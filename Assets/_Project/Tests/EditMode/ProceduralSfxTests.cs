using MyShooter.Audio;
using NUnit.Framework;
using UnityEngine;

namespace MyShooter.Tests.EditMode
{
    /// <summary>
    /// Edit-mode tests for <see cref="ProceduralSfx"/>: the runtime-synthesized placeholder SFX must
    /// produce valid, in-range, deterministic mono clips so audio playback is stable and asset-free.
    /// </summary>
    public class ProceduralSfxTests
    {
        private static AudioClip[] AllClips() => new[]
        {
            ProceduralSfx.Gunshot(),
            ProceduralSfx.Footstep(),
            ProceduralSfx.Reload(),
            ProceduralSfx.Impact(),
            ProceduralSfx.Hurt(),
        };

        [Test]
        public void Generators_ProduceValidMonoClips()
        {
            foreach (AudioClip clip in AllClips())
            {
                Assert.IsNotNull(clip);
                Assert.AreEqual(1, clip.channels, "clips are mono");
                Assert.AreEqual(44100, clip.frequency);
                Assert.Greater(clip.samples, 0);
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void SampleData_StaysWithinUnitRange()
        {
            AudioClip clip = ProceduralSfx.Gunshot();
            var data = new float[clip.samples];
            clip.GetData(data, 0);

            foreach (float s in data)
                Assert.That(s, Is.InRange(-1f, 1f));

            Object.DestroyImmediate(clip);
        }

        [Test]
        public void Generation_IsDeterministic()
        {
            AudioClip a = ProceduralSfx.Gunshot();
            AudioClip b = ProceduralSfx.Gunshot();

            Assert.AreEqual(a.samples, b.samples);
            var da = new float[a.samples];
            var db = new float[b.samples];
            a.GetData(da, 0);
            b.GetData(db, 0);
            Assert.AreEqual(da, db, "same generator must yield identical samples each call");

            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }
}
