using System;
using System.Collections.Generic;
using MyShooter.AI;
using MyShooter.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyShooter.Game
{
    /// <summary>
    /// Drives a 5v5 team-deathmatch round entirely with bots (a single-player stand-in until real
    /// multiplayer in Phase 4). The player is one member of <see cref="Team.A"/>; the manager spawns the
    /// remaining friendly bots plus the enemy <see cref="Team.B"/> bots at runtime (built in code, no
    /// prefabs), tags the player as a <see cref="Combatant"/>, and keeps team scores by crediting the
    /// killer's team on every death. Runs a start countdown, gates combat via <see cref="MatchState"/>,
    /// raises kill-feed events, and reloads the scene for a fresh round when the match ends.
    /// </summary>
    public class TeamDeathmatch : MonoBehaviour
    {
        public enum Phase { Countdown, Active, Over }

        [Header("Teams")]
        [SerializeField] private int _friendlyBots = 4;
        [SerializeField] private int _enemyBots = 5;

        [Header("Spawns (set these to walkable spots on your map)")]
        [SerializeField] private Vector3 _teamASpawnCenter = new(-8f, 1f, -10f);
        [SerializeField] private Vector3 _teamBSpawnCenter = new(8f, 1f, 14f);
        [SerializeField] private float _spawnSpread = 5f;

        [Header("Rules")]
        [SerializeField] private int _scoreLimit = 30;
        [SerializeField] private float _countdownSeconds = 3f;
        [SerializeField] private float _restartSeconds = 6f;

        public int ScoreA { get; private set; }
        public int ScoreB { get; private set; }
        public int ScoreLimit => _scoreLimit;
        public Phase CurrentPhase { get; private set; } = Phase.Countdown;
        public bool MatchOver => CurrentPhase == Phase.Over;

        public event Action<int, int> ScoreChanged;          // (teamA, teamB)
        public event Action<int> CountdownChanged;           // whole seconds left (0 = "FIGHT")
        public event Action MatchStarted;
        public event Action<Team> MatchEnded;                // winning team
        public event Action<float> RestartCountdown;         // seconds until scene reload
        public event Action<string, string, Team> Killed;    // killerName, victimName, killerTeam

        private readonly List<(Health health, Combatant combatant)> _tracked = new();
        private float _phaseTimer;
        private int _lastCountdownShown = -1;

        private void Start()
        {
            MatchState.CombatEnabled = false;
            MatchState.FriendlyFire = false; // team mode: you can't damage your own team
            MatchState.Paused = false;
            StartAmbience();
            RegisterPlayer();
            SpawnTeam(Team.A, _friendlyBots, _teamASpawnCenter, _teamBSpawnCenter, "Ally");
            SpawnTeam(Team.B, _enemyBots, _teamBSpawnCenter, _teamASpawnCenter, "Enemy");
            ScoreChanged?.Invoke(ScoreA, ScoreB);

            CurrentPhase = Phase.Countdown;
            _phaseTimer = _countdownSeconds;
        }

        /// <summary>Low looping wind bed so the map isn't silent (2D, quiet, under the action).</summary>
        private void StartAmbience()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = MyShooter.Audio.ProceduralSfx.Wind();
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0.22f;
            src.playOnAwake = false;
            src.Play();
        }

        private void Update()
        {
            switch (CurrentPhase)
            {
                case Phase.Countdown:
                    _phaseTimer -= Time.deltaTime;
                    int shown = Mathf.Max(0, Mathf.CeilToInt(_phaseTimer));
                    if (shown != _lastCountdownShown)
                    {
                        _lastCountdownShown = shown;
                        CountdownChanged?.Invoke(shown);
                    }
                    if (_phaseTimer <= 0f)
                    {
                        CurrentPhase = Phase.Active;
                        MatchState.CombatEnabled = true;
                        MatchStarted?.Invoke();
                    }
                    break;

                case Phase.Over:
                    _phaseTimer -= Time.deltaTime;
                    RestartCountdown?.Invoke(Mathf.Max(0f, _phaseTimer));
                    if (_phaseTimer <= 0f)
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    break;
            }
        }

        private void OnDestroy()
        {
            foreach ((Health health, _) in _tracked)
                if (health != null)
                    health.Died -= OnAnyDeath;
            MatchState.CombatEnabled = true; // don't leave combat gated for the next scene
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
            combatant.DisplayName = MyShooter.Core.GameSettings.PlayerName;

            if (player.GetComponent<MyShooter.Player.ScorestreakController>() == null)
                player.AddComponent<MyShooter.Player.ScorestreakController>();

            if (player.TryGetComponent(out Health health))
                Track(health, combatant);
        }

        private void SpawnTeam(Team team, int count, Vector3 center, Vector3 faceTowards, string label)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * _spawnSpread;
                Vector3 pos = center + new Vector3(offset.x, 0f, offset.y);
                SpawnBot(team, pos, faceTowards, $"{label} {i + 1}");
            }
        }

        private void SpawnBot(Team team, Vector3 position, Vector3 faceTowards, string displayName)
        {
            var go = new GameObject($"Bot_{team}_{displayName}");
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
            var combatant = go.AddComponent<Combatant>();
            combatant.DisplayName = displayName;
            var bot = go.AddComponent<EnemyBot>();
            bot.SetTeam(team);

            if (go.TryGetComponent(out Health health))
                Track(health, combatant);
        }

        private void Track(Health health, Combatant combatant)
        {
            if (health == null)
                return;
            foreach ((Health h, _) in _tracked)
                if (h == health)
                    return;
            _tracked.Add((health, combatant));
            health.Died += OnAnyDeath;
        }

        // ---- scoring ---------------------------------------------------------------------

        private void OnAnyDeath(DamageInfo info)
        {
            if (CurrentPhase != Phase.Active)
                return;

            // Resolve the victim from the dead health (the closest tracked, currently-dead one).
            Combatant victim = null;
            foreach ((Health h, Combatant c) in _tracked)
                if (h != null && !h.IsAlive)
                {
                    victim = c;
                    break;
                }

            if (!Combatant.TryGetTeam(info.Source, out Team killerTeam))
                return; // environmental / unknown kill — no score
            Team victimTeam = victim != null ? victim.Team : (killerTeam == Team.A ? Team.B : Team.A);
            if (killerTeam == victimTeam)
                return; // team kill — no score

            if (killerTeam == Team.A) ScoreA++; else ScoreB++;
            ScoreChanged?.Invoke(ScoreA, ScoreB);

            string killerName = info.Source != null && info.Source.GetComponentInParent<Combatant>() is { } kc
                ? kc.DisplayName : "?";
            Killed?.Invoke(killerName, victim != null ? victim.DisplayName : "?", killerTeam);

            if (ScoreA >= _scoreLimit) EndMatch(Team.A);
            else if (ScoreB >= _scoreLimit) EndMatch(Team.B);
        }

        private void EndMatch(Team winner)
        {
            if (CurrentPhase == Phase.Over)
                return;
            CurrentPhase = Phase.Over;
            MatchState.CombatEnabled = false;
            _phaseTimer = _restartSeconds;
            MatchEnded?.Invoke(winner);
        }
    }
}
