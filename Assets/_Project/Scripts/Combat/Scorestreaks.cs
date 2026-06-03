using System;
using UnityEngine;

namespace MyShooter.Combat
{
    /// <summary>
    /// Shared scorestreak state that crosses assembly boundaries. The Player-side controller owns the logic
    /// and pushes its display state here; the UI (minimap, streak HUD) reads it — neither references the
    /// other, matching the one-directional assembly graph. Reset at play start like <see cref="MatchState"/>.
    /// </summary>
    public static class Scorestreaks
    {
        // ---- UAV reveal (read by the minimap) --------------------------------------------
        /// <summary><see cref="Time.time"/> the active UAV sweep expires at (0 = none).</summary>
        public static float UavActiveUntil { get; private set; }

        /// <summary>True while a UAV is up — the radar reveals every enemy across the whole map.</summary>
        public static bool UavActive => Time.time < UavActiveUntil;

        /// <summary>Starts (or extends) a UAV sweep for <paramref name="seconds"/>.</summary>
        public static void ActivateUav(float seconds) =>
            UavActiveUntil = Mathf.Max(UavActiveUntil, Time.time + Mathf.Max(0f, seconds));

        // ---- HUD model (pushed by the player controller, read by the streak HUD) ----------
        /// <summary>Rewards banked and ready to fire.</summary>
        public static int ReadyCount { get; private set; }
        /// <summary>Name of the next reward that would fire (null if none).</summary>
        public static string NextReadyName { get; private set; }
        /// <summary>Name of the next streak still being worked toward (null if all earned this life).</summary>
        public static string GoalName { get; private set; }
        /// <summary>Current streak progress toward <see cref="GoalName"/>.</summary>
        public static int GoalHave { get; private set; }
        /// <summary>Streak kills needed for <see cref="GoalName"/>.</summary>
        public static int GoalNeed { get; private set; }

        /// <summary>Raised when the banked rewards / progress change (HUD refresh).</summary>
        public static event Action Changed;
        /// <summary>Raised with a short banner string (earned / fired / denied).</summary>
        public static event Action<string> Announced;

        /// <summary>Pushed by the player controller whenever its state changes.</summary>
        public static void PushState(int readyCount, string nextReady, string goalName, int goalHave, int goalNeed)
        {
            ReadyCount = readyCount;
            NextReadyName = nextReady;
            GoalName = goalName;
            GoalHave = goalHave;
            GoalNeed = goalNeed;
            Changed?.Invoke();
        }

        /// <summary>Fires a short banner message to the HUD.</summary>
        public static void Announce(string message) => Announced?.Invoke(message);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            UavActiveUntil = 0f;
            ReadyCount = 0;
            NextReadyName = null;
            GoalName = null;
            GoalHave = GoalNeed = 0;
            Changed = null;
            Announced = null;
        }
    }
}
