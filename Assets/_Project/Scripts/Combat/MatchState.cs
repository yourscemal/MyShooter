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
    }
}
