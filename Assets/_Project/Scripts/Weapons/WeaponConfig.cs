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

        /// <summary>Minimum seconds between two shots, derived from <see cref="FireRate"/>.</summary>
        public float SecondsBetweenShots => FireRate > 0f ? 60f / FireRate : 0f;
    }
}
