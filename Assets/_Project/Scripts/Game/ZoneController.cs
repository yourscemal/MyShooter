using MyShooter.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Game
{
    /// <summary>
    /// The battle-royale "storm": a circular safe area on the XZ plane that periodically shrinks toward a
    /// new centre. Anything (player or bot) outside the current radius takes ticking damage through
    /// <see cref="IDamageable"/>, forcing combatants together. Owns a translucent emissive cylinder as the
    /// boundary wall (scaled to the radius). Driven by <see cref="BattleRoyale"/> via <see cref="BeginShrink"/>;
    /// built in code, no prefab.
    /// </summary>
    public class ZoneController : MonoBehaviour
    {
        [SerializeField] private float _damagePerTick = 4f;
        [SerializeField] private float _tickInterval = 1f;
        [SerializeField] private Color _wallColor = new(0.25f, 0.7f, 1f, 0.22f);

        public Vector3 Center { get; private set; }
        public float CurrentRadius { get; private set; }
        public float TargetRadius { get; private set; }
        public bool Shrinking { get; private set; }

        private Vector3 _startCenter;
        private Vector3 _targetCenter;
        private float _startRadius;
        private float _shrinkDuration;
        private float _shrinkElapsed;
        private float _tickTimer;
        private Transform _wall;

        public void Initialize(Vector3 center, float radius)
        {
            Center = _startCenter = _targetCenter = center;
            CurrentRadius = TargetRadius = _startRadius = radius;
            BuildWall();
            UpdateWall();
        }

        /// <summary>Begins a timed shrink to a new radius and centre (centre kept inside the old circle).</summary>
        public void BeginShrink(float newRadius, Vector3 newCenter, float duration)
        {
            _startRadius = CurrentRadius;
            _startCenter = Center;
            TargetRadius = newRadius;
            _targetCenter = newCenter;
            _shrinkDuration = Mathf.Max(0.01f, duration);
            _shrinkElapsed = 0f;
            Shrinking = true;
        }

        public bool IsOutside(Vector3 worldPos)
        {
            float dx = worldPos.x - Center.x;
            float dz = worldPos.z - Center.z;
            return Mathf.Sqrt(dx * dx + dz * dz) > CurrentRadius;
        }

        private void Update()
        {
            if (Shrinking)
            {
                _shrinkElapsed += Time.deltaTime;
                float k = Mathf.Clamp01(_shrinkElapsed / _shrinkDuration);
                CurrentRadius = Mathf.Lerp(_startRadius, TargetRadius, k);
                Center = Vector3.Lerp(_startCenter, _targetCenter, k);
                if (k >= 1f)
                    Shrinking = false;
            }

            UpdateWall();

            _tickTimer -= Time.deltaTime;
            if (_tickTimer <= 0f)
            {
                _tickTimer = _tickInterval;
                ApplyZoneDamage();
            }
        }

        private void ApplyZoneDamage()
        {
            var all = Combatant.All;
            for (int i = 0; i < all.Count; i++)
            {
                Combatant c = all[i];
                if (c == null || !c.IsAlive || c.Damageable == null)
                    continue;
                if (IsOutside(c.transform.position))
                    c.Damageable.TakeDamage(new DamageInfo(_damagePerTick, c.transform.position, Vector3.up, Vector3.zero, gameObject));
            }
        }

        private void BuildWall()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "ZoneWall";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            _wall = go.transform;

            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetFloat("_Surface", 1f); // transparent
            mat.SetFloat("_Blend", 0f);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", _wallColor);
            mat.color = _wallColor;
            mr.sharedMaterial = mat;
        }

        private void UpdateWall()
        {
            if (_wall == null)
                return;
            const float wallHeight = 60f;
            // Negative X scale flips the cylinder inside-out so the wall is visible from inside the zone.
            _wall.localScale = new Vector3(-CurrentRadius * 2f, wallHeight, CurrentRadius * 2f);
            _wall.position = new Vector3(Center.x, Center.y, Center.z);
        }
    }
}
