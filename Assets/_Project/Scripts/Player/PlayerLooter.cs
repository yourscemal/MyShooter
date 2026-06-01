using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Detects ground loot the player walks over and consumes it: a <see cref="WeaponPickup"/> goes to the
    /// <see cref="PlayerLoadout"/> (which equips it and returns any displaced gun, dropped back onto the
    /// ground in front of the player), and an <see cref="AmmoPickup"/> tops up reserve ammo. Lives on the
    /// player so the Weapons assembly stays free of any player reference. Relies on the player's
    /// <see cref="CharacterController"/> generating trigger callbacks against the pickups' trigger colliders.
    /// </summary>
    [RequireComponent(typeof(PlayerLoadout))]
    public class PlayerLooter : MonoBehaviour
    {
        [SerializeField] private PlayerLoadout _loadout;
        [Tooltip("Reach within which ground loot is collected.")]
        [SerializeField] private float _pickupRadius = 1.5f;
        [Tooltip("How far in front the swapped-out weapon is tossed when you pick up a new one.")]
        [SerializeField] private float _dropForward = 1.3f;

        private readonly Collider[] _hits = new Collider[16];

        private void Awake()
        {
            if (_loadout == null) _loadout = GetComponent<PlayerLoadout>();
        }

        // Proximity poll rather than OnTriggerEnter — reliable against a CharacterController and for any
        // walk-over (trigger callbacks can miss fast/teleported moves).
        private void Update()
        {
            Vector3 centre = transform.position + Vector3.up * 0.6f;
            int n = Physics.OverlapSphereNonAlloc(centre, _pickupRadius, _hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider col = _hits[i];
                if (col == null) continue;

                var weapon = col.GetComponentInParent<WeaponPickup>();
                if (weapon != null)
                {
                    if (!weapon.CanPickup) continue;
                    WeaponConfig dropped = _loadout.PickUpWeapon(weapon.Config);
                    Destroy(weapon.gameObject);
                    if (dropped != null)
                        WeaponPickup.Spawn(dropped, transform.position + transform.forward * _dropForward, armDelay: 1f);
                    return;
                }

                var ammo = col.GetComponentInParent<AmmoPickup>();
                if (ammo != null && _loadout.AddReserveAmmo(ammo.Amount))
                    Destroy(ammo.gameObject);
            }
        }
    }
}
