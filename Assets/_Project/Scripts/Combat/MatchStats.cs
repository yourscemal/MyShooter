using System;
using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>
    /// Attributes the global combat bus (<see cref="CombatEvents"/>) to per-<see cref="Combatant"/> match
    /// stats — kills, deaths, damage and the live kill streak — so the scoreboard and scorestreaks can read
    /// them without any per-target wiring. The same "subscribe once to the bus" pattern the kill feed uses.
    ///
    /// <para>Hooks itself at play start via <see cref="RuntimeInitializeOnLoadMethod"/> and clears stale
    /// subscriptions first, so it survives a domain reload being disabled (stats live on the Combatant
    /// instances, which are recreated each scene load, so there is nothing else to reset here).</para>
    /// </summary>
    public static class MatchStats
    {
        /// <summary>Raised when a combatant scores a kill: (killer, killer's new streak). Drives scorestreaks.</summary>
        public static event Action<Combatant, int> KillScored;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            KillScored = null;
            CombatEvents.Hit -= OnHit;
            CombatEvents.Kill -= OnKill;
            CombatEvents.Hit += OnHit;
            CombatEvents.Kill += OnKill;
        }

        private static void OnHit(CombatHitEvent e)
        {
            if (e.Attacker == null)
                return;
            Combatant attacker = e.Attacker.GetComponentInParent<Combatant>();
            Combatant victim = e.Victim != null ? e.Victim.GetComponentInParent<Combatant>() : null;
            if (attacker != null && attacker != victim)
                attacker.RecordDamage(e.TotalDamage);
        }

        private static void OnKill(CombatHitEvent e)
        {
            Combatant victim = e.Victim != null ? e.Victim.GetComponentInParent<Combatant>() : null;
            if (victim != null)
                victim.RecordDeath();

            if (e.Attacker == null)
                return;
            Combatant attacker = e.Attacker.GetComponentInParent<Combatant>();
            if (attacker != null && attacker != victim)
            {
                int streak = attacker.RecordKill();
                KillScored?.Invoke(attacker, streak);
            }
        }
    }
}
