using System;
using UnityEngine;

namespace MyShooter.Audio
{
    /// <summary>
    /// Generates sound effects procedurally at runtime, so the project ships with audible feedback
    /// (gunfire, footsteps, reload, impacts, hurt, explosions) without committing any binary audio assets.
    ///
    /// Each effect layers a sharp transient, a saturated low body, and a filtered noise tail with proper
    /// envelopes, run through soft saturation (tanh) for punch — a big step up from a single decaying tone.
    /// Filter state is carried in closure-captured locals so generators can low-pass across samples.
    /// Mirrors the project's "build it in code" approach; call sites are unchanged when authored
    /// <see cref="AudioClip"/>s replace these (assign them on <c>PlayerAudio</c>).
    ///
    /// Synthesis is deterministic (fixed seeds) so clips are stable across runs and unit-testable.
    /// </summary>
    public static class ProceduralSfx
    {
        private const int SampleRate = 44100;
        private const float TwoPi = Mathf.PI * 2f;

        /// <summary>A punchy gunshot: sharp transient crack + saturated low body (pitch-dropping) + a dark,
        /// filtered noise tail, soft-clipped for weight.</summary>
        public static AudioClip Gunshot()
        {
            float lp = 0f, lp2 = 0f;
            return Build("sfx_gunshot", 0.34f, seed: 1, (t, rng) =>
            {
                float n = Noise(rng);
                float crack = n * Mathf.Exp(-t * 130f);                       // initial snap
                float pitch = Mathf.Lerp(170f, 68f, Mathf.Clamp01(t * 32f));  // body drops in pitch
                float body = Mathf.Sin(TwoPi * pitch * t) * Mathf.Exp(-t * 26f);
                lp = Mathf.Lerp(lp, n, 0.22f);                                 // 2-pole low-pass tail
                lp2 = Mathf.Lerp(lp2, lp, 0.22f);
                float tail = lp2 * Mathf.Exp(-t * 9f);
                return Saturate((crack * 0.8f + body * 0.95f + tail * 0.7f) * 1.8f);
            });
        }

        public static AudioClip Footstep() => Footstep(SurfaceType.Concrete);

        /// <summary>
        /// A footfall tuned per <see cref="SurfaceType"/>: a weighty low thud plus surface-coloured noise
        /// (brightness / decay) and an optional ring — concrete thud, metal ring, wood knock, dirt scuff.
        /// </summary>
        public static AudioClip Footstep(SurfaceType surface)
        {
            float lpAmt, decay, ringHz, ringMix, gain, thudHz;
            switch (surface)
            {
                case SurfaceType.Metal: lpAmt = 0.55f; decay = 24f; ringHz = 1300f; ringMix = 0.4f;  gain = 0.7f; thudHz = 90f; break;
                case SurfaceType.Wood:  lpAmt = 0.30f; decay = 30f; ringHz = 320f;  ringMix = 0.32f; gain = 0.7f; thudHz = 80f; break;
                case SurfaceType.Dirt:  lpAmt = 0.10f; decay = 46f; ringHz = 0f;    ringMix = 0f;    gain = 0.6f; thudHz = 65f; break;
                default:                lpAmt = 0.14f; decay = 34f; ringHz = 0f;    ringMix = 0f;    gain = 0.7f; thudHz = 75f; break; // Concrete
            }

            int seed = 2 + (int)surface;
            float low = 0f;
            return Build("sfx_footstep_" + surface, 0.16f, seed, (t, rng) =>
            {
                float noise = Noise(rng);
                low = Mathf.Lerp(low, noise, lpAmt);
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 140f);
                float thud = Mathf.Sin(TwoPi * thudHz * t) * Mathf.Exp(-t * decay * 1.4f); // weight
                float ring = ringHz > 0f ? Mathf.Sin(TwoPi * ringHz * t) * Mathf.Exp(-t * decay * 0.8f) : 0f;
                float body = low * env * (1f - ringMix) + ring * ringMix;
                return Saturate((body + thud * 0.6f) * gain);
            });
        }

        /// <summary>A believable reload: mag-release click, mag-in thunk, then a metallic charging-handle
        /// snap — three distinct mechanical hits with tonal colour, spaced over ~0.7&#160;s.</summary>
        public static AudioClip Reload()
        {
            return Build("sfx_reload", 0.75f, seed: 3, (t, rng) =>
            {
                float a = MechClick(t, 0.00f, rng, 240f, 0.7f, 0f);     // mag release (dry, bright)
                float b = MechClick(t, 0.26f, rng, 150f, 0.9f, 90f);    // mag seated (lower thunk)
                float c = MechClick(t, 0.52f, rng, 300f, 0.8f, 520f);   // charging handle (metallic)
                return Saturate(a + b + c);
            });
        }

        /// <summary>A snappy surface impact for bullet hits / hitmarkers.</summary>
        public static AudioClip Impact()
        {
            float lp = 0f;
            return Build("sfx_impact", 0.12f, seed: 4, (t, rng) =>
            {
                float n = Noise(rng);
                lp = Mathf.Lerp(lp, n, 0.5f);
                float tone = Mathf.Sin(TwoPi * 240f * t);
                return Saturate((lp * 0.7f + tone * 0.4f) * Mathf.Exp(-t * 70f) * 1.3f);
            });
        }

        /// <summary>A breathy pained grunt (filtered noise + a vibrato'd falling formant) — not a pure beep.</summary>
        public static AudioClip Hurt()
        {
            float lp = 0f;
            return Build("sfx_hurt", 0.34f, seed: 5, (t, rng) =>
            {
                float n = Noise(rng);
                lp = Mathf.Lerp(lp, n, 0.08f); // dark "breath"
                float pitch = Mathf.Lerp(168f, 108f, t / 0.34f);
                float vibrato = Mathf.Sin(TwoPi * 7f * t) * 0.5f;
                float tone = Mathf.Sin(TwoPi * pitch * t + vibrato);
                float env = Mathf.Exp(-t * 7f) * Mathf.Min(1f, t * 45f);
                return Saturate((tone * 0.5f + lp * 0.6f) * env * 0.85f);
            });
        }

        /// <summary>A deep grenade explosion: crack + a long pitch-dropping boom and a rumbling noise tail.</summary>
        public static AudioClip Explosion()
        {
            float lp = 0f, lp2 = 0f;
            return Build("sfx_explosion", 0.9f, seed: 6, (t, rng) =>
            {
                float n = Noise(rng);
                float crack = n * Mathf.Exp(-t * 45f);
                float boomHz = Mathf.Lerp(120f, 34f, Mathf.Clamp01(t * 3.5f));
                float boom = Mathf.Sin(TwoPi * boomHz * t) * Mathf.Exp(-t * 5f);
                lp = Mathf.Lerp(lp, n, 0.12f);
                lp2 = Mathf.Lerp(lp2, lp, 0.12f);
                float rumble = lp2 * Mathf.Exp(-t * 3.2f);
                return Saturate((crack * 0.7f + boom * 1.15f + rumble * 0.8f) * 1.6f);
            });
        }

        /// <summary>A quick weapon-ready "clack" for picking up / equipping a weapon.</summary>
        public static AudioClip Equip()
        {
            return Build("sfx_equip", 0.3f, seed: 7, (t, rng) =>
            {
                float a = MechClick(t, 0.00f, rng, 280f, 0.8f, 110f);
                float b = MechClick(t, 0.12f, rng, 200f, 0.7f, 70f);
                return Saturate(a + b);
            });
        }

        /// <summary>A short whoosh + faint blade ring for a melee swing (knife).</summary>
        public static AudioClip MeleeSwing()
        {
            float lp = 0f;
            return Build("sfx_melee", 0.26f, seed: 11, (t, rng) =>
            {
                // Rise-and-fall envelope shapes a noise whoosh; a low-pass turns hiss into airy "swish".
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.26f) * Mathf.PI);
                env *= env;
                lp = Mathf.Lerp(lp, Noise(rng), 0.08f);
                float ring = Mathf.Sin(TwoPi * 900f * t) * Mathf.Exp(-t * 16f) * 0.18f;
                return Saturate((lp * 2.4f + ring) * env);
            });
        }

        /// <summary>
        /// A long, loopable low wind/air bed for map ambience. Heavily low-passed noise with a slow swell so
        /// it sits under the action without being noticed. Play on a looping 2D source at low volume.
        /// </summary>
        public static AudioClip Wind()
        {
            float lp = 0f, lp2 = 0f;
            return Build("sfx_wind", 4f, seed: 23, (t, rng) =>
            {
                lp = Mathf.Lerp(lp, Noise(rng), 0.02f);   // deep low-pass → airy rumble
                lp2 = Mathf.Lerp(lp2, lp, 0.05f);
                float swell = 0.55f + 0.45f * Mathf.Sin(TwoPi * 0.07f * t); // slow gust swell
                return Saturate(lp2 * 3.2f * swell);
            });
        }

        /// <summary>A loopable propeller-plane engine drone (for the battle-royale dropship). Play 3D, looping.</summary>
        public static AudioClip PlaneEngine()
        {
            float lp = 0f;
            return Build("sfx_plane", 2f, seed: 31, (t, rng) =>
            {
                float drone = Mathf.Sin(TwoPi * 92f * t) * 0.5f + Mathf.Sin(TwoPi * 138f * t) * 0.28f
                            + Mathf.Sin(TwoPi * 46f * t) * 0.4f;
                float prop = 0.6f + 0.4f * Mathf.Sin(TwoPi * 19f * t); // propeller chop
                lp = Mathf.Lerp(lp, Noise(rng), 0.16f);
                return Saturate((drone * prop + lp * 0.5f) * 0.8f);
            });
        }

        /// <summary>A fabric "fwoomp" for a parachute snapping open.</summary>
        public static AudioClip ChuteDeploy()
        {
            float lp = 0f;
            return Build("sfx_chute", 0.5f, seed: 37, (t, rng) =>
            {
                float env = Mathf.Exp(-t * 5f) * (1f - Mathf.Exp(-t * 45f)); // fast attack, soft decay
                lp = Mathf.Lerp(lp, Noise(rng), 0.25f);
                float flap = Mathf.Sin(TwoPi * 11f * t) * 0.3f;
                return Saturate((lp * 2.6f + flap) * env * 1.6f);
            });
        }

        // ---- building blocks -------------------------------------------------------------

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        /// <summary>Soft saturation (tanh) keeps peaks in range while adding weight/punch.</summary>
        private static float Saturate(float x) => (float)Math.Tanh(x);

        /// <summary>A single mechanical click at <paramref name="at"/> seconds: a fast noise burst plus a
        /// short tonal "clack" (and optional low thunk) for a metallic, bodied hit.</summary>
        private static float MechClick(float t, float at, System.Random rng, float clackHz, float gain, float thunkHz)
        {
            float local = t - at;
            if (local < 0f)
                return 0f;
            float noise = Noise(rng) * Mathf.Exp(-local * 240f);
            float clack = Mathf.Sin(TwoPi * clackHz * local) * Mathf.Exp(-local * 90f);
            float thunk = thunkHz > 0f ? Mathf.Sin(TwoPi * thunkHz * local) * Mathf.Exp(-local * 55f) : 0f;
            return (noise * 0.7f + clack * 0.5f + thunk * 0.6f) * gain;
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
