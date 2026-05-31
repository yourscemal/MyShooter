using MyShooter.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Level
{
    /// <summary>
    /// Builds a designed greybox arena at runtime — perimeter walls, cover crates, low walls, pillars,
    /// a raised platform with climbable steps, and emissive accents — using colour-blocked URP
    /// materials created in code. This follows the project's "build it in code" approach (HUD,
    /// viewmodel, enemy visuals) so the map needs no imported art: it turns the bare test plane into a
    /// readable combat space with cover and sightlines. Real art (a map kit / modular meshes) can
    /// replace this later by disabling the builder and dropping authored geometry into the scene.
    ///
    /// It reskins the existing scene ground and hides the placeholder obstacle blocks so the look is
    /// consistent, then lays out everything relative to the world origin (avoiding the player/enemy
    /// spawn points).
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        [Header("Layout")]
        [Tooltip("Distance from origin to each perimeter wall (arena is 2x this on a side).")]
        [SerializeField] private float _arenaHalfExtent = 24f;
        [SerializeField] private float _wallHeight = 7f;
        [SerializeField] private float _wallThickness = 1f;

        [Header("Legacy scene geometry")]
        [Tooltip("Existing ground object to reskin with the floor material.")]
        [SerializeField] private string _groundName = "Ground";
        [Tooltip("Placeholder objects to hide (replaced by the designed cover).")]
        [SerializeField] private string[] _hideObjects = { "Obstacle A", "Obstacle B", "Obstacle C" };

        private Material _floor, _wall, _crate, _metal, _accentWarm, _accentCool;

        private void Awake()
        {
            BuildMaterials();
            ReskinGround();
            HideLegacy();
            BuildPerimeter();
            BuildCover();
            BuildPlatform();
            BuildAccents();
        }

        // ---- materials -------------------------------------------------------------------

        private void BuildMaterials()
        {
            _floor = Lit(new Color(0.16f, 0.17f, 0.19f), 0.0f, 0.12f);
            _wall = Lit(new Color(0.30f, 0.31f, 0.34f), 0.0f, 0.18f);
            _crate = Lit(new Color(0.45f, 0.32f, 0.18f), 0.0f, 0.25f);
            _metal = Lit(new Color(0.26f, 0.29f, 0.35f), 0.75f, 0.55f);
            _accentWarm = Lit(new Color(0.9f, 0.45f, 0.1f), 0f, 0.5f, new Color(1f, 0.45f, 0.08f) * 3f);
            _accentCool = Lit(new Color(0.1f, 0.6f, 0.9f), 0f, 0.5f, new Color(0.1f, 0.7f, 1f) * 3f);
        }

        private static Material Lit(Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", baseColor);
            m.color = baseColor;
            if (m.HasProperty("_Metallic"))
                m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness"))
                m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (m.HasProperty("_EmissionColor"))
                    m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        private void ReskinGround()
        {
            GameObject go = GameObject.Find(_groundName);
            if (go != null && go.TryGetComponent(out MeshRenderer mr))
                mr.sharedMaterial = _floor;
        }

        private void HideLegacy()
        {
            if (_hideObjects == null)
                return;
            foreach (string n in _hideObjects)
            {
                GameObject go = GameObject.Find(n);
                if (go != null)
                    go.SetActive(false);
            }
        }

        // ---- primitives ------------------------------------------------------------------

        private GameObject Box(string name, Vector3 pos, Vector3 scale, Material mat, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            TagSurface(go, mat);
            return go;
        }

        /// <summary>
        /// Adds a <see cref="SurfaceTag"/> matching the build material so footstep audio varies by surface.
        /// Tagged only for non-default surfaces (metal/wood); concrete is the implicit fallback.
        /// </summary>
        private void TagSurface(GameObject go, Material mat)
        {
            SurfaceType surface;
            if (mat == _metal) surface = SurfaceType.Metal;
            else if (mat == _crate) surface = SurfaceType.Wood;
            else return; // floor / walls / accents read as the default Concrete
            go.AddComponent<SurfaceTag>().Configure(surface);
        }

        private void Cylinder(string name, Vector3 pos, float radius, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ---- layout ----------------------------------------------------------------------

        private void BuildPerimeter()
        {
            float e = _arenaHalfExtent, h = _wallHeight, t = _wallThickness;
            float span = e * 2f + t;
            Box("Wall N", new Vector3(0f, h * 0.5f, e), new Vector3(span, h, t), _wall);
            Box("Wall S", new Vector3(0f, h * 0.5f, -e), new Vector3(span, h, t), _wall);
            Box("Wall E", new Vector3(e, h * 0.5f, 0f), new Vector3(t, h, span), _wall);
            Box("Wall W", new Vector3(-e, h * 0.5f, 0f), new Vector3(t, h, span), _wall);
        }

        private void BuildCover()
        {
            // Crates (chest-high cover), placed clear of spawns (player ~z=-6, enemies ~z=16).
            Box("Crate", new Vector3(-8f, 1f, 2f), new Vector3(2f, 2f, 2f), _crate, 12f);
            Box("Crate", new Vector3(-6f, 1f, 4.2f), new Vector3(2f, 2f, 2f), _crate, -20f);
            Box("Crate", new Vector3(9f, 1f, -3f), new Vector3(2f, 2f, 2f), _crate);
            Box("Crate", new Vector3(12f, 1f, 6f), new Vector3(2f, 2f, 2f), _crate);
            Box("Crate", new Vector3(12f, 2.6f, 6f), new Vector3(1.6f, 1.6f, 1.6f), _crate, 18f);
            Box("Crate", new Vector3(-13f, 1f, 12f), new Vector3(2f, 2f, 2f), _crate);
            Box("Crate", new Vector3(5f, 1f, 13f), new Vector3(2f, 2f, 2f), _crate, 35f);

            // Long low metal cover walls to break sightlines.
            Box("Cover", new Vector3(0f, 0.7f, 8f), new Vector3(8f, 1.4f, 0.7f), _metal);
            Box("Cover", new Vector3(-15f, 0.7f, -6f), new Vector3(0.7f, 1.4f, 8f), _metal);
            Box("Cover", new Vector3(15f, 0.7f, 4f), new Vector3(0.7f, 1.4f, 8f), _metal);

            // Pillars at the corners of the play space.
            Cylinder("Pillar", new Vector3(-11f, 2.5f, -12f), 0.7f, 5f, _wall);
            Cylinder("Pillar", new Vector3(11f, 2.5f, -12f), 0.7f, 5f, _wall);
            Cylinder("Pillar", new Vector3(-11f, 2.5f, 19f), 0.7f, 5f, _wall);
            Cylinder("Pillar", new Vector3(11f, 2.5f, 19f), 0.7f, 5f, _wall);

            // Central low dais for a duel point.
            Box("Dais", new Vector3(0f, 0.25f, 0f), new Vector3(6f, 0.5f, 6f), _metal);
        }

        private void BuildPlatform()
        {
            // Raised platform (top at y=1.2) reachable by a short staircase from the arena side.
            Box("Platform", new Vector3(-15f, 0.95f, 0f), new Vector3(8f, 0.5f, 8f), _wall);

            // Stairs ascending toward -X (player approaches from the centre), each rise within the
            // controller's step offset so it is reliably climbable.
            const int steps = 4;
            const float stepHeight = 0.3f, stepDepth = 0.7f, width = 8f;
            for (int i = 0; i < steps; i++)
            {
                float h = stepHeight * (i + 1);
                float x = -11f - stepDepth * (i + 0.5f);
                Box($"Step {i}", new Vector3(x, h * 0.5f, 0f), new Vector3(stepDepth, h, width), _wall);
            }
        }

        private void BuildAccents()
        {
            // Emissive floor strips by the two end walls — orientation cues and a less sterile look.
            float e = _arenaHalfExtent;
            Box("Accent S", new Vector3(0f, 0.06f, -e + 0.8f), new Vector3(12f, 0.12f, 0.3f), _accentCool);
            Box("Accent N", new Vector3(0f, 0.06f, e - 0.8f), new Vector3(12f, 0.12f, 0.3f), _accentWarm);
            Box("Accent Dais", new Vector3(0f, 0.51f, 0f), new Vector3(6.1f, 0.04f, 0.25f), _accentCool);
        }
    }
}
