using UnityEngine;

namespace MyShooter.Core
{
    /// <summary>
    /// Persistent player settings and menu selections, backed by <see cref="PlayerPrefs"/> so they
    /// survive between sessions and across scene loads. Foundation-level (no game deps): gameplay reads
    /// these statically rather than wiring serialized references through the menu.
    ///
    /// <para>Settings are written by the main menu and consumed at startup: audio is applied globally via
    /// <see cref="AudioListener.volume"/>, look sensitivity and invert-Y are read by the player controller
    /// when it spawns. Map/mode selections are read by the gameplay bootstrap.</para>
    /// </summary>
    public static class GameSettings
    {
        private const string LookKey = "settings.lookSensitivity";
        private const string VolumeKey = "settings.masterVolume";
        private const string InvertKey = "settings.invertY";
        private const string SceneKey = "selection.scene";
        private const string ModeKey = "selection.mode";

        /// <summary>Look sensitivity multiplier (1 = the controller's authored default). Range ~0.25–3.</summary>
        public static float LookSensitivity
        {
            get => PlayerPrefs.GetFloat(LookKey, 1f);
            set => PlayerPrefs.SetFloat(LookKey, Mathf.Clamp(value, 0.1f, 5f));
        }

        /// <summary>Master volume, 0–1. Applied to <see cref="AudioListener.volume"/> via <see cref="Apply"/>.</summary>
        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 1f);
            set => PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
        }

        /// <summary>Invert the vertical look axis.</summary>
        public static bool InvertY
        {
            get => PlayerPrefs.GetInt(InvertKey, 0) != 0;
            set => PlayerPrefs.SetInt(InvertKey, value ? 1 : 0);
        }

        /// <summary>Scene name the menu's Play flow selected (e.g. "Playground", "Alley").</summary>
        public static string SelectedScene
        {
            get => PlayerPrefs.GetString(SceneKey, "Playground");
            set => PlayerPrefs.SetString(SceneKey, value);
        }

        /// <summary>Selected game mode label (e.g. "Team Deathmatch"). Reserved for future modes.</summary>
        public static string SelectedMode
        {
            get => PlayerPrefs.GetString(ModeKey, "Team Deathmatch");
            set => PlayerPrefs.SetString(ModeKey, value);
        }

        /// <summary>Persists pending writes and applies global settings (audio). Call after editing settings.</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            PlayerPrefs.Save();
        }

        /// <summary>Applies settings that must take effect at startup. Safe to call from any scene load.</summary>
        public static void ApplyAtStartup() => AudioListener.volume = MasterVolume;
    }
}
