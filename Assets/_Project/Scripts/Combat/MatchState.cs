namespace MyShooter.Combat
{
    /// <summary>
    /// A tiny global gate so weapons and AI can hold fire while a round isn't live (during the start
    /// countdown and after the match ends). Lives in Combat (foundation) so both the Player and AI
    /// assemblies can read it without depending on the match/Game assembly.
    /// </summary>
    public static class MatchState
    {
        /// <summary>True while the round is live and combatants are allowed to shoot.</summary>
        public static bool CombatEnabled = true;

        /// <summary>
        /// When false (team modes), damage between combatants on the same <see cref="Team"/> is ignored —
        /// you can't kill your own teammates. Battle-royale sets it true (free-for-all: everyone hostile).
        /// </summary>
        public static bool FriendlyFire = false;

        /// <summary>True while the in-game pause menu is open (gameplay look/fire is suppressed).</summary>
        public static bool Paused = false;
    }
}
