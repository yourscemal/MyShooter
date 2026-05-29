using System.Collections;
using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>
    /// A simple shooting-range target: tints itself via a <see cref="Health"/> component, "dies"
    /// (greys out + disables its collider) when depleted, and respawns after a delay. Uses a
    /// <see cref="MaterialPropertyBlock"/> so it never instances materials (no per-target material leak).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TargetDummy : MonoBehaviour
    {
        [SerializeField] private float _respawnDelay = 3f;
        [SerializeField] private Renderer _renderer;
        [SerializeField] private Collider _collider;
        [SerializeField] private Color _aliveColor = new(0.3f, 0.8f, 0.35f, 1f);
        [SerializeField] private Color _deadColor = new(0.15f, 0.15f, 0.15f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Health _health;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _health = GetComponent<Health>();
            if (_renderer == null)
                _renderer = GetComponentInChildren<Renderer>();
            if (_collider == null)
                _collider = GetComponent<Collider>();
            _mpb = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _health.Died += OnDied;
            SetColor(_aliveColor);
        }

        private void OnDisable() => _health.Died -= OnDied;

        private void OnDied(DamageInfo _) => StartCoroutine(DeathRoutine());

        private IEnumerator DeathRoutine()
        {
            SetColor(_deadColor);
            if (_collider != null)
                _collider.enabled = false;

            yield return new WaitForSeconds(_respawnDelay);

            _health.ResetHealth();
            if (_collider != null)
                _collider.enabled = true;
            SetColor(_aliveColor);
        }

        private void SetColor(Color color)
        {
            if (_renderer == null)
                return;
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, color);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
