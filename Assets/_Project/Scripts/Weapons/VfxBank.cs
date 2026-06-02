using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>
    /// A data-driven bank of authored combat VFX prefabs, resolved once from <c>Resources/VfxBank</c>.
    /// Mirrors <c>SfxBank</c>: drop authored particle prefabs (e.g. War FX) into one diffable asset and the
    /// weapon/viewmodel use them, with code fallbacks when a field is empty. Covers every weapon — including
    /// the battle-royale configs built at runtime — because it's a single global asset, not a per-config ref.
    /// </summary>
    [CreateAssetMenu(menuName = "MyShooter/VFX Bank", fileName = "VfxBank")]
    public class VfxBank : ScriptableObject
    {
        [Tooltip("Spawned at a hitscan hit point (oriented to the surface normal). Empty = primitive fallback.")]
        public GameObject BulletImpact;
        [Tooltip("Optional muzzle flash prefab for the first-person viewmodel. Empty = procedural flash.")]
        public GameObject MuzzleFlash;
        [Tooltip("Seconds before a spawned impact effect is recycled.")]
        public float ImpactLifetime = 1.6f;

        private static VfxBank _active;
        private static bool _looked;

        /// <summary>The project's VFX bank, or null if none is present (code fallbacks used). Cached.</summary>
        public static VfxBank Active
        {
            get
            {
                if (!_looked)
                {
                    _active = Resources.Load<VfxBank>("VfxBank");
                    _looked = true;
                }
                return _active;
            }
        }
    }
}
