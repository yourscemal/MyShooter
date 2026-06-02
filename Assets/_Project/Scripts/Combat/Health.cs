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
        [Tooltip("Bleed-out health pool when knocked into the downed state (squad modes).")]
        [SerializeField] private float _downedBleedHp = 100f;
        [Tooltip("Bleed-out drain per second while downed (100hp / 3.3 ≈ 30s to bleed out).")]
        [SerializeField] private float _bleedPerSecond = 3.3f;

        public float Max => _maxHealth;
        public float Current { get; private set; }
        /// <summary>Still in the match: standing OR downed (a downed combatant hasn't been eliminated).</summary>
        public bool IsAlive => Current > 0f;
        /// <summary>True while knocked but not yet eliminated (bleeding out, can be revived or finished).</summary>
        public bool IsDowned { get; private set; }
        public float Normalised => _maxHealth > 0f ? Current / _maxHealth : 0f;
        /// <summary>Bleed-out fraction remaining while downed (1 = just knocked, 0 = bled out).</summary>
        public float BleedNormalised => _downedBleedHp > 0f ? Mathf.Clamp01(Current / _downedBleedHp) : 0f;

        public float MaxArmor => _maxArmor;
        public float Armor { get; private set; }

        private Combatant _combatant; // resolved lazily for friendly-fire checks
        public float ArmorNormalised => _maxArmor > 0f ? Armor / _maxArmor : 0f;

        /// <summary>Raised on every non-lethal and lethal hit.</summary>
        public event Action<DamageInfo> Damaged;
        /// <summary>Raised once when truly eliminated (health zero, and not caught by the downed state).</summary>
        public event Action<DamageInfo> Died;
        /// <summary>Raised when a would-be-lethal hit knocks the combatant into the downed state instead.</summary>
        public event Action<DamageInfo> Downed;
        /// <summary>Raised when a downed combatant is revived back to standing.</summary>
        public event Action Revived;
        /// <summary>Raised whenever current/max changes (current, max).</summary>
        public event Action<float, float> Changed;
        /// <summary>Raised whenever armour changes (current, max).</summary>
        public event Action<float, float> ArmorChanged;

        private Combatant Combatant => _combatant != null ? _combatant : _combatant = GetComponent<Combatant>();

        private void OnEnable()
        {
            Current = _maxHealth;
            Armor = _maxArmor;
            IsDowned = false;
            Changed?.Invoke(Current, _maxHealth);
            ArmorChanged?.Invoke(Armor, _maxArmor);
        }

        private void Update()
        {
            // Bleed out while downed; reaching zero is a true elimination.
            if (!IsDowned)
                return;
            Current = Mathf.Max(0f, Current - _bleedPerSecond * Time.deltaTime);
            Changed?.Invoke(Current, _maxHealth);
            if (Current <= 0f)
                Eliminate(default);
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!IsAlive)
                return;

            // Squadmates never damage each other (battle-royale squads) — checked before the team rule so it
            // holds even in free-for-all. Self-damage (own grenade) still applies.
            if (info.Source != null && info.Source != gameObject)
            {
                if (Combatant.SameSquad(info.Source, gameObject))
                    return;
                // Team modes: a hit from a same-team combatant is ignored. FFA/BR sets FriendlyFire = true.
                if (!MatchState.FriendlyFire && Combatant != null
                    && Combatant.TryGetTeam(info.Source, out Team sourceTeam) && sourceTeam == Combatant.Team)
                    return;
            }

            float remaining = info.Amount;
            float armorAbsorbed = 0f;
            if (Armor > 0f && !IsDowned) // armour is stripped while downed — finishers hit the bleed pool directly
            {
                armorAbsorbed = Mathf.Min(Armor, remaining);
                Armor -= armorAbsorbed;
                remaining -= armorAbsorbed;
                ArmorChanged?.Invoke(Armor, _maxArmor);
            }

            float before = Current;
            Current = Mathf.Max(0f, Current - remaining);
            float healthRemoved = before - Current;
            Changed?.Invoke(Current, _maxHealth);
            Damaged?.Invoke(info);

            if (Current > 0f)
            {
                // Non-lethal hit (or chipping a downed target's bleed pool).
                CombatEvents.Raise(new CombatHitEvent(gameObject, info.Source, healthRemoved, armorAbsorbed,
                    info.HitPoint, false));
                return;
            }

            // Health hit zero. If squad rules allow and we're not already downed, this is a KNOCKDOWN, not a kill.
            if (!IsDowned && MatchState.AllowDownState && Combatant != null && Combatant.HasLivingSquadmate())
            {
                IsDowned = true;
                Current = _downedBleedHp;
                Changed?.Invoke(Current, _maxHealth);
                CombatEvents.Raise(new CombatHitEvent(gameObject, info.Source, healthRemoved, armorAbsorbed,
                    info.HitPoint, false)); // a knock is feedback but not a kill on the feed
                Downed?.Invoke(info);
                return;
            }

            // True elimination (no squadmates left, downed mode off, or a finisher on a downed target).
            Eliminate(info, healthRemoved, armorAbsorbed);
        }

        private void Eliminate(in DamageInfo info, float healthRemoved = 0f, float armorAbsorbed = 0f)
        {
            IsDowned = false;
            Current = 0f;
            CombatEvents.Raise(new CombatHitEvent(gameObject, info.Source, healthRemoved, armorAbsorbed,
                info.HitPoint, true));
            Died?.Invoke(info);
        }

        /// <summary>Revives a downed combatant to <paramref name="toHealth"/> hit points (squad revive).</summary>
        public void Revive(float toHealth)
        {
            if (!IsDowned)
                return;
            IsDowned = false;
            Current = Mathf.Clamp(toHealth, 1f, _maxHealth);
            Changed?.Invoke(Current, _maxHealth);
            Revived?.Invoke();
        }

        /// <summary>Restore to full (used by respawn flows).</summary>
        public void ResetHealth()
        {
            Current = _maxHealth;
            Armor = _maxArmor;
            IsDowned = false;
            Changed?.Invoke(Current, _maxHealth);
            ArmorChanged?.Invoke(Armor, _maxArmor);
        }

        /// <summary>Adds armour (e.g. from a pickup), clamped to max.</summary>
        public void AddArmor(float amount)
        {
            Armor = Mathf.Clamp(Armor + amount, 0f, _maxArmor);
            ArmorChanged?.Invoke(Armor, _maxArmor);
        }

        /// <summary>Restores health (e.g. a bandage / med-kit), clamped to max. Returns true if any was applied.</summary>
        public bool Heal(float amount)
        {
            if (amount <= 0f || Current >= _maxHealth || !IsAlive)
                return false;
            Current = Mathf.Min(_maxHealth, Current + amount);
            Changed?.Invoke(Current, _maxHealth);
            return true;
        }
    }
}
