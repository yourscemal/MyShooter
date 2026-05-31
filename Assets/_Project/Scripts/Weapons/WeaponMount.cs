using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>
    /// Mounts a <see cref="WeaponConfig.Model"/> mesh onto a character's hand socket so the rig actually
    /// holds the weapon (instead of gripping empty air). Reusable across the player's third-person body,
    /// the first-person viewmodel, and AI bots — all of which share the Soldier rig — so weapon visuals
    /// stay data-driven: swap the model on the <see cref="WeaponConfig"/> and every holder updates.
    ///
    /// The socket defaults to the Mixamo right-hand bone (<c>mixamorig:RightHand</c>) found under this
    /// object, but can be assigned explicitly. The mounted model is offset by the config's grip transform
    /// so designers can line the grip up with the hand without editing the source mesh.
    /// </summary>
    public class WeaponMount : MonoBehaviour
    {
        [Tooltip("Hand bone the weapon parents to. Auto-resolved to the Mixamo right hand if left empty.")]
        [SerializeField] private Transform _socket;
        [Tooltip("Weapon to mount. If null, the mount stays empty until SetWeapon is called.")]
        [SerializeField] private WeaponConfig _config;
        [Tooltip("Right-hand bone name to search for when no socket is assigned.")]
        [SerializeField] private string _handBoneName = "mixamorig:RightHand";

        private GameObject _instance;
        private WeaponConfig _mounted;

        /// <summary>World-space muzzle tip of the mounted model (origin for flashes / tracers).</summary>
        public Vector3 MuzzleWorldPosition =>
            _instance != null ? _instance.transform.TransformPoint(_config.MuzzleLocalPosition) : transform.position;

        /// <summary>The instantiated model's transform, or null if nothing is mounted.</summary>
        public Transform MountedModel => _instance != null ? _instance.transform : null;

        private void Awake()
        {
            if (_socket == null)
                _socket = FindSocket();
            if (_config != null)
                Mount(_config);
        }

        /// <summary>Swaps the mounted weapon at runtime (e.g. loadout change).</summary>
        public void SetWeapon(WeaponConfig config)
        {
            if (config == _mounted)
                return;
            Mount(config);
        }

        private void Mount(WeaponConfig config)
        {
            if (_instance != null)
                Destroy(_instance);
            _instance = null;
            _mounted = config;
            _config = config;

            if (config == null || config.Model == null || _socket == null)
                return;

            _instance = Instantiate(config.Model, _socket, false);
            _instance.name = config.Model.name;
            _instance.transform.localPosition = config.GripPositionOffset;
            _instance.transform.localRotation = Quaternion.Euler(config.GripEulerOffset);
            _instance.transform.localScale = Vector3.one * config.ModelScale;

            // Match the host body's visibility so the weapon hides exactly when the body does. The local
            // player's third-person body is rendered shadows-only (the player sees the first-person
            // viewmodel instead), so its mounted weapon must not draw into the player's own camera —
            // otherwise it shows up as a second gun when the camera dips (e.g. during a slide). Bots render
            // their body normally, so their mounted weapon stays visible.
            Renderer hostBody = FindHostBodyRenderer();
            if (hostBody != null)
            {
                var shadowMode = hostBody.shadowCastingMode;
                foreach (var r in _instance.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = shadowMode;
            }
        }

        /// <summary>The host character's own body (skinned) renderer, excluding the mounted weapon.</summary>
        private Renderer FindHostBodyRenderer()
        {
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (_instance == null || !r.transform.IsChildOf(_instance.transform))
                    return r;
            return null;
        }

        private Transform FindSocket()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == _handBoneName)
                    return t;
            }
            return transform;
        }
    }
}
