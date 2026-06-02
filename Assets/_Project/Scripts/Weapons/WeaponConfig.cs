using UnityEngine;

namespace MyShooter.Weapons
{
    public enum FireMode
    {
        /// <summary>One shot per trigger pull.</summary>
        Semi,
        /// <summary>Fires continuously while held, gated by fire rate.</summary>
        Auto,
    }

    /// <summary>What kind of weapon this is — drives whether it shoots bullets or swings as a melee.</summary>
    public enum WeaponClass
    {
        /// <summary>A firearm: consumes ammo, fires a hitscan bullet with a tracer, can reload and aim.</summary>
        Ranged,
        /// <summary>A melee (e.g. knife): no ammo, no tracer, a short-reach swing on a cooldown.</summary>
        Melee,
    }

    /// <summary>
    /// Data-driven definition of a weapon. All tunables live here as a <see cref="ScriptableObject"/>
    /// so designers can create and balance weapons without touching code, and so a single config can
    /// be shared by many weapon instances. The runtime <see cref="Weapon"/> reads from this and holds
    /// only mutable state (current ammo, timers).
    /// </summary>
    [CreateAssetMenu(menuName = "MyShooter/Weapon Config", fileName = "WeaponConfig")]
    public class WeaponConfig : ScriptableObject
    {
        [Header("Identity")]
        public string DisplayName = "Rifle";
        [Tooltip("Ranged firearm vs. Melee. Melee weapons carry no ammo, fire no tracer, and swing at short reach.")]
        public WeaponClass Class = WeaponClass.Ranged;
        [Tooltip("Loot quality — colours the ground pickup glow and the HUD name.")]
        public Rarity Rarity = Rarity.Common;

        /// <summary>Convenience: true for melee weapons (knife). Drives ammo display, tracers, audio and pose.</summary>
        public bool IsMelee => Class == WeaponClass.Melee;

        [Header("Firing")]
        public FireMode FireMode = FireMode.Auto;
        public float Damage = 18f;
        [Tooltip("Rounds per minute.")]
        public float FireRate = 600f;
        public float Range = 250f;
        [Tooltip("Max bullet spread half-angle in degrees while firing from the hip.")]
        public float SpreadDegrees = 1.5f;
        [Tooltip("Spread multiplier while aiming down sights (lower = tighter).")]
        public float AdsSpreadMultiplier = 0.25f;
        [Tooltip("Physics layers the shot can hit.")]
        public LayerMask HitMask = ~0;

        [Header("Ammo")]
        public int MagazineSize = 30;
        public int ReserveAmmo = 120;
        public float ReloadTime = 2f;

        [Header("Aim Down Sights")]
        public float AdsFieldOfView = 50f;
        public float AdsTransitionSpeed = 14f;

        [Header("Recoil (degrees per shot)")]
        public float RecoilVertical = 1.1f;
        public float RecoilHorizontal = 0.35f;
        public float RecoilRecoverySpeed = 10f;

        [Header("Model")]
        [Tooltip("Weapon mesh prefab. Mounted into a character's right-hand socket for the world/third-person " +
                 "view, and reused (without arms) by the first-person viewmodel. Leave null to fall back to the " +
                 "primitive placeholder. The mesh should face +Z with its grip near the prefab origin.")]
        public GameObject Model;
        [Tooltip("Local position offset applied when mounting the model in the hand socket (fine-tunes grip).")]
        public Vector3 GripPositionOffset = Vector3.zero;
        [Tooltip("Local euler rotation offset applied when mounting the model in the hand socket.")]
        public Vector3 GripEulerOffset = Vector3.zero;
        [Tooltip("Uniform scale applied to the mounted model (use if the source FBX scale is off).")]
        public float ModelScale = 1f;
        [Tooltip("Muzzle tip in the model's local space — origin for muzzle flash and tracers.")]
        public Vector3 MuzzleLocalPosition = new(0f, 0f, 0.5f);

        // First-person mount: how a non-rigged weapon (anything other than the AR the arms are rigged for)
        // is framed on the first-person arms. The AR ignores these (it shows its own rigged mesh).
        [Header("First-Person Mounted Model")]
        [Tooltip("If true, the first-person rig shows its own authored rigged weapon mesh for this config. " +
                 "If false, the rig instead mounts this config's Model in the (still animated) hands — used " +
                 "when the weapon has its own art (e.g. the MP7) rather than the pack's rigged AR mesh.")]
        public bool UseRiggedFpArms = true;
        [Tooltip("Recenter the model's visual bounds onto the hand socket before applying the offset below, " +
                 "so off-pivot meshes still land in view instead of hanging off-screen.")]
        public bool FpRecenter = true;
        [Tooltip("Uniform scale for the model in first person (0 = fall back to ModelScale).")]
        public float FpModelScale = 0f;
        [Tooltip("Local position offset (relative to the FP weapon socket) after recentering — fine-tunes the grip.")]
        public Vector3 FpPositionOffset = Vector3.zero;
        [Tooltip("Local euler rotation offset for the mounted first-person model.")]
        public Vector3 FpEulerOffset = Vector3.zero;

        [Header("First-Person Hand IK")]
        [Tooltip("Weld the support (left) hand to this weapon's foregrip via Animation Rigging, so the hand " +
                 "tracks the gun frame-perfectly instead of floating in the rig's authored AR pose.")]
        public bool UseLeftHandIK = true;
        [Tooltip("Foregrip point for the left hand, as an offset from the model's mesh-bounds centre in the " +
                 "model's LOCAL units (z = toward the muzzle, y = up, x = right). Stable across spawn/pickup. " +
                 "Tune until the support hand sits on the handguard.")]
        public Vector3 LeftHandGripLocal = new(0f, -0.3f, 2.3f);

        [Header("First-Person View Pose (local to camera)")]
        [Tooltip("Resting hip-fire position of the viewmodel relative to the camera.")]
        public Vector3 HipLocalPosition = new(0.18f, -0.18f, 0.34f);
        [Tooltip("Resting hip-fire rotation (euler) of the viewmodel relative to the camera.")]
        public Vector3 HipLocalEuler = Vector3.zero;
        [Tooltip("Aim-down-sights position — should line the sights up with screen center.")]
        public Vector3 AdsLocalPosition = new(0f, -0.06f, 0.28f);
        [Tooltip("Aim-down-sights rotation (euler).")]
        public Vector3 AdsLocalEuler = Vector3.zero;

        /// <summary>Minimum seconds between two shots, derived from <see cref="FireRate"/>.</summary>
        public float SecondsBetweenShots => FireRate > 0f ? 60f / FireRate : 0f;
    }
}
