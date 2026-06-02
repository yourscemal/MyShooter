using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Bridges player input to the equipped <see cref="Weapon"/>: translates Fire/Aim/Reload from the
    /// shared <see cref="InputReader"/> into weapon calls, applies the weapon's recoil to the camera
    /// via <see cref="FirstPersonController"/>, and drives aim-down-sights FOV. Lives in the Player
    /// assembly because it is the player-specific composition of input + weapon + camera; the
    /// <see cref="Weapon"/> itself stays input-agnostic and reusable (e.g. for AI later).
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerWeapons : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [SerializeField] private Weapon _weapon;
        [SerializeField] private FirstPersonController _controller;

        [Header("Camera feel")]
        [Tooltip("Degrees of FOV added while sprinting (gives a sense of speed). Suppressed while aiming.")]
        [SerializeField] private float _sprintFovKick = 8f;

        private Camera _camera;
        private float _baseFieldOfView;
        private bool _firePrev;

        /// <summary>The equipped weapon (read-only), so view/animation systems can subscribe to its events.</summary>
        public Weapon Weapon => _weapon;

        /// <summary>True while the aim (ADS) input is held. Drives ADS pose on the viewmodel/animator.</summary>
        public bool IsAiming => _input != null && _input.AimHeld;

        private void Awake()
        {
            if (_controller == null)
                _controller = GetComponent<FirstPersonController>();
            _camera = GetComponentInChildren<Camera>();
            if (_camera != null)
                _baseFieldOfView = _camera.fieldOfView;
        }

        private void OnEnable()
        {
            if (_input != null)
                _input.ReloadPerformed += OnReload;
        }

        private void OnDisable()
        {
            if (_input != null)
                _input.ReloadPerformed -= OnReload;
        }

        private void OnReload()
        {
            if (_weapon != null)
                _weapon.Reload();
        }

        private void Update()
        {
            if (_weapon == null || _camera == null || _input == null)
                return;
            if (MyShooter.Combat.MatchState.Paused)
                return; // don't fire/aim while the pause menu (and cursor) is up
            if (_controller != null && _controller.Downed)
            {
                HandleAimDownSights(false); // ease out of ADS; you can't shoot while knocked
                _firePrev = false;
                return;
            }

            bool aiming = _input.AimHeld;
            HandleAimDownSights(aiming);
            HandleFire(aiming);
        }

        private void HandleFire(bool aiming)
        {
            if (!MyShooter.Combat.MatchState.CombatEnabled)
            {
                _firePrev = _input.FireHeld;
                return;
            }

            bool fireHeld = _input.FireHeld;
            bool automatic = _weapon.Config != null && _weapon.Config.FireMode == FireMode.Auto;
            bool shootThisFrame = automatic ? fireHeld : (fireHeld && !_firePrev);
            _firePrev = fireHeld;

            if (!shootThisFrame)
                return;

            Transform view = _camera.transform;
            if (_weapon.TryFire(view.position, view.forward, aiming) && _controller != null)
            {
                WeaponConfig cfg = _weapon.Config;
                float horizontal = Random.Range(-_weapon.EffectiveRecoilHorizontal, _weapon.EffectiveRecoilHorizontal);
                _controller.AddRecoil(new Vector2(horizontal, _weapon.EffectiveRecoilVertical), cfg.RecoilRecoverySpeed);
            }
        }

        private void HandleAimDownSights(bool aiming)
        {
            WeaponConfig cfg = _weapon.Config;
            float target;
            if (aiming && cfg != null && !cfg.IsMelee)
            {
                target = cfg.AdsFieldOfView;
            }
            else
            {
                target = _baseFieldOfView;
                if (_controller != null && _controller.IsSprinting)
                    target += _sprintFovKick;
            }

            float speed = cfg != null ? _weapon.EffectiveAdsTransitionSpeed : 12f;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, target, speed * Time.deltaTime);
        }
    }
}
