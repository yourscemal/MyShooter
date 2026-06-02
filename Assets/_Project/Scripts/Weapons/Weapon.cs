using System;
using System.Collections;
using MyShooter.Combat;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Rendering;

namespace MyShooter.Weapons
{
    /// <summary>
    /// Runtime weapon: owns mutable firing state (ammo, timers) and performs hitscan shots driven by
    /// its <see cref="WeaponConfig"/>. It knows nothing about input or the camera — a caller (e.g.
    /// <c>PlayerWeapons</c>) supplies the ray origin/direction and decides when to fire. Damage is
    /// applied through <see cref="IDamageable"/>, and tracer/impact visuals are pooled to avoid GC.
    /// </summary>
    public class Weapon : MonoBehaviour
    {
        [SerializeField] private WeaponConfig _config;
        [Tooltip("Visual origin of tracers. Falls back to the shot origin if unset.")]
        [SerializeField] private Transform _muzzle;

        public WeaponConfig Config => _config;
        public int Magazine { get; private set; }
        public int Reserve { get; private set; }
        public bool IsReloading { get; private set; }

        /// <summary>True when the equipped weapon is a melee (knife): no ammo, no tracer, short-reach swing.</summary>
        public bool IsMelee => _config != null && _config.IsMelee;

        // Equipped attachments fold into the effective stats below (1 = no change when none fitted).
        private WeaponAttachment[] _attachments = System.Array.Empty<WeaponAttachment>();
        private float _dmgMul = 1f, _fireRateMul = 1f, _spreadMul = 1f, _recoilMul = 1f, _adsMul = 1f, _magMul = 1f;

        /// <summary>The attachments fitted to the active weapon (read-only).</summary>
        public System.Collections.Generic.IReadOnlyList<WeaponAttachment> Attachments => _attachments;

        public float EffectiveDamage => _config != null ? _config.Damage * _dmgMul : 0f;
        public int EffectiveMagazineSize => _config != null ? Mathf.Max(1, Mathf.RoundToInt(_config.MagazineSize * _magMul)) : 0;
        public float EffectiveSecondsBetweenShots => _config != null ? _config.SecondsBetweenShots / Mathf.Max(0.01f, _fireRateMul) : 0f;
        public float EffectiveSpread => _config != null ? _config.SpreadDegrees * _spreadMul : 0f;
        public float EffectiveRecoilVertical => _config != null ? _config.RecoilVertical * _recoilMul : 0f;
        public float EffectiveRecoilHorizontal => _config != null ? _config.RecoilHorizontal * _recoilMul : 0f;
        public float EffectiveAdsTransitionSpeed => _config != null ? _config.AdsTransitionSpeed * _adsMul : 0f;

        /// <summary>Sets the fitted attachments and recomputes the cached stat multipliers (one per slot).</summary>
        public void SetAttachments(System.Collections.Generic.IReadOnlyList<WeaponAttachment> list)
        {
            _dmgMul = _fireRateMul = _spreadMul = _recoilMul = _adsMul = _magMul = 1f;
            int n = list != null ? list.Count : 0;
            var arr = new WeaponAttachment[n];
            for (int i = 0; i < n; i++)
            {
                WeaponAttachment a = list[i];
                arr[i] = a;
                if (a == null) continue;
                _dmgMul *= a.DamageMultiplier;
                _fireRateMul *= a.FireRateMultiplier;
                _spreadMul *= a.SpreadMultiplier;
                _recoilMul *= a.RecoilMultiplier;
                _adsMul *= a.AdsSpeedMultiplier;
                _magMul *= a.MagazineMultiplier;
            }
            _attachments = arr;
            AmmoChanged?.Invoke(Magazine, Reserve); // HUD refresh (effective mag may have changed)
        }

        public event Action<int, int> AmmoChanged;   // (magazine, reserve)
        public event Action Fired;
        public event Action<bool> HitRegistered;       // true when a damageable was hit
        public event Action ReloadStarted;
        public event Action ReloadFinished;

        private float _nextFireTime;
        private ObjectPool<LineRenderer> _tracerPool;
        private ObjectPool<Transform> _impactPool;
        private Material _tracerMaterial;
        private Material _impactMaterial;
        private GameObject _impactPrefab;            // authored impact VFX (War FX) from the VfxBank, if any
        private float _impactLifetime = 1.5f;
        private ObjectPool<GameObject> _impactFxPool; // pool for the authored impact prefab

        private void Awake()
        {
            if (_config != null)
            {
                Magazine = _config.MagazineSize;
                Reserve = _config.ReserveAmmo;
            }

            _tracerMaterial = MakeUnlitMaterial(new Color(1f, 0.85f, 0.4f, 1f));
            _impactMaterial = MakeUnlitMaterial(new Color(0.1f, 0.1f, 0.1f, 1f));

            _tracerPool = new ObjectPool<LineRenderer>(
                CreateTracer, t => t.gameObject.SetActive(true), t => t.gameObject.SetActive(false),
                t => { if (t != null) Destroy(t.gameObject); }, false, 8, 32);
            _impactPool = new ObjectPool<Transform>(
                CreateImpact, t => t.gameObject.SetActive(true), t => t.gameObject.SetActive(false),
                t => { if (t != null) Destroy(t.gameObject); }, false, 8, 32);

            // Prefer an authored impact effect (War FX via the VfxBank) over the primitive quad; pooled so
            // there's no per-shot allocation. Falls back to the primitive when no bank/prefab is present.
            VfxBank vfx = VfxBank.Active;
            if (vfx != null && vfx.BulletImpact != null)
            {
                _impactPrefab = vfx.BulletImpact;
                _impactLifetime = vfx.ImpactLifetime;
                _impactFxPool = new ObjectPool<GameObject>(
                    () => Instantiate(_impactPrefab), g => g.SetActive(true), g => g.SetActive(false),
                    g => { if (g != null) Destroy(g); }, false, 8, 32);
            }
        }

        private void Start() => AmmoChanged?.Invoke(Magazine, Reserve);

        /// <summary>
        /// Swaps the active weapon definition (loadout switching). Pass remembered ammo to restore a slot's
        /// state, or leave them negative to refill from the config. Cancels any in-progress reload.
        /// </summary>
        public void Equip(WeaponConfig config, int magazine = -1, int reserve = -1)
        {
            _config = config;
            IsReloading = false;
            Magazine = magazine >= 0 ? magazine : EffectiveMagazineSize; // attachments are set before Equip
            Reserve = reserve >= 0 ? reserve : (config != null ? config.ReserveAmmo : 0);
            AmmoChanged?.Invoke(Magazine, Reserve);
        }

        /// <summary>Adds reserve ammunition (e.g. from a ground pickup).</summary>
        public void AddReserve(int amount)
        {
            if (amount <= 0) return;
            Reserve += amount;
            AmmoChanged?.Invoke(Magazine, Reserve);
        }

        /// <summary>
        /// Attempts to fire one round along the given ray. Returns true if a shot actually went off
        /// (respects fire rate, ammo, and reload state). <paramref name="aiming"/> tightens spread.
        /// </summary>
        public bool TryFire(Vector3 origin, Vector3 direction, bool aiming)
        {
            if (_config == null || IsReloading || Time.time < _nextFireTime)
                return false;

            if (_config.IsMelee)
                return TrySwing(origin, direction);

            if (Magazine <= 0)
                return false;

            _nextFireTime = Time.time + EffectiveSecondsBetweenShots;
            Magazine--;
            AmmoChanged?.Invoke(Magazine, Reserve);

            float spread = EffectiveSpread * (aiming ? _config.AdsSpreadMultiplier : 1f);
            Vector3 dir = ApplySpread(direction, spread);
            Vector3 endPoint = origin + dir * _config.Range;
            bool hitDamageable = false;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, _config.Range, _config.HitMask, QueryTriggerInteraction.Ignore))
            {
                endPoint = hit.point;
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    damageable.TakeDamage(new DamageInfo(EffectiveDamage, hit.point, hit.normal, dir, gameObject));
                    hitDamageable = true;
                }
                SpawnImpact(hit.point, hit.normal);
            }

            SpawnTracer(_muzzle != null ? _muzzle.position : origin, endPoint);
            Fired?.Invoke();
            HitRegistered?.Invoke(hitDamageable);
            return true;
        }

        /// <summary>
        /// A melee swing: a short, slightly forgiving sphere-cast along the view ray. No ammo, no tracer —
        /// just an immediate close-range hit. Reuses <see cref="Fired"/>/<see cref="HitRegistered"/> so the
        /// viewmodel, audio and HUD react (they branch on <see cref="IsMelee"/>).
        /// </summary>
        private bool TrySwing(Vector3 origin, Vector3 direction)
        {
            _nextFireTime = Time.time + EffectiveSecondsBetweenShots;

            const float swingRadius = 0.3f;
            bool hitDamageable = false;
            if (Physics.SphereCast(origin, swingRadius, direction, out RaycastHit hit, _config.Range,
                    _config.HitMask, QueryTriggerInteraction.Ignore))
            {
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    damageable.TakeDamage(new DamageInfo(EffectiveDamage, hit.point, hit.normal, direction, gameObject));
                    hitDamageable = true;
                    SpawnImpact(hit.point, hit.normal);
                }
            }

            Fired?.Invoke();
            HitRegistered?.Invoke(hitDamageable);
            return true;
        }

        public void Reload()
        {
            if (_config == null || IsReloading || _config.IsMelee) return;
            if (Magazine >= EffectiveMagazineSize || Reserve <= 0) return;
            StartCoroutine(ReloadRoutine());
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            ReloadStarted?.Invoke();

            yield return new WaitForSeconds(_config.ReloadTime);

            int needed = EffectiveMagazineSize - Magazine;
            int taken = Mathf.Min(needed, Reserve);
            Magazine += taken;
            Reserve -= taken;

            IsReloading = false;
            AmmoChanged?.Invoke(Magazine, Reserve);
            ReloadFinished?.Invoke();
        }

        private static Vector3 ApplySpread(Vector3 direction, float degrees)
        {
            if (degrees <= 0f)
                return direction;
            float yaw = UnityEngine.Random.Range(-degrees, degrees);
            float pitch = UnityEngine.Random.Range(-degrees, degrees);
            return Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right) * direction;
        }

        // ---- pooled visuals --------------------------------------------------------------

        private static Material MakeUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            mat.color = color;
            return mat;
        }

        private LineRenderer CreateTracer()
        {
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.widthMultiplier = 0.025f;
            lr.numCapVertices = 0;
            lr.material = _tracerMaterial;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.useWorldSpace = true;
            go.SetActive(false);
            return lr;
        }

        private Transform CreateImpact()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Impact";
            var col = go.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            go.transform.localScale = Vector3.one * 0.12f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _impactMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        private void SpawnTracer(Vector3 from, Vector3 to)
        {
            LineRenderer lr = _tracerPool.Get();
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            StartCoroutine(ReleaseAfter(lr, 0.04f));
        }

        private void SpawnImpact(Vector3 point, Vector3 normal)
        {
            if (_impactFxPool != null)
            {
                GameObject fx = _impactFxPool.Get();
                fx.transform.SetPositionAndRotation(point + normal * 0.02f, Quaternion.LookRotation(normal));
                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) { ps.Clear(); ps.Play(); }
                StartCoroutine(ReleaseFxAfter(fx, _impactLifetime));
                return;
            }

            Transform t = _impactPool.Get();
            t.SetPositionAndRotation(point + normal * 0.01f, Quaternion.LookRotation(-normal));
            StartCoroutine(ReleaseAfter(t, 1.5f));
        }

        private IEnumerator ReleaseFxAfter(GameObject go, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (go != null && _impactFxPool != null)
                _impactFxPool.Release(go);
        }

        private IEnumerator ReleaseAfter(LineRenderer lr, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (lr != null)
                _tracerPool.Release(lr);
        }

        private IEnumerator ReleaseAfter(Transform t, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (t != null)
                _impactPool.Release(t);
        }
    }
}
