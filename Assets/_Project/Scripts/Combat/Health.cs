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
        [Tooltip("Optional armour/shield pool that soaks damage before health (0 = none). Set on the player.")]
        [SerializeField] private float _maxArmor = 0f;

        public float Max => _maxHealth;
        public float Current { get; private set; }
        public bool IsAlive => Current > 0f;
        public float Normalised => _maxHealth > 0f ? Current / _maxHealth : 0f;

        public float MaxArmor => _maxArmor;
        public float Armor { get; private set; }
        public float ArmorNormalised => _maxArmor > 0f ? Armor / _maxArmor : 0f;

        /// <summary>Raised on every non-lethal and lethal hit.</summary>
        public event Action<DamageInfo> Damaged;
        /// <summary>Raised once when health reaches zero.</summary>
        public event Action<DamageInfo> Died;
        /// <summary>Raised whenever current/max changes (current, max).</summary>
        public event Action<float, float> Changed;
        /// <summary>Raised whenever armour changes (current, max).</summary>
        public event Action<float, float> ArmorChanged;

        private void OnEnable()
        {
            Current = _maxHealth;
            Armor = _maxArmor;
            Changed?.Invoke(Current, _maxHealth);
            ArmorChanged?.Invoke(Armor, _maxArmor);
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!IsAlive)
                return;

            float remaining = info.Amount;
            if (Armor > 0f)
            {
                float absorbed = Mathf.Min(Armor, remaining);
                Armor -= absorbed;
                remaining -= absorbed;
                ArmorChanged?.Invoke(Armor, _maxArmor);
            }

            Current = Mathf.Max(0f, Current - remaining);
            Changed?.Invoke(Current, _maxHealth);
            Damaged?.Invoke(info);

            if (Current <= 0f)
                Died?.Invoke(info);
        }

        /// <summary>Restore to full (used by respawn flows).</summary>
        public void ResetHealth()
        {
            Current = _maxHealth;
            Armor = _maxArmor;
            Changed?.Invoke(Current, _maxHealth);
            ArmorChanged?.Invoke(Armor, _maxArmor);
        }

        /// <summary>Adds armour (e.g. from a pickup), clamped to max.</summary>
        public void AddArmor(float amount)
        {
            Armor = Mathf.Clamp(Armor + amount, 0f, _maxArmor);
            ArmorChanged?.Invoke(Armor, _maxArmor);
        }
    }
}
