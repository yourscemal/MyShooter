using MyShooter.Combat;
using NUnit.Framework;
using UnityEngine;

namespace MyShooter.Tests.EditMode
{
    /// <summary>
    /// Edit-mode tests for the <see cref="Health"/> damage/death contract that combat relies on.
    /// </summary>
    public class HealthTests
    {
        private GameObject _go;
        private Health _health;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("health");
            _health = _go.AddComponent<Health>();
            _health.ResetHealth();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private static DamageInfo Hit(float amount) =>
            new(amount, Vector3.zero, Vector3.up, Vector3.forward, null);

        [Test]
        public void TakeDamage_ReducesCurrentHealth()
        {
            float start = _health.Current;
            _health.TakeDamage(Hit(30f));
            Assert.AreEqual(start - 30f, _health.Current, 1e-3f);
            Assert.IsTrue(_health.IsAlive);
        }

        [Test]
        public void TakeDamage_ClampsAtZeroAndKills()
        {
            _health.TakeDamage(Hit(9999f));
            Assert.AreEqual(0f, _health.Current);
            Assert.IsFalse(_health.IsAlive);
        }

        [Test]
        public void Died_RaisedExactlyOnce()
        {
            int deaths = 0;
            _health.Died += _ => deaths++;
            _health.TakeDamage(Hit(60f)); // non-lethal first
            _health.TakeDamage(Hit(60f)); // lethal
            _health.TakeDamage(Hit(60f)); // already dead — must not raise again
            Assert.AreEqual(1, deaths);
        }

        [Test]
        public void ResetHealth_RestoresToMax()
        {
            _health.TakeDamage(Hit(50f));
            _health.ResetHealth();
            Assert.AreEqual(_health.Max, _health.Current, 1e-3f);
            Assert.IsTrue(_health.IsAlive);
        }
    }
}
