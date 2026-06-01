using MyShooter.Audio;
using MyShooter.Combat;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// The player's audio glue: turns gameplay events into sound. It subscribes to the weapon
    /// (fire / reload / hit), the controller (landings + distance-based footsteps), and health
    /// (hurt), and plays procedurally-generated clips from <see cref="ProceduralSfx"/> through
    /// runtime-created <see cref="AudioSource"/>s — so no audio assets need to be authored or
    /// committed. Swapping in real clips later means assigning them here; nothing else changes.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerAudio : MonoBehaviour
    {
        [SerializeField] private Weapon _weapon;
        [SerializeField] private FirstPersonController _controller;
        [SerializeField] private Health _health;

        [Header("Footsteps")]
        [Tooltip("Metres of travel between footstep sounds.")]
        [SerializeField] private float _strideLength = 2.2f;
        [SerializeField, Range(0f, 1f)] private float _footstepVolume = 0.5f;
        [Tooltip("Layers the ground-probe ray tests when picking a footstep surface.")]
        [SerializeField] private LayerMask _surfaceMask = ~0;

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float _fireVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float _reloadVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float _hurtVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _landVolume = 0.6f;

        [Header("Authored clips (optional — leave empty to use the procedural sounds)")]
        [Tooltip("Drop in a real gunshot clip to override the procedural one. Same for the others below.")]
        [SerializeField] private AudioClip _gunshotClip;
        [SerializeField] private AudioClip _reloadClip;
        [SerializeField] private AudioClip _impactClip;
        [SerializeField] private AudioClip _hurtClip;
        [Tooltip("Per-surface footstep clips, indexed by SurfaceType order. Any left empty fall back to procedural.")]
        [SerializeField] private AudioClip[] _footstepClips;

        private AudioSource _weaponSource;
        private AudioSource _bodySource;

        private AudioClip _gunshot, _reload, _impact, _hurt, _meleeSwing;
        private AudioClip[] _footsteps; // one per SurfaceType, indexed by (int)surface
        private float _stepDistance;

        private void Awake()
        {
            if (_controller == null)
                _controller = GetComponent<FirstPersonController>();
            if (_health == null)
                _health = GetComponent<Health>();
            if (_weapon == null)
                _weapon = GetComponentInChildren<Weapon>();

            _weaponSource = CreateSource();
            _bodySource = CreateSource();

            // Use authored clips when assigned, otherwise generate the procedural ones (deterministic, no assets).
            _gunshot = _gunshotClip != null ? _gunshotClip : ProceduralSfx.Gunshot();
            _reload = _reloadClip != null ? _reloadClip : ProceduralSfx.Reload();
            _impact = _impactClip != null ? _impactClip : ProceduralSfx.Impact();
            _hurt = _hurtClip != null ? _hurtClip : ProceduralSfx.Hurt();
            _meleeSwing = ProceduralSfx.MeleeSwing();

            // Pre-bake a footstep variant per surface so playback is allocation-free (authored clip wins if set).
            var surfaces = (SurfaceType[])System.Enum.GetValues(typeof(SurfaceType));
            _footsteps = new AudioClip[surfaces.Length];
            foreach (SurfaceType s in surfaces)
            {
                AudioClip authored = _footstepClips != null && (int)s < _footstepClips.Length ? _footstepClips[(int)s] : null;
                _footsteps[(int)s] = authored != null ? authored : ProceduralSfx.Footstep(s);
            }
        }

        /// <summary>Probes straight down for the surface under the player; defaults to concrete.</summary>
        private AudioClip CurrentFootstep()
        {
            SurfaceType surface = SurfaceType.Concrete;
            Vector3 origin = transform.position + Vector3.up * 0.3f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.6f, _surfaceMask, QueryTriggerInteraction.Ignore))
                surface = SurfaceTag.Resolve(hit.collider);
            return _footsteps[(int)surface];
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // first-person sounds are non-positional
            return source;
        }

        private void OnEnable()
        {
            if (_weapon != null)
            {
                _weapon.Fired += OnFired;
                _weapon.ReloadStarted += OnReloadStarted;
                _weapon.HitRegistered += OnHitRegistered;
            }
            if (_controller != null)
                _controller.Landed += OnLanded;
            if (_health != null)
                _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (_weapon != null)
            {
                _weapon.Fired -= OnFired;
                _weapon.ReloadStarted -= OnReloadStarted;
                _weapon.HitRegistered -= OnHitRegistered;
            }
            if (_controller != null)
                _controller.Landed -= OnLanded;
            if (_health != null)
                _health.Damaged -= OnDamaged;
        }

        private void OnFired()
        {
            bool melee = _weapon != null && _weapon.Config != null && _weapon.Config.IsMelee;
            _weaponSource.PlayOneShot(melee ? _meleeSwing : _gunshot, _fireVolume);
        }
        private void OnReloadStarted() => _weaponSource.PlayOneShot(_reload, _reloadVolume);

        private void OnHitRegistered(bool hitDamageable)
        {
            if (hitDamageable)
                _weaponSource.PlayOneShot(_impact, 0.5f);
        }

        private void OnLanded(float impactSpeed)
        {
            // Ignore the tiny ground-snap "landings"; scale louder with harder impacts.
            if (impactSpeed < 2f)
                return;
            float volume = Mathf.Clamp01(impactSpeed / 8f) * _landVolume;
            _bodySource.PlayOneShot(_impact, volume);
            _stepDistance = 0f; // avoid an immediate footstep right after landing
        }

        private void OnDamaged(DamageInfo _) => _bodySource.PlayOneShot(_hurt, _hurtVolume);

        private void Update()
        {
            if (_controller == null)
                return;

            if (_controller.IsMoving)
            {
                _stepDistance += _controller.PlanarSpeed * Time.deltaTime;
                if (_stepDistance >= _strideLength)
                {
                    _stepDistance -= _strideLength;
                    _bodySource.PlayOneShot(CurrentFootstep(), _footstepVolume);
                }
            }
            else
            {
                _stepDistance = _strideLength; // first step lands promptly when movement resumes
            }
        }
    }
}
