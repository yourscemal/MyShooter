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

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float _fireVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float _reloadVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float _hurtVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _landVolume = 0.6f;

        private AudioSource _weaponSource;
        private AudioSource _bodySource;

        private AudioClip _gunshot, _reload, _footstep, _impact, _hurt;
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

            // Generate placeholder clips once. Cheap, deterministic, no assets.
            _gunshot = ProceduralSfx.Gunshot();
            _reload = ProceduralSfx.Reload();
            _footstep = ProceduralSfx.Footstep();
            _impact = ProceduralSfx.Impact();
            _hurt = ProceduralSfx.Hurt();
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

        private void OnFired() => _weaponSource.PlayOneShot(_gunshot, _fireVolume);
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
                    _bodySource.PlayOneShot(_footstep, _footstepVolume);
                }
            }
            else
            {
                _stepDistance = _strideLength; // first step lands promptly when movement resumes
            }
        }
    }
}
