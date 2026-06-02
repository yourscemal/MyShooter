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
        [Tooltip("Each shrink phase multiplies storm damage by (1 + this) — later circles bite harder.")]
        [SerializeField] private float _damageGrowthPerPhase = 0.6f;
        [Tooltip("Storm wall colour — a bright, menacing red so the closing zone reads at a distance.")]
        [SerializeField] private Color _wallColor = new(1f, 0.15f, 0.12f, 0.34f);
        [Tooltip("Next-circle preview colour (where the zone is about to shrink to).")]
        [SerializeField] private Color _previewColor = new(1f, 0.95f, 0.3f, 0.16f);

        public Vector3 Center { get; private set; }
        public float CurrentRadius { get; private set; }
        public float TargetRadius { get; private set; }
        public bool Shrinking { get; private set; }
        /// <summary>The current storm damage per tick, escalated by phase (for the HUD).</summary>
        public float DamagePerTick => _damagePerTick * (1f + _phase * _damageGrowthPerPhase);

        private Vector3 _startCenter;
        private Vector3 _targetCenter;
        private float _startRadius;
        private float _shrinkDuration;
        private float _shrinkElapsed;
        private float _tickTimer;
        private int _phase;
        private Transform _wall;
        private Transform _previewWall;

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
            _phase++;          // each shrink escalates damage
            HidePreview();     // the preview has become the real boundary
        }

        /// <summary>Shows a translucent ring where the zone is about to close to (the next safe circle).</summary>
        public void ShowPreview(Vector3 center, float radius)
        {
            if (_previewWall == null) _previewWall = BuildWallObject("ZonePreview", _previewColor);
            _previewWall.gameObject.SetActive(true);
            const float h = 70f;
            _previewWall.localScale = new Vector3(-radius * 2f, h, radius * 2f);
            _previewWall.position = new Vector3(center.x, center.y, center.z);
        }

        public void HidePreview()
        {
            if (_previewWall != null) _previewWall.gameObject.SetActive(false);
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

            // Publish the safe circle so bots (AI, foundation-level) can rotate to safety — no AI→Game dep.
            MatchState.StormActive = true;
            MatchState.SafeZoneCenter = Center;
            MatchState.SafeZoneRadius = CurrentRadius;

            _tickTimer -= Time.deltaTime;
            if (_tickTimer <= 0f)
            {
                _tickTimer = _tickInterval;
                ApplyZoneDamage();
            }
        }

        private void ApplyZoneDamage()
        {
            if (!MatchState.CombatEnabled)
                return; // storm is harmless before the round goes live (e.g. during the parachute drop-in)
            var all = Combatant.All;
            for (int i = 0; i < all.Count; i++)
            {
                Combatant c = all[i];
                if (c == null || !c.IsAlive || c.Damageable == null)
                    continue;
                if (IsOutside(c.transform.position))
                    c.Damageable.TakeDamage(new DamageInfo(DamagePerTick, c.transform.position, Vector3.up, Vector3.zero, gameObject));
            }
        }

        private void OnDisable() => MatchState.StormActive = false; // storm gone (scene unload / match end)

        private void BuildWall() => _wall = BuildWallObject("ZoneWall", _wallColor);

        /// <summary>Builds a translucent, double-sided cylinder boundary (used for the storm wall + preview).</summary>
        private Transform BuildWallObject(string name, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);

            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // Explicit transparent + double-sided setup so the wall reliably draws from inside the zone.
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetFloat("_Surface", 1f); // transparent
            mat.SetFloat("_Blend", 0f);   // alpha blend
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off); // render both faces (visible from in and out)
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            mr.sharedMaterial = mat;
            return go.transform;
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
