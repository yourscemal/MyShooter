using System;
using System.Collections.Generic;
using MyShooter.AI;
using MyShooter.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyShooter.Game
{
    /// <summary>
    /// Free-for-all deathmatch: the player and a field of bots all fight everyone (no teams, respawns on),
    /// scoring a point per kill. First combatant to the kill limit wins the round. Mirrors
    /// <see cref="TeamDeathmatch"/>'s code-built, event-driven structure (countdown, kill feed, restart) but
    /// scores per-combatant instead of per-team, and uses the bots' free-for-all targeting.
    /// </summary>
    public class FreeForAll : MonoBehaviour
    {
        public enum Phase { Countdown, Active, Over }

        [Header("Field")]
        [SerializeField] private int _botCount = 9;
        [SerializeField] private Vector3 _mapCenter = new(13f, 1f, -76f);
        [SerializeField] private float _spawnRadius = 70f;
        [SerializeField] private float _groundProbeHeight = 80f;

        [Header("Rules")]
        [SerializeField] private int _killLimit = 25;
        [SerializeField] private float _countdownSeconds = 3f;
        [SerializeField] private float _restartSeconds = 8f;

        public Phase CurrentPhase { get; private set; } = Phase.Countdown;
        public int KillLimit => _killLimit;
        public int PlayerKills { get; private set; }
        public int LeaderKills { get; private set; }
        public string LeaderName { get; private set; } = "—";

        public event Action<int, int, string> ScoreChanged;   // (playerKills, leaderKills, leaderName)
        public event Action<int> CountdownChanged;
        public event Action MatchStarted;
        public event Action<bool> MatchEnded;                  // playerWon
        public event Action<float> RestartCountdown;
        public event Action<string, string> Killed;           // killer, victim

        private Combatant _playerCombatant;
        private readonly List<Health> _tracked = new();
        private readonly Dictionary<Combatant, int> _kills = new();
        private float _phaseTimer;
        private int _lastCountdownShown = -1;

        private void Start()
        {
            MatchState.CombatEnabled = false;
            RegisterPlayer();
            SpawnField();
            ScoreChanged?.Invoke(0, 0, "—");
            CurrentPhase = Phase.Countdown;
            _phaseTimer = _countdownSeconds;
        }

        private void Update()
        {
            switch (CurrentPhase)
            {
                case Phase.Countdown:
                    _phaseTimer -= Time.deltaTime;
                    int shown = Mathf.Max(0, Mathf.CeilToInt(_phaseTimer));
                    if (shown != _lastCountdownShown) { _lastCountdownShown = shown; CountdownChanged?.Invoke(shown); }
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
            foreach (Health h in _tracked) if (h != null) h.Died -= OnAnyDeath;
            MatchState.CombatEnabled = true;
        }

        // ---- setup -----------------------------------------------------------------------

        private void RegisterPlayer()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) { Debug.LogWarning($"{nameof(FreeForAll)}: no 'Player' found.", this); return; }
            if (!player.TryGetComponent(out _playerCombatant)) _playerCombatant = player.AddComponent<Combatant>();
            _playerCombatant.Team = Team.A;
            _playerCombatant.DisplayName = MyShooter.Core.GameSettings.PlayerName;
            _kills[_playerCombatant] = 0;
            if (player.GetComponent<MyShooter.Player.ScorestreakController>() == null)
                player.AddComponent<MyShooter.Player.ScorestreakController>();
            if (player.TryGetComponent(out Health health)) Track(health);
        }

        private void SpawnField()
        {
            for (int i = 0; i < _botCount; i++)
            {
                if (!TryGroundPoint(out Vector3 pos)) continue;
                SpawnBot(pos, $"Bot {i + 1}");
            }
        }

        private void SpawnBot(Vector3 position, string displayName)
        {
            var go = new GameObject($"FFA_{displayName}");
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.1f,
                Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));

            var cc = go.AddComponent<CharacterController>();
            cc.height = 2f; cc.radius = 0.4f; cc.center = new Vector3(0f, 1f, 0f);
            cc.slopeLimit = 45f; cc.stepOffset = 0.3f;

            go.AddComponent<Health>();
            var combatant = go.AddComponent<Combatant>();
            combatant.DisplayName = displayName;
            _kills[combatant] = 0;

            var bot = go.AddComponent<EnemyBot>();
            bot.SetTeam(UnityEngine.Random.value < 0.5f ? Team.A : Team.B);
            bot.SetFreeForAll(true); // everyone is a target; respawns stay on (no permadeath)

            if (go.TryGetComponent(out Health health)) Track(health);
        }

        private bool TryGroundPoint(out Vector3 point)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 off = UnityEngine.Random.insideUnitCircle * _spawnRadius;
                Vector3 from = new(_mapCenter.x + off.x, _mapCenter.y + _groundProbeHeight, _mapCenter.z + off.y);
                if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, _groundProbeHeight * 2f, ~0, QueryTriggerInteraction.Ignore))
                { point = hit.point; return true; }
            }
            point = _mapCenter;
            return false;
        }

        private void Track(Health health)
        {
            if (health == null || _tracked.Contains(health)) return;
            _tracked.Add(health);
            health.Died += OnAnyDeath;
        }

        // ---- scoring ---------------------------------------------------------------------

        private void OnAnyDeath(DamageInfo info)
        {
            if (CurrentPhase != Phase.Active) return;

            Combatant killer = info.Source != null ? info.Source.GetComponentInParent<Combatant>() : null;
            Combatant victim = null;
            foreach ((Health h, Combatant c) in PairsOfDead()) { victim = c; break; }

            if (killer == null || killer == victim) // suicide / zone / unknown — no point
            {
                Recompute();
                return;
            }
            _kills.TryGetValue(killer, out int k);
            _kills[killer] = k + 1;

            Killed?.Invoke(killer.DisplayName, victim != null ? victim.DisplayName : "?");
            Recompute();

            if (_kills[killer] >= _killLimit)
                EndMatch(killer == _playerCombatant);
        }

        private IEnumerable<(Health, Combatant)> PairsOfDead()
        {
            foreach (Health h in _tracked)
                if (h != null && !h.IsAlive && h.TryGetComponent(out Combatant c))
                    yield return (h, c);
        }

        private void Recompute()
        {
            PlayerKills = _playerCombatant != null && _kills.TryGetValue(_playerCombatant, out int pk) ? pk : 0;
            LeaderKills = 0; LeaderName = "—";
            foreach (var kv in _kills)
                if (kv.Key != null && kv.Value > LeaderKills) { LeaderKills = kv.Value; LeaderName = kv.Key.DisplayName; }
            ScoreChanged?.Invoke(PlayerKills, LeaderKills, LeaderName);
        }

        private void EndMatch(bool playerWon)
        {
            if (CurrentPhase == Phase.Over) return;
            CurrentPhase = Phase.Over;
            MatchState.CombatEnabled = false;
            _phaseTimer = _restartSeconds;
            MatchEnded?.Invoke(playerWon);
        }
    }
}
