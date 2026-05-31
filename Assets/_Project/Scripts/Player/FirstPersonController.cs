using System;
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
        [Tooltip("Optional camera-feel driver (headbob, shake, dip). Auto-resolved from children.")]
        [SerializeField] private CameraFeel _cameraFeel;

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
        private bool _wasGrounded = true;

        // Base (pre-feel) camera pose, recomputed each frame; CameraFeel offsets are layered on top so
        // this controller stays the single writer of the camera transform. _cameraRestLocalPosition is
        // the authored neutral position captured once, so feel offsets never feed back into the base.
        private Vector3 _cameraRestLocalPosition;
        private Vector3 _baseCameraLocalPosition;
        private Quaternion _basePitchRotation = Quaternion.identity;

        // Additive view recoil (x = yaw, y = pitch-up) that recovers toward zero each frame.
        private Vector2 _recoil;
        private float _recoilRecoverySpeed = 10f;

        /// <summary>The first-person camera, resolved from children. Used by weapon/ADS systems.</summary>
        public Camera ViewCamera { get; private set; }

        /// <summary>True while the character controller is touching the ground.</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>True while crouch is held.</summary>
        public bool IsCrouching { get; private set; }

        /// <summary>True while sprinting (sprint held, moving forward, not crouching).</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>Horizontal (XZ) ground speed in m/s, derived from the controller's velocity.</summary>
        public float PlanarSpeed { get; private set; }

        /// <summary>True while grounded and moving fast enough to warrant headbob / footsteps.</summary>
        public bool IsMoving => IsGrounded && PlanarSpeed > 0.4f;

        /// <summary><see cref="PlanarSpeed"/> as a 0..1 fraction of sprint speed (for scaling feel/audio).</summary>
        public float NormalizedSpeed => _sprintSpeed > 0f ? Mathf.Clamp01(PlanarSpeed / _sprintSpeed) : 0f;

        /// <summary>
        /// Velocity in the body's local space (x = strafe, z = forward/back), with the vertical
        /// component zeroed. Used to drive a 2D locomotion blend tree so the animator can pick
        /// strafe/forward/back clips, not just a scalar speed.
        /// </summary>
        public Vector3 LocalPlanarVelocity { get; private set; }

        /// <summary>Raised when the character touches down after being airborne. Argument is the downward
        /// impact speed in m/s (larger = harder landing) — used to scale landing dip and audio.</summary>
        public event Action<float> Landed;

        /// <summary>Raised on the frame the character actually leaves the ground from a jump.</summary>
        public event Action Jumped;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            ViewCamera = GetComponentInChildren<Camera>();
            if (_cameraPivot == null && ViewCamera != null)
                _cameraPivot = ViewCamera.transform;
            if (_cameraFeel == null)
                _cameraFeel = GetComponentInChildren<CameraFeel>();

            // Apply persisted look settings from the menu (sensitivity multiplier + invert-Y).
            float lookScale = GameSettings.LookSensitivity;
            _pointerSensitivity *= lookScale;
            _stickSensitivity *= lookScale;
            _invertY = GameSettings.InvertY;

            _yaw = transform.eulerAngles.y;
            _cameraRestLocalPosition = _cameraPivot != null ? _cameraPivot.localPosition : Vector3.zero;
            _cameraStandHeight = _cameraRestLocalPosition.y > 0f ? _cameraRestLocalPosition.y : _standHeight * 0.9f;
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
            ApplyCameraPose();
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
            // The body owns yaw; the camera pivot owns pitch (composited with feel in ApplyCameraPose).
            transform.rotation = Quaternion.Euler(0f, _yaw + _recoil.x, 0f);
            _basePitchRotation = Quaternion.Euler(Mathf.Clamp(_pitch - _recoil.y, _minPitch, _maxPitch), 0f, 0f);

            _recoil = Vector2.Lerp(_recoil, Vector2.zero, _recoilRecoverySpeed * Time.deltaTime);
        }

        private void HandleCrouch()
        {
            bool crouching = _input.CrouchHeld;
            IsCrouching = crouching;
            float targetHeight = crouching ? _crouchHeight : _standHeight;

            _controller.height = Mathf.Lerp(_controller.height, targetHeight, _crouchLerpSpeed * Time.deltaTime);
            _controller.center = new Vector3(0f, _controller.height * 0.5f, 0f);

            float ratio = _standHeight > 0f ? _controller.height / _standHeight : 1f;
            _baseCameraLocalPosition = _cameraRestLocalPosition;
            _baseCameraLocalPosition.y = _cameraStandHeight * ratio;
        }

        /// <summary>
        /// Writes the camera pivot from the base pose computed this frame plus any <see cref="CameraFeel"/>
        /// offsets. Keeping a single writer here avoids two systems fighting over the camera transform.
        /// </summary>
        private void ApplyCameraPose()
        {
            if (_cameraPivot == null)
                return;

            Vector3 position = _baseCameraLocalPosition;
            Quaternion rotation = _basePitchRotation;

            if (_cameraFeel != null)
            {
                _cameraFeel.Advance(Time.deltaTime, this);
                position += _cameraFeel.PositionOffset;
                rotation *= _cameraFeel.RotationOffset;
            }

            _cameraPivot.localPosition = position;
            _cameraPivot.localRotation = rotation;
        }

        private void HandleMovement()
        {
            bool grounded = _controller.isGrounded;
            IsGrounded = grounded;

            // Touchdown after being airborne: report the impact speed for landing feel/audio.
            if (grounded && !_wasGrounded)
                Landed?.Invoke(Mathf.Max(0f, -_velocity.y));

            if (grounded && _velocity.y < 0f)
                _velocity.y = -2f; // keep the controller snapped to the ground

            Vector2 move = _input.MoveInput;
            bool crouching = _input.CrouchHeld;
            bool sprinting = _input.SprintHeld && move.y > 0.1f && !crouching;
            IsSprinting = sprinting && grounded;

            float speed = crouching ? _crouchSpeed : (sprinting ? _sprintSpeed : _walkSpeed);
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y);
            if (horizontal.sqrMagnitude > 1f)
                horizontal.Normalize();

            if (_jumpQueued && grounded && !crouching)
            {
                _velocity.y = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
                Jumped?.Invoke();
            }
            _jumpQueued = false;

            _velocity.y += _gravity * Time.deltaTime;

            Vector3 motion = horizontal * speed + Vector3.up * _velocity.y;
            _controller.Move(motion * Time.deltaTime);

            Vector3 v = _controller.velocity;
            PlanarSpeed = new Vector2(v.x, v.z).magnitude;

            Vector3 localV = transform.InverseTransformDirection(v);
            localV.y = 0f;
            LocalPlanarVelocity = localV;

            _wasGrounded = grounded;
        }
    }
}
