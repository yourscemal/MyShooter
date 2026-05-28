using MyShooter.GameInput;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MyShooter.UI
{
    /// <summary>
    /// A transparent screen region (typically the right half) that turns touch drags into
    /// look deltas. Feeds the <see cref="InputReader"/> as a pointer-style delta, so the
    /// player controller treats it just like mouse look.
    /// </summary>
    public class VirtualTouchLook : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private InputReader _input;
        private float _sensitivity = 1f;

        public void Initialise(InputReader input, float sensitivity)
        {
            _input = input;
            _sensitivity = sensitivity;
        }

        public void OnPointerDown(PointerEventData eventData) => _input.AddVirtualLook(Vector2.zero);

        public void OnDrag(PointerEventData eventData) => _input.AddVirtualLook(eventData.delta * _sensitivity);

        public void OnPointerUp(PointerEventData eventData) => _input.EndVirtualLook();
    }
}
