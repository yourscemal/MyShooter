using MyShooter.Core;
using MyShooter.GameInput;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// First-person character controller for desktop and mobile.
    ///
    /// Movement uses a <see cref="CharacterController"/> (kinematic, deterministic, the standard
    /// choice for shooters). All input is read through the shared <see cref="InputReader"/>, so the
    /// exact same controller works with keyboard &amp; mouse, gamepad, or the on-screen touch UI.
    ///
    /// Yaw is applied to the body, pitch to the camera, which keeps the collider upright and is the
    /// arrangement netcode expects when this is split into input/state in a later phase.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputReader _input;

        [Header("References")]
        [Tooltip("The first-person camera. Auto-resolved from children if left empty.")]
        [SerializeField] private Transform _cameraPivot;

        [Header("Movement (m/s)")]
        [SerializeField] private float _walkSpeed = 4.5f;
        [SerializeField] private float _sprintSpeed = 7.5f;
        [SerializeField] private float _crouchSpeed = 2.0f;
        [SerializeField] private float _jumpHeight = 1.1f;
        [SerializeField] private float _gravity = -20f;

        [Header("Look")]
        [Tooltip("Degrees per pixel of pointer (mouse / touch) delta.")]
        [SerializeField] private float _pointerSensitivity = 0.12f;
        [Tooltip("Degrees per second at full gamepad stick deflection.")]
        [SerializeField] private float _stickSensitivity = 220f;
        [SerializeField] private float _minPitch = -85f;
        [SerializeField] private float _maxPitch = 85f;
        [SerializeField] private bool _invertY;

        [Header("Crouch")]
        [SerializeField] private float _standHeight = 1.8f;
        [SerializeField] private float _crouchHeight = 1.1f;
        [SerializeField] private float _crouchLerpSpeed = 10f;

        private CharacterController _controller;
        private float _yaw;
        private float _pitch;
        private Vector3 _velocity;
        private bool _jumpQueued;
        private float _cameraStandHeight;

        // Additive view recoil (x = yaw, y = pitch-up) that recovers toward zero each frame.
        private Vector2 _recoil;
        private float _recoilRecoverySpeed = 10f;

        /// <summary>The first-person camera, resolved from children. Used by weapon/ADS systems.</summary>
        public Camera ViewCamera { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            ViewCamera = GetComponentInChildren<Camera>();
            if (_cameraPivot == null && ViewCamera != null)
                _cameraPivot = ViewCamera.transform;

            _yaw = transform.eulerAngles.y;
            _cameraStandHeight = _cameraPivot != null ? _cameraPivot.localPosition.y : _standHeight * 0.9f;
            _controller.height = _standHeight;
            _controller.center = new Vector3(0f, _standHeight * 0.5f, 0f);
        }

        private void OnEnable()
        {
            if (_input == null)
            {
                Debug.LogError($"{nameof(FirstPersonController)} on '{name}' has no InputReader assigned.", this);
                enabled = false;
                return;
            }

            _input.Enable();
            _input.JumpPerformed += OnJump;

            // Capture the cursor on desktop; touch builds keep it free for the UI.
            if (!PlatformService.ShouldUseTouchControls)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.JumpPerformed -= OnJump;
                _input.Disable();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnJump() => _jumpQueued = true;

        /// <summary>
        /// Adds a one-shot view kick. <paramref name="recoil"/>.x is horizontal (yaw) degrees,
        /// .y is vertical (pitch-up) degrees. The view recovers toward neutral at
        /// <paramref name="recoverySpeed"/>. Called by the weapon system on each shot.
        /// </summary>
        public void AddRecoil(Vector2 recoil, float recoverySpeed)
        {
            _recoil += recoil;
            _recoilRecoverySpeed = recoverySpeed;
        }

        private void Update()
        {
            HandleLook();
            HandleCrouch();
            HandleMovement();
        }

        private void HandleLook()
        {
            Vector2 look = _input.LookInput;

            // Pointer deltas are already per-frame; stick values must be scaled by time.
            float scale = _input.IsLookDelta ? _pointerSensitivity : _stickSensitivity * Time.deltaTime;
            float deltaYaw = look.x * scale;
            float deltaPitch = look.y * scale * (_invertY ? 1f : -1f);

            _yaw += deltaYaw;
            _pitch = Mathf.Clamp(_pitch + deltaPitch, _minPitch, _maxPitch);

            // Apply recoil additively on top of the aimed orientation, then recover it toward zero.
            transform.rotation = Quaternion.Euler(0f, _yaw + _recoil.x, 0f);
            if (_cameraPivot != null)
                _cameraPivot.localRotation = Quaternion.Euler(
                    Mathf.Clamp(_pitch - _recoil.y, _minPitch, _maxPitch), 0f, 0f);

            _recoil = Vector2.Lerp(_recoil, Vector2.zero, _recoilRecoverySpeed * Time.deltaTime);
        }

        private void HandleCrouch()
        {
            bool crouching = _input.CrouchHeld;
            float targetHeight = crouching ? _crouchHeight : _standHeight;

            _controller.height = Mathf.Lerp(_controller.height, targetHeight, _crouchLerpSpeed * Time.deltaTime);
            _controller.center = new Vector3(0f, _controller.height * 0.5f, 0f);

            if (_cameraPivot != null)
            {
                float ratio = _standHeight > 0f ? _controller.height / _standHeight : 1f;
                Vector3 camPos = _cameraPivot.localPosition;
                camPos.y = _cameraStandHeight * ratio;
                _cameraPivot.localPosition = camPos;
            }
        }

        private void HandleMovement()
        {
            bool grounded = _controller.isGrounded;
            if (grounded && _velocity.y < 0f)
                _velocity.y = -2f; // keep the controller snapped to the ground

            Vector2 move = _input.MoveInput;
            bool crouching = _input.CrouchHeld;
            bool sprinting = _input.SprintHeld && move.y > 0.1f && !crouching;

            float speed = crouching ? _crouchSpeed : (sprinting ? _sprintSpeed : _walkSpeed);
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y);
            if (horizontal.sqrMagnitude > 1f)
                horizontal.Normalize();

            if (_jumpQueued && grounded && !crouching)
                _velocity.y = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
            _jumpQueued = false;

            _velocity.y += _gravity * Time.deltaTime;

            Vector3 motion = horizontal * speed + Vector3.up * _velocity.y;
            _controller.Move(motion * Time.deltaTime);
        }
    }
}
