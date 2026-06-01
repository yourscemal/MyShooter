using System;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Lets the player collect ground loot by pressing the interact key (E) while standing near a pickup,
    /// rather than auto-grabbing on contact. Each frame it finds the nearest in-range
    /// <see cref="WeaponPickup"/> / <see cref="AmmoPickup"/> and raises <see cref="PromptChanged"/> so the
    /// HUD can show a "Press E …" prompt; on interact it hands the weapon to the <see cref="PlayerLoadout"/>
    /// (dropping any displaced gun) or tops up ammo. Lives on the player so the Weapons assembly needs no
    /// player reference.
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
        private WeaponPickup _nearbyWeapon;
        private AmmoPickup _nearbyAmmo;
        private string _prompt;

        private void Awake()
        {
            if (_loadout == null) _loadout = GetComponent<PlayerLoadout>();
            // Fall back to the loadout's shared InputReader if the reference wasn't wired in the scene —
            // otherwise the interact (E) event is never subscribed and ground loot can't be picked up.
            if (_input == null && _loadout != null) _input = _loadout.Input;
        }

        private void OnEnable()  { if (_input != null) _input.InteractPerformed += Collect; }
        private void OnDisable() { if (_input != null) _input.InteractPerformed -= Collect; }

        private void Update()
        {
            // Find the nearest pickup in reach and publish a prompt for it.
            _nearbyWeapon = null;
            _nearbyAmmo = null;
            float best = float.MaxValue;
            Vector3 centre = transform.position + Vector3.up * 0.6f;
            int n = Physics.OverlapSphereNonAlloc(centre, _pickupRadius, _hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider col = _hits[i];
                if (col == null) continue;
                float d = (col.transform.position - centre).sqrMagnitude;

                var wp = col.GetComponentInParent<WeaponPickup>();
                if (wp != null && wp.CanPickup && d < best) { best = d; _nearbyWeapon = wp; _nearbyAmmo = null; continue; }
                if (_nearbyWeapon == null)
                {
                    var ap = col.GetComponentInParent<AmmoPickup>();
                    if (ap != null && d < best) { best = d; _nearbyAmmo = ap; }
                }
            }

            string prompt = _nearbyWeapon != null
                ? $"Press E to equip {_nearbyWeapon.Config.DisplayName}"
                : _nearbyAmmo != null ? "Press E for Ammo" : null;
            if (prompt != _prompt)
            {
                _prompt = prompt;
                PromptChanged?.Invoke(prompt);
            }
        }

        private void Collect()
        {
            if (_nearbyWeapon != null)
            {
                WeaponConfig dropped = _loadout.PickUpWeapon(_nearbyWeapon.Config);
                Destroy(_nearbyWeapon.gameObject);
                if (dropped != null)
                    WeaponPickup.Spawn(dropped, transform.position + transform.forward * _dropForward, armDelay: 1f);
                _nearbyWeapon = null;
                SetPromptNull();
            }
            else if (_nearbyAmmo != null)
            {
                if (_loadout.AddReserveAmmo(_nearbyAmmo.Amount))
                {
                    Destroy(_nearbyAmmo.gameObject);
                    _nearbyAmmo = null;
                    SetPromptNull();
                }
            }
        }

        private void SetPromptNull()
        {
            _prompt = null;
            PromptChanged?.Invoke(null);
        }
    }
}
