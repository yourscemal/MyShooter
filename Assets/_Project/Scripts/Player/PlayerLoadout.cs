using System;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// The player's carried weapons and the active selection. Switching (Q / gamepad north, or the HUD's
    /// weapon buttons) swaps the runtime <see cref="Weapon"/>'s config and ammo, remembering each slot's
    /// remaining ammo, and re-mounts the matching model on the third-person body's <see cref="WeaponMount"/>.
    ///
    /// <para>Note: the animated first-person viewmodel is currently rigged to the assault-rifle arms, so the
    /// on-screen FP gun stays that rig regardless of slot — but stats, ammo, recoil, and the third-person /
    /// world weapon all switch. A second rigged viewmodel would complete the visual swap (see ROADMAP).</para>
    /// </summary>
    public class PlayerLoadout : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [SerializeField] private Weapon _weapon;
        [Tooltip("Third-person body weapon mount (re-mounted on switch). Auto-resolved from children.")]
        [SerializeField] private WeaponMount _bodyMount;
        [Tooltip("Carried weapons, in slot order (slot 1 = primary).")]
        [SerializeField] private WeaponConfig[] _weapons;

        public WeaponConfig[] Weapons => _weapons;
        public int ActiveSlot { get; private set; }
        public WeaponConfig ActiveConfig => _weapons != null && ActiveSlot < _weapons.Length ? _weapons[ActiveSlot] : null;

        /// <summary>Raised when the active slot changes (new slot index). HUD listens to re-highlight.</summary>
        public event Action<int> ActiveSlotChanged;
        /// <summary>Raised once the loadout is initialised (HUD listens to build the slot list).</summary>
        public event Action LoadoutReady;

        private int[] _magazine;
        private int[] _reserve;

        private void Awake()
        {
            if (_weapon == null) _weapon = GetComponentInChildren<Weapon>();
            if (_bodyMount == null) _bodyMount = GetComponentInChildren<WeaponMount>();

            // Seed per-slot ammo from each config.
            int n = _weapons != null ? _weapons.Length : 0;
            _magazine = new int[n];
            _reserve = new int[n];
            for (int i = 0; i < n; i++)
            {
                _magazine[i] = _weapons[i] != null ? _weapons[i].MagazineSize : 0;
                _reserve[i] = _weapons[i] != null ? _weapons[i].ReserveAmmo : 0;
            }
        }

        private void Start()
        {
            // Default the active slot to whatever the Weapon already had configured, else slot 0.
            if (_weapon != null && _weapon.Config != null && _weapons != null)
                for (int i = 0; i < _weapons.Length; i++)
                    if (_weapons[i] == _weapon.Config) { ActiveSlot = i; break; }

            EquipSlot(ActiveSlot, refill: true);
            LoadoutReady?.Invoke();
        }

        private void OnEnable()
        {
            if (_input != null) _input.SwapWeaponPerformed += CycleNext;
        }

        private void OnDisable()
        {
            if (_input != null) _input.SwapWeaponPerformed -= CycleNext;
        }

        /// <summary>Cycles to the next carried weapon (wraps).</summary>
        public void CycleNext()
        {
            if (_weapons == null || _weapons.Length < 2)
                return;
            SelectSlot((ActiveSlot + 1) % _weapons.Length);
        }

        /// <summary>Selects a specific slot (used by the HUD weapon buttons).</summary>
        public void SelectSlot(int slot)
        {
            if (_weapons == null || slot < 0 || slot >= _weapons.Length || slot == ActiveSlot || _weapons[slot] == null)
                return;
            RememberCurrentAmmo();
            ActiveSlot = slot;
            EquipSlot(slot, refill: false);
            ActiveSlotChanged?.Invoke(slot);
        }

        private void RememberCurrentAmmo()
        {
            if (_weapon == null || _magazine == null || ActiveSlot >= _magazine.Length)
                return;
            _magazine[ActiveSlot] = _weapon.Magazine;
            _reserve[ActiveSlot] = _weapon.Reserve;
        }

        private void EquipSlot(int slot, bool refill)
        {
            if (_weapon == null || _weapons == null || slot >= _weapons.Length)
                return;
            WeaponConfig cfg = _weapons[slot];
            if (refill)
                _weapon.Equip(cfg);
            else
                _weapon.Equip(cfg, _magazine[slot], _reserve[slot]);
            if (_bodyMount != null)
                _bodyMount.SetWeapon(cfg);
        }
    }
}
