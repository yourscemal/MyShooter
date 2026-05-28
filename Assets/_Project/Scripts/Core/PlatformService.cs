using UnityEngine;
using UnityEngine.InputSystem;

namespace MyShooter.Core
{
    /// <summary>
    /// Central, platform-agnostic queries about the device the game is running on.
    /// Keeps device branching out of gameplay code so the rest of the project can ask
    /// simple questions ("should I show touch controls?") without sprinkling #if everywhere.
    /// </summary>
    public static class PlatformService
    {
        /// <summary>
        /// Editor-only override so the on-screen touch controls can be exercised on desktop
        /// (e.g. while using the Device Simulator). Ignored in player builds.
        /// </summary>
        public static bool ForceTouchControls;

        /// <summary>True when a touchscreen is currently connected.</summary>
        public static bool HasTouchscreen => Touchscreen.current != null;

        /// <summary>True on phones/tablets.</summary>
        public static bool IsMobilePlatform => Application.isMobilePlatform;

        /// <summary>
        /// Whether the on-screen virtual controls (joystick / look pad / buttons) should be shown.
        /// True on mobile platforms, or on any device that has a touchscreen but no mouse/gamepad.
        /// </summary>
        public static bool ShouldUseTouchControls
        {
            get
            {
                if (ForceTouchControls)
                    return true;
                if (Application.isMobilePlatform)
                    return true;
                return Touchscreen.current != null && Mouse.current == null && Gamepad.current == null;
            }
        }
    }
}
