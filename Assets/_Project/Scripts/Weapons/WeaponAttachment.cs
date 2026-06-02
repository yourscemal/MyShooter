using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>Which slot an attachment occupies (one per slot per weapon).</summary>
    public enum AttachmentSlot
    {
        Optic,
        Magazine,
        Barrel,
        Grip,
    }

    /// <summary>
    /// A weapon attachment (red-dot, extended mag, compensator, grip…): a data-only
    /// <see cref="ScriptableObject"/> of stat multipliers that the runtime <see cref="Weapon"/> folds into
    /// its effective stats. One attachment per <see cref="AttachmentSlot"/> can be equipped at a time.
    /// </summary>
    [CreateAssetMenu(menuName = "MyShooter/Weapon Attachment", fileName = "Attachment")]
    public class WeaponAttachment : ScriptableObject
    {
        public string DisplayName = "Attachment";
        public AttachmentSlot Slot = AttachmentSlot.Optic;
        public Rarity Rarity = Rarity.Uncommon;

        [Header("Stat multipliers (1 = no change)")]
        public float DamageMultiplier = 1f;
        public float FireRateMultiplier = 1f;
        [Tooltip("Lower = tighter hip spread.")]
        public float SpreadMultiplier = 1f;
        [Tooltip("Lower = less recoil.")]
        public float RecoilMultiplier = 1f;
        [Tooltip("Higher = faster aim-down-sights.")]
        public float AdsSpeedMultiplier = 1f;
        [Tooltip("Higher = bigger magazine.")]
        public float MagazineMultiplier = 1f;
    }
}
