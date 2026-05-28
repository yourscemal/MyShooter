using System;
using MyShooter.GameInput;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MyShooter.UI
{
    /// <summary>
    /// An on-screen action button. Supports two modes:
    ///   * Momentary  — fires a one-shot callback on press (Jump, Reload).
    ///   * Held       — reports pressed/released to the <see cref="InputReader"/> (Fire, Aim, Sprint, Crouch).
    /// </summary>
    public class VirtualButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private bool _momentary;
        private Action _onPress;               // momentary mode
        private Action<bool> _onHeldChanged;   // held mode

        /// <summary>Configure as a one-shot button (e.g. Jump, Reload).</summary>
        public void InitialiseMomentary(Action onPress)
        {
            _momentary = true;
            _onPress = onPress;
        }

        /// <summary>Configure as a held button (e.g. Fire, Aim, Sprint, Crouch).</summary>
        public void InitialiseHeld(Action<bool> onHeldChanged)
        {
            _momentary = false;
            _onHeldChanged = onHeldChanged;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_momentary)
                _onPress?.Invoke();
            else
                _onHeldChanged?.Invoke(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_momentary)
                _onHeldChanged?.Invoke(false);
        }
    }
}
