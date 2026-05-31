namespace MyShooter.Audio
{
    /// <summary>
    /// Acoustic surface categories used to pick footstep/impact variants. Lives in the foundation-level
    /// <c>MyShooter.Audio</c> assembly so both level geometry (which tags surfaces) and the player audio
    /// (which reads them) can share the type without an upward dependency.
    /// </summary>
    public enum SurfaceType
    {
        /// <summary>Default hard floor — dull, mid thud. Used when nothing more specific is tagged.</summary>
        Concrete = 0,
        /// <summary>Metal plating — brighter, ringing step.</summary>
        Metal = 1,
        /// <summary>Wood — hollow, woody knock.</summary>
        Wood = 2,
        /// <summary>Dirt / grass — soft, damped scuff.</summary>
        Dirt = 3,
    }
}
