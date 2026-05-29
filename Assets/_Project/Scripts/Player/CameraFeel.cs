using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Procedural first-person camera "feel": view headbob while moving, a spring landing dip, and a
    /// decaying recoil shake on each shot. It does <b>not</b> write any transform itself — it exposes
    /// additive <see cref="PositionOffset"/> / <see cref="RotationOffset"/> that
    /// <see cref="FirstPersonController"/> composites on top of the aimed camera pose. Keeping a single
    /// transform writer (the controller) avoids two systems fighting over the camera each frame.
    ///
    /// Field of view is intentionally left to <see cref="PlayerWeapons"/> (ADS + sprint kick) so FOV has
    /// one owner too.
    /// </summary>
    public class CameraFeel : MonoBehaviour
    {
        [Header("Headbob")]
        [Tooltip("Bob cycles per second at walking speed.")]
        [SerializeField] private float _bobFrequency = 1.9f;
        [Tooltip("Extra frequency multiplier while sprinting.")]
        [SerializeField] private float _sprintFrequencyScale = 1.5f;
        [SerializeField] private float _bobVertical = 0.045f;
        [SerializeField] private float _bobHorizontal = 0.035f;
        [Tooltip("View roll (degrees) coupled to the horizontal bob.")]
        [SerializeField] private float _bobRoll = 0.6f;
        [Tooltip("Seconds to blend bob in/out as movement starts/stops.")]
        [SerializeField] private float _bobBlendTime = 0.18f;

        [Header("Landing dip (spring)")]
        [SerializeField] private float _landStiffness = 140f;
        [SerializeField] private float _landDamping = 14f;
        [Tooltip("Downward dip velocity per m/s of impact speed.")]
        [SerializeField] private float _landImpulseScale = 0.02f;
        [Tooltip("Pitch (degrees) per metre of dip.")]
        [SerializeField] private float _landPitch = 80f;
        [SerializeField] private float _maxLandImpulse = 0.12f;

        [Header("Recoil shake")]
        [Tooltip("Trauma added per shot (0..1).")]
        [SerializeField] private float _shakePerShot = 0.35f;
        [SerializeField] private float _shakeDecay = 2.2f;
        [Tooltip("Max angular shake (degrees) at full trauma.")]
        [SerializeField] private float _shakeAngle = 2.5f;
        [SerializeField] private float _shakeFrequency = 26f;

        [SerializeField] private Weapon _weapon;
        private FirstPersonController _controller;

        private float _bobPhase;
        private float _bobWeight;
        private float _landOffset;   // metres (negative = dipped down)
        private float _landVelocity;
        private float _trauma;       // 0..1
        private Vector2 _shakeSeed;

        /// <summary>Additive local-space position offset for the camera this frame.</summary>
        public Vector3 PositionOffset { get; private set; }

        /// <summary>Additive local-space rotation offset for the camera this frame.</summary>
        public Quaternion RotationOffset { get; private set; } = Quaternion.identity;

        private void Awake()
        {
            _controller = GetComponentInParent<FirstPersonController>();
            if (_weapon == null)
                _weapon = GetComponentInChildren<Weapon>();
            _shakeSeed = new Vector2(Random.value * 100f, Random.value * 100f);
        }

        private void OnEnable()
        {
            if (_controller != null)
                _controller.Landed += OnLanded;
            if (_weapon != null)
                _weapon.Fired += OnFired;
        }

        private void OnDisable()
        {
            if (_controller != null)
                _controller.Landed -= OnLanded;
            if (_weapon != null)
                _weapon.Fired -= OnFired;
        }

        private void OnLanded(float impactSpeed) =>
            _landVelocity -= Mathf.Min(impactSpeed * _landImpulseScale, _maxLandImpulse);

        private void OnFired() => _trauma = Mathf.Min(1f, _trauma + _shakePerShot);

        /// <summary>
        /// Advances the procedural state by <paramref name="dt"/> using the given controller's motion,
        /// then refreshes <see cref="PositionOffset"/> / <see cref="RotationOffset"/>. Driven by
        /// <see cref="FirstPersonController"/> so update order is deterministic.
        /// </summary>
        public void Advance(float dt, FirstPersonController controller)
        {
            if (dt <= 0f)
                return;

            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;

            // ---- Headbob ----------------------------------------------------------------
            bool moving = controller != null && controller.IsMoving;
            _bobWeight = Mathf.MoveTowards(_bobWeight, moving ? 1f : 0f,
                _bobBlendTime > 0f ? dt / _bobBlendTime : 1f);

            if (moving)
            {
                float freq = _bobFrequency * (controller.IsSprinting ? _sprintFrequencyScale : 1f);
                _bobPhase += dt * freq * Mathf.PI * 2f;
            }

            float speedScale = (controller != null ? Mathf.Lerp(0.6f, 1f, controller.NormalizedSpeed) : 1f) * _bobWeight;
            float bobX = Mathf.Cos(_bobPhase) * _bobHorizontal * speedScale;
            float bobY = Mathf.Sin(_bobPhase * 2f) * _bobVertical * speedScale;
            position += new Vector3(bobX, bobY, 0f);
            rotation *= Quaternion.Euler(0f, 0f, -bobX / Mathf.Max(_bobHorizontal, 1e-4f) * _bobRoll * _bobWeight);

            // ---- Landing dip (critically-ish damped spring toward 0) --------------------
            _landVelocity += (-_landOffset * _landStiffness - _landVelocity * _landDamping) * dt;
            _landOffset += _landVelocity * dt;
            position += Vector3.up * _landOffset;
            rotation *= Quaternion.Euler(-_landOffset * _landPitch, 0f, 0f);

            // ---- Recoil shake -----------------------------------------------------------
            _trauma = Mathf.Max(0f, _trauma - _shakeDecay * dt);
            float magnitude = _trauma * _trauma; // quadratic falloff feels punchier
            if (magnitude > 0f)
            {
                float t = Time.time * _shakeFrequency;
                float sx = (Mathf.PerlinNoise(_shakeSeed.x, t) * 2f - 1f) * _shakeAngle * magnitude;
                float sy = (Mathf.PerlinNoise(_shakeSeed.y, t) * 2f - 1f) * _shakeAngle * magnitude;
                float sz = (Mathf.PerlinNoise(_shakeSeed.x + _shakeSeed.y, t) * 2f - 1f) * _shakeAngle * 0.5f * magnitude;
                rotation *= Quaternion.Euler(sx, sy, sz);
            }

            PositionOffset = position;
            RotationOffset = rotation;
        }
    }
}
