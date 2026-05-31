using System.Collections.Generic;
using MyShooter.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Weapons
{
    /// <summary>
    /// A thrown frag grenade: flies as a physics rigidbody, counts down a fuse, then explodes — dealing
    /// distance-falloff damage to every <see cref="IDamageable"/> in radius (each hit once) through the
    /// shared <see cref="DamageInfo"/> path, and spawning a brief light + expanding flash. Configured by
    /// the thrower via <see cref="Arm"/>; self-contained so no prefab is needed.
    /// </summary>
    public class Grenade : MonoBehaviour
    {
        private GameObject _owner;
        private float _fuse;
        private float _radius;
        private float _maxDamage;

        private bool _exploded;
        private float _vfxTimer;
        private Transform _flash;
        private Light _light;
        private Renderer _renderer;

        public void Arm(GameObject owner, float fuse, float radius, float maxDamage)
        {
            _owner = owner;
            _fuse = fuse;
            _radius = radius;
            _maxDamage = maxDamage;
            _renderer = GetComponent<Renderer>();
        }

        private void Update()
        {
            if (!_exploded)
            {
                _fuse -= Time.deltaTime;
                if (_fuse <= 0f)
                    Explode();
                return;
            }

            // Explosion VFX playout, then clean up.
            _vfxTimer -= Time.deltaTime;
            float k = Mathf.Clamp01(1f - _vfxTimer / 0.4f);
            if (_flash != null)
                _flash.localScale = Vector3.one * Mathf.Lerp(0.3f, _radius * 1.6f, k);
            if (_light != null)
                _light.intensity = Mathf.Lerp(8f, 0f, k);
            if (_vfxTimer <= 0f)
                Destroy(gameObject);
        }

        private void Explode()
        {
            _exploded = true;
            _vfxTimer = 0.4f;

            var hit = new HashSet<IDamageable>();
            foreach (Collider col in Physics.OverlapSphere(transform.position, _radius, ~0, QueryTriggerInteraction.Ignore))
            {
                IDamageable d = col.GetComponentInParent<IDamageable>();
                if (d == null || !d.IsAlive || hit.Contains(d))
                    continue;
                hit.Add(d);
                float dist = Vector3.Distance(transform.position, col.ClosestPoint(transform.position));
                float falloff = Mathf.Clamp01(1f - dist / _radius);
                float dmg = _maxDamage * falloff;
                if (dmg > 0f)
                    d.TakeDamage(new DamageInfo(dmg, transform.position, Vector3.up, Vector3.up, _owner));
            }

            BuildVfx();
            if (TryGetComponent(out Collider c)) c.enabled = false;
            if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
            if (_renderer != null) _renderer.enabled = false;
        }

        private void BuildVfx()
        {
            var lightGo = new GameObject("ExplosionLight");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.7f, 0.35f);
            _light.range = _radius * 2f;
            _light.intensity = 8f;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "ExplosionFlash";
            if (sphere.TryGetComponent(out Collider sc)) Destroy(sc);
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * 0.3f;
            var mr = sphere.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f, 1f));
            mat.color = new Color(1f, 0.55f, 0.2f, 1f);
            mr.sharedMaterial = mat;
            _flash = sphere.transform;
        }
    }
}
