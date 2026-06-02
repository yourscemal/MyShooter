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
        [Tooltip("Crawl speed while downed (knocked) in squad battle-royale.")]
        [SerializeField] private float _downedSpeed = 1.4f;
        [Tooltip("Collider/eye height while downed (lower than crouch — you're on the ground).")]
        [SerializeField] private float _downedHeight = 0.7f;
        [SerializeField] private float _jumpHeight = 1.4f;
        [SerializeField] private float _gravity = -20f;

        [Header("Parkour")]
        [Tooltip("Extra mid-air jumps (1 = double-jump) for gaining height and crossing rooftop gaps.")]
        [SerializeField] private int _airJumps = 1;
        [Tooltip("Air-jump height relative to a ground jump (1 = same).")]
        [SerializeField] private float _airJumpScale = 1f;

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

        [Header("Tactical sprint")]
        [Tooltip("Top speed reached after sprinting continuously for the ramp time (CODM-style tac-sprint).")]
        [SerializeField] private float _tacSprintSpeed = 9.5f;
        [Tooltip("Seconds of continuous sprint before speed ramps from sprint to tac-sprint.")]
        [SerializeField] private float _tacSprintRampTime = 0.7f;

        [Header("Slide")]
        [Tooltip("Initial slide burst speed (crouch while sprinting to slide).")]
        [SerializeField] private float _slideSpeed = 11f;
        [Tooltip("How fast the slide bleeds speed (m/s per second).")]
        [SerializeField] private float _slideFriction = 13f;
        [Tooltip("Slide ends once it slows below this.")]
        [SerializeField] private float _slideMinSpeed = 3.8f;
        [SerializeField] private float _slideHeight = 0.9f;
        [SerializeField] private float _slideMaxTime = 1.1f;
        [SerializeField] private float _slideCooldown = 0.45f;

        [Header("Mantle / vault")]
        [Tooltip("Highest ledge the player can auto-climb (above the controller step offset).")]
        [SerializeField] private float _mantleMaxHeight = 1.5f;
        [Tooltip("How far ahead a wall must be to trigger a mantle.")]
        [SerializeField] private float _mantleReach = 0.6f;
        [SerializeField] private float _mantleDuration = 0.35f;
        [SerializeField] private LayerMask _mantleMask = ~0;

        private CharacterController _controller;
        private float _yaw;
        private float _pitch;
        private Vector3 _velocity;
        private bool _jumpQueued;
        private float _cameraStandHeight;
        private bool _wasGrounded = true;

        // Tactical sprint / slide / mantle state.
        private float _sprintHeldTime;
        private bool _crouchPrev;
        private bool _isSliding;
        private float _slideTimer;
        private float _slideCooldownTimer;
        private Vector3 _slideDir;
        private float _slideCurrentSpeed;
        private bool _isMantling;
        private int _airJumpsUsed;
        private float _mantleTimer;
        private Vector3 _mantleStart;
        private Vector3 _mantleEnd;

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

        /// <summary>True during a slide (crouch initiated while sprinting).</summary>
        public bool IsSliding => _isSliding;

        /// <summary>When true the player is knocked (downed): movement is reduced to a low crawl and
        /// sprint / slide / jump are suppressed. Set by <c>DownedController</c>.</summary>
        public bool Downed { get; set; }

        /// <summary>True while auto-climbing a ledge (movement is scripted; collisions are off).</summary>
        public bool IsMantling => _isMantling;

        /// <summary>Raised when a slide begins (for audio / animator / camera lean).</summary>
        public event Action SlideStarted;

        /// <summary>Raised when a mantle/vault completes.</summary>
        public event Action Mantled;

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
            // Re-sync yaw to the body's current facing so handing control back (e.g. after the skydive
            // drop-in) doesn't snap the view to a stale heading.
            _yaw = transform.eulerAngles.y;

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
            if (MyShooter.Combat.MatchState.Paused)
                return; // pause menu open: don't turn/move (mouse look isn't time-scaled, so gate it here)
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
            // Crouching is the held state; sliding forces an even lower profile (handled in movement).
            IsCrouching = _input.CrouchHeld && !_isSliding;
            float targetHeight = Downed ? _downedHeight
                : _isSliding ? _slideHeight : (_input.CrouchHeld ? _crouchHeight : _standHeight);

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
            // A mantle scripts position directly (collisions off), so it owns movement while active.
            if (_isMantling)
            {
                TickMantle();
                return;
            }

            bool grounded = _controller.isGrounded;
            IsGrounded = grounded;
            if (grounded)
                _airJumpsUsed = 0; // refresh air jumps on landing

            // Touchdown after being airborne: report the impact speed for landing feel/audio.
            if (grounded && !_wasGrounded)
                Landed?.Invoke(Mathf.Max(0f, -_velocity.y));

            if (grounded && _velocity.y < 0f)
                _velocity.y = -2f; // keep the controller snapped to the ground

            if (_slideCooldownTimer > 0f)
                _slideCooldownTimer -= Time.deltaTime;

            Vector2 move = _input.MoveInput;
            bool crouchHeld = _input.CrouchHeld;
            bool crouchPressed = crouchHeld && !_crouchPrev;
            _crouchPrev = crouchHeld;

            bool sprinting = _input.SprintHeld && move.y > 0.1f && !crouchHeld && !_isSliding && !Downed;
            IsSprinting = sprinting && grounded;
            _sprintHeldTime = IsSprinting ? _sprintHeldTime + Time.deltaTime : 0f;

            // Start a slide: crouch tapped while sprinting fast and grounded.
            if (crouchPressed && grounded && !_isSliding && _slideCooldownTimer <= 0f && !Downed
                && move.y > 0.1f && PlanarSpeed > _sprintSpeed * 0.6f)
                StartSlide();

            Vector3 horizontal;
            float speed;
            if (_isSliding)
            {
                TickSlide(move, grounded);
                horizontal = _slideDir;
                speed = _slideCurrentSpeed;
            }
            else
            {
                speed = Downed ? _downedSpeed
                    : crouchHeld ? _crouchSpeed : (sprinting ? CurrentSprintSpeed() : _walkSpeed);
                horizontal = transform.right * move.x + transform.forward * move.y;
                if (horizontal.sqrMagnitude > 1f)
                    horizontal.Normalize();
            }

            // Jump leaves the ground (cancelling a slide); a queued jump while airborne spends an air-jump
            // (double-jump) for rooftop parkour — gaining height and crossing gaps.
            if (_jumpQueued && !crouchHeld && !Downed)
            {
                bool groundJump = grounded;
                bool airJump = !grounded && _airJumpsUsed < _airJumps;
                if (groundJump || airJump)
                {
                    if (_isSliding)
                        EndSlide();
                    float h = _jumpHeight * (groundJump ? 1f : Mathf.Max(0.1f, _airJumpScale));
                    _velocity.y = Mathf.Sqrt(h * -2f * _gravity);
                    if (airJump)
                        _airJumpsUsed++;
                    Jumped?.Invoke();
                }
            }
            _jumpQueued = false;

            // Auto-mantle when pushing forward into a climbable ledge.
            if (!_isSliding && move.y > 0.1f && TryStartMantle())
                return;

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

        /// <summary>Sprint speed ramped from base sprint up to tac-sprint the longer sprint is held.</summary>
        private float CurrentSprintSpeed()
        {
            float t = _tacSprintRampTime > 0f ? Mathf.Clamp01(_sprintHeldTime / _tacSprintRampTime) : 1f;
            return Mathf.Lerp(_sprintSpeed, _tacSprintSpeed, t);
        }

        private void StartSlide()
        {
            _isSliding = true;
            _slideTimer = 0f;
            _slideDir = transform.forward;
            _slideDir.y = 0f;
            _slideDir.Normalize();
            _slideCurrentSpeed = Mathf.Max(_slideSpeed, PlanarSpeed * 1.15f);
            SlideStarted?.Invoke();
        }

        private void TickSlide(Vector2 move, bool grounded)
        {
            _slideTimer += Time.deltaTime;
            _slideCurrentSpeed -= _slideFriction * Time.deltaTime;
            // Limited steering during the slide so it still feels committed.
            _slideDir = (_slideDir + transform.right * move.x * 0.6f * Time.deltaTime).normalized;
            if (_slideTimer >= _slideMaxTime || _slideCurrentSpeed <= _slideMinSpeed || !grounded)
                EndSlide();
        }

        private void EndSlide()
        {
            _isSliding = false;
            _slideCooldownTimer = _slideCooldown;
            _sprintHeldTime = 0f;
        }

        /// <summary>
        /// Detects a climbable ledge directly ahead and, if the top is clear, begins a scripted mantle.
        /// Casts a chest-height ray for a wall, a downward ray just past it for the ledge top, and a capsule
        /// check for headroom. Returns true if a mantle was started (caller should stop normal movement).
        /// </summary>
        private bool TryStartMantle()
        {
            // Code-side parkour minimums so ledge-grab reaches rooftop-height ledges even if a scene baked
            // the older, shorter serialized values (the player isn't a prefab, so defaults don't propagate).
            float mantleMax = Mathf.Max(_mantleMaxHeight, 2.3f);
            float mantleReach = Mathf.Max(_mantleReach, 0.9f);

            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            fwd.Normalize();

            Vector3 chest = transform.position + Vector3.up * (_controller.height * 0.55f);
            if (!Physics.Raycast(chest, fwd, mantleReach + _controller.radius, _mantleMask, QueryTriggerInteraction.Ignore))
                return false;

            Vector3 probeTop = transform.position + Vector3.up * (mantleMax + 0.3f) + fwd * (_controller.radius + 0.4f);
            if (!Physics.Raycast(probeTop, Vector3.down, out RaycastHit topHit, mantleMax + 0.4f, _mantleMask, QueryTriggerInteraction.Ignore))
                return false;

            float ledgeHeight = topHit.point.y - transform.position.y;
            if (ledgeHeight <= _controller.stepOffset + 0.05f || ledgeHeight > mantleMax)
                return false;

            Vector3 standPos = topHit.point + fwd * (_controller.radius + 0.1f);
            if (Physics.CheckCapsule(standPos + Vector3.up * (_controller.radius + 0.05f),
                    standPos + Vector3.up * (_standHeight - _controller.radius),
                    _controller.radius * 0.9f, _mantleMask, QueryTriggerInteraction.Ignore))
                return false;

            _isMantling = true;
            _mantleTimer = 0f;
            _mantleStart = transform.position;
            _mantleEnd = standPos;
            _velocity = Vector3.zero;
            if (_isSliding)
                EndSlide();
            _controller.enabled = false; // scripted climb ignores the wall we're going over
            return true;
        }

        private void TickMantle()
        {
            _mantleTimer += Time.deltaTime;
            float k = _mantleDuration > 0f ? Mathf.Clamp01(_mantleTimer / _mantleDuration) : 1f;

            Vector3 pos = Vector3.Lerp(_mantleStart, _mantleEnd, k);
            pos.y = Mathf.Lerp(_mantleStart.y, _mantleEnd.y, Mathf.Sqrt(k)); // rise first, then over
            transform.position = pos;

            PlanarSpeed = 0f;
            LocalPlanarVelocity = Vector3.zero;
            IsGrounded = true;

            if (k >= 1f)
            {
                _controller.enabled = true;
                _isMantling = false;
                _wasGrounded = true;
                Mantled?.Invoke();
            }
        }
    }
}
