using System.Collections.Generic;
using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>
    /// The single source of truth for which <see cref="WeaponAttachment"/>s exist. Prefers authored assets
    /// in <c>Resources/Loot</c> (the project's data-driven path); when none are committed it synthesizes the
    /// built-in set once and caches it for the session. Used by the menu loadout (pre-match fitting), the
    /// player spawn (resolving persisted names), and battle royale's ground-loot pool — so all three always
    /// agree on what an attachment name means.
    /// </summary>
    public static class AttachmentCatalog
    {
        private static WeaponAttachment[] _all;

        /// <summary>Every available attachment (authored if present, else the built-in set).</summary>
        public static IReadOnlyList<WeaponAttachment> All
        {
            get
            {
                if (_all == null || _all.Length == 0 || _all[0] == null) Load();
                return _all;
            }
        }

        /// <summary>Finds an attachment by display name (case-insensitive), or null.</summary>
        public static WeaponAttachment Find(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return null;
            foreach (var a in All)
                if (a != null && string.Equals(a.DisplayName, displayName, System.StringComparison.OrdinalIgnoreCase))
                    return a;
            return null;
        }

        /// <summary>All attachments that fit the given slot, in catalog order.</summary>
        public static List<WeaponAttachment> OptionsFor(AttachmentSlot slot)
        {
            var list = new List<WeaponAttachment>();
            foreach (var a in All)
                if (a != null && a.Slot == slot)
                    list.Add(a);
            return list;
        }

        private static void Load()
        {
            var authored = Resources.LoadAll<WeaponAttachment>("Loot");
            _all = authored != null && authored.Length > 0 ? authored : BuildDefaults();
        }

        // The built-in set (previously private to BattleRoyale). Created once per session; instances are
        // plain data SOs so surviving scene loads via the static cache is safe.
        private static WeaponAttachment[] BuildDefaults()
        {
            WeaponAttachment Make(string n, AttachmentSlot s, Rarity r,
                float dmg, float fr, float spread, float recoil, float ads, float mag)
            {
                var a = ScriptableObject.CreateInstance<WeaponAttachment>();
                a.hideFlags = HideFlags.DontUnloadUnusedAsset;
                a.DisplayName = n; a.Slot = s; a.Rarity = r;
                a.DamageMultiplier = dmg; a.FireRateMultiplier = fr; a.SpreadMultiplier = spread;
                a.RecoilMultiplier = recoil; a.AdsSpeedMultiplier = ads; a.MagazineMultiplier = mag;
                return a;
            }
            return new[]
            {
                Make("Red Dot", AttachmentSlot.Optic, Rarity.Uncommon, 1f, 1f, 1f, 1f, 1.35f, 1f),
                Make("Tactical Scope", AttachmentSlot.Optic, Rarity.Rare, 1f, 1f, 0.85f, 1f, 1.15f, 1f),
                Make("Extended Mag", AttachmentSlot.Magazine, Rarity.Rare, 1f, 1f, 1f, 1f, 1f, 1.5f),
                Make("Quickdraw Mag", AttachmentSlot.Magazine, Rarity.Uncommon, 1f, 1f, 1f, 1f, 1.25f, 1.15f),
                Make("Compensator", AttachmentSlot.Barrel, Rarity.Uncommon, 1f, 1f, 1f, 0.7f, 1f, 1f),
                Make("Heavy Barrel", AttachmentSlot.Barrel, Rarity.Epic, 1.2f, 0.95f, 1f, 1.12f, 1f, 1f),
                Make("Vertical Grip", AttachmentSlot.Grip, Rarity.Uncommon, 1f, 1f, 0.7f, 1f, 1f, 1f),
                Make("Stippled Grip", AttachmentSlot.Grip, Rarity.Rare, 1f, 1.06f, 1f, 0.88f, 1.1f, 1f),
            };
        }
    }
}
