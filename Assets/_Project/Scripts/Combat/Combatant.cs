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
        [SerializeField] private int _squadId = -1;

        /// <summary>The team this combatant fights for. Settable so spawners can assign it at runtime.</summary>
        public Team Team
        {
            get => _team;
            set => _team = value;
        }

        /// <summary>
        /// Battle-royale squad id (-1 = no squad / not a squads mode). Squadmates can't damage each other,
        /// AI won't target them, and a knocked squadmate can be revived by another. Assigned by the mode.
        /// </summary>
        public int SquadId
        {
            get => _squadId;
            set => _squadId = value;
        }

        /// <summary>The health/damage interface on this object (used to check alive state).</summary>
        public IDamageable Damageable { get; private set; }

        /// <summary>Friendly name shown in the kill feed / scoreboard (defaults to the object name).</summary>
        public string DisplayName { get; set; }

        /// <summary>True while this combatant exists and its health is alive (standing OR downed — both are
        /// still "in the match" until truly eliminated).</summary>
        public bool IsAlive => Damageable != null && Damageable.IsAlive;

        /// <summary>True only while standing (alive and not knocked down).</summary>
        public bool IsStanding => IsAlive && (_health == null || !_health.IsDowned);

        /// <summary>True while knocked into the downed state (revivable / finishable).</summary>
        public bool IsDowned => _health != null && _health.IsDowned;

        /// <summary>The <see cref="Health"/> on this object, if its damageable is one (else null).</summary>
        public Health Health => _health;

        // ---- match stats (fed by MatchStats from the global combat bus) ------------------
        /// <summary>Kills this combatant has scored this match (scoreboard + scorestreaks).</summary>
        public int Kills { get; private set; }
        /// <summary>Times this combatant has been killed this match.</summary>
        public int Deaths { get; private set; }
        /// <summary>Total damage (health + armour) this combatant has dealt this match.</summary>
        public float DamageDealt { get; private set; }
        /// <summary>Current kill streak (consecutive kills without dying) — drives scorestreaks. Resets on death.</summary>
        public int Streak { get; private set; }

        /// <summary>Credits damage dealt. Called by <see cref="MatchStats"/>; not for gameplay code.</summary>
        public void RecordDamage(float amount) => DamageDealt += Mathf.Max(0f, amount);

        /// <summary>Credits a kill and advances the streak; returns the new streak. Called by <see cref="MatchStats"/>.</summary>
        public int RecordKill() { Kills++; Streak++; return Streak; }

        /// <summary>Records a death and breaks the streak. Called by <see cref="MatchStats"/>.</summary>
        public void RecordDeath() { Deaths++; Streak = 0; }

        private Health _health;

        private static readonly List<Combatant> _all = new();

        /// <summary>Every active combatant in the scene.</summary>
        public static IReadOnlyList<Combatant> All => _all;

        private void Awake()
        {
            Damageable = GetComponent<IDamageable>();
            _health = Damageable as Health;
            if (string.IsNullOrEmpty(DisplayName))
                DisplayName = name;
        }

        // ---- squads (battle-royale) ------------------------------------------------------

        /// <summary>True if both objects resolve to combatants in the same (valid) squad.</summary>
        public static bool SameSquad(GameObject a, GameObject b)
        {
            if (a == null || b == null) return false;
            Combatant ca = a.GetComponentInParent<Combatant>();
            Combatant cb = b.GetComponentInParent<Combatant>();
            return ca != null && cb != null && ca._squadId >= 0 && ca._squadId == cb._squadId;
        }

        /// <summary>True if any other member of this combatant's squad is still in the match (standing or downed).</summary>
        public bool HasLivingSquadmate()
        {
            if (_squadId < 0) return false;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (c != null && c != this && c._squadId == _squadId && c.IsAlive)
                    return true;
            }
            return false;
        }

        /// <summary>Number of distinct squads with at least one member still in the match (battle-royale placement).</summary>
        public static int SquadsAlive()
        {
            var seen = new HashSet<int>();
            int soloAlive = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (c == null || !c.IsAlive) continue;
                if (c._squadId >= 0) seen.Add(c._squadId);
                else soloAlive++;
            }
            return seen.Count + soloAlive;
        }

        /// <summary>Nearest downed squadmate of <paramref name="self"/> within range (a revive candidate), or null.</summary>
        public static Combatant FindNearestDownedSquadmate(Combatant self, Vector3 from, float maxDistance)
        {
            if (self == null || self._squadId < 0) return null;
            Combatant best = null;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < _all.Count; i++)
            {
                Combatant c = _all[i];
                if (c == null || c == self || c._squadId != self._squadId || !c.IsDowned) continue;
                float sqr = (c.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; best = c; }
            }
            return best;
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
                if (self != null && c._squadId >= 0 && c._squadId == self._squadId)
                    continue; // never target a squadmate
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
