using System;
using System.Collections.Generic;
using MyShooter.AI;
using MyShooter.Combat;
using MyShooter.Core;
using MyShooter.Player;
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
        public enum Phase { Dropping, Active, Over }

        [Header("Field")]
        [SerializeField] private int _botCount = 24;
        [Tooltip("Squad size (you + teammates). Squadmates can't hurt each other, aren't targeted by each "
            + "other's AI, and can revive each other. Squad 0 is the player's.")]
        [SerializeField] private int _squadSize = 4;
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
        [Tooltip("Number of consumable (heal/armour) ground pickups. Item types are auto-loaded from Resources/Loot.")]
        [SerializeField] private int _consumablePickups = 12;
        [Tooltip("Number of attachment ground pickups. Attachment types are auto-loaded from Resources/Loot.")]
        [SerializeField] private int _attachmentPickups = 10;

        [Header("Supply drops")]
        [SerializeField] private float _firstSupplySeconds = 35f;
        [SerializeField] private float _supplyIntervalSeconds = 45f;

        [Header("Rules")]
        [Tooltip("Failsafe: if the player hasn't landed from the drop within this long, the match starts anyway.")]
        [SerializeField] private float _maxDropSeconds = 40f;
        [SerializeField] private float _restartSeconds = 8f;

        public Phase CurrentPhase { get; private set; } = Phase.Dropping;
        public int PlayersRemaining { get; private set; }
        public ZoneController Zone { get; private set; }
        public bool PlayerOutsideZone { get; private set; }
        /// <summary>The player's finishing place once eliminated (1 = winner). 0 until they die.</summary>
        public int PlayerPlacement { get; private set; }
        /// <summary>True once the player is dead and watching the match play out.</summary>
        public bool Spectating { get; private set; }
        /// <summary>Total competitors this match (bots + the player).</summary>
        public int TotalPlayers => _botCount + 1;

        public event Action<int> AliveChanged;            // players remaining
        public event Action<int> CountdownChanged;        // whole seconds (0 = "DROP IN")
        public event Action MatchStarted;
        public event Action<bool, float> ZoneStatus;      // (shrinking, seconds until next event)
        public event Action<bool> PlayerOutsideChanged;   // true = outside the safe zone
        public event Action<bool> MatchEnded;             // won?
        public event Action<float> RestartCountdown;
        public event Action<int, int> PlayerEliminated;   // (placement, totalPlayers)

        private GameObject _player;
        private Combatant _playerCombatant;
        private readonly List<Health> _tracked = new();
        private float _phaseTimer;
        private SkydiveController _sky;
        private SpectateController _spectate;
        private float _dropFailsafe;

        // Loot loaded from Resources/Loot (no per-scene wiring needed for consumables/attachments).
        private ConsumableConfig[] _consumablePool;
        private WeaponAttachment[] _attachmentPool;
        private float _supplyTimer;

        // Zone scheduling.
        private int _zoneIndex = -1;
        private float _zoneTimer;
        private bool _zoneWaitingToShrink;
        private float _nextRadius;
        private Vector3 _nextCenter;
        private bool _hasNextCircle;

        private void Start()
        {
            MatchState.CombatEnabled = false;
            MatchState.FriendlyFire = true;   // cross-squad it's a free-for-all (squadmates are protected separately)
            MatchState.AllowDownState = true; // squads: a knock with a living squadmate is revivable, not lethal
            MatchState.Paused = false;
            Spectating = false;
            PlayerPlacement = 0;
            _supplyTimer = _firstSupplySeconds;
            _consumablePool = Resources.LoadAll<ConsumableConfig>("Loot");
            _attachmentPool = Resources.LoadAll<WeaponAttachment>("Loot");
            if (_consumablePool == null || _consumablePool.Length == 0) _consumablePool = BuildDefaultConsumables();
            if (_attachmentPool == null || _attachmentPool.Length == 0) _attachmentPool = BuildDefaultAttachments();
            StartAmbience();
            RegisterPlayer();
            SpawnField();
            SpawnLoot();

            Zone = gameObject.AddComponent<ZoneController>();
            Zone.Initialize(new Vector3(_mapCenter.x, _mapCenter.y, _mapCenter.z), _initialRadius);

            PlayersRemaining = Combatant.AliveTotal();
            AliveChanged?.Invoke(PlayersRemaining);

            StartDrop();
        }

        /// <summary>Begins the parachute drop-in: the player rides the dropship and dives; combat is held
        /// off (and the storm is harmless) until they touch down via <see cref="OnPlayerLanded"/>.</summary>
        private void StartDrop()
        {
            CurrentPhase = Phase.Dropping;
            _dropFailsafe = _maxDropSeconds;
            if (_player == null) { BeginActive(); return; }

            _sky = _player.GetComponent<SkydiveController>();
            if (_sky == null) _sky = _player.AddComponent<SkydiveController>();
            _sky.Landed += OnPlayerLanded;
            _sky.BeginDrop(_mapCenter, _spawnRadius);
        }

        private void OnPlayerLanded()
        {
            if (_sky != null) _sky.Landed -= OnPlayerLanded;
            BeginActive();
        }

        private void BeginActive()
        {
            if (CurrentPhase == Phase.Active) return;
            CurrentPhase = Phase.Active;
            MatchState.CombatEnabled = true;
            MatchStarted?.Invoke();
            _zoneTimer = _holdSeconds;
            _zoneWaitingToShrink = true;
            PrepareNextCircle();
        }

        private void Update()
        {
            switch (CurrentPhase)
            {
                case Phase.Dropping:
                    // The SkydiveController drives the player; we just wait for the landing (or time out).
                    _dropFailsafe -= Time.deltaTime;
                    if (_dropFailsafe <= 0f)
                    {
                        if (_sky != null) _sky.ForceLand(); // fires Landed → OnPlayerLanded → BeginActive
                        else BeginActive();
                    }
                    break;

                case Phase.Active:
                    TickZoneSchedule();
                    TickOutsideWarning();
                    TickSupply();
                    break;

                case Phase.Over:
                    // Match is over — the HUD shows a Play Again / Quit-to-Menu end screen. No auto-restart.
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
                if (_zoneTimer <= 0f && _hasNextCircle)
                {
                    _zoneIndex++;
                    Zone.BeginShrink(_nextRadius, _nextCenter, _shrinkSeconds); // also hides the preview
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
                    PrepareNextCircle();
                }
            }
        }

        /// <summary>Picks (and previews) the next safe circle so players can pre-position before it closes.</summary>
        private void PrepareNextCircle()
        {
            if (Zone == null || _zoneIndex + 1 >= _zoneRadii.Length)
            {
                _hasNextCircle = false;
                Zone?.HidePreview();
                return;
            }
            _nextRadius = _zoneRadii[_zoneIndex + 1];
            float wiggle = Mathf.Max(0f, Zone.CurrentRadius - _nextRadius);
            Vector2 off = UnityEngine.Random.insideUnitCircle * wiggle * 0.6f;
            _nextCenter = new Vector3(Zone.Center.x + off.x, Zone.Center.y, Zone.Center.z + off.y);
            _hasNextCircle = true;
            Zone.ShowPreview(_nextCenter, _nextRadius);
        }

        // ---- supply drops ----------------------------------------------------------------

        private void TickSupply()
        {
            _supplyTimer -= Time.deltaTime;
            if (_supplyTimer > 0f) return;
            _supplyTimer = _supplyIntervalSeconds;
            DropSupply();
        }

        private void DropSupply()
        {
            if (Zone == null) return;
            Vector2 off = UnityEngine.Random.insideUnitCircle * Zone.CurrentRadius * 0.7f;
            Vector3 from = new(Zone.Center.x + off.x, _mapCenter.y + _groundProbeHeight, Zone.Center.z + off.y);
            Vector3 ground = Physics.Raycast(from, Vector3.down, out RaycastHit hit, _groundProbeHeight * 2f,
                ~0, QueryTriggerInteraction.Ignore) ? hit.point : new Vector3(Zone.Center.x, _mapCenter.y, Zone.Center.z);

            ConsumableConfig[] cons = _consumablePool != null && _consumablePool.Length > 0
                ? new[] { RandomConsumable(), RandomConsumable() } : null;
            SupplyDrop.Spawn(ground, BestLootWeapon(), cons);
        }

        private WeaponConfig BestLootWeapon()
        {
            if (_lootWeapons == null || _lootWeapons.Length == 0) return null;
            WeaponConfig best = _lootWeapons[0];
            foreach (WeaponConfig w in _lootWeapons)
                if (w != null && (int)w.Rarity > (int)best.Rarity) best = w;
            return best;
        }

        private ConsumableConfig RandomConsumable() =>
            _consumablePool[UnityEngine.Random.Range(0, _consumablePool.Length)];

        // ---- default loot (used when no authored loot SOs exist in Resources/Loot) -------

        private static ConsumableConfig[] BuildDefaultConsumables()
        {
            ConsumableConfig Make(string n, ConsumableType t, float amt, float secs, int count, Rarity r, Color col)
            {
                var c = ScriptableObject.CreateInstance<ConsumableConfig>();
                c.DisplayName = n; c.Type = t; c.Amount = amt; c.UseSeconds = secs;
                c.PickupCount = count; c.Rarity = r; c.Color = col;
                return c;
            }
            return new[]
            {
                Make("Bandage", ConsumableType.Heal, 25f, 1.5f, 3, Rarity.Common, new Color(0.95f, 0.5f, 0.5f)),
                Make("Med-Kit", ConsumableType.Heal, 100f, 4f, 1, Rarity.Rare, new Color(1f, 0.35f, 0.35f)),
                Make("Armor Plate", ConsumableType.Armor, 50f, 2.5f, 1, Rarity.Uncommon, new Color(0.4f, 0.7f, 1f)),
            };
        }

        private static WeaponAttachment[] BuildDefaultAttachments()
        {
            WeaponAttachment Make(string n, AttachmentSlot s, Rarity r,
                float dmg, float fr, float spread, float recoil, float ads, float mag)
            {
                var a = ScriptableObject.CreateInstance<WeaponAttachment>();
                a.DisplayName = n; a.Slot = s; a.Rarity = r;
                a.DamageMultiplier = dmg; a.FireRateMultiplier = fr; a.SpreadMultiplier = spread;
                a.RecoilMultiplier = recoil; a.AdsSpeedMultiplier = ads; a.MagazineMultiplier = mag;
                return a;
            }
            return new[]
            {
                Make("Red Dot", AttachmentSlot.Optic, Rarity.Uncommon, 1f, 1f, 1f, 1f, 1.35f, 1f),
                Make("Extended Mag", AttachmentSlot.Magazine, Rarity.Rare, 1f, 1f, 1f, 1f, 1f, 1.5f),
                Make("Compensator", AttachmentSlot.Barrel, Rarity.Uncommon, 1f, 1f, 1f, 0.7f, 1f, 1f),
                Make("Vertical Grip", AttachmentSlot.Grip, Rarity.Uncommon, 1f, 1f, 0.7f, 1f, 1f, 1f),
                Make("Heavy Barrel", AttachmentSlot.Barrel, Rarity.Epic, 1.2f, 0.95f, 1f, 1.12f, 1f, 1f),
            };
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
            _playerCombatant.SquadId = 0; // the player's squad
            _playerCombatant.DisplayName = GameSettings.PlayerName;

            // The player can be knocked & revived, and can revive downed squadmates (the player isn't a
            // prefab, so the squad-mechanic component is attached here in code).
            if (_player.GetComponent<DownedController>() == null)
                _player.AddComponent<DownedController>();

            if (_player.GetComponent<ScorestreakController>() == null)
                _player.AddComponent<ScorestreakController>();

            if (TryGroundPoint(out Vector3 spawn))
                _player.transform.position = spawn + Vector3.up * 1.1f;

            if (_player.TryGetComponent(out Health health))
                Track(health);
        }

        private void SpawnField()
        {
            int squadSize = Mathf.Max(1, _squadSize);
            for (int i = 0; i < _botCount; i++)
            {
                if (!TryGroundPoint(out Vector3 pos))
                    continue;
                // Fill squad 0 first (player occupies slot 0), then squad 1, 2, … of squadSize each.
                int squad = (i + 1) / squadSize;
                SpawnBot(pos, $"Player {i + 2}", squad);
            }
        }

        private void SpawnBot(Vector3 groundPosition, string displayName, int squadId)
        {
            var go = new GameObject($"BR_{displayName}");
            // Spawn high so the bot parachutes down to its ground spot — the sky fills with drops at start.
            Vector3 air = groundPosition + Vector3.up * UnityEngine.Random.Range(150f, 260f);
            go.transform.SetPositionAndRotation(air, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));

            var cc = go.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 1f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;

            go.AddComponent<Health>();
            var combatant = go.AddComponent<Combatant>();
            combatant.DisplayName = displayName;
            combatant.SquadId = squadId;

            var bot = go.AddComponent<EnemyBot>();
            // Name-tag colour conveys squad allegiance: the player's squad (0) reads as allies (blue), every
            // other squad as hostile (red). Hostility itself is squad-based (squadmates protected), not team.
            bot.SetTeam(squadId == 0 ? Team.A : Team.B);
            bot.SetFreeForAll(true);
            bot.SetPermadeath(true);

            if (go.TryGetComponent(out Health health))
                Track(health);

            // Keep the bot inert (no collisions, no AI) while it descends; activate it when it lands.
            cc.enabled = false;
            bot.enabled = false;
            ParachuteDescent.Begin(go, groundPosition, UnityEngine.Random.Range(18f, 26f), () =>
            {
                if (go == null) return;
                go.transform.position = groundPosition + Vector3.up * 0.1f;
                cc.enabled = true;
                bot.enabled = true;
            });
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

            if (_consumablePool != null && _consumablePool.Length > 0)
                for (int i = 0; i < _consumablePickups; i++)
                    if (TryGroundPoint(out Vector3 pos))
                        ConsumablePickup.Spawn(RandomConsumable(), pos);

            if (_attachmentPool != null && _attachmentPool.Length > 0)
                for (int i = 0; i < _attachmentPickups; i++)
                    if (TryGroundPoint(out Vector3 pos))
                        AttachmentPickup.Spawn(_attachmentPool[UnityEngine.Random.Range(0, _attachmentPool.Length)], pos);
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

            // Win/placement resolve on SQUADS remaining, not individuals — your squad wins by being the last
            // one in the match. A downed (not eliminated) player still counts as alive, so being knocked
            // never ends the round.
            int squadsLeft = Combatant.SquadsAlive();
            bool playerAlive = _playerCombatant != null && _playerCombatant.IsAlive;

            if (playerAlive)
            {
                if (info.HitPoint != Vector3.zero) DropDeathLoot(info.HitPoint); // someone fell — drop their gear
                if (squadsLeft <= 1) EndMatch(true);                             // last squad standing — victory
            }
            else if (!Spectating)
            {
                // The player was eliminated: record squad placement, spectate, and let the match resolve.
                Spectating = true;
                PlayerPlacement = Mathf.Max(1, squadsLeft);
                PlayerEliminated?.Invoke(PlayerPlacement, TotalPlayers);
                _spectate = _player.GetComponent<SpectateController>();
                if (_spectate == null) _spectate = _player.AddComponent<SpectateController>();
                _spectate.Begin();
                if (squadsLeft <= 1) EndMatch(false);
            }
            else if (squadsLeft <= 1)
            {
                EndMatch(false); // another squad won while we watched
            }
        }

        /// <summary>Scatters a fallen combatant's gear at the kill spot (weapon + ammo, sometimes a consumable).</summary>
        private void DropDeathLoot(Vector3 pos)
        {
            if (_lootWeapons != null && _lootWeapons.Length > 0 && UnityEngine.Random.value < 0.6f)
                WeaponPickup.Spawn(_lootWeapons[UnityEngine.Random.Range(0, _lootWeapons.Length)], pos, armDelay: 0.5f);
            AmmoPickup.Spawn(_ammoPerPickup, pos);
            if (_consumablePool != null && _consumablePool.Length > 0 && UnityEngine.Random.value < 0.5f)
                ConsumablePickup.Spawn(RandomConsumable(), pos + Vector3.right * 0.6f);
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
