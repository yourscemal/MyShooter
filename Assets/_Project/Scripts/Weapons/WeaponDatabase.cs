using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>
    /// A code-resolved registry of every <see cref="WeaponConfig"/> the game ships, stored as a single
    /// asset at <c>Resources/WeaponDatabase.asset</c>. The front-end loadout screen lists the selectable
    /// primaries from it, and <c>PlayerLoadout</c> resolves the player's chosen weapon by name at spawn —
    /// neither needs a per-scene serialized reference (the player is not a prefab). This is the same
    /// "one diffable asset, resolved in code" pattern used by <c>SfxBank</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponDatabase", menuName = "MyShooter/Weapon Database")]
    public class WeaponDatabase : ScriptableObject
    {
        [Tooltip("All weapon configs the game can offer (primaries + melee). Order is the loadout list order.")]
        [SerializeField] private WeaponConfig[] _weapons;

        private static WeaponDatabase _instance;

        /// <summary>The shared instance loaded from <c>Resources/WeaponDatabase</c> (null if absent).</summary>
        public static WeaponDatabase Instance =>
            _instance != null ? _instance : _instance = Resources.Load<WeaponDatabase>("WeaponDatabase");

        /// <summary>All registered weapons (never null).</summary>
        public WeaponConfig[] All => _weapons ?? System.Array.Empty<WeaponConfig>();

        /// <summary>Resolves a weapon config by its asset name (case-insensitive), or null if unknown.</summary>
        public WeaponConfig Resolve(string assetName)
        {
            if (string.IsNullOrEmpty(assetName) || _weapons == null) return null;
            foreach (var w in _weapons)
                if (w != null && string.Equals(w.name, assetName, System.StringComparison.OrdinalIgnoreCase))
                    return w;
            return null;
        }

        /// <summary>Convenience static resolve against <see cref="Instance"/> (null-safe).</summary>
        public static WeaponConfig Find(string assetName) =>
            Instance != null ? Instance.Resolve(assetName) : null;
    }
}
