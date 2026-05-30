using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Level
{
    /// <summary>
    /// Sets the scene's environment at runtime: a procedural gradient skybox, skybox-based ambient
    /// light, distance fog, and a tuned directional "sun". This gives the greybox arena depth and a
    /// finished feel without committing a skybox asset or lightmaps. Authored lighting can replace this
    /// later by removing the component and configuring the Lighting window instead.
    /// </summary>
    public class Atmosphere : MonoBehaviour
    {
        [Header("Sky")]
        [SerializeField] private Color _skyTint = new(0.45f, 0.55f, 0.72f);
        [SerializeField] private Color _groundColor = new(0.18f, 0.17f, 0.16f);
        [SerializeField, Range(0f, 5f)] private float _atmosphereThickness = 0.9f;
        [SerializeField, Range(0f, 8f)] private float _exposure = 1.1f;

        [Header("Ambient")]
        [SerializeField, Range(0f, 2f)] private float _ambientIntensity = 1.05f;

        [Header("Fog")]
        [SerializeField] private bool _fog = true;
        [SerializeField] private Color _fogColor = new(0.52f, 0.58f, 0.66f);
        [SerializeField] private float _fogStartDistance = 25f;
        [SerializeField] private float _fogEndDistance = 95f;

        [Header("Sun")]
        [SerializeField] private Color _sunColor = new(1f, 0.96f, 0.86f);
        [SerializeField, Range(0f, 4f)] private float _sunIntensity = 1.25f;
        [SerializeField] private Vector3 _sunEuler = new(50f, -35f, 0f);

        private void Awake()
        {
            ApplySky();
            ApplySun();
            ApplyFog();
            DynamicGI.UpdateEnvironment();
        }

        private void ApplySky()
        {
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader != null)
            {
                var sky = new Material(shader);
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", _skyTint);
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", _groundColor);
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", _atmosphereThickness);
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", _exposure);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = _ambientIntensity;
        }

        private void ApplySun()
        {
            Light sun = FindSun();
            if (sun == null)
                return;
            sun.color = _sunColor;
            sun.intensity = _sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(_sunEuler);
            RenderSettings.sun = sun;
        }

        private void ApplyFog()
        {
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStartDistance;
            RenderSettings.fogEndDistance = _fogEndDistance;
        }

        private static Light FindSun()
        {
            Light best = null;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && (best == null || l.intensity > best.intensity))
                    best = l;
            return best;
        }
    }
}
