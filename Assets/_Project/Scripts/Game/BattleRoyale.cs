using System;
using System.Collections.Generic;
using MyShooter.AI;
using MyShooter.Combat;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyShooter.Game
{
    /// <summary>
    /// A single-player battle-royale round against bots: the player and a field of free-for-all bots
    /// (every one hostile to everyone, permadeath — no respawns) are scattered across the map, and a
    /// <see cref="ZoneController"/> storm periodically shrinks, damaging anyone caught outside. The round
    /// ends in victory when the player is the last one standing, or defeat the moment the player dies.
    /// Mirrors <see cref="TeamDeathmatch"/>'s code-built, event-driven approach so the HUD stays decoupled.
    /// </summary>
    public class BattleRoyale : MonoBehaviour
    {
        public enum Phase { Countdown, Active, Over }

        [Header("Field")]
        [SerializeField] private int _botCount = 24;
        [SerializeField] private Vector3 _mapCenter = new(13f, 1f, -76f);
        [Tooltip("Radius around the map centre that bots and the player scatter into.")]
        [SerializeField] private float _spawnRadius = 110f;
        [Tooltip("Vertical raycast range used to drop spawns onto the ground.")]
        [SerializeField] private float _groundProbeHeight = 80f;

        [Header("Zone")]
        [SerializeField] private float _initialRadius = 130f;
        [Tooltip("Radius at the end of each successive shrink.")]
        [SerializeField] private float[] _zoneRadii = { 90f, 55f, 30f, 14f, 5f };
        [SerializeField] private float _holdSeconds = 14f;
        [SerializeField] private float _shrinkSeconds = 10f;

        [Header("Loot (scattered on the ground — you land with only a knife)")]
        [Tooltip("Weapon types that spawn as ground pickups.")]
        [SerializeField] private WeaponConfig[] _lootWeapons;
        [SerializeField] private int _weaponPickups = 16;
        [SerializeField] private int _ammoPickups = 12;
        [SerializeField] private int _ammoPerPickup = 60;

        [Header("Rules")]
        [SerializeField] private float _countdownSeconds = 3f;
        [SerializeField] private float _restartSeconds = 8f;

        public Phase CurrentPhase { get; private set; } = Phase.Countdown;
        public int PlayersRemaining { get; private set; }
        public ZoneController Zone { get; private set; }
        public bool PlayerOutsideZone { get; private set; }

        public event Action<int> AliveChanged;            // players remaining
        public event Action<int> CountdownChanged;        // whole seconds (0 = "DROP IN")
        public event Action MatchStarted;
        public event Action<bool, float> ZoneStatus;      // (shrinking, seconds until next event)
        public event Action<bool> PlayerOutsideChanged;   // true = outside the safe zone
        public event Action<bool> MatchEnded;             // won?
        public event Action<float> RestartCountdown;

        private GameObject _player;
        private Combatant _playerCombatant;
        private readonly List<Health> _tracked = new();
        private float _phaseTimer;
        private int _lastCountdownShown = -1;

        // Zone scheduling.
        private int _zoneIndex = -1;
        private float _zoneTimer;
        private bool _zoneWaitingToShrink;

        private void Start()
        {
            MatchState.CombatEnabled = false;
            MatchState.FriendlyFire = true; // battle-royale is free-for-all: everyone can hurt everyone
            MatchState.Paused = false;
            StartAmbience();
            RegisterPlayer();
            SpawnField();
            SpawnLoot();

            Zone = gameObject.AddComponent<ZoneController>();
            Zone.Initialize(new Vector3(_mapCenter.x, _mapCenter.y, _mapCenter.z), _initialRadius);

            PlayersRemaining = Combatant.AliveTotal();
            AliveChanged?.Invoke(PlayersRemaining);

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
                        _zoneTimer = _holdSeconds;
                        _zoneWaitingToShrink = true;
                    }
                    break;

                case Phase.Active:
                    TickZoneSchedule();
                    TickOutsideWarning();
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
            foreach (Health h in _tracked)
                if (h != null)
                    h.Died -= OnAnyDeath;
            MatchState.CombatEnabled = true; // don't leave combat gated for the next scene
        }

        // ---- zone schedule ---------------------------------------------------------------

        private void TickZoneSchedule()
        {
            if (Zone == null)
                return;
            _zoneTimer -= Time.deltaTime;

            if (_zoneWaitingToShrink)
            {
                ZoneStatus?.Invoke(false, Mathf.Max(0f, _zoneTimer));
                if (_zoneTimer <= 0f && _zoneIndex + 1 < _zoneRadii.Length)
                {
                    _zoneIndex++;
                    float newRadius = _zoneRadii[_zoneIndex];
                    Vector3 newCenter = PickNextCenter(newRadius);
                    Zone.BeginShrink(newRadius, newCenter, _shrinkSeconds);
                    _zoneWaitingToShrink = false;
                    _zoneTimer = _shrinkSeconds;
                }
            }
            else
            {
                ZoneStatus?.Invoke(true, Mathf.Max(0f, _zoneTimer));
                if (!Zone.Shrinking)
                {
                    _zoneWaitingToShrink = true;
                    _zoneTimer = _holdSeconds;
                }
            }
        }

        // Keep the next centre inside the current circle so the safe area always overlaps.
        private Vector3 PickNextCenter(float newRadius)
        {
            float wiggle = Mathf.Max(0f, Zone.CurrentRadius - newRadius);
            Vector2 off = UnityEngine.Random.insideUnitCircle * wiggle * 0.6f;
            return new Vector3(Zone.Center.x + off.x, Zone.Center.y, Zone.Center.z + off.y);
        }

        private void TickOutsideWarning()
        {
            if (_player == null || Zone == null)
                return;
            bool outside = Zone.IsOutside(_player.transform.position);
            if (outside != PlayerOutsideZone)
            {
                PlayerOutsideZone = outside;
                PlayerOutsideChanged?.Invoke(outside);
            }
        }

        // ---- setup -----------------------------------------------------------------------

        private void RegisterPlayer()
        {
            _player = GameObject.FindGameObjectWithTag("Player");
            if (_player == null)
            {
                Debug.LogWarning($"{nameof(BattleRoyale)}: no GameObject tagged 'Player' found.", this);
                return;
            }
            if (!_player.TryGetComponent(out _playerCombatant))
                _playerCombatant = _player.AddComponent<Combatant>();
            _playerCombatant.Team = Team.A;
            _playerCombatant.DisplayName = "You";

            if (TryGroundPoint(out Vector3 spawn))
                _player.transform.position = spawn + Vector3.up * 1.1f;

            if (_player.TryGetComponent(out Health health))
                Track(health);
        }

        private void SpawnField()
        {
            for (int i = 0; i < _botCount; i++)
            {
                if (!TryGroundPoint(out Vector3 pos))
                    continue;
                SpawnBot(pos, $"Player {i + 2}");
            }
        }

        private void SpawnBot(Vector3 position, string displayName)
        {
            var go = new GameObject($"BR_{displayName}");
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.1f,
                Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));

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
            // Alternate nominal teams so the body-tag colours vary; FFA makes everyone hostile anyway.
            bot.SetTeam(UnityEngine.Random.value < 0.5f ? Team.A : Team.B);
            bot.SetFreeForAll(true);
            bot.SetPermadeath(true);

            if (go.TryGetComponent(out Health health))
                Track(health);
        }

        private void SpawnLoot()
        {
            if (_lootWeapons != null && _lootWeapons.Length > 0)
                for (int i = 0; i < _weaponPickups; i++)
                {
                    if (!TryGroundPoint(out Vector3 pos)) continue;
                    WeaponConfig cfg = _lootWeapons[UnityEngine.Random.Range(0, _lootWeapons.Length)];
                    WeaponPickup.Spawn(cfg, pos);
                }

            for (int i = 0; i < _ammoPickups; i++)
                if (TryGroundPoint(out Vector3 pos))
                    AmmoPickup.Spawn(_ammoPerPickup, pos);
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

        private bool TryGroundPoint(out Vector3 point)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 off = UnityEngine.Random.insideUnitCircle * _spawnRadius;
                Vector3 from = new(_mapCenter.x + off.x, _mapCenter.y + _groundProbeHeight, _mapCenter.z + off.y);
                if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, _groundProbeHeight * 2f,
                        ~0, QueryTriggerInteraction.Ignore))
                {
                    point = hit.point;
                    return true;
                }
            }
            point = _mapCenter;
            return false;
        }

        private void Track(Health health)
        {
            if (health == null || _tracked.Contains(health))
                return;
            _tracked.Add(health);
            health.Died += OnAnyDeath;
        }

        // ---- win / lose ------------------------------------------------------------------

        private void OnAnyDeath(DamageInfo info)
        {
            if (CurrentPhase != Phase.Active)
                return;

            PlayersRemaining = Combatant.AliveTotal();
            AliveChanged?.Invoke(PlayersRemaining);

            bool playerAlive = _playerCombatant != null && _playerCombatant.IsAlive;
            if (!playerAlive)
                EndMatch(false);                       // you died — eliminated
            else if (PlayersRemaining <= 1)
                EndMatch(true);                        // last one standing — winner
        }

        private void EndMatch(bool won)
        {
            if (CurrentPhase == Phase.Over)
                return;
            CurrentPhase = Phase.Over;
            MatchState.CombatEnabled = false;
            _phaseTimer = _restartSeconds;
            MatchEnded?.Invoke(won);
        }
    }
}
