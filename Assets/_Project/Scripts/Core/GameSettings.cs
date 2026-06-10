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
        private const string QualityKey = "settings.graphicsQuality";
        private const string FpsKey = "settings.targetFps";
        private const string PlatformDefaultsKey = "settings.platformDefaultsApplied";
        private const string NameKey = "profile.playerName";
        private const string WeaponKey = "loadout.primaryWeapon";
        private const string SkinKey = "profile.operatorSkin";
        private const string AttachmentsKeyPrefix = "loadout.attachments."; // + weapon asset name

        /// <summary>Selectable frame-rate caps. 0 = uncapped (the device decides).</summary>
        public static readonly int[] FpsOptions = { 30, 60, 120, 0 };

        /// <summary>Human labels for <see cref="FpsOptions"/> (index-aligned).</summary>
        public static readonly string[] FpsLabels = { "30 FPS", "60 FPS", "120 FPS", "Unlimited" };

        /// <summary>Graphics-fidelity presets (index-aligned with the levels applied in <see cref="ApplyGraphics"/>).</summary>
        public static readonly string[] GraphicsLabels = { "Performance", "Balanced", "Max" };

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
            get => PlayerPrefs.GetString(ModeKey, "Battle Royale");
            set => PlayerPrefs.SetString(ModeKey, value);
        }

        /// <summary>
        /// The player's display name (shown on the front-end and, later, the scoreboard / kill feed). Defaults
        /// to a stable random "Operator####" on first launch so the profile is never blank.
        /// </summary>
        public static string PlayerName
        {
            get
            {
                string n = PlayerPrefs.GetString(NameKey, "");
                if (string.IsNullOrWhiteSpace(n))
                {
                    n = "Operator" + Random.Range(100, 999);
                    PlayerPrefs.SetString(NameKey, n);
                }
                return n;
            }
            set => PlayerPrefs.SetString(NameKey, string.IsNullOrWhiteSpace(value)
                ? "Operator" + Random.Range(100, 999)
                : value.Trim());
        }

        /// <summary>
        /// The starting primary weapon chosen in the Loadout screen (a <c>WeaponConfig</c> asset name, e.g.
        /// "MP7"). Read by the player loadout at spawn in non-battle-royale modes (BR is scavenge-only).
        /// Empty = use the scene/player's authored default.
        /// </summary>
        public static string SelectedWeapon
        {
            get => PlayerPrefs.GetString(WeaponKey, "MP7");
            set => PlayerPrefs.SetString(WeaponKey, value ?? "");
        }

        /// <summary>Index into <see cref="OperatorSkins.All"/> — the player's chosen appearance.</summary>
        public static int OperatorSkin
        {
            get => OperatorSkins.ClampIndex(PlayerPrefs.GetInt(SkinKey, 0));
            set => PlayerPrefs.SetInt(SkinKey, OperatorSkins.ClampIndex(value));
        }

        /// <summary>
        /// Attachment display-names fitted to <paramref name="weapon"/> in the Loadout screen (one per slot;
        /// empty array = bare weapon). Stored as names so Core stays free of Weapons types — callers resolve
        /// them through the attachment catalog. Applied to starting weapons at spawn (BR stays scavenge-only).
        /// </summary>
        public static string[] GetWeaponAttachments(string weapon)
        {
            if (string.IsNullOrEmpty(weapon)) return System.Array.Empty<string>();
            string raw = PlayerPrefs.GetString(AttachmentsKeyPrefix + weapon, "");
            return string.IsNullOrEmpty(raw) ? System.Array.Empty<string>() : raw.Split('|');
        }

        /// <summary>Persists the attachment names fitted to <paramref name="weapon"/> (see <see cref="GetWeaponAttachments"/>).</summary>
        public static void SetWeaponAttachments(string weapon, string[] names)
        {
            if (string.IsNullOrEmpty(weapon)) return;
            PlayerPrefs.SetString(AttachmentsKeyPrefix + weapon,
                names == null || names.Length == 0 ? "" : string.Join("|", names));
        }

        /// <summary>
        /// Graphics-fidelity preset (0 = Performance, 1 = Balanced, 2 = Max). Defaults to Max so the game
        /// looks its best out of the box. Drives global quality knobs in <see cref="ApplyGraphics"/> (works
        /// even though the project ships a single URP quality tier).
        /// </summary>
        public static int GraphicsQuality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, GraphicsLabels.Length - 1), 0, GraphicsLabels.Length - 1);
            set => PlayerPrefs.SetInt(QualityKey, Mathf.Clamp(value, 0, GraphicsLabels.Length - 1));
        }

        /// <summary>Index into <see cref="FpsOptions"/> for the chosen frame-rate cap (default 60 FPS).</summary>
        public static int FpsIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(FpsKey, 1), 0, FpsOptions.Length - 1);
            set => PlayerPrefs.SetInt(FpsKey, Mathf.Clamp(value, 0, FpsOptions.Length - 1));
        }

        /// <summary>Persists pending writes and applies global settings (audio, graphics, frame-rate).</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            ApplyGraphics();
            PlayerPrefs.Save();
        }

        /// <summary>Applies settings that must take effect at startup. Safe to call from any scene load.</summary>
        public static void ApplyAtStartup()
        {
            EnsurePlatformDefaults();
            AudioListener.volume = MasterVolume;
            ApplyGraphics();
        }

        /// <summary>
        /// On the very first launch, seeds graphics/frame-rate defaults to suit the platform: phones and
        /// tablets boot to <c>Performance</c> + 60 FPS (battery/thermal budget), desktop boots to <c>Max</c>.
        /// Runs once — afterwards the player's explicit choices win, so this never fights a user setting.
        /// </summary>
        public static void EnsurePlatformDefaults()
        {
            if (PlayerPrefs.GetInt(PlatformDefaultsKey, 0) != 0)
                return;

            if (Application.isMobilePlatform)
            {
                GraphicsQuality = 0;        // Performance
                FpsIndex = 1;               // 60 FPS
            }
            else
            {
                GraphicsQuality = GraphicsLabels.Length - 1; // Max
                FpsIndex = 1;                                // 60 FPS
            }

            PlayerPrefs.SetInt(PlatformDefaultsKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Applies the graphics preset (global quality knobs that work regardless of how many URP tiers
        /// exist) and the frame-rate cap. vSync is disabled so the cap actually holds.
        /// </summary>
        public static void ApplyGraphics()
        {
            switch (GraphicsQuality)
            {
                case 0: // Performance
                    QualitySettings.globalTextureMipmapLimit = 1;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                    QualitySettings.shadows = ShadowQuality.HardOnly;
                    QualitySettings.shadowResolution = ShadowResolution.Low;
                    QualitySettings.shadowDistance = 40f;
                    QualitySettings.lodBias = 0.7f;
                    break;
                case 1: // Balanced
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowResolution = ShadowResolution.High;
                    QualitySettings.shadowDistance = 90f;
                    QualitySettings.lodBias = 1f;
                    break;
                default: // Max
                    QualitySettings.globalTextureMipmapLimit = 0;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                    QualitySettings.shadowDistance = 160f;
                    QualitySettings.lodBias = 2f;
                    break;
            }

            QualitySettings.vSyncCount = 0; // otherwise vSync overrides the target frame rate
            Application.targetFrameRate = FpsOptions[FpsIndex] <= 0 ? -1 : FpsOptions[FpsIndex];
        }
    }
}
