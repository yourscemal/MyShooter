using UnityEditor;
using UnityEditor.SceneManagement;

namespace MyShooter.EditorTools
{
    /// <summary>
    /// Editor-only convenience: pressing Play in the editor always boots from the first scene in
    /// Build Settings (MainMenu) instead of whatever scene happens to be open. This mirrors a real
    /// built player — where the game starts at build index 0 — so the map-select menu is never skipped
    /// during in-editor testing.
    ///
    /// <para>Unity resets <see cref="EditorSceneManager.playModeStartScene"/> on editor restart, so this
    /// re-applies it on every domain load via <see cref="InitializeOnLoadAttribute"/>. Toggle it from the
    /// <c>Tools/MyShooter/Play From Main Menu</c> menu if you want to iterate inside a map directly.</para>
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayFromMainMenu
    {
        private const string MenuPath = "Tools/MyShooter/Play From Main Menu";
        private const string PrefKey = "MyShooter.PlayFromMainMenu";

        static PlayFromMainMenu()
        {
            EditorApplication.delayCall += Apply;
        }

        private static void Apply()
        {
            EditorSceneManager.playModeStartScene = IsEnabled ? LoadFirstBuildScene() : null;
            Menu.SetChecked(MenuPath, IsEnabled);
        }

        private static bool IsEnabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        private static SceneAsset LoadFirstBuildScene()
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0)
                return null;
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0].path);
        }

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            IsEnabled = !IsEnabled;
            Apply();
        }
    }
}
