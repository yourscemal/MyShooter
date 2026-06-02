using UnityEngine;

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

        /// <summary>
        /// When true (squads battle-royale), a would-be-lethal hit on a combatant that still has a living
        /// squadmate knocks them into a revivable <em>downed</em> state instead of killing them. Off in
        /// solo / team-deathmatch modes (a lethal hit just kills). Set by the mode manager in <c>Start</c>.
        /// </summary>
        public static bool AllowDownState = false;

        // --- Battle-royale safe zone (published by the storm so AI can rotate to safety without an AI→Game
        // dependency). The player isn't a prefab and AI is foundation-level, so this static is the clean bus. ---

        /// <summary>True when a battle-royale storm is active (the safe-zone fields below are meaningful).</summary>
        public static bool StormActive = false;
        /// <summary>Centre of the current safe circle (XZ).</summary>
        public static Vector3 SafeZoneCenter = Vector3.zero;
        /// <summary>Radius of the current safe circle.</summary>
        public static float SafeZoneRadius = 0f;

        /// <summary>Horizontal distance from <paramref name="pos"/> to the safe-zone centre.</summary>
        public static float DistanceToZoneCenter(Vector3 pos)
        {
            float dx = pos.x - SafeZoneCenter.x, dz = pos.z - SafeZoneCenter.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>True if <paramref name="pos"/> is outside the safe circle by more than <paramref name="margin"/>.</summary>
        public static bool IsOutsideSafeZone(Vector3 pos, float margin = 0f) =>
            StormActive && DistanceToZoneCenter(pos) > SafeZoneRadius - margin;

        // Statics persist across play sessions when domain reload is disabled — clear the storm flag on every
        // play start so non-battle-royale scenes don't inherit a stale safe zone from a previous BR match.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTransientState()
        {
            StormActive = false;
            AllowDownState = false;
        }
    }
}
