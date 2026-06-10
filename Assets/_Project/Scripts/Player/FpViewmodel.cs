using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace MyShooter.Player
{
    /// <summary>
    /// Drives the imported first-person arms + weapon rig (INFIMA Low Poly Shooter Pack) as a pure
    /// animated viewmodel, fed entirely from our own state. It replaces the pack's <c>Character.cs</c>
    /// gameplay driver: the rig keeps its high-quality additive animator layers (poses, locomotion,
    /// fire overlay, reload actions) but every parameter and state transition is replayed here from the
    /// shared <see cref="InputReader"/>, the runtime <see cref="Weapon"/>, and the
    /// <see cref="FirstPersonController"/>. Gameplay (movement, hitscan, ammo, damage) stays authoritative
    /// in those systems — this object only animates what the player sees, so the viewmodel is a consumer
    /// of state exactly like <see cref="PlayerAnimator"/> is for the third-person body.
    ///
    /// The animator contract mirrors the pack: arms floats <c>Movement</c>/<c>Aiming</c>, bools
    /// <c>Aim</c>/<c>Running</c>/<c>Holstered</c>; fire = CrossFade("Fire") on the overlay layer; reload =
    /// Play("Reload"/"Reload Empty") on the actions layer; the weapon's own animator plays matching
    /// Fire/Reload states and tracks <c>Aiming</c>/<c>Reloading</c>.
    /// </summary>
    public class FpViewmodel : MonoBehaviour
    {
        [Header("Dependencies (auto-resolved from parents if empty)")]
        [SerializeField] private InputReader _input;
        [SerializeField] private Weapon _weapon;
        [SerializeField] private FirstPersonController _controller;

        [Header("Rig animators")]
        [Tooltip("Animator on the arms root (runs the OC_LPSP_PCH_AR_01 override controller).")]
        [SerializeField] private Animator _armsAnimator;
        [Tooltip("Animator on the weapon mesh (runs the OC_LPSP_WEP_AR_01 override controller).")]
        [SerializeField] private Animator _weaponAnimator;

        [Header("Camera alignment")]
        [Tooltip("The player's camera the viewmodel should be framed for.")]
        [SerializeField] private Transform _playerCamera;
        [Tooltip("The rig's authored camera socket bone (SOCKET_Camera, on the head). Each LateUpdate the " +
                 "viewmodel is moved so this bone coincides with the player camera, reproducing the pack's " +
                 "authored framing and inheriting its head-bob without a second camera.")]
        [SerializeField] private Transform _cameraSocket;
        [Tooltip("Fine-tune offset (local to the camera) applied after socket alignment.")]
        [SerializeField] private Vector3 _aimOffset = Vector3.zero;

        [Header("Tuning")]
        [Tooltip("Smoothing time for the locomotion blend (Movement float).")]
        [SerializeField] private float _movementDamp = 0.1f;
        [Tooltip("Smoothing time for the aim blend (Aiming float).")]
        [SerializeField] private float _aimDamp = 0.08f;
        [Tooltip("Crossfade time into the fire overlay state.")]
        [SerializeField] private float _fireFade = 0.05f;

        [Header("Weapon swap (first-person held model follows the loadout)")]
        [SerializeField] private MyShooter.Weapons.Weapon _weaponRef; // kept in sync; usually == _weapon
        [SerializeField] private PlayerLoadout _loadout;
        [Tooltip("The config the rigged FP arms represent (the AR) — shown with full animation. Other weapons mount their model instead.")]
        [SerializeField] private MyShooter.Weapons.WeaponConfig _riggedConfig;
        [Tooltip("Local scale for a mounted (non-rigged) weapon/knife on the FP weapon socket.")]
        [SerializeField] private float _swapModelScale = 0.03f;
        [SerializeField] private Vector3 _swapModelOffset = Vector3.zero;
        [SerializeField] private Vector3 _swapModelEuler = Vector3.zero;

        private static readonly int MovementHash = Animator.StringToHash("Movement");
        private static readonly int AimingHash = Animator.StringToHash("Aiming");
        private static readonly int AimHash = Animator.StringToHash("Aim");
        private static readonly int RunningHash = Animator.StringToHash("Running");
        private static readonly int HolsteredHash = Animator.StringToHash("Holstered");
        private static readonly int ReloadingHash = Animator.StringToHash("Reloading");

        private int _layerOverlay = -1;
        private int _layerActions = -1;

        private Renderer[] _riggedWeaponRenderers;
        private GameObject _mountedModel;
        private Vector3 _mountedBaseLocalPos;
        private Quaternion _mountedBaseLocalRot;

        // Procedural pose state for a mounted (non-rigged) weapon — it has no animator, so we move it in
        // code to stay synced with firing / reloading / aiming / being airborne (fixes the "static gun" feel).
        private float _mountKick;    // 0..1 recoil impulse, decays each frame
        private float _mountAds;     // 0..1 eased aim-in
        private float _mountReload;  // 0..1 eased reload dip
        private float _mountAir;     // 0..1 eased airborne lower
        private bool _meleeStabbing; // true while a stab coroutine owns the mounted transform

        // Look sway: the mounted gun lags a touch behind camera turns (and recentres when the view settles),
        // which sells weapon weight. Derived from the camera's own rotation delta so it needs no input refs,
        // normalised to a 60 fps reference so the feel is framerate-independent. Damped hard while aiming.
        private Vector2 _sway;            // smoothed (yaw, pitch) turn rate, degrees per reference-frame
        private float _lastCamYaw, _lastCamPitch;
        private bool _swayInitialised;
        private const float SwayMaxDeg = 6f;       // clamp so a flick shake stays subtle
        private const float SwayResponse = 9f;     // how quickly the lag catches up
        private const float SwayPosPerDeg = 0.0018f;
        private const float SwayRotPerDeg = 0.55f;

        private Transform _muzzleFlash;
        private Light _muzzleLight;
        private Coroutine _flashRoutine;
        private bool _hidden;

        // Support-hand (left) IK: welds the left hand to the held weapon's foregrip so it tracks the gun
        // frame-perfectly instead of floating in the rig's authored AR pose. The right hand holds the gun
        // (the model is parented to it), so only the left arm needs IK — IK-ing the right would feed back.
        private TwoBoneIKConstraint _leftIK;
        private Transform _leftIKTarget;

        /// <summary>
        /// Hides/shows the whole first-person viewmodel (arms + weapon). Used during the skydive drop, where
        /// the AR-rigged arms would otherwise read as "holding a gun" while parachuting — there's no parachute
        /// pose on this rig, so the wrong pose is hidden rather than shown.
        /// </summary>
        public void SetHidden(bool hidden)
        {
            _hidden = hidden;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                r.enabled = !hidden;
            // Rebuild the correct held visual when un-hiding (e.g. after the skydive) so we don't show a stale
            // weapon (or the rigged AR) until the next weapon switch.
            if (!hidden) RefreshWeaponVisual();
        }

        private void HideRenderers()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                r.enabled = false;
        }

        private void Awake()
        {
            if (_controller == null) _controller = GetComponentInParent<FirstPersonController>();
            if (_armsAnimator == null) _armsAnimator = GetComponentInChildren<Animator>();
            if (_loadout == null) _loadout = GetComponentInParent<PlayerLoadout>();
            if (_weaponAnimator != null)
                _riggedWeaponRenderers = _weaponAnimator.GetComponentsInChildren<Renderer>(true);
        }

        private void Start()
        {
            if (_armsAnimator != null)
            {
                _layerOverlay = _armsAnimator.GetLayerIndex("Layer Overlay");
                _layerActions = _armsAnimator.GetLayerIndex("Layer Actions");
                _armsAnimator.SetBool(HolsteredHash, false);
            }
            SetupHandIK();
            RefreshWeaponVisual();
        }

        /// <summary>
        /// Centre of the held model's mesh bounds expressed in the model's OWN local space — stable no matter
        /// where the model currently sits in the world. World-AABB corners are converted back to local, which
        /// cancels the world transform, so the grip is identical whether the weapon was equipped at spawn or
        /// picked up mid-match (the previous world-space calc baked a wrong spot before the viewmodel settled).
        /// </summary>
        private static Vector3 LocalBoundsCenter(GameObject model)
        {
            var rends = model.GetComponentsInChildren<Renderer>(true);
            Transform m = model.transform;
            bool has = false; Bounds lb = new Bounds();
            foreach (var r in rends)
            {
                Bounds wb = r.bounds; Vector3 c = wb.center, e = wb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Vector3 lp = m.InverseTransformPoint(corner);
                    if (!has) { lb = new Bounds(lp, Vector3.zero); has = true; } else lb.Encapsulate(lp);
                }
            }
            return has ? lb.center : Vector3.zero;
        }

        /// <summary>Bone lookup by exact name within the arms rig.</summary>
        private Transform FindBone(string boneName)
        {
            if (_armsAnimator == null) return null;
            foreach (var t in _armsAnimator.GetComponentsInChildren<Transform>(true))
                if (t.name == boneName) return t;
            return null;
        }

        /// <summary>
        /// Builds a runtime Animation-Rigging Two-Bone IK on the left arm (upperarm_l → lowerarm_l → hand_l)
        /// driving the hand to a target placed on the held weapon's foregrip. Off (weight 0) until a gun with
        /// <see cref="WeaponConfig.UseLeftHandIK"/> is mounted; <see cref="RefreshWeaponVisual"/> toggles it.
        /// </summary>
        private void SetupHandIK()
        {
            if (_armsAnimator == null || _leftIK != null) return;
            Transform root = FindBone("upperarm_l"), mid = FindBone("lowerarm_l"), tip = FindBone("hand_l");
            if (root == null || mid == null || tip == null) return; // rig without expected bones — skip IK

            _leftIKTarget = new GameObject("LeftHandIKTarget").transform;
            _leftIKTarget.SetParent(transform, false);

            var rigGo = new GameObject("FP_Rig");
            rigGo.transform.SetParent(_armsAnimator.transform, false);
            var rig = rigGo.AddComponent<Rig>();

            var ikGo = new GameObject("LeftHandIK");
            ikGo.transform.SetParent(rigGo.transform, false);
            _leftIK = ikGo.AddComponent<TwoBoneIKConstraint>();
            var d = _leftIK.data;
            d.root = root; d.mid = mid; d.tip = tip;
            d.target = _leftIKTarget;
            d.hint = mid;                       // keep a natural elbow bend
            d.targetPositionWeight = 1f;
            d.targetRotationWeight = 0f;        // move the hand to the grip but keep its animated orientation
            d.hintWeight = 0.5f;
            d.maintainTargetPositionOffset = false;
            d.maintainTargetRotationOffset = false;
            _leftIK.data = d;
            _leftIK.weight = 0f;                // enabled per-weapon in RefreshWeaponVisual

            var rb = _armsAnimator.GetComponent<RigBuilder>();
            if (rb == null) rb = _armsAnimator.gameObject.AddComponent<RigBuilder>();
            rb.layers.Add(new RigLayer(rig, true));
            rb.Build();
        }

        private void OnEnable()
        {
            if (_weapon != null)
            {
                _weapon.Fired += OnFired;
                _weapon.ReloadStarted += OnReloadStarted;
            }
            if (_loadout != null)
            {
                _loadout.ActiveSlotChanged += OnSlotChanged;
                _loadout.LoadoutReady += RefreshWeaponVisual;
            }
        }

        private void OnDisable()
        {
            if (_weapon != null)
            {
                _weapon.Fired -= OnFired;
                _weapon.ReloadStarted -= OnReloadStarted;
            }
            if (_loadout != null)
            {
                _loadout.ActiveSlotChanged -= OnSlotChanged;
                _loadout.LoadoutReady -= RefreshWeaponVisual;
            }
        }

        private void OnSlotChanged(int _) => RefreshWeaponVisual();

        /// <summary>
        /// Shows the rigged AR arms+weapon when the active weapon is the one the rig represents; otherwise
        /// hides that weapon mesh and mounts the active weapon's model (or a built knife) on the weapon
        /// socket so the held weapon visually matches the loadout. The arms stay AR-posed, so non-AR weapons
        /// won't be perfectly gripped without their own rigged viewmodel.
        /// </summary>
        private void RefreshWeaponVisual()
        {
            // Prefer the loadout's active slot; fall back to the weapon's own config for scenes where the
            // loadout isn't slot-seeded (e.g. test scenes where the Weapon is configured directly), so the
            // correct held model + muzzle flash show everywhere — not just where the loadout drives it.
            MyShooter.Weapons.WeaponConfig cfg =
                _loadout != null && _loadout.ActiveConfig != null ? _loadout.ActiveConfig
                : _weapon != null ? _weapon.Config : null;
            if (cfg == null && _loadout == null && _weapon == null) return;
            // Show the pack's rigged AR mesh ONLY for a config that explicitly opts in (none do now). We never
            // fall back to the rigged AR for a null / knife / mounted-gun config — that caused the "AK shows
            // while holding the knife or mid-drop" bug.
            bool useRigged = cfg != null && cfg == _riggedConfig && cfg.UseRiggedFpArms;

            if (_riggedWeaponRenderers != null)
                foreach (var r in _riggedWeaponRenderers)
                    if (r != null) r.enabled = useRigged && !_hidden;

            // Detach the persistent IK target before destroying the old model so it survives the weapon swap.
            if (_leftIKTarget != null) _leftIKTarget.SetParent(transform, false);
            if (_mountedModel != null) { Destroy(_mountedModel); _mountedModel = null; }
            _muzzleFlash = null;
            _muzzleLight = null;

            // Nothing to mount (no weapon, or the rigged mesh is showing its own): respect hidden + bail.
            if (useRigged || cfg == null)
            {
                if (_leftIK != null) _leftIK.weight = 0f;
                if (_hidden) HideRenderers();
                return;
            }

            Transform socket = _weaponAnimator != null ? _weaponAnimator.transform : transform;
            int layer = _riggedWeaponRenderers != null && _riggedWeaponRenderers.Length > 0
                ? _riggedWeaponRenderers[0].gameObject.layer : gameObject.layer;

            _mountedModel = cfg.Model != null ? Instantiate(cfg.Model, socket) : BuildKnife(socket);
            _mountedModel.transform.localPosition = Vector3.zero;
            _mountedModel.transform.localRotation = Quaternion.Euler(cfg.FpEulerOffset + _swapModelEuler);
            if (cfg.Model != null)
            {
                float scale = cfg.FpModelScale > 0f ? cfg.FpModelScale
                            : _swapModelScale > 0f ? _swapModelScale : cfg.ModelScale;
                _mountedModel.transform.localScale = Vector3.one * scale;
            }

            foreach (var c in _mountedModel.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in _mountedModel.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetLayer(_mountedModel, layer);

            // Off-pivot meshes would otherwise hang below the frame; recenter the model's visual bounds onto
            // the hand socket (where the rigged AR sits) before applying the per-weapon fine-tune offset.
            Vector3 offset = cfg.FpPositionOffset + _swapModelOffset;
            if (cfg.FpRecenter)
                offset -= LocalRendererCenter(_mountedModel, socket);
            _mountedModel.transform.localPosition = offset;
            _mountedBaseLocalPos = _mountedModel.transform.localPosition;
            _mountedBaseLocalRot = _mountedModel.transform.localRotation;
            _mountKick = _mountAds = _mountReload = _mountAir = 0f;
            _meleeStabbing = false;

            // Muzzle flash for the mounted gun (parented to the model so it tracks the barrel). Melee gets none.
            if (!cfg.IsMelee && cfg.Model != null)
                BuildMuzzleFlash(_mountedModel, layer);

            // Weld the support (left) hand to this weapon's foregrip via Two-Bone IK so it tracks the gun.
            if (_leftIK != null)
            {
                bool useIK = !cfg.IsMelee && cfg.Model != null && cfg.UseLeftHandIK;
                if (useIK)
                {
                    _leftIKTarget.SetParent(_mountedModel.transform, false);
                    _leftIKTarget.localPosition = LocalBoundsCenter(_mountedModel) + cfg.LeftHandGripLocal;
                    _leftIKTarget.localRotation = Quaternion.identity;
                }
                _leftIK.weight = useIK ? 1f : 0f;
            }

            if (_hidden) HideRenderers();
        }

        /// <summary>Builds an inactive muzzle flash (unlit quad + point light) at the model's forward tip.</summary>
        private void BuildMuzzleFlash(GameObject model, int layer)
        {
            var rends = model.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            // Forward-most point of the bounds along the model's facing — the barrel tip.
            Vector3 fwd = model.transform.forward;
            Vector3 muzzleWorld = b.center + fwd * b.extents.magnitude * 0.8f;

            var flashGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flashGo.name = "MuzzleFlash";
            if (flashGo.TryGetComponent(out Collider col)) Destroy(col);
            flashGo.transform.SetParent(model.transform, true);
            flashGo.transform.position = muzzleWorld;
            flashGo.transform.forward = fwd;
            flashGo.transform.localScale = Vector3.one * (b.extents.magnitude * 0.5f);
            var mr = flashGo.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var hot = new Color(1f, 0.82f, 0.4f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hot);
            mat.color = hot;
            mr.sharedMaterial = mat;
            SetLayer(flashGo, layer);
            _muzzleFlash = flashGo.transform;

            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(model.transform, true);
            lightGo.transform.position = muzzleWorld;
            _muzzleLight = lightGo.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.color = new Color(1f, 0.78f, 0.42f);
            _muzzleLight.range = 2.4f;
            _muzzleLight.intensity = 1.1f; // subtle — was flooding the FP arms white on every shot

            _muzzleFlash.gameObject.SetActive(false);
            _muzzleLight.enabled = false;
        }

        private System.Collections.IEnumerator FlashMuzzle()
        {
            if (_muzzleFlash != null)
            {
                _muzzleFlash.gameObject.SetActive(true);
                _muzzleFlash.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }
            if (_muzzleLight != null) _muzzleLight.enabled = true;
            yield return new WaitForSeconds(0.04f);
            if (_muzzleFlash != null) _muzzleFlash.gameObject.SetActive(false);
            if (_muzzleLight != null) _muzzleLight.enabled = false;
        }

        /// <summary>Centre of the model's combined renderer bounds, expressed in <paramref name="space"/>'s local frame.</summary>
        private static Vector3 LocalRendererCenter(GameObject go, Transform space)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return Vector3.zero;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return space.InverseTransformPoint(b.center);
        }

        private static GameObject BuildKnife(Transform parent)
        {
            var root = new GameObject("FP_Knife");
            root.transform.SetParent(parent, false);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.7f, 0.72f, 0.78f, 1f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.9f);

            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (blade.TryGetComponent(out Collider bc)) Destroy(bc);
            blade.transform.SetParent(root.transform, false);
            blade.transform.localScale = new Vector3(0.02f, 0.012f, 0.16f);
            blade.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            blade.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (handle.TryGetComponent(out Collider hc)) Destroy(hc);
            handle.transform.SetParent(root.transform, false);
            handle.transform.localScale = new Vector3(0.022f, 0.022f, 0.06f);
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (dark.HasProperty("_BaseColor")) dark.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.12f, 1f));
            handle.GetComponent<MeshRenderer>().sharedMaterial = dark;
            return root;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
        }

        private void Update()
        {
            if (_armsAnimator == null) return;
            float dt = Time.deltaTime;

            bool grounded = _controller == null || _controller.IsGrounded;
            bool isMelee = _weapon != null && _weapon.IsMelee;
            float movement = _controller != null ? Mathf.Clamp01(_controller.NormalizedSpeed) : 0f;
            bool sprinting = _controller != null && _controller.IsSprinting && movement > 0.1f;
            // You can't aim a knife, and you don't hold a weapon trained while falling — so the arms relax
            // out of the aim pose for melee and when airborne (fixes "hands act like there's a gun").
            bool aiming = _input != null && _input.AimHeld && !sprinting && !isMelee && grounded;
            float aimAlpha = aiming ? 1f : 0f;

            _armsAnimator.SetFloat(MovementHash, movement, _movementDamp, dt);
            _armsAnimator.SetFloat(AimingHash, aimAlpha, _aimDamp, dt);
            _armsAnimator.SetBool(AimHash, aiming);
            _armsAnimator.SetBool(RunningHash, sprinting);

            // Only drive the pack's weapon animator when its rigged mesh is what's showing. With a mounted
            // model (e.g. the MP7) those AR-authored Aiming/Reload poses would shove the weapon root around
            // and misplace the gun in different stances — PoseMountedModel owns the mounted gun instead.
            if (_weaponAnimator != null && _mountedModel == null)
            {
                _weaponAnimator.SetFloat(AimingHash, aimAlpha, _aimDamp, dt);
                _weaponAnimator.SetBool(ReloadingHash, _weapon != null && _weapon.IsReloading);
            }

            PoseMountedModel(dt, aiming, grounded, isMelee);
        }

        /// <summary>
        /// Procedurally animates a mounted (non-rigged) weapon so it stays in sync with gameplay even though
        /// it carries no animator: a decaying fire kick, an eased aim-in (sights toward centre), a reload dip,
        /// and an airborne lower. The rigged AR mesh ignores this (it has its own animation).
        /// </summary>
        private void PoseMountedModel(float dt, bool aiming, bool grounded, bool isMelee)
        {
            if (_mountedModel == null || _meleeStabbing) return;

            _mountKick = Mathf.MoveTowards(_mountKick, 0f, 9f * dt);
            _mountAds = Mathf.MoveTowards(_mountAds, aiming ? 1f : 0f, 7f * dt);
            bool reloading = !isMelee && _weapon != null && _weapon.IsReloading;
            _mountReload = Mathf.MoveTowards(_mountReload, reloading ? 1f : 0f, 4f * dt);
            _mountAir = Mathf.MoveTowards(_mountAir, grounded ? 0f : 1f, 5f * dt);

            Vector3 pos = _mountedBaseLocalPos;
            Quaternion rot = _mountedBaseLocalRot;

            // Fire recoil: punch the gun back toward the camera and pitch the muzzle up. Damped while aiming
            // so a burst doesn't shove the gun up over the crosshair.
            float kick = _mountKick * (1f - 0.6f * _mountAds);
            pos += Vector3.back * (kick * 0.04f);
            rot *= Quaternion.Euler(-kick * 7f, 0f, 0f);

            // Aim-in: the arms animation already raises the weapon to the aim line and the gun follows it
            // (so it stays in the hands — no gap). We only push it slightly FORWARD along the barrel so it
            // recedes a bit instead of ballooning over the screen; no vertical shift that would detach it.
            pos += new Vector3(0f, 0f, 0.05f) * _mountAds;

            // Reload: dip and tilt the weapon down out of the aim line.
            pos += Vector3.down * (0.05f * _mountReload);
            rot *= Quaternion.Euler(28f * _mountReload, 0f, 0f);

            // Airborne: drop the weapon to a relaxed low-ready instead of staying trained.
            pos += Vector3.down * (0.045f * _mountAir);
            rot *= Quaternion.Euler(18f * _mountAir, -12f * _mountAir, 0f);

            // Look sway: lag opposite the camera's turn, with a hint of roll, then recentre.
            if (_playerCamera != null && dt > 0f)
            {
                Vector3 camEuler = _playerCamera.eulerAngles;
                if (!_swayInitialised)
                {
                    _lastCamYaw = camEuler.y;
                    _lastCamPitch = camEuler.x;
                    _swayInitialised = true;
                }
                float refFrame = 1f / 60f; // normalise the per-frame delta to a 60 fps reference
                float yawRate = Mathf.Clamp(Mathf.DeltaAngle(_lastCamYaw, camEuler.y) / dt * refFrame, -SwayMaxDeg, SwayMaxDeg);
                float pitchRate = Mathf.Clamp(Mathf.DeltaAngle(_lastCamPitch, camEuler.x) / dt * refFrame, -SwayMaxDeg, SwayMaxDeg);
                _lastCamYaw = camEuler.y;
                _lastCamPitch = camEuler.x;
                _sway = Vector2.Lerp(_sway, new Vector2(yawRate, pitchRate), 1f - Mathf.Exp(-SwayResponse * dt));

                float swayDamp = 1f - 0.8f * _mountAds; // sights stay glued to centre while aiming
                pos += new Vector3(-_sway.x * SwayPosPerDeg, _sway.y * SwayPosPerDeg, 0f) * swayDamp;
                rot *= Quaternion.Euler(-_sway.y * SwayRotPerDeg * swayDamp,
                    -_sway.x * SwayRotPerDeg * swayDamp,
                    _sway.x * SwayRotPerDeg * 0.5f * swayDamp);
            }

            _mountedModel.transform.localPosition = pos;
            _mountedModel.transform.localRotation = rot;
        }

        /// <summary>
        /// Runs after the controller has placed the camera and the animator has posed the rig: snaps the
        /// viewmodel so its authored camera socket lands exactly on the player camera. Because the socket
        /// rides the animated head bone, the arms+weapon are framed precisely as the pack intended and the
        /// procedural head motion carries through as viewmodel sway.
        /// </summary>
        private void LateUpdate()
        {
            if (_hidden || _playerCamera == null || _cameraSocket == null) return;

            // Socket's transform relative to this viewmodel root (depends only on the posed bone chain).
            Matrix4x4 socketRelative = transform.worldToLocalMatrix * _cameraSocket.localToWorldMatrix;
            // Place the root so socket == camera, then apply the fine-tune offset in camera space.
            Matrix4x4 camMatrix = Matrix4x4.TRS(
                _playerCamera.TransformPoint(_aimOffset), _playerCamera.rotation, Vector3.one);
            Matrix4x4 target = camMatrix * socketRelative.inverse;
            transform.SetPositionAndRotation(target.GetColumn(3), target.rotation);
        }

        private void OnFired()
        {
            // A melee swing isn't a gunshot — thrust the mounted blade instead of playing the gun fire kick.
            if (_weapon != null && _weapon.IsMelee)
            {
                if (_mountedModel != null) StartCoroutine(MeleeStab(_mountedModel));
                return;
            }
            _mountKick = 1f; // visible recoil for a mounted (non-rigged) gun like the MP7
            if (_muzzleFlash != null || _muzzleLight != null)
            {
                if (_flashRoutine != null) StopCoroutine(_flashRoutine);
                _flashRoutine = StartCoroutine(FlashMuzzle());
            }
            if (_armsAnimator != null && _layerOverlay >= 0)
                _armsAnimator.CrossFade("Fire", _fireFade, _layerOverlay, 0f);
            if (_weaponAnimator != null && _mountedModel == null)
                _weaponAnimator.Play("Fire", 0, 0f);
        }

        /// <summary>A quick forward stab of the mounted melee model, returning to its mounted rest pose.</summary>
        private System.Collections.IEnumerator MeleeStab(GameObject model)
        {
            Transform t = model.transform;
            const float dur = 0.18f;
            _meleeStabbing = true; // PoseMountedModel yields the transform to us during the swing
            for (float e = 0f; e < dur; e += Time.deltaTime)
            {
                if (model == null || _mountedModel != model) { _meleeStabbing = false; yield break; }
                float p = Mathf.Sin(Mathf.Clamp01(e / dur) * Mathf.PI); // 0 → 1 → 0
                t.localPosition = _mountedBaseLocalPos + new Vector3(0f, -0.02f, 0.12f) * p;
                t.localRotation = _mountedBaseLocalRot * Quaternion.Euler(38f * p, 0f, 0f);
                yield return null;
            }
            if (model != null && _mountedModel == model)
            {
                t.localPosition = _mountedBaseLocalPos;
                t.localRotation = _mountedBaseLocalRot;
            }
            _meleeStabbing = false;
        }

        private void OnReloadStarted()
        {
            bool hasAmmo = _weapon != null && _weapon.Magazine > 0;
            string state = hasAmmo ? "Reload" : "Reload Empty";
            if (_armsAnimator != null && _layerActions >= 0)
                _armsAnimator.Play(state, _layerActions, 0f);
            if (_weaponAnimator != null && _mountedModel == null)
                _weaponAnimator.Play(state, 0, 0f);
        }
    }
}
