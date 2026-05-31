using System.Collections.Generic;
using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>Which side a combatant fights for in a team match.</summary>
    public enum Team
    {
        A,
        B,
    }

    /// <summary>
    /// Tags an entity (the player or a bot) as belonging to a <see cref="Team"/> and registers it in a
    /// global roster so AI and the match manager can query "who is on the enemy team near me" without
    /// any direct references between player/bot types. Pairs with an <see cref="IDamageable"/>
    /// (usually <see cref="Health"/>) on the same object so others can tell if it is still alive.
    /// </summary>
    public class Combatant : MonoBehaviour
    {
        [SerializeField] private Team _team;

        /// <summary>The team this combatant fights for. Settable so spawners can assign it at runtime.</summary>
        public Team Team
        {
            get => _team;
            set => _team = value;
        }

        /// <summary>The health/damage interface on this object (used to check alive state).</summary>
        public IDamageable Damageable { get; private set; }

        /// <summary>Friendly name shown in the kill feed / scoreboard (defaults to the object name).</summary>
        public string DisplayName { get; set; }

        /// <summary>True while this combatant exists and its health is alive.</summary>
        public bool IsAlive => Damageable != null && Damageable.IsAlive;

        private static readonly List<Combatant> _all = new();

        /// <summary>Every active combatant in the scene.</summary>
        public static IReadOnlyList<Combatant> All => _all;

        private void Awake()
        {
            Damageable = GetComponent<IDamageable>();
            if (string.IsNullOrEmpty(DisplayName))
                DisplayName = name;
        }

        /// <summary>Count of living combatants on the given team (for the scoreboard).</summary>
        public static int AliveCount(Team team)
        {
            int n = 0;
            for (int i = 0; i < _all.Count; i++)
                if (_all[i] != null && _all[i].Team == team && _all[i].IsAlive)
                    n++;
            return n;
        }

        private void OnEnable()
        {
            if (!_all.Contains(this))
                _all.Add(this);
        }

        private void OnDisable() => _all.Remove(this);

        /// <summary>
        /// Returns the nearest living combatant on a team other than <paramref name="myTeam"/> within
        /// <paramref name="maxDistance"/> of <paramref name="from"/>, or null if none.
        /// </summary>
        public static Combatant FindNearestEnemy(Team myTeam, Vector3 from, float maxDistance)
        {
            Combatant best = null;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (c == null || c.Team == myTeam || !c.IsAlive)
                    continue;
                float sqr = (c.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>
        /// Free-for-all targeting: the nearest living combatant that is not <paramref name="self"/>, within
        /// <paramref name="maxDistance"/>. Ignores teams — used by battle-royale where everyone is hostile.
        /// </summary>
        public static Combatant FindNearestLiving(Combatant self, Vector3 from, float maxDistance)
        {
            Combatant best = null;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (c == null || c == self || !c.IsAlive)
                    continue;
                float sqr = (c.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>Total living combatants in the scene (battle-royale "players remaining").</summary>
        public static int AliveTotal()
        {
            int n = 0;
            for (int i = 0; i < _all.Count; i++)
                if (_all[i] != null && _all[i].IsAlive)
                    n++;
            return n;
        }

        /// <summary>Resolves the team of whatever caused a hit (walks up parents from the source).</summary>
        public static bool TryGetTeam(GameObject source, out Team team)
        {
            team = default;
            if (source == null)
                return false;
            Combatant c = source.GetComponentInParent<Combatant>();
            if (c == null)
                return false;
            team = c.Team;
            return true;
        }
    }
}
