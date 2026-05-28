using MyShooter.GameInput;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MyShooter.UI
{
    /// <summary>
    /// A draggable on-screen thumbstick. Reports a normalised [-1, 1] vector to the
    /// <see cref="InputReader"/> as movement intent, exactly mirroring a gamepad's left stick.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private InputReader _input;
        private RectTransform _background;
        private RectTransform _handle;
        private float _radius;

        public void Initialise(InputReader input, RectTransform background, RectTransform handle, float radius)
        {
            _input = input;
            _background = background;
            _handle = handle;
            _radius = radius;
        }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _background, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            Vector2 clamped = Vector2.ClampMagnitude(local, _radius);
            _handle.anchoredPosition = clamped;
            _input.SetVirtualMove(clamped / _radius);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _handle.anchoredPosition = Vector2.zero;
            _input.ClearVirtualMove();
        }
    }
}
