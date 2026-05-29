using MyShooter.GameInput;
using NUnit.Framework;
using UnityEngine;

namespace MyShooter.Tests.EditMode
{
    /// <summary>
    /// Edit-mode tests for the device-agnostic surface of <see cref="InputReader"/> — specifically
    /// the virtual (touch) input path, which is deterministic and needs no live input backend.
    /// These guard the contract that gameplay relies on: clamping, consume-on-read look deltas,
    /// held-button merging, and momentary events.
    /// </summary>
    public class InputReaderTests
    {
        private InputReader _reader;

        [SetUp]
        public void SetUp() => _reader = ScriptableObject.CreateInstance<InputReader>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_reader);

        [Test]
        public void VirtualMove_IsClampedToUnitMagnitude()
        {
            _reader.SetVirtualMove(new Vector2(2f, 0f));
            Assert.AreEqual(1f, _reader.MoveInput.magnitude, 1e-3f);
        }

        [Test]
        public void ClearVirtualMove_ResetsMoveToZero()
        {
            _reader.SetVirtualMove(Vector2.one);
            _reader.ClearVirtualMove();
            Assert.AreEqual(Vector2.zero, _reader.MoveInput);
        }

        [Test]
        public void VirtualHeldButton_TogglesFireHeld()
        {
            Assert.IsFalse(_reader.FireHeld);
            _reader.SetVirtualButton(HeldButton.Fire, true);
            Assert.IsTrue(_reader.FireHeld);
            _reader.SetVirtualButton(HeldButton.Fire, false);
            Assert.IsFalse(_reader.FireHeld);
        }

        [Test]
        public void TriggerVirtualJump_RaisesJumpPerformedOnce()
        {
            int count = 0;
            _reader.JumpPerformed += () => count++;
            _reader.TriggerVirtualJump();
            Assert.AreEqual(1, count);
        }

        [Test]
        public void VirtualLook_IsConsumedOnRead()
        {
            _reader.AddVirtualLook(new Vector2(5f, 3f));
            Assert.AreEqual(new Vector2(5f, 3f), _reader.LookInput);
            Assert.AreEqual(Vector2.zero, _reader.LookInput, "look delta must be consumed after a read");
        }
    }
}
