using UnityEngine;

namespace MyShooter.Weapons
{
    /// <summary>Loot quality tier — drives pickup glow, HUD colour, and which loot a tier spawns.</summary>
    public enum Rarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary,
    }

    /// <summary>Shared colour + label lookup for <see cref="Rarity"/> (the genre-standard palette).</summary>
    public static class RarityPalette
    {
        public static Color Of(Rarity r) => r switch
        {
            Rarity.Common => new Color(0.72f, 0.74f, 0.78f),     // grey
            Rarity.Uncommon => new Color(0.45f, 0.85f, 0.4f),    // green
            Rarity.Rare => new Color(0.3f, 0.6f, 1f),            // blue
            Rarity.Epic => new Color(0.7f, 0.4f, 0.95f),         // purple
            Rarity.Legendary => new Color(1f, 0.7f, 0.2f),       // gold
            _ => Color.white,
        };

        /// <summary>Hex (no '#') for rich-text HUD tags.</summary>
        public static string Hex(Rarity r) => ColorUtility.ToHtmlStringRGB(Of(r));
    }
}
