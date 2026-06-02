using System;
using MyShooter.Combat;
using MyShooter.GameInput;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Player-side glue for the squad <b>down-but-not-out</b> mechanic. When the player's <see cref="Health"/>
    /// is knocked into the downed state it puts the <see cref="FirstPersonController"/> into a crawl (handled
    /// by <c>FirstPersonController.Downed</c>, which also gates weapons), and while standing it lets the player
    /// channel a <b>revive</b> on a nearby downed squadmate by holding Interact. Bots run their own equivalent
    /// in <c>EnemyBot</c> (the AI assembly can't depend on Player), so squadmates of either kind can revive.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class DownedController : MonoBehaviour
    {
        [SerializeField] private float _reviveRange = 2.4f;
        [SerializeField] private float _reviveSeconds = 4f;
        [SerializeField] private float _reviveToHealth = 50f;

        private Health _health;
        private Combatant _combatant;
        private FirstPersonController _controller;
        private InputReader _input;

        private Combatant _reviveTarget;
        private float _reviveProgress; // 0..1 on the current target

        /// <summary>True while this player is knocked down (bleeding out).</summary>
        public bool IsDowned => _health != null && _health.IsDowned;
        /// <summary>Bleed-out fraction remaining while downed (1 → 0).</summary>
        public float BleedNormalised => _health != null ? _health.BleedNormalised : 0f;
        /// <summary>The downed squadmate currently in revive range, or null.</summary>
        public Combatant ReviveTarget => _reviveTarget;
        /// <summary>Revive channel progress on <see cref="ReviveTarget"/> (0..1).</summary>
        public float ReviveProgress => _reviveProgress;

        /// <summary>Raised when this player is knocked down.</summary>
        public event Action Downed;
        /// <summary>Raised when this player is revived back up.</summary>
        public event Action Revived;
        /// <summary>Raised when the reviveable target / progress changes (target may be null).</summary>
        public event Action<Combatant, float> ReviveStateChanged;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _combatant = GetComponent<Combatant>();
            _controller = GetComponent<FirstPersonController>();
            var loadout = GetComponent<PlayerLoadout>();
            _input = loadout != null ? loadout.Input : null;
        }

        private void OnEnable()
        {
            _health.Downed += OnDowned;
            _health.Revived += OnRevived;
        }

        private void OnDisable()
        {
            _health.Downed -= OnDowned;
            _health.Revived -= OnRevived;
        }

        private void OnDowned(DamageInfo _)
        {
            if (_controller != null) _controller.Downed = true;
            Downed?.Invoke();
        }

        private void OnRevived()
        {
            if (_controller != null) _controller.Downed = false;
            Revived?.Invoke();
        }

        private void Update()
        {
            // A downed player can't revive others; they only crawl and bleed out.
            if (_health.IsDowned || _combatant == null)
            {
                SetReviveTarget(null);
                return;
            }

            Combatant target = Combatant.FindNearestDownedSquadmate(_combatant, transform.position, _reviveRange);
            if (target != _reviveTarget)
                SetReviveTarget(target);
            if (target == null)
                return;

            bool channeling = _input != null && _input.InteractHeld && !MatchState.Paused;
            if (channeling)
            {
                _reviveProgress += Time.deltaTime / Mathf.Max(0.1f, _reviveSeconds);
                ReviveStateChanged?.Invoke(target, _reviveProgress);
                if (_reviveProgress >= 1f && target.Health != null)
                {
                    target.Health.Revive(_reviveToHealth);
                    SetReviveTarget(null);
                }
            }
            else if (_reviveProgress > 0f)
            {
                _reviveProgress = Mathf.Max(0f, _reviveProgress - Time.deltaTime); // decay if released
                ReviveStateChanged?.Invoke(target, _reviveProgress);
            }
        }

        private void SetReviveTarget(Combatant target)
        {
            _reviveTarget = target;
            _reviveProgress = 0f;
            ReviveStateChanged?.Invoke(target, 0f);
        }
    }
}
