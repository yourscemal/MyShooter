using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MyShooter.Level
{
    /// <summary>
    /// Makes the (HDRP-authored) alley scene render correctly under URP and gives it a clean cinematic
    /// grade — entirely from hardcoded values so nothing depends on how the component was serialized
    /// when first added (avoids the "new serialized field defaults to zero" trap). On Start it:
    ///   • neutralises the scene's hundreds of physical-unit HDRP lights (they blow URP out to white),
    ///     replacing them with one sane directional sun + a flat ambient fill so everything is visible;
    ///   • turns off the scene's fog and forces a controlled camera background so nothing washes out;
    ///   • enables post-processing (ACES tonemapping, gentle bloom, contrast/vignette) + anti-aliasing.
    /// Drop it on an always-present object (GameSystems). Authored lighting can replace this later.
    /// </summary>
    public class PostFx : MonoBehaviour
    {
        private void Start()
        {
            FixLighting();
            FixCamera();
            BuildPostProcessing();
        }

        private void FixLighting()
        {
            // The pack ships BAKED lightmaps baked with HDRP-intensity lights, so the brightness is
            // painted into the surfaces and disabling live lights does nothing. Clear the baked data so
            // geometry falls back to realtime lighting (our sun + ambient below).
            LightmapSettings.lightmaps = System.Array.Empty<LightmapData>();
            LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;

            Light sun = null;
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional)
                {
                    if (sun == null) { sun = light; }
                    else { light.enabled = false; }
                }
                else
                {
                    // Hundreds of bright HDRP point/spot/area lights — switch them off; ambient covers it.
                    light.enabled = false;
                }
            }

            if (sun == null)
            {
                var sunGo = new GameObject("Sun (PostFx)");
                sunGo.transform.SetParent(transform, false);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.enabled = true;
            sun.intensity = 1.4f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.5f);
            RenderSettings.fog = false;        // the pack's fog washes the scene to white in URP
            RenderSettings.skybox = null;      // kill the bright HDRP skybox
            RenderSettings.reflectionIntensity = 0f;          // baked reflection probes are blown out
            RenderSettings.customReflectionTexture = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            // Disable every baked reflection probe (the wet street samples them and goes white).
            foreach (ReflectionProbe probe in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                probe.enabled = false;

            DynamicGI.UpdateEnvironment();
        }

        private void FixCamera()
        {
            // Configure EVERY camera (Camera.main may resolve to a leftover demo camera), so the actual
            // rendering camera clears to a controlled dark colour instead of the white skybox.
            foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);

                if (cam.TryGetComponent(out UniversalAdditionalCameraData data))
                {
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.High;
                }
            }
        }

        private void BuildPostProcessing()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(0.25f);
            bloom.threshold.Override(1.4f); // only genuinely bright pixels bloom — no full-screen wash

            var color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(0f);
            color.contrast.Override(8f);
            color.saturation.Override(6f);

            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.4f);

            var volumeObject = new GameObject("Global PostFX Volume");
            volumeObject.transform.SetParent(transform, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.profile = profile;
        }
    }
}
