using System.Collections;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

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

        private Light _muzzleLight;
        private Transform _muzzleFlash;
        private Coroutine _flashRoutine;

        private void Awake()
        {
            _hipLocalPosition = transform.localPosition;
            BuildGun();
            BuildMuzzleFlash();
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

        private void OnFired()
        {
            _kick = _kickDistance;
            if (_flashRoutine != null)
                StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(MuzzleFlash());
        }

        private IEnumerator MuzzleFlash()
        {
            if (_muzzleFlash != null)
            {
                _muzzleFlash.gameObject.SetActive(true);
                _muzzleFlash.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                _muzzleFlash.localScale = Vector3.one * Random.Range(0.16f, 0.24f);
            }
            if (_muzzleLight != null)
                _muzzleLight.enabled = true;

            yield return new WaitForSeconds(0.045f);

            if (_muzzleFlash != null)
                _muzzleFlash.gameObject.SetActive(false);
            if (_muzzleLight != null)
                _muzzleLight.enabled = false;
        }

        private void BuildMuzzleFlash()
        {
            var tip = new Vector3(0f, 0.012f, 0.36f); // end of the barrel

            var flashGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flashGo.name = "MuzzleFlash";
            var col = flashGo.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            flashGo.transform.SetParent(transform, false);
            flashGo.transform.localPosition = tip;
            flashGo.transform.localScale = Vector3.one * 0.2f;
            var mr = flashGo.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.45f, 1f));
            mat.color = new Color(1f, 0.85f, 0.45f, 1f);
            mr.sharedMaterial = mat;
            _muzzleFlash = flashGo.transform;
            flashGo.SetActive(false);

            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = tip;
            _muzzleLight = lightGo.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.color = new Color(1f, 0.8f, 0.4f);
            _muzzleLight.range = 6f;
            _muzzleLight.intensity = 3f;
            _muzzleLight.enabled = false;
        }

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

            BuildArms();
        }

        /// <summary>
        /// Adds placeholder first-person arms so the player sees hands holding the weapon: a rear hand on
        /// the grip and a forward hand supporting the barrel, each with a forearm angled back toward the
        /// camera. Primitive stand-ins for a rigged arms mesh (Phase 3) — they share the viewmodel transform
        /// so they kick and swing to ADS with the gun.
        /// </summary>
        private void BuildArms()
        {
            var skin = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (skin.HasProperty("_BaseColor"))
                skin.SetColor("_BaseColor", new Color(0.62f, 0.46f, 0.36f, 1f)); // neutral skin tone
            if (skin.HasProperty("_Smoothness"))
                skin.SetFloat("_Smoothness", 0.2f);

            // Rear hand + forearm on the grip (comes in from lower-right).
            AddArmPart(skin, "RearHand", new Vector3(0.02f, -0.085f, -0.05f),
                new Vector3(0.05f, 0.05f, 0.09f), Quaternion.identity);
            AddArmPart(skin, "RearForearm", new Vector3(0.07f, -0.16f, -0.16f),
                new Vector3(0.05f, 0.05f, 0.22f), Quaternion.Euler(-35f, 18f, 0f));

            // Forward support hand + forearm under the barrel (comes in from lower-left).
            AddArmPart(skin, "FrontHand", new Vector3(-0.01f, -0.03f, 0.16f),
                new Vector3(0.05f, 0.05f, 0.08f), Quaternion.identity);
            AddArmPart(skin, "FrontForearm", new Vector3(-0.08f, -0.12f, 0.04f),
                new Vector3(0.05f, 0.05f, 0.24f), Quaternion.Euler(-28f, -28f, 0f));
        }

        private void AddArmPart(Material material, string name, Vector3 localPos, Vector3 scale, Quaternion localRot)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            var col = part.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = localRot;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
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
