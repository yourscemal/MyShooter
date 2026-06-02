using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>What a consumable restores when used.</summary>
    public enum ConsumableType
    {
        Heal,
        Armor,
    }

    /// <summary>
    /// A usable healing/armour item (bandage, med-kit, armour plate): a data-only
    /// <see cref="ScriptableObject"/> the player carries in their inventory and applies over a short use time.
    /// </summary>
    [CreateAssetMenu(menuName = "MyShooter/Consumable", fileName = "Consumable")]
    public class ConsumableConfig : ScriptableObject
    {
        public string DisplayName = "Med-Kit";
        public ConsumableType Type = ConsumableType.Heal;
        [Tooltip("Health or armour points restored per use.")]
        public float Amount = 50f;
        [Tooltip("Seconds the use animation/channel takes before it applies.")]
        public float UseSeconds = 2f;
        [Tooltip("How many are granted by one ground pickup of this item.")]
        public int PickupCount = 1;
        public Rarity Rarity = Rarity.Common;
        public Color Color = new(0.9f, 0.5f, 0.5f);
    }
}
