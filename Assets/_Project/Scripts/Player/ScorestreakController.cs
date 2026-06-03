using System.Collections;
using System.Collections.Generic;
using MyShooter.Audio;
using MyShooter.Combat;
using MyShooter.GameInput;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Player
{
    /// <summary>
    /// Earns and fires scorestreaks for the local player. Listens to the global <see cref="MatchStats"/> bus
    /// for the player's own kills; at each streak threshold it banks a reward (UAV at 4, Airstrike at 7),
    /// and the Streak input (X / gamepad LB / mobile button) cashes the oldest banked reward. Dying clears
    /// any un-used rewards (classic killstreak rules — use them or lose them).
    ///
    /// <para>A match rule, so it is attached to the player by the game modes (alongside the squad
    /// <c>DownedController</c>), not by the player prefab. The UAV reveal is shared with the minimap via
    /// <see cref="Scorestreaks"/>; the airstrike is a self-contained AoE that credits the player.</para>
    /// </summary>
    public class ScorestreakController : MonoBehaviour
    {
        private enum Kind { Uav, Airstrike }

        private readonly struct Def
        {
            public readonly Kind Kind;
            public readonly string Name;
            public readonly int Cost;   // kills (this life) required to bank it
            public Def(Kind kind, string name, int cost) { Kind = kind; Name = name; Cost = cost; }
        }

        private static readonly Def[] Defs =
        {
            new(Kind.Uav, "UAV", 4),
            new(Kind.Airstrike, "AIRSTRIKE", 7),
        };

        [Header("UAV")]
        [SerializeField] private float _uavSeconds = 15f;

        [Header("Airstrike")]
        [SerializeField] private int _airstrikeBlasts = 9;
        [SerializeField] private float _airstrikeRadius = 7f;
        [SerializeField] private float _airstrikeDamage = 85f;
        [SerializeField] private float _airstrikeLength = 26f; // metres the run of blasts walks across
        [SerializeField] private float _airstrikeLeadSeconds = 1.4f;
        [SerializeField] private float _airstrikeBlastInterval = 0.18f;

        private Combatant _combatant;
        private Health _health;
        private InputReader _input;
        private Camera _camera;
        private AudioSource _audio;

        private readonly List<int> _banked = new();          // FIFO queue of earned def indices
        private readonly HashSet<int> _awardedThisLife = new();
        private bool _resolved;

        private int CurrentStreak => _combatant != null ? _combatant.Streak : 0;

        /// <summary>Publishes the current banked rewards / progress to the shared HUD model.</summary>
        private void PushState()
        {
            string goalName = null;
            int need = 0;
            for (int i = 0; i < Defs.Length; i++)
            {
                if (_awardedThisLife.Contains(i)) continue;
                goalName = Defs[i].Name; need = Defs[i].Cost;
                break;
            }
            Scorestreaks.PushState(_banked.Count, _banked.Count > 0 ? Defs[_banked[0]].Name : null,
                goalName, CurrentStreak, need);
        }

        private void Start() => Resolve();

        private void Update()
        {
            if (!_resolved) Resolve();
        }

        private void Resolve()
        {
            if (_combatant == null) _combatant = GetComponent<Combatant>();
            if (_health == null) _health = GetComponent<Health>();
            if (_input == null)
            {
                var loadout = GetComponent<PlayerLoadout>();
                _input = loadout != null ? loadout.Input : null;
            }
            if (_camera == null) _camera = GetComponentInChildren<Camera>() ?? Camera.main;
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f;
            }

            if (_combatant == null || _input == null)
                return;

            MatchStats.KillScored += OnKillScored;
            _input.StreakPerformed += Activate;
            if (_health != null) _health.Died += OnPlayerDied;
            _resolved = true;
            PushState();
        }

        private void OnDestroy()
        {
            MatchStats.KillScored -= OnKillScored;
            if (_input != null) _input.StreakPerformed -= Activate;
            if (_health != null) _health.Died -= OnPlayerDied;
        }

        private void OnKillScored(Combatant who, int streak)
        {
            if (who != _combatant) return;
            for (int i = 0; i < Defs.Length; i++)
            {
                if (_awardedThisLife.Contains(i) || streak < Defs[i].Cost) continue;
                _awardedThisLife.Add(i);
                _banked.Add(i);
                Scorestreaks.Announce(Defs[i].Name + " READY  ·  [X]");
            }
            PushState();
        }

        private void OnPlayerDied(DamageInfo _)
        {
            // Use-them-or-lose-them: a death wipes banked rewards and the per-life award log.
            _banked.Clear();
            _awardedThisLife.Clear();
            PushState();
        }

        private void Activate()
        {
            if (MatchState.Paused) return;
            if (_banked.Count == 0) { Scorestreaks.Announce("NO STREAK READY"); return; }
            int idx = _banked[0];
            _banked.RemoveAt(0);
            Fire(Defs[idx]);
            PushState();
        }

        private void Fire(Def def)
        {
            switch (def.Kind)
            {
                case Kind.Uav:
                    Scorestreaks.ActivateUav(_uavSeconds);
                    if (_audio != null) _audio.PlayOneShot(ProceduralSfx.PlaneEngine(), 0.5f);
                    Scorestreaks.Announce("UAV ONLINE  ·  enemies revealed");
                    break;
                case Kind.Airstrike:
                    Scorestreaks.Announce("AIRSTRIKE INBOUND");
                    StartCoroutine(RunAirstrike());
                    break;
            }
        }

        // ---- airstrike -------------------------------------------------------------------

        private IEnumerator RunAirstrike()
        {
            Vector3 center = PickTargetPoint();
            // Walk the blasts along the player's facing so the run reads as a strafing pass.
            Vector3 forward = transform.forward; forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            if (_audio != null) _audio.PlayOneShot(ProceduralSfx.PlaneEngine(), 0.8f);
            yield return new WaitForSeconds(_airstrikeLeadSeconds);

            int n = Mathf.Max(1, _airstrikeBlasts);
            float half = _airstrikeLength * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float t = n > 1 ? (float)i / (n - 1) : 0.5f;
                Vector3 along = forward * Mathf.Lerp(-half, half, t);
                Vector3 jitter = transform.right * UnityEngine.Random.Range(-3f, 3f);
                Vector3 pos = GroundAt(center + along + jitter);
                Blast(pos, _airstrikeRadius, _airstrikeDamage, gameObject);
                yield return new WaitForSeconds(_airstrikeBlastInterval);
            }
        }

        /// <summary>Targets where the player is looking (ground impact), else a point out in front.</summary>
        private Vector3 PickTargetPoint()
        {
            if (_camera == null) _camera = Camera.main;
            Transform view = _camera != null ? _camera.transform : transform;
            if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, 300f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            Vector3 ahead = view.position + view.forward * 70f;
            return GroundAt(ahead);
        }

        private static Vector3 GroundAt(Vector3 near)
        {
            Vector3 from = near + Vector3.up * 60f;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return near;
        }

        /// <summary>One explosion: falloff AoE damage to every living damageable in radius + a brief flash.</summary>
        private void Blast(Vector3 pos, float radius, float maxDamage, GameObject owner)
        {
            var hit = new HashSet<IDamageable>();
            foreach (Collider col in Physics.OverlapSphere(pos, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                IDamageable d = col.GetComponentInParent<IDamageable>();
                if (d == null || !d.IsAlive || hit.Contains(d)) continue;
                hit.Add(d);
                float dist = Vector3.Distance(pos, col.ClosestPoint(pos));
                float falloff = Mathf.Clamp01(1f - dist / radius);
                float dmg = maxDamage * falloff;
                if (dmg > 0f)
                    d.TakeDamage(new DamageInfo(dmg, pos, Vector3.up, Vector3.up, owner));
            }
            StartCoroutine(BlastVfx(pos, radius));
            if (_audio != null) _audio.PlayOneShot(ProceduralSfx.Explosion(), 0.6f);
        }

        private static IEnumerator BlastVfx(Vector3 pos, float radius)
        {
            var lightGo = new GameObject("AirstrikeLight");
            lightGo.transform.position = pos + Vector3.up * 1.5f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.7f, 0.35f);
            light.range = radius * 2.5f;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            if (sphere.TryGetComponent(out Collider sc)) Destroy(sc);
            sphere.transform.position = pos + Vector3.up * 0.5f;
            var mr = sphere.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var col = new Color(1f, 0.55f, 0.2f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            mr.sharedMaterial = mat;

            float life = 0.45f, t = 0f;
            while (t < life)
            {
                t += Time.deltaTime;
                float k = t / life;
                sphere.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, radius * 2f, k);
                light.intensity = Mathf.Lerp(9f, 0f, k);
                if (mat.HasProperty("_BaseColor")) { col.a = Mathf.Lerp(1f, 0f, k); mat.SetColor("_BaseColor", col); }
                yield return null;
            }
            UnityEngine.Object.Destroy(sphere);
            UnityEngine.Object.Destroy(lightGo);
        }
    }
}
