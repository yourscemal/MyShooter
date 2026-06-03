using System.Collections;
using MyShooter.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.AI
{
    /// <summary>
    /// A team-aware combat bot: it picks the nearest living enemy <see cref="Combatant"/> (which may be
    /// the player or another bot), senses it by line-of-sight, chases until in range, then hitscan-shoots
    /// it through <see cref="IDamageable"/>. Used for both sides of a team match — friendly and enemy
    /// bots run the same component and differ only by their <see cref="Combatant.Team"/> (and colour).
    /// Has its own <see cref="Health"/>; on death it hides and respawns at its spawn point. Visuals
    /// (capsule body + head) and a tracer are built in code, so no prefab is needed. Movement is simple
    /// direct steering (NavMesh pathfinding can replace <see cref="MoveToward"/> later).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Combatant))]
    public class EnemyBot : MonoBehaviour
    {
        /// <summary>Weapon archetype a bot fights with — drives damage, range, cadence, spread and spacing.</summary>
        public enum WeaponClass { Smg, Rifle, Lmg, Shotgun, Sniper }

        [Header("Senses")]
        [SerializeField] private float _detectionRange = 45f;
        [SerializeField] private float _eyeHeight = 1.6f;
        [Tooltip("Layers that block line of sight (and that bot shots collide with).")]
        [SerializeField] private LayerMask _sightMask = ~0;
        [Tooltip("How often (seconds) to re-pick the nearest enemy target.")]
        [SerializeField] private float _retargetInterval = 0.5f;

        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 3.5f;
        [Tooltip("Stops approaching and holds position once this close to the target.")]
        [SerializeField] private float _stopDistance = 14f;
        [SerializeField] private float _turnSpeed = 9f;
        [SerializeField] private float _gravity = -20f;

        [Header("Attack")]
        [SerializeField] private float _attackRange = 24f;
        [SerializeField] private float _attackCooldown = 1.2f;
        [SerializeField] private float _damage = 8f;
        [Tooltip("Aim error in degrees — higher = bots miss more (less brutal).")]
        [SerializeField] private float _aimSpread = 4f;

        [Header("Loadout")]
        [Tooltip("Weapon class this bot fights with. Auto-assigned a random archetype in Awake unless set "
            + "first via SetWeaponClass — it drives damage, range, cadence, accuracy and preferred distance.")]
        [SerializeField] private WeaponClass _weaponClass = WeaponClass.Rifle;
        [Tooltip("Per-bot skill 0..1 (auto-randomised): higher = tighter aim and faster reactions.")]
        [SerializeField, Range(0f, 1f)] private float _skill = 0.5f;
        private bool _archetypeAssigned;

        [Header("Life")]
        [SerializeField] private float _respawnDelay = 4.8f;

        [Header("Tactics")]
        [Tooltip("Distance the bot tries to hold from its target while fighting (circle-strafes around it).")]
        [SerializeField] private float _preferredRange = 16f;
        [Tooltip("Sideways circle-strafe speed while engaged.")]
        [SerializeField] private float _strafeSpeed = 2.4f;
        [Tooltip("When health fraction drops to/below this, the bot breaks contact and falls back.")]
        [SerializeField] private float _retreatHealthFraction = 0.3f;

        [Header("Team colours (name tag only — bodies keep their real skin)")]
        [SerializeField] private Color _teamAColor = new(0.2f, 0.5f, 0.95f, 1f);
        [SerializeField] private Color _teamBColor = new(0.9f, 0.22f, 0.2f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private CharacterController _cc;
        private Health _health;
        private Combatant _combatant;

        private Combatant _target;
        private float _nextRetargetTime;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private float _verticalVelocity;
        private float _nextAttackTime;

        private int _strafeDir = 1;
        private float _nextStrafeFlipTime;

        // Smarter targeting: react with a short human-like delay, and hunt the last place the target was
        // seen rather than its live position (no wall-hacking). Personality is randomized per bot in Awake.
        private static AudioClip _gunshotClip;
        private AudioSource _audio;
        private float _reactionDelay;
        private float _targetVisibleSince = -999f;
        private bool _couldSeeLast;
        private Vector3 _lastKnownTargetPos;
        private bool _hasLastKnown;
        private Transform _modelRoot;     // instantiated soldier model (collapsed on death)
        private Vector3 _modelLocalPos;
        private bool _freeForAll;         // battle-royale: hostile to everyone, not just the other team
        private bool _permadeath;         // battle-royale: eliminated on death, no respawn

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private LineRenderer _tracer;
        private Coroutine _tracerRoutine;
        private TextMesh _nameLabel;

        private Animator _anim;
        private static GameObject _soldierPrefab;
        private static bool _triedLoadPrefab;
        // Shared parameter set with the player's animator (one controller serves both). MoveX/MoveY feed
        // the 2D locomotion blend tree; Firing/Dead are held bools (a timer keeps Firing up for full-auto).
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int FiringHash = Animator.StringToHash("Firing");
        private static readonly int DeadHash = Animator.StringToHash("Dead");

        [Tooltip("Seconds the firing pose is held after a shot so full-auto reads continuously.")]
        [SerializeField] private float _fireHold = 0.15f;
        private float _fireTimer;

        private Vector3 Eye => transform.position + Vector3.up * _eyeHeight;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _health = GetComponent<Health>();
            _combatant = GetComponent<Combatant>();
            if (_combatant == null)
                _combatant = gameObject.AddComponent<Combatant>();
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _mpb = new MaterialPropertyBlock();
            BuildVisuals();
            BuildTracer();
            BuildNameLabel();

            // Spatial gunfire so you hear nearby firefights (the clip is shared across all bots).
            if (_gunshotClip == null) _gunshotClip = MyShooter.Audio.ProceduralSfx.Gunshot();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.minDistance = 5f;
            _audio.maxDistance = 80f;
            _audio.rolloffMode = AudioRolloffMode.Linear;

            // Pick a weapon archetype (unless a mode pre-assigned one) so firefights feel varied — an SMG
            // bot rushes and sprays, a sniper holds long lanes, a shotgunner hunts corners, etc.
            if (!_archetypeAssigned)
            {
                _skill = UnityEngine.Random.value;
                AssignArchetype(RandomClass());
            }

            // Per-bot personality on top of the archetype: skill tightens aim & reactions, plus small jitter
            // so no two bots of the same class play identically.
            _reactionDelay = UnityEngine.Random.Range(0.18f, 0.5f) * Mathf.Lerp(1.35f, 0.65f, _skill);
            _preferredRange *= UnityEngine.Random.Range(0.85f, 1.2f);
            _attackCooldown *= UnityEngine.Random.Range(0.9f, 1.15f);
            _aimSpread *= Mathf.Lerp(1.5f, 0.65f, _skill);
        }

        /// <summary>Forces a weapon archetype (modes may call this before/after spawn); re-tunes combat stats.</summary>
        public void SetWeaponClass(WeaponClass weaponClass) => AssignArchetype(weaponClass);

        private static WeaponClass RandomClass()
        {
            float r = UnityEngine.Random.value;
            if (r < 0.30f) return WeaponClass.Smg;
            if (r < 0.62f) return WeaponClass.Rifle;
            if (r < 0.78f) return WeaponClass.Lmg;
            if (r < 0.90f) return WeaponClass.Shotgun;
            return WeaponClass.Sniper;
        }

        /// <summary>Applies the per-class combat profile (and tints the tracer for readability).</summary>
        private void AssignArchetype(WeaponClass weaponClass)
        {
            _archetypeAssigned = true;
            _weaponClass = weaponClass;
            Color tracer;
            switch (weaponClass)
            {
                case WeaponClass.Smg:
                    _damage = 6f; _attackRange = 22f; _attackCooldown = 0.10f; _aimSpread = 5.5f;
                    _preferredRange = 9f; _detectionRange = 40f; _moveSpeed = 4.2f; _strafeSpeed = 3.2f;
                    tracer = new Color(1f, 0.85f, 0.3f, 1f); break;
                case WeaponClass.Lmg:
                    _damage = 8f; _attackRange = 36f; _attackCooldown = 0.11f; _aimSpread = 5f;
                    _preferredRange = 22f; _detectionRange = 50f; _moveSpeed = 2.9f; _strafeSpeed = 1.8f;
                    tracer = new Color(1f, 0.45f, 0.15f, 1f); break;
                case WeaponClass.Shotgun:
                    _damage = 26f; _attackRange = 12f; _attackCooldown = 0.9f; _aimSpread = 7.5f;
                    _preferredRange = 7f; _detectionRange = 30f; _moveSpeed = 4.4f; _strafeSpeed = 3f;
                    tracer = new Color(1f, 0.4f, 0.25f, 1f); break;
                case WeaponClass.Sniper:
                    _damage = 40f; _attackRange = 85f; _attackCooldown = 1.7f; _aimSpread = 1.2f;
                    _preferredRange = 42f; _detectionRange = 80f; _moveSpeed = 2.6f; _strafeSpeed = 1.4f;
                    tracer = new Color(0.5f, 0.8f, 1f, 1f); break;
                default: // Rifle
                    _damage = 9f; _attackRange = 32f; _attackCooldown = 0.16f; _aimSpread = 3.5f;
                    _preferredRange = 18f; _detectionRange = 48f; _moveSpeed = 3.6f; _strafeSpeed = 2.6f;
                    tracer = new Color(1f, 0.6f, 0.2f, 1f); break;
            }
            if (_tracer != null && _tracer.material != null && _tracer.material.HasProperty("_BaseColor"))
                _tracer.material.SetColor("_BaseColor", tracer);
        }

        /// <summary>Keeps the floating name tag facing the camera (cheap per-frame billboard).</summary>
        private void LateUpdate()
        {
            if (_nameLabel == null)
                return;
            Camera cam = Camera.main;
            if (cam == null)
                return;
            _nameLabel.transform.rotation =
                Quaternion.LookRotation(_nameLabel.transform.position - cam.transform.position);
        }

        private void OnEnable()
        {
            _health.Died += OnDied;
            ApplyTeamColor();
        }

        private void OnDisable() => _health.Died -= OnDied;

        /// <summary>Assigns the team and refreshes colour — used by the runtime team spawner.</summary>
        public void SetTeam(Team team)
        {
            if (_combatant == null)
                _combatant = GetComponent<Combatant>();
            _combatant.Team = team;
            ApplyTeamColor();
        }

        /// <summary>Battle-royale config: hostile to everyone (not just the other team), never respawns.</summary>
        public void SetFreeForAll(bool ffa) => _freeForAll = ffa;

        [Header("Squad revive (battle-royale)")]
        [SerializeField] private float _reviveSeekRange = 18f;
        [SerializeField] private float _reviveRange = 2.4f;
        [SerializeField] private float _reviveSeconds = 4f;
        [SerializeField] private float _reviveToHealth = 50f;
        private Combatant _reviveTarget;
        private float _reviveTimer;

        /// <summary>
        /// If a squadmate is downed within seek range and we're not locked in a close fight, move to them and
        /// channel a revive. Returns true while engaged in reviving (so it overrides normal combat steering).
        /// </summary>
        private bool TryReviveSquadmate()
        {
            Combatant downed = Combatant.FindNearestDownedSquadmate(_combatant, transform.position, _reviveSeekRange);
            if (downed == null) { _reviveTarget = null; _reviveTimer = 0f; return false; }

            // Don't abandon a live, nearby threat to go for a pickup.
            if (_target != null && _target.IsStanding
                && (_target.transform.position - transform.position).sqrMagnitude < 16f * 16f)
                return false;

            _reviveTarget = downed;
            Vector3 to = downed.transform.position - transform.position; to.y = 0f;
            float dist = to.magnitude;
            if (dist > _reviveRange)
            {
                Vector3 move = AvoidObstacles((to.sqrMagnitude > 0.01f ? to.normalized : transform.forward) * _moveSpeed);
                FaceToward(downed.transform.position);
                ApplyGravity(move);
                UpdateAnimator(move);
                _reviveTimer = 0f;
            }
            else
            {
                FaceToward(downed.transform.position);
                ApplyGravity(Vector3.zero);
                UpdateAnimator(Vector3.zero);
                _reviveTimer += Time.deltaTime;
                if (_reviveTimer >= _reviveSeconds && downed.Health != null)
                {
                    downed.Health.Revive(_reviveToHealth);
                    _reviveTimer = 0f;
                    _reviveTarget = null;
                }
            }
            return true;
        }

        /// <summary>When true, a killed bot is eliminated for good instead of respawning.</summary>
        public void SetPermadeath(bool value) => _permadeath = value;

        private void AcquireTarget()
        {
            _nextRetargetTime = Time.time + _retargetInterval;
            if (_combatant == null)
                return;
            _target = _freeForAll
                ? Combatant.FindNearestLiving(_combatant, transform.position, _detectionRange)
                : Combatant.FindNearestEnemy(_combatant.Team, transform.position, _detectionRange);
        }

        private void Update()
        {
            if (!_health.IsAlive)
                return; // dead: hidden and CharacterController disabled until respawn

            // Knocked down (squad battle-royale): can't fight — lie still and bleed out (or wait for a revive).
            if (_health.IsDowned)
            {
                ApplyGravity(Vector3.zero);
                UpdateAnimator(Vector3.zero);
                return;
            }

            if (Time.time >= _nextRetargetTime || _target == null || !_target.IsAlive)
                AcquireTarget();

            // Squad revive: if a squadmate is downed nearby and we're not in a close fight, go pick them up.
            if (MatchState.AllowDownState && TryReviveSquadmate())
                return;

            // STORM SURVIVAL (battle royale): if caught outside the safe circle, sprint to the centre,
            // overriding combat — bots that ignore the storm just die to it, which collapses the match.
            if (MatchState.IsOutsideSafeZone(transform.position, 2f))
            {
                Vector3 toCenter = MatchState.SafeZoneCenter - transform.position; toCenter.y = 0f;
                Vector3 run = (toCenter.sqrMagnitude > 0.01f ? toCenter.normalized : transform.forward) * _moveSpeed;
                run = AvoidObstacles(run);
                FaceToward(transform.position + run);
                ApplyGravity(run);
                UpdateAnimator(run);
                return;
            }

            if (_target == null)
            {
                // No enemy in range: drift toward the safe-zone centre so the lobby funnels together (and
                // survives the storm) instead of standing still and getting wiped. Idle when comfortably inside.
                Vector3 roam = ZoneSeekMove(MatchState.SafeZoneRadius * 0.55f);
                roam = AvoidObstacles(roam);
                if (roam.sqrMagnitude > 0.01f) FaceToward(transform.position + roam);
                ApplyGravity(roam);
                UpdateAnimator(roam);
                return;
            }

            Vector3 toTarget = _target.transform.position - transform.position;
            float distance = toTarget.magnitude;
            bool canSee = distance <= _detectionRange && HasLineOfSight();

            // Remember the last spot we actually saw the target, and stamp when sight was regained so a
            // short reaction delay precedes the first shot (less robotic, without changing accuracy).
            if (canSee)
            {
                _lastKnownTargetPos = _target.transform.position;
                _hasLastKnown = true;
                if (!_couldSeeLast) _targetVisibleSince = Time.time;
            }
            _couldSeeLast = canSee;

            // Steer toward the live target when seen, otherwise hunt the last place we saw it (no wall-hack);
            // once we reach that spot still blind, drop it and let retargeting wander/reacquire.
            Vector3 goal = canSee || !_hasLastKnown ? _target.transform.position : _lastKnownTargetPos;
            Vector3 toGoal = new Vector3(goal.x - transform.position.x, 0f, goal.z - transform.position.z);
            if (!canSee && _hasLastKnown && toGoal.magnitude < 2f) _hasLastKnown = false;

            Vector3 horizontal = ComputeTacticalMove(toGoal, distance, canSee);
            horizontal = AvoidObstacles(horizontal);
            ApplyGravity(horizontal);
            UpdateAnimator(horizontal);

            if (canSee)
            {
                FaceToward(_target.transform.position);
                bool reacted = Time.time - _targetVisibleSince >= _reactionDelay;
                if (MatchState.CombatEnabled && reacted && distance <= _attackRange && Time.time >= _nextAttackTime)
                    Attack();
            }
        }

        /// <summary>
        /// Feeds the Soldier animator from steering: a 2D blend (local strafe/forward velocity normalized
        /// to move speed) plus the held firing pose. Mirrors the player's animator so both use one controller.
        /// </summary>
        private void UpdateAnimator(Vector3 worldHorizontal)
        {
            _fireTimer = Mathf.Max(0f, _fireTimer - Time.deltaTime);
            if (_anim == null) return;

            Vector3 local = transform.InverseTransformDirection(worldHorizontal);
            float norm = _moveSpeed > 0.01f ? Mathf.Clamp01(new Vector2(local.x, local.z).magnitude / _moveSpeed) : 0f;
            Vector2 dir = new Vector2(local.x, local.z);
            if (dir.sqrMagnitude > 0.0001f) dir = dir.normalized * norm; else dir = Vector2.zero;

            _anim.SetFloat(MoveXHash, dir.x);
            _anim.SetFloat(MoveYHash, dir.y);
            _anim.SetFloat(SpeedHash, dir.magnitude);
            _anim.SetBool(GroundedHash, _cc.enabled && _cc.isGrounded);
            _anim.SetBool(FiringHash, _fireTimer > 0f);
        }

        /// <summary>
        /// Tactical steering instead of a dumb straight-line charge: hold a preferred fighting distance,
        /// circle-strafe (flipping direction unpredictably) so the bot is a moving target, push in when too
        /// far and back off when too close, and break contact + juke when badly hurt. When it can't see the
        /// target it advances to re-acquire.
        /// </summary>
        private Vector3 ComputeTacticalMove(Vector3 toTarget, float distance, bool canSee)
        {
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            Vector3 dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;

            if (!canSee)
                return dir * _moveSpeed; // chase to regain line of sight

            if (Time.time >= _nextStrafeFlipTime)
            {
                _strafeDir = UnityEngine.Random.value < 0.5f ? -1 : 1;
                _nextStrafeFlipTime = Time.time + UnityEngine.Random.Range(1.2f, 2.8f);
            }
            Vector3 strafe = Vector3.Cross(Vector3.up, dir) * _strafeDir;

            if (_health.Normalised <= _retreatHealthFraction)
                return (-dir * 0.9f + strafe * 0.5f).normalized * _moveSpeed; // wounded: fall back, juke

            Vector3 move = strafe * _strafeSpeed;
            if (distance > _preferredRange + 2f) move += dir * _moveSpeed;        // close the gap
            else if (distance < _preferredRange - 4f) move += -dir * _moveSpeed;  // create space
            return Vector3.ClampMagnitude(move, _moveSpeed);
        }

        /// <summary>
        /// Move toward the safe-zone centre when farther than <paramref name="comfortRadius"/> from it (so
        /// idle bots gather inside the circle), else zero (idle). No-op when no storm is active.
        /// </summary>
        private Vector3 ZoneSeekMove(float comfortRadius)
        {
            if (!MatchState.StormActive)
                return Vector3.zero;
            if (MatchState.DistanceToZoneCenter(transform.position) <= Mathf.Max(2f, comfortRadius))
                return Vector3.zero;
            Vector3 toCenter = MatchState.SafeZoneCenter - transform.position; toCenter.y = 0f;
            return toCenter.sqrMagnitude > 0.01f ? toCenter.normalized * _moveSpeed : Vector3.zero;
        }

        /// <summary>Slides around walls/props: if the path ahead is blocked, pick an open side direction.</summary>
        private Vector3 AvoidObstacles(Vector3 desired)
        {
            if (desired.sqrMagnitude < 0.01f)
                return desired;
            Vector3 origin = transform.position + Vector3.up * 0.6f;
            Vector3 move = desired.normalized;
            if (!Physics.Raycast(origin, move, 1.7f, _sightMask, QueryTriggerInteraction.Ignore))
                return desired;
            Vector3 left = Quaternion.Euler(0f, -55f, 0f) * move;
            Vector3 right = Quaternion.Euler(0f, 55f, 0f) * move;
            if (!Physics.Raycast(origin, left, 1.7f, _sightMask, QueryTriggerInteraction.Ignore))
                return left * desired.magnitude;
            if (!Physics.Raycast(origin, right, 1.7f, _sightMask, QueryTriggerInteraction.Ignore))
                return right * desired.magnitude;
            return Vector3.zero; // boxed in — hold position
        }

        private void ApplyGravity(Vector3 horizontal)
        {
            if (!_cc.enabled)
                return; // disabled during the death/respawn window
            if (_cc.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            _verticalVelocity += _gravity * Time.deltaTime;
            Vector3 motion = horizontal + Vector3.up * _verticalVelocity;
            _cc.Move(motion * Time.deltaTime);
        }

        private void FaceToward(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return;
            Quaternion look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, _turnSpeed * Time.deltaTime);
        }

        private bool HasLineOfSight()
        {
            if (_target == null)
                return false;
            Vector3 origin = Eye;
            Vector3 aimAt = _target.transform.position + Vector3.up * 1.5f;
            Vector3 dir = aimAt - origin;
            if (Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dir.magnitude, _sightMask, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<IDamageable>() == _target.Damageable;
            return true; // unobstructed
        }

        private void Attack()
        {
            _nextAttackTime = Time.time + _attackCooldown;
            _fireTimer = _fireHold;
            SpawnMuzzleFlash();
            if (_audio != null && _gunshotClip != null) _audio.PlayOneShot(_gunshotClip, 0.45f);
            Vector3 origin = Eye;
            Vector3 aimAt = _target.transform.position + Vector3.up * 1.5f;
            Vector3 dir = (aimAt - origin).normalized;
            if (_aimSpread > 0f)
                dir = Quaternion.Euler(
                    UnityEngine.Random.Range(-_aimSpread, _aimSpread),
                    UnityEngine.Random.Range(-_aimSpread, _aimSpread), 0f) * dir;
            Vector3 endPoint = origin + dir * _attackRange;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, _attackRange * 1.5f, _sightMask, QueryTriggerInteraction.Ignore))
            {
                endPoint = hit.point;
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable == _target.Damageable && damageable.IsAlive)
                    damageable.TakeDamage(new DamageInfo(_damage, hit.point, hit.normal, dir, gameObject));
            }
            ShowTracer(origin, endPoint);
        }

        private void SpawnMuzzleFlash()
        {
            // Brief light + sprite at the rifle muzzle (the soldier holds the gun ~chest height, forward).
            Vector3 muzzle = transform.position + Vector3.up * 1.4f + transform.forward * 0.55f + transform.right * 0.12f;

            var lightGo = new GameObject("BotMuzzleLight");
            lightGo.transform.position = muzzle;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.4f);
            light.range = 5f;
            light.intensity = 2.5f;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            StripCollider(quad);
            quad.name = "BotMuzzleFlash";
            quad.transform.position = muzzle;
            quad.transform.rotation = transform.rotation * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            quad.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.18f, 0.28f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.45f, 1f));
            mr.sharedMaterial = mat;

            StartCoroutine(KillAfter(lightGo, 0.05f));
            StartCoroutine(KillAfter(quad, 0.05f));
        }

        private static IEnumerator KillAfter(GameObject go, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (go != null) Destroy(go);
        }

        private void OnDied(DamageInfo info)
        {
            // Stop acting/being targetable and play the rig's Death animation (AnyState -> Death on Dead).
            _cc.enabled = false;
            _target = null;
            if (_anim != null) _anim.SetBool(DeadHash, true);
            SpawnDeathBurst(info.HitPoint != Vector3.zero ? info.HitPoint : transform.position + Vector3.up);
            StartCoroutine(_permadeath ? EliminateRoutine() : RespawnRoutine());
        }

        /// <summary>Battle-royale death: play the death animation, lie a moment, then remove (no respawn).</summary>
        private IEnumerator EliminateRoutine()
        {
            yield return new WaitForSeconds(4.6f); // let the full death animation play before removing
            SetVisible(false);
            enabled = false; // stop acting; stays a dead (not-alive) combatant for the alive count
        }

        private void SpawnDeathBurst(Vector3 at)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            StripCollider(go);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * 0.3f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            Color c = _combatant != null && _combatant.Team == Team.A ? _teamAColor : _teamBColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            mr.sharedMaterial = mat;
            StartCoroutine(AnimateBurst(go.transform, mr, mat));
        }

        private static IEnumerator AnimateBurst(Transform t, Renderer r, Material mat)
        {
            float life = 0.35f, elapsed = 0f;
            while (elapsed < life && t != null)
            {
                elapsed += Time.deltaTime;
                float k = elapsed / life;
                t.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.6f, k);
                if (mat.HasProperty("_BaseColor"))
                {
                    Color c = mat.GetColor("_BaseColor");
                    c.a = Mathf.Lerp(1f, 0f, k);
                    mat.SetColor("_BaseColor", c);
                }
                yield return null;
            }
            if (t != null)
                Destroy(t.gameObject);
        }

        private IEnumerator RespawnRoutine()
        {
            // The Death animation plays while we wait, then we respawn at the spawn point.
            yield return new WaitForSeconds(_respawnDelay);

            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            _verticalVelocity = 0f;
            _cc.enabled = true;
            _health.ResetHealth();
            SetVisible(true);

            if (_anim != null)
            {
                _anim.SetBool(DeadHash, false); // Death -> Locomotion
                _anim.SetFloat(SpeedHash, 0f);
                _anim.SetFloat(MoveXHash, 0f);
                _anim.SetFloat(MoveYHash, 0f);
            }
        }

        // ---- visuals ---------------------------------------------------------------------

        private void ApplyTeamColor()
        {
            bool teamA = _combatant != null && _combatant.Team == Team.A;
            Color teamColor = teamA ? _teamAColor : _teamBColor;
            // Bodies keep their imported soldier skin; team identity is conveyed by the name tag colour only.
            if (_nameLabel != null)
            {
                _nameLabel.color = teamColor;
                _nameLabel.text = _combatant != null && !string.IsNullOrEmpty(_combatant.DisplayName)
                    ? _combatant.DisplayName
                    : (teamA ? "Ally" : "Enemy");
            }
        }

        /// <summary>Floating name tag above the head, tinted by team (blue ally / red enemy).</summary>
        private void BuildNameLabel()
        {
            var go = new GameObject("NameLabel");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            _nameLabel = go.AddComponent<TextMesh>();
            _nameLabel.anchor = TextAnchor.LowerCenter;
            _nameLabel.alignment = TextAlignment.Center;
            _nameLabel.fontSize = 64;
            _nameLabel.characterSize = 0.08f;
            _nameLabel.fontStyle = FontStyle.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            ApplyTeamColor();
        }

        private void BuildVisuals()
        {
            if (!_triedLoadPrefab)
            {
                _triedLoadPrefab = true;
                _soldierPrefab = Resources.Load<GameObject>("Soldier");
            }

            if (_soldierPrefab != null)
            {
                var model = Instantiate(_soldierPrefab, transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                _modelRoot = model.transform;
                _modelLocalPos = _modelRoot.localPosition;
                _anim = model.GetComponentInChildren<Animator>();
                // Keep animating (and play the death transition) even when off the player's camera —
                // otherwise culled bots freeze mid-pose and never visibly die.
                if (_anim != null)
                    _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _renderers = model.GetComponentsInChildren<Renderer>(true);
                return;
            }

            // Fallback: primitive capsule soldier (used if the Soldier prefab is missing).
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            StripCollider(body);
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            body.GetComponent<MeshRenderer>().sharedMaterial = material;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            StripCollider(head);
            head.transform.SetParent(transform, false);
            head.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            head.transform.localScale = Vector3.one * 0.5f;
            head.GetComponent<MeshRenderer>().sharedMaterial = material;

            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void BuildTracer()
        {
            var go = new GameObject("BotTracer");
            go.transform.SetParent(transform, false);
            _tracer = go.AddComponent<LineRenderer>();
            _tracer.positionCount = 2;
            _tracer.widthMultiplier = 0.03f;
            _tracer.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (_tracer.material.HasProperty("_BaseColor"))
                _tracer.material.SetColor("_BaseColor", new Color(1f, 0.6f, 0.2f, 1f));
            _tracer.shadowCastingMode = ShadowCastingMode.Off;
            _tracer.useWorldSpace = true;
            _tracer.enabled = false;
        }

        private void ShowTracer(Vector3 from, Vector3 to)
        {
            if (_tracer == null)
                return;
            _tracer.SetPosition(0, from);
            _tracer.SetPosition(1, to);
            _tracer.enabled = true;
            if (_tracerRoutine != null)
                StopCoroutine(_tracerRoutine);
            _tracerRoutine = StartCoroutine(HideTracer());
        }

        private IEnumerator HideTracer()
        {
            yield return new WaitForSeconds(0.05f);
            if (_tracer != null)
                _tracer.enabled = false;
        }

        private void SetVisible(bool visible)
        {
            if (_nameLabel != null)
                _nameLabel.gameObject.SetActive(visible);
            if (_renderers == null)
                return;
            foreach (Renderer r in _renderers)
                if (r != null && r != _tracer)
                    r.enabled = visible;
        }

        private void SetColor(Color color)
        {
            if (_renderers == null)
                return;
            foreach (Renderer r in _renderers)
            {
                if (r == null || r == _tracer)
                    continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
        }
    }
}
