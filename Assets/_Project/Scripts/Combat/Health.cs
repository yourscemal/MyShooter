using System;
using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>
    /// Hit-point container implementing <see cref="IDamageable"/>. Raises events for damage, death,
    /// and value changes so UI/feedback systems can react without polling. Kept deliberately small —
    /// it owns hit points and nothing else (no respawn, no VFX); those are layered on by other
    /// components (e.g. <c>TargetDummy</c>) listening to the events.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] private float _maxHealth = 100f;

        public float Max => _maxHealth;
        public float Current { get; private set; }
        public bool IsAlive => Current > 0f;
        public float Normalised => _maxHealth > 0f ? Current / _maxHealth : 0f;

        /// <summary>Raised on every non-lethal and lethal hit.</summary>
        public event Action<DamageInfo> Damaged;
        /// <summary>Raised once when health reaches zero.</summary>
        public event Action<DamageInfo> Died;
        /// <summary>Raised whenever current/max changes (current, max).</summary>
        public event Action<float, float> Changed;

        private void OnEnable()
        {
            Current = _maxHealth;
            Changed?.Invoke(Current, _maxHealth);
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!IsAlive)
                return;

            Current = Mathf.Max(0f, Current - info.Amount);
            Changed?.Invoke(Current, _maxHealth);
            Damaged?.Invoke(info);

            if (Current <= 0f)
                Died?.Invoke(info);
        }

        /// <summary>Restore to full (used by respawn flows).</summary>
        public void ResetHealth()
        {
            Current = _maxHealth;
            Changed?.Invoke(Current, _maxHealth);
        }
    }
}
