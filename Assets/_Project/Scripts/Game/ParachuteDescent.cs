using System;
using MyShooter.Player;
using UnityEngine;

namespace MyShooter.Game
{
    /// <summary>
    /// Drops a bot (or any object) in under a parachute: kinematically lowers it from altitude to a target
    /// ground point with a gentle sway, then removes the canopy and fires a callback (which re-enables the
    /// bot). Purely visual descent — the object's own logic stays disabled until it lands, so the sky fills
    /// with parachutes at match start without running AI mid-air. Built in code via
    /// <see cref="SkydiveController.BuildCanopy"/> (shared with the player's drop), no prefab.
    /// </summary>
    public class ParachuteDescent : MonoBehaviour
    {
        private Vector3 _ground;
        private float _speed;
        private Action _onLanded;
        private GameObject _canopy;
        private float _swayPhase;

        /// <summary>Attaches a descent to <paramref name="target"/>, lowering it to <paramref name="ground"/>.</summary>
        public static void Begin(GameObject target, Vector3 ground, float speed, Action onLanded)
        {
            var d = target.AddComponent<ParachuteDescent>();
            d._ground = ground;
            d._speed = speed;
            d._onLanded = onLanded;
            d._swayPhase = UnityEngine.Random.value * 6.283f;
            d._canopy = SkydiveController.BuildCanopy(target.transform);
        }

        private void Update()
        {
            Vector3 pos = transform.position;
            pos.y -= _speed * Time.deltaTime;
            float sway = Mathf.Sin(Time.time * 0.8f + _swayPhase);
            pos.x += sway * 0.5f * Time.deltaTime;
            pos.z += Mathf.Cos(Time.time * 0.7f + _swayPhase) * 0.5f * Time.deltaTime;

            if (pos.y <= _ground.y)
            {
                pos.y = _ground.y;
                transform.position = pos;
                Finish();
                return;
            }
            transform.position = pos;
        }

        private void Finish()
        {
            if (_canopy != null) Destroy(_canopy);
            Action cb = _onLanded;
            _onLanded = null;
            cb?.Invoke();
            Destroy(this);
        }
    }
}
