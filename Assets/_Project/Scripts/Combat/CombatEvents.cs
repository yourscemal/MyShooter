using System;
using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>
    /// A single damage/kill event, broadcast globally so feedback systems (kill feed, floating damage
    /// numbers, hitmarkers, damage-direction indicator) can react to <em>any</em> combatant being hit
    /// without per-target wiring. Passed by <c>in</c> reference so the hot path stays allocation-free.
    /// </summary>
    public readonly struct CombatHitEvent
    {
        /// <summary>The thing that was hit (object carrying the <see cref="Health"/>).</summary>
        public readonly GameObject Victim;
        /// <summary>What caused the hit — a shooter, a thrown grenade, the storm. May be null.</summary>
        public readonly GameObject Attacker;
        /// <summary>Health points actually removed (after armour soak).</summary>
        public readonly float HealthDamage;
        /// <summary>Armour points absorbed by this hit.</summary>
        public readonly float ArmorDamage;
        /// <summary>World point of impact (for floating numbers / decals).</summary>
        public readonly Vector3 HitPoint;
        /// <summary>True if this hit dropped the victim to zero health.</summary>
        public readonly bool WasKill;

        public CombatHitEvent(GameObject victim, GameObject attacker, float healthDamage, float armorDamage,
            Vector3 hitPoint, bool wasKill)
        {
            Victim = victim;
            Attacker = attacker;
            HealthDamage = healthDamage;
            ArmorDamage = armorDamage;
            HitPoint = hitPoint;
            WasKill = wasKill;
        }

        /// <summary>Total points removed this hit (health + armour) — what a damage number shows.</summary>
        public float TotalDamage => HealthDamage + ArmorDamage;
    }

    /// <summary>
    /// Global combat feedback bus. <see cref="Health"/> raises <see cref="Hit"/> on every applied hit (and
    /// the convenience <see cref="Kill"/> when that hit was lethal). UI feedback subscribes here rather than
    /// to each <see cref="Health"/>, so a new damageable needs no UI wiring. Subscribers must unsubscribe in
    /// <c>OnDestroy</c> — these are static and survive scene loads / play sessions when domain reload is off.
    /// </summary>
    public static class CombatEvents
    {
        /// <summary>Raised for every applied hit (lethal or not).</summary>
        public static event Action<CombatHitEvent> Hit;
        /// <summary>Raised only for hits that killed the victim (a subset of <see cref="Hit"/>).</summary>
        public static event Action<CombatHitEvent> Kill;

        public static void Raise(in CombatHitEvent e)
        {
            Hit?.Invoke(e);
            if (e.WasKill)
                Kill?.Invoke(e);
        }
    }
}
