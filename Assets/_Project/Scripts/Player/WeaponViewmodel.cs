using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// A placeholder first-person weapon viewmodel built from primitives and parented to the camera.
    /// Animates between a hip pose and an aim-down-sights pose, and kicks back on each shot. This is a
    /// stand-in for a proper animated arms+weapon model (Phase 3); it lives on the same object as the
    /// <see cref="Weapon"/> so the muzzle moves with it.
    /// </summary>
    public class WeaponViewmodel : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [SerializeField] private Weapon _weapon;

        [Header("Poses (local space)")]
        [Tooltip("Position when aiming down sights. Hip pose is taken from the object's start position.")]
        [SerializeField] private Vector3 _adsLocalPosition = new(0f, -0.075f, 0.34f);
        [SerializeField] private float _poseSpeed = 14f;

        [Header("Recoil kick")]
        [SerializeField] private float _kickDistance = 0.06f;
        [SerializeField] private float _kickRecovery = 12f;

        private Vector3 _hipLocalPosition;
        private float _kick;

        private void Awake()
        {
            _hipLocalPosition = transform.localPosition;
            BuildGun();
        }

        private void OnEnable()
        {
            if (_weapon != null)
                _weapon.Fired += OnFired;
        }

        private void OnDisable()
        {
            if (_weapon != null)
                _weapon.Fired -= OnFired;
        }

        private void OnFired() => _kick = _kickDistance;

        private void Update()
        {
            bool aiming = _input != null && _input.AimHeld;
            Vector3 target = aiming ? _adsLocalPosition : _hipLocalPosition;
            target += Vector3.back * _kick; // pull toward the player on fire

            transform.localPosition = Vector3.Lerp(transform.localPosition, target, _poseSpeed * Time.deltaTime);
            _kick = Mathf.MoveTowards(_kick, 0f, _kickRecovery * Time.deltaTime);
        }

        private void BuildGun()
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.14f, 1f));

            AddPart(material, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.06f, 0.08f, 0.28f));
            AddPart(material, "Barrel", new Vector3(0f, 0.012f, 0.24f), new Vector3(0.03f, 0.03f, 0.22f));
            AddPart(material, "Grip", new Vector3(0f, -0.09f, -0.06f), new Vector3(0.05f, 0.12f, 0.06f));
            AddPart(material, "Magazine", new Vector3(0f, -0.08f, 0.06f), new Vector3(0.04f, 0.1f, 0.05f));
        }

        private void AddPart(Material material, string name, Vector3 localPos, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            var col = part.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
