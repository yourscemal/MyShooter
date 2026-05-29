using System.Collections;
using MyShooter.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.AI
{
    /// <summary>
    /// A basic hostile bot: senses the player by line-of-sight, chases until in range, then shoots
    /// (hitscan) on a cooldown, damaging the player through <see cref="IDamageable"/>. Has its own
    /// <see cref="Health"/> so the player's weapon can kill it; on death it hides and respawns at its
    /// spawn point. Visuals (capsule body + head) and a tracer are built in code, so no prefab is
    /// needed. Movement uses a <see cref="CharacterController"/> — simple direct steering, sufficient
    /// for the open playground (NavMesh pathfinding can replace <see cref="MoveToward"/> later).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Health))]
    public class EnemyBot : MonoBehaviour
    {
        [Header("Senses")]
        [SerializeField] private float _detectionRange = 28f;
        [SerializeField] private float _eyeHeight = 1.6f;
        [Tooltip("Layers that block line of sight (and that bot shots collide with).")]
        [SerializeField] private LayerMask _sightMask = ~0;

        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 3.5f;
        [Tooltip("Stops approaching and holds position once this close to the player.")]
        [SerializeField] private float _stopDistance = 12f;
        [SerializeField] private float _turnSpeed = 9f;
        [SerializeField] private float _gravity = -20f;

        [Header("Attack")]
        [SerializeField] private float _attackRange = 20f;
        [SerializeField] private float _attackCooldown = 1.1f;
        [SerializeField] private float _damage = 7f;

        [Header("Life")]
        [SerializeField] private float _respawnDelay = 4f;
        [SerializeField] private Color _color = new(0.85f, 0.2f, 0.2f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private CharacterController _cc;
        private Health _health;
        private Transform _player;
        private IDamageable _playerDamageable;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private float _verticalVelocity;
        private float _nextAttackTime;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private LineRenderer _tracer;
        private Coroutine _tracerRoutine;

        private Vector3 Eye => transform.position + Vector3.up * _eyeHeight;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _health = GetComponent<Health>();
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _mpb = new MaterialPropertyBlock();
            BuildVisuals();
            BuildTracer();
        }

        private void OnEnable()
        {
            _health.Died += OnDied;
            CachePlayer();
        }

        private void OnDisable() => _health.Died -= OnDied;

        private void CachePlayer()
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go == null)
                return;
            _player = go.transform;
            _playerDamageable = go.GetComponentInParent<IDamageable>();
        }

        private void Update()
        {
            if (!_health.IsAlive)
                return; // dead: hidden and CharacterController disabled until respawn
            if (_player == null)
            {
                CachePlayer();
                ApplyGravity(Vector3.zero);
                return;
            }

            Vector3 toPlayer = _player.position - transform.position;
            float distance = toPlayer.magnitude;
            bool canSee = distance <= _detectionRange && HasLineOfSight();

            Vector3 horizontal = Vector3.zero;
            if (canSee && distance > _stopDistance)
            {
                Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z).normalized;
                horizontal = flat * _moveSpeed;
            }
            ApplyGravity(horizontal);

            if (canSee)
            {
                FaceToward(_player.position);
                if (distance <= _attackRange && Time.time >= _nextAttackTime)
                    Attack();
            }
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
            Vector3 origin = Eye;
            Vector3 target = _player.position + Vector3.up * 1.5f;
            Vector3 dir = target - origin;
            if (Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dir.magnitude, _sightMask, QueryTriggerInteraction.Ignore))
                return _playerDamageable != null && hit.collider.GetComponentInParent<IDamageable>() == _playerDamageable;
            return true; // unobstructed
        }

        private void Attack()
        {
            _nextAttackTime = Time.time + _attackCooldown;
            Vector3 origin = Eye;
            Vector3 target = _player.position + Vector3.up * 1.5f;
            Vector3 dir = (target - origin).normalized;
            Vector3 endPoint = origin + dir * _attackRange;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, _attackRange * 1.5f, _sightMask, QueryTriggerInteraction.Ignore))
            {
                endPoint = hit.point;
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable == _playerDamageable && damageable.IsAlive)
                    damageable.TakeDamage(new DamageInfo(_damage, hit.point, hit.normal, dir, gameObject));
            }
            ShowTracer(origin, endPoint);
        }

        private void OnDied(DamageInfo _) => StartCoroutine(RespawnRoutine());

        private IEnumerator RespawnRoutine()
        {
            SetVisible(false);
            _cc.enabled = false; // also removes it as a target while dead

            yield return new WaitForSeconds(_respawnDelay);

            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            _verticalVelocity = 0f;
            _cc.enabled = true;
            _health.ResetHealth();
            SetVisible(true);
        }

        // ---- visuals ---------------------------------------------------------------------

        private void BuildVisuals()
        {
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
            SetColor(_color);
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
                _tracer.material.SetColor("_BaseColor", new Color(1f, 0.4f, 0.2f, 1f));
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
