using System;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Lets the player collect ground loot by pressing the interact key (E) while standing near a pickup.
    /// Each frame it finds the nearest in-range pickup — weapon, ammo, consumable (heal/armour), or
    /// attachment — and raises <see cref="PromptChanged"/> so the HUD can show a "Press E …" prompt; on
    /// interact it routes the item to the <see cref="PlayerLoadout"/> (weapons / attachments) or the
    /// <see cref="PlayerInventory"/> (consumables / ammo). Lives on the player so the Weapons assembly needs
    /// no player reference.
    /// </summary>
    [RequireComponent(typeof(PlayerLoadout))]
    public class PlayerLooter : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [SerializeField] private PlayerLoadout _loadout;
        [Tooltip("Reach within which ground loot can be picked up.")]
        [SerializeField] private float _pickupRadius = 2.2f;
        [Tooltip("How far in front the swapped-out weapon is tossed when you pick up a new one.")]
        [SerializeField] private float _dropForward = 1.3f;

        /// <summary>Current loot prompt (e.g. "Press E to equip MP7"), or null when nothing is in reach.</summary>
        public event Action<string> PromptChanged;

        private readonly Collider[] _hits = new Collider[24];
        private PlayerInventory _inventory;
        private WeaponPickup _nearbyWeapon;
        private AmmoPickup _nearbyAmmo;
        private ConsumablePickup _nearbyConsumable;
        private AttachmentPickup _nearbyAttachment;
        private string _prompt;

        private void Awake()
        {
            if (_loadout == null) _loadout = GetComponent<PlayerLoadout>();
            if (_input == null && _loadout != null) _input = _loadout.Input;
            _inventory = GetComponent<PlayerInventory>();
            if (_inventory == null) _inventory = gameObject.AddComponent<PlayerInventory>();
        }

        private void OnEnable()  { if (_input != null) _input.InteractPerformed += Collect; }
        private void OnDisable() { if (_input != null) _input.InteractPerformed -= Collect; }

        private void Update()
        {
            _nearbyWeapon = null; _nearbyAmmo = null; _nearbyConsumable = null; _nearbyAttachment = null;
            float best = float.MaxValue;
            Vector3 centre = transform.position + Vector3.up * 0.6f;
            int n = Physics.OverlapSphereNonAlloc(centre, _pickupRadius, _hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider col = _hits[i];
                if (col == null) continue;
                float d = (col.transform.position - centre).sqrMagnitude;
                if (d >= best) continue;

                var wp = col.GetComponentInParent<WeaponPickup>();
                if (wp != null && wp.CanPickup) { best = d; SetNearest(wp, null, null, null); continue; }
                var cp = col.GetComponentInParent<ConsumablePickup>();
                if (cp != null) { best = d; SetNearest(null, null, cp, null); continue; }
                var atp = col.GetComponentInParent<AttachmentPickup>();
                if (atp != null) { best = d; SetNearest(null, null, null, atp); continue; }
                var ap = col.GetComponentInParent<AmmoPickup>();
                if (ap != null) { best = d; SetNearest(null, ap, null, null); continue; }
            }

            string prompt =
                _nearbyWeapon != null ? $"Press E to equip {_nearbyWeapon.Config.DisplayName}" :
                _nearbyConsumable != null ? $"Press E to pick up {_nearbyConsumable.Config.DisplayName}" :
                _nearbyAttachment != null ? $"Press E to fit {_nearbyAttachment.Attachment.DisplayName}" :
                _nearbyAmmo != null ? "Press E for Ammo" : null;
            if (prompt != _prompt)
            {
                _prompt = prompt;
                PromptChanged?.Invoke(prompt);
            }
        }

        private void SetNearest(WeaponPickup w, AmmoPickup a, ConsumablePickup c, AttachmentPickup at)
        {
            _nearbyWeapon = w; _nearbyAmmo = a; _nearbyConsumable = c; _nearbyAttachment = at;
        }

        private void Collect()
        {
            if (_nearbyWeapon != null)
            {
                WeaponConfig dropped = _loadout.PickUpWeapon(_nearbyWeapon.Config);
                Destroy(_nearbyWeapon.gameObject);
                if (dropped != null)
                    WeaponPickup.Spawn(dropped, transform.position + transform.forward * _dropForward, armDelay: 1f);
                SetPromptNull();
            }
            else if (_nearbyConsumable != null)
            {
                _inventory.Add(_nearbyConsumable.Config, Mathf.Max(1, _nearbyConsumable.Config.PickupCount));
                Destroy(_nearbyConsumable.gameObject);
                SetPromptNull();
            }
            else if (_nearbyAttachment != null)
            {
                if (_loadout.FitAttachment(_nearbyAttachment.Attachment))
                {
                    Destroy(_nearbyAttachment.gameObject);
                    SetPromptNull();
                }
            }
            else if (_nearbyAmmo != null)
            {
                if (_loadout.AddReserveAmmo(_nearbyAmmo.Amount))
                {
                    Destroy(_nearbyAmmo.gameObject);
                    SetPromptNull();
                }
            }
        }

        private void SetPromptNull()
        {
            _nearbyWeapon = null; _nearbyAmmo = null; _nearbyConsumable = null; _nearbyAttachment = null;
            _prompt = null;
            PromptChanged?.Invoke(null);
        }
    }
}
