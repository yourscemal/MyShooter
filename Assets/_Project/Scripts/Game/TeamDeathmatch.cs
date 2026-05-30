using System;
using System.Collections.Generic;
using MyShooter.AI;
using MyShooter.Combat;
using UnityEngine;

namespace MyShooter.Game
{
    /// <summary>
    /// Drives a 5v5 team-deathmatch round entirely with bots (a single-player stand-in until real
    /// multiplayer in Phase 4). The player is one member of <see cref="Team.A"/>; the manager spawns the
    /// remaining friendly bots plus the enemy <see cref="Team.B"/> bots at runtime (built in code, no
    /// prefabs), tags the player as a <see cref="Combatant"/>, and keeps team scores by listening to
    /// every combatant's death and crediting the killer's team. First team to <see cref="_scoreLimit"/>
    /// (or the higher score when the timer runs out) wins. Bots and the player respawn themselves.
    /// </summary>
    public class TeamDeathmatch : MonoBehaviour
    {
        [Header("Teams")]
        [Tooltip("Friendly bots on the player's team (the player is the 5th member).")]
        [SerializeField] private int _friendlyBots = 4;
        [SerializeField] private int _enemyBots = 5;

        [Header("Spawns (set these to walkable spots on your map)")]
        [SerializeField] private Vector3 _teamASpawnCenter = new(-20f, 1f, -6f);
        [SerializeField] private Vector3 _teamBSpawnCenter = new(-2f, 1f, 22f);
        [SerializeField] private float _spawnSpread = 5f;

        [Header("Rules")]
        [SerializeField] private int _scoreLimit = 50;
        [Tooltip("Match length in seconds. 0 = no time limit.")]
        [SerializeField] private float _matchTime = 0f;

        public int ScoreA { get; private set; }
        public int ScoreB { get; private set; }
        public int ScoreLimit => _scoreLimit;
        public bool MatchOver { get; private set; }
        public float TimeRemaining { get; private set; }
        public bool HasTimeLimit => _matchTime > 0f;

        /// <summary>(teamA score, teamB score).</summary>
        public event Action<int, int> ScoreChanged;
        /// <summary>Raised once when a team reaches the score limit or time expires.</summary>
        public event Action<Team> MatchEnded;

        private readonly List<(Health health, Action<DamageInfo> handler)> _tracked = new();

        private void Start()
        {
            TimeRemaining = _matchTime;
            RegisterPlayer();
            SpawnTeam(Team.A, _friendlyBots, _teamASpawnCenter, faceTowards: _teamBSpawnCenter);
            SpawnTeam(Team.B, _enemyBots, _teamBSpawnCenter, faceTowards: _teamASpawnCenter);
            ScoreChanged?.Invoke(ScoreA, ScoreB);
        }

        private void Update()
        {
            if (MatchOver || !HasTimeLimit)
                return;
            TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.deltaTime);
            if (TimeRemaining <= 0f)
                EndMatch(ScoreA >= ScoreB ? Team.A : Team.B);
        }

        private void OnDestroy()
        {
            foreach ((Health health, Action<DamageInfo> handler) in _tracked)
                if (health != null)
                    health.Died -= handler;
        }

        // ---- setup -----------------------------------------------------------------------

        private void RegisterPlayer()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                Debug.LogWarning($"{nameof(TeamDeathmatch)}: no GameObject tagged 'Player' found.", this);
                return;
            }

            if (!player.TryGetComponent(out Combatant combatant))
                combatant = player.AddComponent<Combatant>();
            combatant.Team = Team.A;

            if (player.TryGetComponent(out Health health))
                Track(health, Team.A);
        }

        private void SpawnTeam(Team team, int count, Vector3 center, Vector3 faceTowards)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * _spawnSpread;
                Vector3 pos = center + new Vector3(offset.x, 0f, offset.y);
                SpawnBot(team, pos, faceTowards);
            }
        }

        private void SpawnBot(Team team, Vector3 position, Vector3 faceTowards)
        {
            var go = new GameObject($"Bot_{team}");
            Vector3 flatFacing = faceTowards - position;
            flatFacing.y = 0f;
            go.transform.SetPositionAndRotation(
                position,
                flatFacing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatFacing) : Quaternion.identity);

            var cc = go.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 1f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;

            go.AddComponent<Health>();
            go.AddComponent<Combatant>();
            var bot = go.AddComponent<EnemyBot>();
            bot.SetTeam(team);

            if (go.TryGetComponent(out Health health))
                Track(health, team);
        }

        private void Track(Health health, Team team)
        {
            if (health == null)
                return;
            void Handler(DamageInfo info) => OnCombatantDied(team, info);
            _tracked.Add((health, Handler));
            health.Died += Handler;
        }

        // ---- scoring ---------------------------------------------------------------------

        private void OnCombatantDied(Team victimTeam, DamageInfo info)
        {
            if (MatchOver)
                return;
            if (!Combatant.TryGetTeam(info.Source, out Team killerTeam))
                return; // environmental / unknown kill — no score
            if (killerTeam == victimTeam)
                return; // team-kill — no score

            if (killerTeam == Team.A)
                ScoreA++;
            else
                ScoreB++;

            ScoreChanged?.Invoke(ScoreA, ScoreB);

            if (ScoreA >= _scoreLimit)
                EndMatch(Team.A);
            else if (ScoreB >= _scoreLimit)
                EndMatch(Team.B);
        }

        private void EndMatch(Team winner)
        {
            if (MatchOver)
                return;
            MatchOver = true;
            MatchEnded?.Invoke(winner);
        }
    }
}
