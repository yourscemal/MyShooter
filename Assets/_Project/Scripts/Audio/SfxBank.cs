using UnityEngine;

namespace MyShooter.Audio
{
    /// <summary>
    /// A data-driven bank of authored sound effects, resolved once from <c>Resources/SfxBank</c> at runtime.
    /// This is the migration path documented for the procedural SFX (decision 3 in the roadmap): drop real
    /// <see cref="AudioClip"/>s into one diffable asset and they override the synthesized fallbacks — with no
    /// per-scene wiring (the player isn't a prefab, so serialized references on it break silently).
    ///
    /// <para>Any field left empty keeps the procedural sound from <see cref="ProceduralSfx"/>. Consumers
    /// (e.g. <c>PlayerAudio</c>) read these through <see cref="Active"/> and fall back per-clip.</para>
    /// </summary>
    [CreateAssetMenu(menuName = "MyShooter/SFX Bank", fileName = "SfxBank")]
    public class SfxBank : ScriptableObject
    {
        [Tooltip("Gunshot one-shot for ranged weapons.")]
        public AudioClip Gunshot;
        [Tooltip("Magazine reload (rounds remaining).")]
        public AudioClip Reload;
        [Tooltip("Reload from empty (bolt/charging). Falls back to Reload, then procedural.")]
        public AudioClip ReloadEmpty;
        [Tooltip("Bullet impact on a damageable/surface.")]
        public AudioClip Impact;
        [Tooltip("Player hurt sting. Usually left empty (procedural).")]
        public AudioClip Hurt;
        [Tooltip("Melee swing whoosh. Usually left empty (procedural).")]
        public AudioClip MeleeSwing;
        [Tooltip("Grenade / explosive blast.")]
        public AudioClip Explosion;

        [Tooltip("Per-surface footstep clips, indexed by SurfaceType order. Any left empty fall back to procedural.")]
        public AudioClip[] Footsteps;

        private static SfxBank _active;
        private static bool _looked;

        /// <summary>The project's bank, or null if none is present (everything stays procedural). Cached.</summary>
        public static SfxBank Active
        {
            get
            {
                if (!_looked)
                {
                    _active = Resources.Load<SfxBank>("SfxBank");
                    _looked = true;
                }
                return _active;
            }
        }
    }
}
