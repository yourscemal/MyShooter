using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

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
            RefreshWeaponVisual();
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
            if (_loadout == null) return;
            MyShooter.Weapons.WeaponConfig cfg = _loadout.ActiveConfig;
            // Use the pack's rigged weapon mesh only for the AR it was authored for AND only when that config
            // opts in. A config with its own art (e.g. the MP7, UseRiggedFpArms=false) mounts its Model in the
            // still-animated hands instead, so the realistic weapon shows in first person too.
            bool useRigged = cfg == null || (cfg == _riggedConfig && cfg.UseRiggedFpArms);

            if (_riggedWeaponRenderers != null)
                foreach (var r in _riggedWeaponRenderers)
                    if (r != null) r.enabled = useRigged;

            if (_mountedModel != null) { Destroy(_mountedModel); _mountedModel = null; }
            if (useRigged) return;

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

            float movement = _controller != null ? Mathf.Clamp01(_controller.NormalizedSpeed) : 0f;
            bool sprinting = _controller != null && _controller.IsSprinting && movement > 0.1f;
            bool aiming = _input != null && _input.AimHeld && !sprinting;
            float aimAlpha = aiming ? 1f : 0f;

            _armsAnimator.SetFloat(MovementHash, movement, _movementDamp, dt);
            _armsAnimator.SetFloat(AimingHash, aimAlpha, _aimDamp, dt);
            _armsAnimator.SetBool(AimHash, aiming);
            _armsAnimator.SetBool(RunningHash, sprinting);

            if (_weaponAnimator != null)
            {
                _weaponAnimator.SetFloat(AimingHash, aimAlpha, _aimDamp, dt);
                _weaponAnimator.SetBool(ReloadingHash, _weapon != null && _weapon.IsReloading);
            }
        }

        /// <summary>
        /// Runs after the controller has placed the camera and the animator has posed the rig: snaps the
        /// viewmodel so its authored camera socket lands exactly on the player camera. Because the socket
        /// rides the animated head bone, the arms+weapon are framed precisely as the pack intended and the
        /// procedural head motion carries through as viewmodel sway.
        /// </summary>
        private void LateUpdate()
        {
            if (_playerCamera == null || _cameraSocket == null) return;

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
            if (_armsAnimator != null && _layerOverlay >= 0)
                _armsAnimator.CrossFade("Fire", _fireFade, _layerOverlay, 0f);
            if (_weaponAnimator != null)
                _weaponAnimator.Play("Fire", 0, 0f);
        }

        /// <summary>A quick forward stab of the mounted melee model, returning to its mounted rest pose.</summary>
        private System.Collections.IEnumerator MeleeStab(GameObject model)
        {
            Transform t = model.transform;
            const float dur = 0.18f;
            for (float e = 0f; e < dur; e += Time.deltaTime)
            {
                if (model == null || _mountedModel != model) yield break;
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
        }

        private void OnReloadStarted()
        {
            bool hasAmmo = _weapon != null && _weapon.Magazine > 0;
            string state = hasAmmo ? "Reload" : "Reload Empty";
            if (_armsAnimator != null && _layerActions >= 0)
                _armsAnimator.Play(state, _layerActions, 0f);
            if (_weaponAnimator != null)
                _weaponAnimator.Play(state, 0, 0f);
        }
    }
}
