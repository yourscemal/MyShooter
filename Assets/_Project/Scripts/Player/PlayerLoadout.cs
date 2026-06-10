using System;
using System.Collections.Generic;
using MyShooter.Audio;
using MyShooter.Core;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// The player's carried weapons and active selection. Holds an optional permanent <see cref="_knife"/>
    /// slot (never dropped) plus gun slots seeded from <see cref="_startingWeapons"/>. In battle royale you
    /// start with just the knife and scavenge guns: <see cref="PickUpWeapon"/> fills the gun slot and
    /// returns the weapon it displaced (so the looter can drop it on the ground), playing an equip sound.
    /// Switching (Q / gamepad north, or the HUD) swaps the runtime <see cref="Weapon"/>'s config + ammo and
    /// re-mounts the third-person model.
    ///
    /// <para>Note: the animated first-person viewmodel is rigged to the assault-rifle arms, so the on-screen
    /// FP gun stays that rig regardless of slot — stats, ammo, recoil, and the third-person weapon switch.</para>
    /// </summary>
    public class PlayerLoadout : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [SerializeField] private Weapon _weapon;
        [SerializeField] private WeaponMount _bodyMount;
        [Tooltip("Guns the player starts with (slot order). Empty for battle-royale (scavenge from the ground).")]
        [SerializeField] private WeaponConfig[] _startingWeapons;
        [Tooltip("Optional permanent melee kept as the last slot and never dropped (the knife).")]
        [SerializeField] private WeaponConfig _knife;
        [Tooltip("How many gun slots the player can carry (battle-royale style: 2 primaries + the knife).")]
        [SerializeField] private int _maxGuns = 2;

        /// <summary>The shared input reader this loadout uses (so sibling player components can reuse it).</summary>
        public InputReader Input => _input;

        public int ActiveSlot { get; private set; }
        public WeaponConfig[] Weapons => _slots.ToArray();
        public WeaponConfig ActiveConfig => ActiveSlot < _slots.Count ? _slots[ActiveSlot] : null;

        /// <summary>Raised when the active slot changes (new slot index).</summary>
        public event Action<int> ActiveSlotChanged;
        /// <summary>Raised when the loadout is first built or its contents change (HUD rebuilds the strip).</summary>
        public event Action LoadoutReady;

        private readonly List<WeaponConfig> _slots = new();
        private readonly List<int> _mag = new();
        private readonly List<int> _reserve = new();
        private readonly List<List<WeaponAttachment>> _attachments = new(); // per slot
        private int _knifeIndex = -1;
        private AudioSource _equipSource;

        /// <summary>Attachments fitted to the active weapon (for the HUD), or null.</summary>
        public IReadOnlyList<WeaponAttachment> ActiveAttachments =>
            ActiveSlot >= 0 && ActiveSlot < _attachments.Count ? _attachments[ActiveSlot] : null;

        private void Awake()
        {
            if (_weapon == null) _weapon = GetComponentInChildren<Weapon>();
            if (_bodyMount == null) _bodyMount = GetComponentInChildren<WeaponMount>();

            _equipSource = gameObject.AddComponent<AudioSource>();
            _equipSource.playOnAwake = false;
            _equipSource.spatialBlend = 0f;

            // Seed starting guns. In modes that grant a starting gun (TDM / FFA — their player carries one
            // in _startingWeapons), the player's chosen Loadout primary replaces the first gun. Battle
            // royale's player carries no starting gun (scavenge-only), so nothing is swapped in and the
            // loadout choice is intentionally ignored there.
            WeaponConfig chosen = WeaponDatabase.Find(GameSettings.SelectedWeapon);
            bool swappedPrimary = false;
            if (_startingWeapons != null)
                foreach (var w in _startingWeapons)
                {
                    if (w == null) continue;
                    WeaponConfig use = w;
                    if (!swappedPrimary && chosen != null && !chosen.IsMelee && !w.IsMelee)
                    {
                        use = chosen;
                        swappedPrimary = true;
                    }
                    AddSlot(use);
                }
            if (_knife != null)
            {
                AddSlot(_knife);
                _knifeIndex = _slots.Count - 1;
            }

            ApplyPersistedAttachments();
        }

        /// <summary>
        /// Fits the attachments chosen in the menu Loadout screen onto each starting gun (resolved by name
        /// through <see cref="AttachmentCatalog"/>). Battle royale spawns with no guns, so this is naturally
        /// a no-op there — scavenged weapons arrive bare, exactly as before.
        /// </summary>
        private void ApplyPersistedAttachments()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                WeaponConfig cfg = _slots[i];
                if (cfg == null || cfg.IsMelee) continue;
                foreach (string name in GameSettings.GetWeaponAttachments(cfg.name))
                {
                    WeaponAttachment a = AttachmentCatalog.Find(name);
                    if (a == null) continue;
                    _attachments[i].RemoveAll(x => x != null && x.Slot == a.Slot);
                    _attachments[i].Add(a);
                }
            }
        }

        private void Start()
        {
            if (_slots.Count == 0)
                return;
            // Match whatever the Weapon already had, else the first slot.
            if (_weapon != null && _weapon.Config != null)
                for (int i = 0; i < _slots.Count; i++)
                    if (_slots[i] == _weapon.Config) { ActiveSlot = i; break; }
            EquipSlot(ActiveSlot, refill: true, sound: false);
            LoadoutReady?.Invoke();
        }

        private void OnEnable()  { if (_input != null) _input.SwapWeaponPerformed += CycleNext; }
        private void OnDisable() { if (_input != null) _input.SwapWeaponPerformed -= CycleNext; }

        private void AddSlot(WeaponConfig cfg)
        {
            _slots.Add(cfg);
            _mag.Add(cfg != null ? cfg.MagazineSize : 0);
            _reserve.Add(cfg != null ? cfg.ReserveAmmo : 0);
            _attachments.Add(new List<WeaponAttachment>());
        }

        /// <summary>Number of (non-knife) gun slots currently filled.</summary>
        private int GunCount()
        {
            int n = 0;
            for (int i = 0; i < _slots.Count; i++)
                if (i != _knifeIndex && _slots[i] != null) n++;
            return n;
        }

        public void CycleNext()
        {
            if (_slots.Count < 2) return;
            SelectSlot((ActiveSlot + 1) % _slots.Count);
        }

        public void SelectSlot(int slot)
        {
            if (slot < 0 || slot >= _slots.Count || slot == ActiveSlot || _slots[slot] == null) return;
            RememberCurrentAmmo();
            ActiveSlot = slot;
            EquipSlot(slot, refill: false, sound: true);
            ActiveSlotChanged?.Invoke(slot);
        }

        /// <summary>
        /// Picks up a ground weapon: fills the (first non-knife) gun slot, equipping it, and returns the
        /// weapon it replaced so the caller can drop it — or null if a slot was empty. Plays the equip sound.
        /// </summary>
        public WeaponConfig PickUpWeapon(WeaponConfig gun)
        {
            if (gun == null) return null;
            RememberCurrentAmmo();

            WeaponConfig dropped = null;
            int gunSlot;
            if (GunCount() < _maxGuns)
            {
                // Room for another gun — add a new slot before the knife (nothing dropped).
                int at = _knifeIndex >= 0 ? _knifeIndex : _slots.Count;
                _slots.Insert(at, gun);
                _mag.Insert(at, gun.MagazineSize);
                _reserve.Insert(at, gun.ReserveAmmo);
                _attachments.Insert(at, new List<WeaponAttachment>());
                if (_knifeIndex >= 0) _knifeIndex++;
                gunSlot = at;
            }
            else
            {
                // Full — swap the held gun (or the first gun if the knife is out); the old one is dropped.
                gunSlot = ActiveSlot != _knifeIndex && _slots[ActiveSlot] != null ? ActiveSlot : FirstGunSlot();
                dropped = _slots[gunSlot];
                _slots[gunSlot] = gun;
                _mag[gunSlot] = gun.MagazineSize;
                _reserve[gunSlot] = gun.ReserveAmmo;
                _attachments[gunSlot].Clear(); // a fresh weapon arrives bare
            }

            ActiveSlot = gunSlot;
            EquipSlot(gunSlot, refill: false, sound: true);
            LoadoutReady?.Invoke();
            ActiveSlotChanged?.Invoke(gunSlot);
            return dropped;
        }

        /// <summary>
        /// Fits an attachment to the active weapon's matching slot (replacing any same-slot attachment) and
        /// re-applies it. Returns false for the knife or when nothing is held.
        /// </summary>
        public bool FitAttachment(WeaponAttachment attachment)
        {
            if (attachment == null || ActiveSlot < 0 || ActiveSlot >= _slots.Count) return false;
            WeaponConfig cfg = _slots[ActiveSlot];
            if (cfg == null || cfg.IsMelee) return false;

            List<WeaponAttachment> list = _attachments[ActiveSlot];
            list.RemoveAll(x => x != null && x.Slot == attachment.Slot);
            list.Add(attachment);
            if (_weapon != null) _weapon.SetAttachments(list);
            ActiveSlotChanged?.Invoke(ActiveSlot); // HUD refresh
            return true;
        }

        /// <summary>Adds reserve ammo to the active weapon (ammo pickup). Returns true if any was needed.</summary>
        public bool AddReserveAmmo(int amount)
        {
            if (_weapon == null || _weapon.Config == null) return false;
            _weapon.AddReserve(amount);
            if (ActiveSlot < _reserve.Count) _reserve[ActiveSlot] = _weapon.Reserve;
            return true;
        }

        private int FirstGunSlot()
        {
            for (int i = 0; i < _slots.Count; i++)
                if (i != _knifeIndex && _slots[i] != null) return i;
            return -1;
        }

        private void RememberCurrentAmmo()
        {
            if (_weapon == null || ActiveSlot >= _mag.Count) return;
            _mag[ActiveSlot] = _weapon.Magazine;
            _reserve[ActiveSlot] = _weapon.Reserve;
        }

        private void EquipSlot(int slot, bool refill, bool sound)
        {
            if (_weapon == null || slot >= _slots.Count) return;
            WeaponConfig cfg = _slots[slot];
            _weapon.SetAttachments(_attachments[slot]); // attachments first so Equip sees effective mag size
            if (refill) _weapon.Equip(cfg);
            else _weapon.Equip(cfg, _mag[slot], _reserve[slot]);
            if (_bodyMount != null) _bodyMount.SetWeapon(cfg);
            if (sound && _equipSource != null) _equipSource.PlayOneShot(ProceduralSfx.Equip(), 0.7f);
        }
    }
}
