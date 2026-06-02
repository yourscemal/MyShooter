using System;
using MyShooter.Audio;
using MyShooter.Combat;
using MyShooter.GameInput;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Player
{
    /// <summary>
    /// The battle-royale drop-in: rides a dropship across the map, then on jump enters freefall (steerable),
    /// auto/manual-deploys a parachute, and lands — handing control back to <see cref="FirstPersonController"/>.
    /// Added at runtime by the match manager and driven through <see cref="BeginDrop"/>; while active it owns
    /// the body yaw + camera pitch and moves the shared <see cref="CharacterController"/> itself (the FPS
    /// controller is disabled for the duration). Reuses the shared <see cref="InputReader"/> like every other
    /// player system. The dropship + canopy are built from primitives (greybox), no prefabs.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SkydiveController : MonoBehaviour
    {
        public enum DropPhase { Idle, OnPlane, Freefall, Parachute, Landed }

        [Header("Plane")]
        [SerializeField] private float _planeAltitude = 290f;
        [SerializeField] private float _planeSpeed = 95f;
        [Tooltip("Seconds the dropship takes to cross the map (the window to choose where to jump).")]
        [SerializeField] private float _planeRideDuration = 18f;

        [Header("Freefall")]
        [SerializeField] private float _gravity = -26f;
        [SerializeField] private float _terminalSpeed = 62f;
        [SerializeField] private float _freefallSteer = 26f;

        [Header("Parachute")]
        [SerializeField] private float _chuteAutoAltitude = 80f;
        [SerializeField] private float _chuteDescentSpeed = 10f;
        [SerializeField] private float _chuteSteer = 17f;
        [SerializeField] private float _landAltitude = 1.4f;

        [Header("Look")]
        [SerializeField] private float _pointerSensitivity = 0.12f;
        [SerializeField] private float _stickSensitivity = 220f;

        public DropPhase Phase { get; private set; } = DropPhase.Idle;
        public bool IsDropping => Phase == DropPhase.OnPlane || Phase == DropPhase.Freefall || Phase == DropPhase.Parachute;
        public float AltitudeAboveGround { get; private set; }
        public string Prompt { get; private set; } = "";

        /// <summary>Raised once the player touches down and the FPS controller resumes.</summary>
        public event Action Landed;

        private CharacterController _cc;
        private FirstPersonController _fpc;
        private FpViewmodel _viewmodel;
        private Transform _cam;
        private InputReader _input;
        private AudioSource _loop, _oneShot;

        private float _yaw, _pitch, _vy;
        private bool _jumpQueued;
        private GameObject _plane, _canopy;
        private Vector3 _planeStart, _planeEnd;
        private float _planeT;

        /// <summary>Disables the FPS controller, builds the dropship over the map, and starts the ride.</summary>
        public void BeginDrop(Vector3 mapCenter, float spawnRadius)
        {
            if (IsDropping) return;

            _cc = GetComponent<CharacterController>();
            _fpc = GetComponent<FirstPersonController>();
            _input = GetComponent<PlayerLoadout>() != null ? GetComponent<PlayerLoadout>().Input : null;
            _cam = _fpc != null && _fpc.ViewCamera != null
                ? _fpc.ViewCamera.transform
                : GetComponentInChildren<Camera>()?.transform;

            if (_fpc != null) _fpc.enabled = false; // we take over movement + camera for the drop

            // Hide the AR-rigged first-person arms for the drop — they'd otherwise look like you're aiming a
            // rifle while parachuting (the rig has no skydive/chute-grip pose).
            _viewmodel = GetComponentInChildren<FpViewmodel>();
            if (_viewmodel != null) _viewmodel.SetHidden(true);

            // Flight path: cross the map through its centre along a random heading, well outside the play area.
            Vector2 d = UnityEngine.Random.insideUnitCircle.normalized;
            if (d == Vector2.zero) d = Vector2.up;
            Vector3 dir = new(d.x, 0f, d.y);
            float reach = spawnRadius + 80f;
            Vector3 high = new(mapCenter.x, mapCenter.y + _planeAltitude, mapCenter.z);
            _planeStart = high - dir * reach;
            _planeEnd = high + dir * reach;
            _planeT = 0f;

            _plane = BuildPlane(dir);
            _yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            _pitch = 45f; // look down at the map while riding so you can pick a landing spot

            if (_input != null)
            {
                _input.Enable();
                _input.JumpPerformed += OnJump;
            }
            LockCursor(true);

            _loop = MakeSource(); _loop.loop = true; _loop.volume = 0.5f;
            _loop.clip = ProceduralSfx.PlaneEngine(); _loop.Play();
            _oneShot = MakeSource();

            Phase = DropPhase.OnPlane;
            PlaceUnderPlane();
        }

        /// <summary>Failsafe used by the match manager to abort a stuck drop (e.g. exceeded the max time).</summary>
        public void ForceLand()
        {
            if (IsDropping) Land();
        }

        private void OnJump() => _jumpQueued = true;

        private void Update()
        {
            if (!IsDropping || MatchState.Paused) return;
            float dt = Time.deltaTime;

            HandleLook(dt);
            switch (Phase)
            {
                case DropPhase.OnPlane: TickPlane(dt); break;
                case DropPhase.Freefall: TickFreefall(dt); break;
                case DropPhase.Parachute: TickParachute(dt); break;
            }
            _jumpQueued = false;

            // Apply orientation: body owns yaw, camera owns pitch (same split as the FPS controller).
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_cam != null) _cam.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleLook(float dt)
        {
            Vector2 look = _input != null ? _input.LookInput : Vector2.zero;
            bool delta = _input != null && _input.IsLookDelta;
            float scale = delta ? _pointerSensitivity : _stickSensitivity * dt;
            _yaw += look.x * scale;
            _pitch = Mathf.Clamp(_pitch - look.y * scale, -89f, 89f);
        }

        private void TickPlane(float dt)
        {
            _planeT += dt / Mathf.Max(1f, _planeRideDuration);
            PlaceUnderPlane();
            Prompt = "PRESS [JUMP] TO DIVE";
            AltitudeAboveGround = _planeAltitude;
            if (_jumpQueued || _planeT >= 1f)
                EnterFreefall();
        }

        private void PlaceUnderPlane()
        {
            if (_plane == null) return;
            Vector3 p = Vector3.Lerp(_planeStart, _planeEnd, Mathf.Clamp01(_planeT));
            _plane.transform.position = p;
            transform.position = p + Vector3.down * 3.2f; // hang under the belly
        }

        private void EnterFreefall()
        {
            Phase = DropPhase.Freefall;
            _vy = -16f;
            if (_plane != null) StartCoroutine(FlyPlaneAway());
            _loop.clip = ProceduralSfx.Wind(); _loop.volume = 0.85f; _loop.pitch = 1.4f; _loop.Play();
        }

        private void TickFreefall(float dt)
        {
            Vector3 wish = SteerWish();
            _vy = Mathf.MoveTowards(_vy, -_terminalSpeed, -_gravity * dt);
            _cc.Move((wish * _freefallSteer + Vector3.up * _vy) * dt);

            UpdateAltitude();
            Prompt = "FREEFALL — [JUMP] TO OPEN CHUTE";
            if (_jumpQueued || AltitudeAboveGround <= _chuteAutoAltitude)
                EnterParachute();
            else if (_cc.isGrounded)
                Land();
        }

        private void EnterParachute()
        {
            Phase = DropPhase.Parachute;
            _canopy = BuildCanopy(transform);
            _oneShot.PlayOneShot(ProceduralSfx.ChuteDeploy(), 0.9f);
            _loop.volume = 0.4f; _loop.pitch = 1f;
        }

        private void TickParachute(float dt)
        {
            Vector3 wish = SteerWish();
            _vy = Mathf.MoveTowards(_vy, -_chuteDescentSpeed, 24f * dt);
            _cc.Move((wish * _chuteSteer + Vector3.up * _vy) * dt);

            UpdateAltitude();
            Prompt = "PARACHUTE — WASD TO STEER";
            if (_cc.isGrounded || AltitudeAboveGround <= _landAltitude)
                Land();
        }

        /// <summary>Horizontal steer direction from move input, in the camera's flattened frame (clamped to 1).</summary>
        private Vector3 SteerWish()
        {
            Vector2 mv = _input != null ? _input.MoveInput : Vector2.zero;
            Vector3 fwd = _cam != null ? _cam.forward : transform.forward; fwd.y = 0f;
            Vector3 right = _cam != null ? _cam.right : transform.right; right.y = 0f;
            return Vector3.ClampMagnitude(fwd.normalized * mv.y + right.normalized * mv.x, 1f);
        }

        private void UpdateAltitude()
        {
            Vector3 from = transform.position + Vector3.up;
            AltitudeAboveGround = Physics.Raycast(from, Vector3.down, out RaycastHit hit, 600f, ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, transform.position.y - hit.point.y)
                : 600f;
        }

        private void Land()
        {
            if (_canopy != null) Destroy(_canopy);
            if (_plane != null) Destroy(_plane);
            if (_input != null) _input.JumpPerformed -= OnJump;
            if (_loop != null) _loop.Stop();
            if (_oneShot != null) _oneShot.PlayOneShot(ProceduralSfx.Impact(), 0.7f);

            Phase = DropPhase.Landed;
            Prompt = "";
            if (_viewmodel != null) _viewmodel.SetHidden(false); // restore the FP arms on touchdown
            if (_fpc != null) _fpc.enabled = true; // resumes input + cursor lock, resyncs yaw
            enabled = false;
            Landed?.Invoke();
        }

        private System.Collections.IEnumerator FlyPlaneAway()
        {
            GameObject plane = _plane;
            _plane = null; // freefall no longer follows it
            Vector3 dir = (_planeEnd - _planeStart).normalized;
            for (float t = 0f; t < 6f && plane != null; t += Time.deltaTime)
            {
                plane.transform.position += dir * _planeSpeed * Time.deltaTime;
                yield return null;
            }
            if (plane != null) Destroy(plane);
        }

        private void LockCursor(bool locked)
        {
            if (MyShooter.Core.PlatformService.ShouldUseTouchControls) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private AudioSource MakeSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        // ---- visuals (greybox) -----------------------------------------------------------

        private GameObject BuildPlane(Vector3 dir)
        {
            var root = new GameObject("Dropship");
            root.transform.rotation = Quaternion.LookRotation(dir);
            var mat = LitMaterial(new Color(0.32f, 0.34f, 0.4f));

            AddBox(root.transform, mat, new Vector3(0f, 0f, 0f), new Vector3(2.4f, 2.6f, 12f));   // fuselage
            AddBox(root.transform, mat, new Vector3(0f, 0.4f, 0f), new Vector3(16f, 0.4f, 2.6f));  // wings
            AddBox(root.transform, mat, new Vector3(0f, 1.6f, -5f), new Vector3(0.4f, 2.2f, 2.2f)); // tail fin
            AddBox(root.transform, mat, new Vector3(0f, 1.1f, -5f), new Vector3(5f, 0.4f, 1.6f));   // tailplane
            return root;
        }

        /// <summary>Builds a parachute canopy + risers above <paramref name="parent"/>. Reused for the bots' drop.</summary>
        public static GameObject BuildCanopy(Transform parent)
        {
            var root = new GameObject("Parachute");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, 4.6f, 0f);

            var canopyMat = LitMaterial(new Color(0.85f, 0.45f, 0.15f));
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            StripCollider(dome);
            dome.transform.SetParent(root.transform, false);
            dome.transform.localScale = new Vector3(6.2f, 2.6f, 6.2f);
            dome.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            Paint(dome, canopyMat);

            var riserMat = LitMaterial(new Color(0.15f, 0.15f, 0.18f));
            float[] xs = { -2.2f, 2.2f }, zs = { -2.2f, 2.2f };
            foreach (float x in xs)
            foreach (float z in zs)
            {
                var riser = GameObject.CreatePrimitive(PrimitiveType.Cube);
                StripCollider(riser);
                riser.transform.SetParent(root.transform, false);
                riser.transform.localPosition = new Vector3(x * 0.4f, -1.4f, z * 0.4f);
                riser.transform.localScale = new Vector3(0.06f, 4.6f, 0.06f);
                riser.transform.localRotation = Quaternion.Euler(z * 3f, 0f, -x * 3f);
                Paint(riser, riserMat);
            }
            return root;
        }

        private static void AddBox(Transform parent, Material mat, Vector3 localPos, Vector3 size)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(box);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = size;
            Paint(box, mat);
        }

        private static Material LitMaterial(Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            return m;
        }

        private static void Paint(GameObject go, Material mat)
        {
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void StripCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
    }
}
