using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Drives the imported first-person arms + weapon rig (INFIMA Low Poly Shooter Pack) as a pure
    /// animated viewmodel, fed entirely from our own state. It replaces the pack's <c>Character.cs</c>
    /// gameplay driver: the rig keeps its high-quality additive animator layers (poses, locomotion,
    /// fire overlay, reload actions) but every parameter and state transition is replayed here from the
    /// shared <see cref="InputReader"/>, the runtime <see cref="Weapon"/>, and the
    /// <see cref="FirstPersonController"/>. Gameplay (movement, hitscan, ammo, damage) stays authoritative
    /// in those systems — this object only animates what the player sees, so the viewmodel is a consumer
    /// of state exactly like <see cref="PlayerAnimator"/> is for the third-person body.
    ///
    /// The animator contract mirrors the pack: arms floats <c>Movement</c>/<c>Aiming</c>, bools
    /// <c>Aim</c>/<c>Running</c>/<c>Holstered</c>; fire = CrossFade("Fire") on the overlay layer; reload =
    /// Play("Reload"/"Reload Empty") on the actions layer; the weapon's own animator plays matching
    /// Fire/Reload states and tracks <c>Aiming</c>/<c>Reloading</c>.
    /// </summary>
    public class FpViewmodel : MonoBehaviour
    {
        [Header("Dependencies (auto-resolved from parents if empty)")]
        [SerializeField] private InputReader _input;
        [SerializeField] private Weapon _weapon;
        [SerializeField] private FirstPersonController _controller;

        [Header("Rig animators")]
        [Tooltip("Animator on the arms root (runs the OC_LPSP_PCH_AR_01 override controller).")]
        [SerializeField] private Animator _armsAnimator;
        [Tooltip("Animator on the weapon mesh (runs the OC_LPSP_WEP_AR_01 override controller).")]
        [SerializeField] private Animator _weaponAnimator;

        [Header("Camera alignment")]
        [Tooltip("The player's camera the viewmodel should be framed for.")]
        [SerializeField] private Transform _playerCamera;
        [Tooltip("The rig's authored camera socket bone (SOCKET_Camera, on the head). Each LateUpdate the " +
                 "viewmodel is moved so this bone coincides with the player camera, reproducing the pack's " +
                 "authored framing and inheriting its head-bob without a second camera.")]
        [SerializeField] private Transform _cameraSocket;
        [Tooltip("Fine-tune offset (local to the camera) applied after socket alignment.")]
        [SerializeField] private Vector3 _aimOffset = Vector3.zero;

        [Header("Tuning")]
        [Tooltip("Smoothing time for the locomotion blend (Movement float).")]
        [SerializeField] private float _movementDamp = 0.1f;
        [Tooltip("Smoothing time for the aim blend (Aiming float).")]
        [SerializeField] private float _aimDamp = 0.08f;
        [Tooltip("Crossfade time into the fire overlay state.")]
        [SerializeField] private float _fireFade = 0.05f;

        private static readonly int MovementHash = Animator.StringToHash("Movement");
        private static readonly int AimingHash = Animator.StringToHash("Aiming");
        private static readonly int AimHash = Animator.StringToHash("Aim");
        private static readonly int RunningHash = Animator.StringToHash("Running");
        private static readonly int HolsteredHash = Animator.StringToHash("Holstered");
        private static readonly int ReloadingHash = Animator.StringToHash("Reloading");

        private int _layerOverlay = -1;
        private int _layerActions = -1;

        private void Awake()
        {
            if (_controller == null) _controller = GetComponentInParent<FirstPersonController>();
            if (_armsAnimator == null) _armsAnimator = GetComponentInChildren<Animator>();
        }

        private void Start()
        {
            if (_armsAnimator != null)
            {
                _layerOverlay = _armsAnimator.GetLayerIndex("Layer Overlay");
                _layerActions = _armsAnimator.GetLayerIndex("Layer Actions");
                _armsAnimator.SetBool(HolsteredHash, false);
            }
        }

        private void OnEnable()
        {
            if (_weapon != null)
            {
                _weapon.Fired += OnFired;
                _weapon.ReloadStarted += OnReloadStarted;
            }
        }

        private void OnDisable()
        {
            if (_weapon != null)
            {
                _weapon.Fired -= OnFired;
                _weapon.ReloadStarted -= OnReloadStarted;
            }
        }

        private void Update()
        {
            if (_armsAnimator == null) return;
            float dt = Time.deltaTime;

            float movement = _controller != null ? Mathf.Clamp01(_controller.NormalizedSpeed) : 0f;
            bool sprinting = _controller != null && _controller.IsSprinting && movement > 0.1f;
            bool aiming = _input != null && _input.AimHeld && !sprinting;
            float aimAlpha = aiming ? 1f : 0f;

            _armsAnimator.SetFloat(MovementHash, movement, _movementDamp, dt);
            _armsAnimator.SetFloat(AimingHash, aimAlpha, _aimDamp, dt);
            _armsAnimator.SetBool(AimHash, aiming);
            _armsAnimator.SetBool(RunningHash, sprinting);

            if (_weaponAnimator != null)
            {
                _weaponAnimator.SetFloat(AimingHash, aimAlpha, _aimDamp, dt);
                _weaponAnimator.SetBool(ReloadingHash, _weapon != null && _weapon.IsReloading);
            }
        }

        /// <summary>
        /// Runs after the controller has placed the camera and the animator has posed the rig: snaps the
        /// viewmodel so its authored camera socket lands exactly on the player camera. Because the socket
        /// rides the animated head bone, the arms+weapon are framed precisely as the pack intended and the
        /// procedural head motion carries through as viewmodel sway.
        /// </summary>
        private void LateUpdate()
        {
            if (_playerCamera == null || _cameraSocket == null) return;

            // Socket's transform relative to this viewmodel root (depends only on the posed bone chain).
            Matrix4x4 socketRelative = transform.worldToLocalMatrix * _cameraSocket.localToWorldMatrix;
            // Place the root so socket == camera, then apply the fine-tune offset in camera space.
            Matrix4x4 camMatrix = Matrix4x4.TRS(
                _playerCamera.TransformPoint(_aimOffset), _playerCamera.rotation, Vector3.one);
            Matrix4x4 target = camMatrix * socketRelative.inverse;
            transform.SetPositionAndRotation(target.GetColumn(3), target.rotation);
        }

        private void OnFired()
        {
            if (_armsAnimator != null && _layerOverlay >= 0)
                _armsAnimator.CrossFade("Fire", _fireFade, _layerOverlay, 0f);
            if (_weaponAnimator != null)
                _weaponAnimator.Play("Fire", 0, 0f);
        }

        private void OnReloadStarted()
        {
            bool hasAmmo = _weapon != null && _weapon.Magazine > 0;
            string state = hasAmmo ? "Reload" : "Reload Empty";
            if (_armsAnimator != null && _layerActions >= 0)
                _armsAnimator.Play(state, _layerActions, 0f);
            if (_weaponAnimator != null)
                _weaponAnimator.Play(state, 0, 0f);
        }
    }
}
