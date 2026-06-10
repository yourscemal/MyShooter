using MyShooter.Combat;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Drives the player's third-person Soldier <see cref="Animator"/> from observable controller, weapon,
    /// and health state. The body is hidden from the player's own camera (the first-person view uses the
    /// arms+gun <see cref="WeaponViewmodel"/>), but it still casts shadows and is what other players and
    /// spectators see, so it must animate correctly.
    ///
    /// Pure consumer of public state — it never writes movement or the camera transform. Locomotion is fed
    /// as a 2D direction (MoveX = strafe, MoveY = forward/back) so the controller's blend tree can pick
    /// strafe/forward/back clips, mirroring <see cref="MyShooter.AI.EnemyBot"/> so a single controller
    /// drives both. Parameter set: Speed, MoveX, MoveY, Grounded, Aiming, Firing, Reloading, Jump, Dead.
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        [Header("Dependencies (auto-resolved from this object / parents if left empty)")]
        [SerializeField] private Animator _animator;
        [SerializeField] private FirstPersonController _controller;
        [SerializeField] private PlayerWeapons _weapons;
        [SerializeField] private Health _health;

        [Header("Tuning")]
        [Tooltip("How quickly the locomotion blend values follow movement.")]
        [SerializeField] private float _locomotionDamp = 12f;
        [Tooltip("Seconds the fire pose is held after a shot so full-auto reads continuously.")]
        [SerializeField] private float _fireHold = 0.12f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int AimingHash = Animator.StringToHash("Aiming");
        private static readonly int FiringHash = Animator.StringToHash("Firing");
        private static readonly int ReloadingHash = Animator.StringToHash("Reloading");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int DeadHash = Animator.StringToHash("Dead");

        private Weapon _weapon;
        private float _fireTimer;
        private Vector2 _locomotion;

        private void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_controller == null) _controller = GetComponentInParent<FirstPersonController>();
            if (_weapons == null) _weapons = GetComponentInParent<PlayerWeapons>();
            if (_health == null) _health = GetComponentInParent<Health>();
            if (_weapons != null) _weapon = _weapons.Weapon;

            if (_animator != null)
                _animator.applyRootMotion = false; // the CharacterController owns movement

            // Wear the operator skin chosen in the menu — this body is what spectators/other players see.
            if (_animator != null)
                MyShooter.Core.OperatorSkins.ApplyTo(_animator.gameObject, MyShooter.Core.GameSettings.OperatorSkin);
        }

        private void OnEnable()
        {
            if (_controller != null) _controller.Jumped += OnJumped;
            if (_weapon != null) _weapon.Fired += OnFired;
            if (_health != null) _health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (_controller != null) _controller.Jumped -= OnJumped;
            if (_weapon != null) _weapon.Fired -= OnFired;
            if (_health != null) _health.Died -= OnDied;
        }

        private void OnJumped()
        {
            if (_animator != null) _animator.SetTrigger(JumpHash);
        }

        private void OnFired() => _fireTimer = _fireHold;

        private void OnDied(DamageInfo _)
        {
            if (_animator != null) _animator.SetBool(DeadHash, true);
        }

        private void Update()
        {
            _fireTimer = Mathf.Max(0f, _fireTimer - Time.deltaTime);
            if (_animator == null) return;

            float dt = Time.deltaTime;

            Vector2 target = Vector2.zero;
            if (_controller != null)
            {
                Vector3 local = _controller.LocalPlanarVelocity;
                Vector2 planar = new(local.x, local.z);
                if (planar.sqrMagnitude > 0.0004f)
                    target = planar.normalized * _controller.NormalizedSpeed;

                _animator.SetBool(GroundedHash, _controller.IsGrounded);
            }

            _locomotion = Vector2.Lerp(_locomotion, target, 1f - Mathf.Exp(-_locomotionDamp * dt));
            _animator.SetFloat(MoveXHash, _locomotion.x);
            _animator.SetFloat(MoveYHash, _locomotion.y);
            _animator.SetFloat(SpeedHash, _locomotion.magnitude);

            if (_weapons != null) _animator.SetBool(AimingHash, _weapons.IsAiming);
            if (_weapon != null) _animator.SetBool(ReloadingHash, _weapon.IsReloading);

            _animator.SetBool(FiringHash, _fireTimer > 0f);
        }
    }
}
