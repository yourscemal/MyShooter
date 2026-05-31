using System;
using MyShooter.Combat;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Player equipment: throws frag grenades from the camera on the grenade input (G / gamepad RB),
    /// tracking a limited count. Spawns a physics <see cref="Grenade"/> in code (no prefab) and arcs it
    /// forward. Gated by <see cref="MatchState.CombatEnabled"/> so you can't throw during the pre-match
    /// countdown. Exposes the count for the HUD.
    /// </summary>
    public class GrenadeThrower : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [SerializeField] private Camera _camera;

        [Header("Pouch")]
        [SerializeField] private int _maxCount = 2;

        [Header("Throw")]
        [SerializeField] private float _throwForce = 16f;
        [SerializeField] private float _upBoost = 2.5f;
        [SerializeField] private float _fuse = 2.5f;
        [SerializeField] private float _radius = 6f;
        [SerializeField] private float _maxDamage = 120f;
        [SerializeField] private float _grenadeScale = 0.18f;

        public int Count { get; private set; }
        public int MaxCount => _maxCount;

        /// <summary>Raised when the carried grenade count changes (for the HUD).</summary>
        public event Action<int> CountChanged;

        private void Awake()
        {
            if (_camera == null) _camera = GetComponentInChildren<Camera>();
            Count = _maxCount;
        }

        private void OnEnable()
        {
            if (_input != null) _input.GrenadePerformed += Throw;
        }

        private void OnDisable()
        {
            if (_input != null) _input.GrenadePerformed -= Throw;
        }

        private void Start() => CountChanged?.Invoke(Count);

        /// <summary>Adds grenades (e.g. from a pickup), clamped to max.</summary>
        public void Refill(int amount)
        {
            Count = Mathf.Clamp(Count + amount, 0, _maxCount);
            CountChanged?.Invoke(Count);
        }

        private void Throw()
        {
            if (Count <= 0 || _camera == null || !MatchState.CombatEnabled)
                return;

            Count--;
            CountChanged?.Invoke(Count);

            Transform cam = _camera.transform;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Grenade";
            go.transform.localScale = Vector3.one * _grenadeScale;
            go.transform.position = cam.position + cam.forward * 0.6f;

            var mr = go.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.15f, 0.18f, 0.12f, 1f));
            mr.sharedMaterial = mat;

            var col = go.GetComponent<SphereCollider>();
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.linearVelocity = cam.forward * _throwForce + Vector3.up * _upBoost;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f;

            // Don't collide with the thrower's own controller.
            if (col != null && TryGetComponent(out Collider self))
                Physics.IgnoreCollision(col, self);

            go.AddComponent<Grenade>().Arm(gameObject, _fuse, _radius, _maxDamage);
        }
    }
}
