using System;
using UnityEngine;

namespace MyShooter.Audio
{
    /// <summary>
    /// Generates placeholder sound effects procedurally at runtime, so the project ships with audible
    /// feedback (gunfire, footsteps, reload, impacts, hurt) without committing any binary audio assets.
    ///
    /// This mirrors the project-wide "build it in code" approach used for the input actions, the mobile
    /// HUD, and the weapon viewmodel: it keeps Phase 3 dependency-free and reproducible, and the call
    /// sites stay identical when real authored <see cref="AudioClip"/>s replace these later — just hand
    /// <see cref="UnityEngine.AudioSource"/> a different clip.
    ///
    /// Synthesis is deterministic (fixed seeds) so clips are stable across runs and unit-testable.
    /// </summary>
    public static class ProceduralSfx
    {
        private const int SampleRate = 44100;

        /// <summary>A dry, percussive gunshot: a bright noise crack over a short low-frequency body.</summary>
        public static AudioClip Gunshot()
        {
            return Build("sfx_gunshot", 0.22f, seed: 1, (t, rng) =>
            {
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 55f);
                float body = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 22f);
                return Mathf.Clamp(crack * 0.9f + body * 0.5f, -1f, 1f);
            });
        }

        /// <summary>A soft, short footfall: low-passed noise with a quick attack and decay (concrete).</summary>
        public static AudioClip Footstep() => Footstep(SurfaceType.Concrete);

        /// <summary>
        /// A footfall tuned for a given <see cref="SurfaceType"/>: surfaces differ in brightness (low-pass
        /// amount), decay, and an optional ringing tone — concrete is a dull thud, metal rings, wood is a
        /// hollow knock, dirt is a soft damped scuff. Deterministic per surface (stable, testable).
        /// </summary>
        public static AudioClip Footstep(SurfaceType surface)
        {
            // Per-surface voice: lpAmount (0..1 toward brighter), decay rate, ring frequency Hz (0 = none),
            // ring mix, and overall gain.
            float lp, decay, ringHz, ringMix, gain;
            switch (surface)
            {
                case SurfaceType.Metal: lp = 0.55f; decay = 26f; ringHz = 1300f; ringMix = 0.35f; gain = 0.6f; break;
                case SurfaceType.Wood:  lp = 0.30f; decay = 34f; ringHz = 320f;  ringMix = 0.30f; gain = 0.6f; break;
                case SurfaceType.Dirt:  lp = 0.08f; decay = 50f; ringHz = 0f;    ringMix = 0f;    gain = 0.5f; break;
                default:                lp = 0.12f; decay = 38f; ringHz = 0f;    ringMix = 0f;    gain = 0.6f; break; // Concrete
            }

            int seed = 2 + (int)surface;
            float low = 0f;
            return Build("sfx_footstep_" + surface, 0.14f, seed, (t, rng) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low = Mathf.Lerp(low, noise, lp); // one-pole low-pass; higher lp = brighter
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 120f);
                float body = low * env;
                float ring = ringHz > 0f ? Mathf.Sin(2f * Mathf.PI * ringHz * t) * Mathf.Exp(-t * decay * 0.8f) : 0f;
                return Mathf.Clamp((body * (1f - ringMix) + ring * ringMix) * gain, -1f, 1f);
            });
        }

        /// <summary>Two mechanical clicks ~80&#160;ms apart, evoking a magazine swap.</summary>
        public static AudioClip Reload()
        {
            return Build("sfx_reload", 0.3f, seed: 3, (t, rng) =>
            {
                float c1 = Click(t, 0.00f, rng);
                float c2 = Click(t, 0.14f, rng);
                return Mathf.Clamp(c1 + c2, -1f, 1f);
            });
        }

        /// <summary>A dull surface impact for bullet hits / hitmarkers.</summary>
        public static AudioClip Impact()
        {
            return Build("sfx_impact", 0.1f, seed: 4, (t, rng) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float tone = Mathf.Sin(2f * Mathf.PI * 220f * t);
                return Mathf.Clamp((noise * 0.5f + tone * 0.5f) * Mathf.Exp(-t * 60f), -1f, 1f);
            });
        }

        /// <summary>A low pained grunt tone for when the player takes damage.</summary>
        public static AudioClip Hurt()
        {
            return Build("sfx_hurt", 0.28f, seed: 5, (t, _) =>
            {
                float pitch = Mathf.Lerp(180f, 130f, t / 0.28f); // falling pitch
                float tone = Mathf.Sin(2f * Mathf.PI * pitch * t);
                float env = Mathf.Exp(-t * 9f) * Mathf.Min(1f, t * 60f);
                return Mathf.Clamp(tone * env * 0.7f, -1f, 1f);
            });
        }

        private static float Click(float t, float at, System.Random rng)
        {
            float local = t - at;
            if (local < 0f)
                return 0f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            return noise * Mathf.Exp(-local * 220f) * 0.8f;
        }

        /// <summary>
        /// Allocates a mono clip of <paramref name="seconds"/> and fills it from <paramref name="sample"/>,
        /// which maps (time-in-seconds, deterministic RNG) to a value in [-1, 1].
        /// </summary>
        private static AudioClip Build(string name, float seconds, int seed, Func<float, System.Random, float> sample)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(seconds * SampleRate));
            var data = new float[count];
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(sample(i / (float)SampleRate, rng), -1f, 1f);

            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
