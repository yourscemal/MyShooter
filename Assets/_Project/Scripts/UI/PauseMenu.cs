using MyShooter.Core;
using MyShooter.Combat;
using MyShooter.GameInput;
using MyShooter.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// In-game pause overlay (Esc / gamepad Start): freezes the round (<see cref="Time.timeScale"/> 0 +
    /// <see cref="MatchState.Paused"/>), frees the cursor, and offers Resume / Settings / Quit-to-menu. The
    /// Settings sub-panel edits the same persistent <see cref="GameSettings"/> as the main menu (sensitivity,
    /// volume, graphics quality, FPS cap, invert-Y). Built at runtime — no prefab — and auto-spawned into any
    /// gameplay scene (one that has a tagged Player) by <see cref="Bootstrap"/>, alongside the <see cref="Minimap"/>.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private InputReader _input;
        private Font _font;
        private GameObject _root;
        private GameObject _mainPanel;
        private GameObject _settingsPanel;
        private bool _open;

        /// <summary>Spawns the gameplay overlay (pause menu + minimap) on every load of a scene that has a player.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (GameObject.FindGameObjectWithTag("Player") == null)
                    return; // front-end / non-gameplay scene
                var go = new GameObject("GameplayOverlay");
                go.AddComponent<PauseMenu>();
                go.AddComponent<Minimap>();
                go.AddComponent<DropHud>();
                go.AddComponent<FullMap>();
            };
        }

        private void Start()
        {
            var loadout = FindFirstObjectByType<PlayerLoadout>();
            _input = loadout != null ? loadout.Input : null;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);

            GameSettings.ApplyAtStartup(); // ensure graphics/FPS hold even if the scene was entered directly
            Build();
            ApplyOpen(false);
            if (_input != null) _input.MenuTogglePerformed += Toggle;
        }

        private void OnDestroy()
        {
            if (_input != null) _input.MenuTogglePerformed -= Toggle;
            if (_open) { Time.timeScale = 1f; MatchState.Paused = false; } // never leave the game frozen
        }

        private void Toggle()
        {
            if (_open && _settingsPanel.activeSelf) { ShowSettings(false); return; } // Esc backs out of Settings
            ApplyOpen(!_open);
        }

        private void ApplyOpen(bool open)
        {
            _open = open;
            _root.SetActive(open);
            ShowSettings(false);
            MatchState.Paused = open;
            Time.timeScale = open ? 0f : 1f;
            bool freeCursor = open || PlatformService.ShouldUseTouchControls;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;
        }

        private void ShowSettings(bool on)
        {
            _settingsPanel.SetActive(on);
            _mainPanel.SetActive(!on);
        }

        private void Quit()
        {
            Time.timeScale = 1f;
            MatchState.Paused = false;
            SceneManager.LoadScene("MainMenu");
        }

        // ---- construction ----------------------------------------------------------------

        private void Build()
        {
            // The pause buttons need an EventSystem; gameplay scenes may not ship one. Use the Input-System
            // UI module since the project runs new-input-only.
            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            var canvasGo = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // above the combat HUD (50)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvas.GetComponent<RectTransform>();

            _root = NewUi("Dim", root);
            var dim = AddImage(_root, new Color(0f, 0f, 0f, 0.72f));
            dim.raycastTarget = true;
            Stretch(dim.rectTransform);

            BuildMainPanel(_root.GetComponent<RectTransform>());
            BuildSettingsPanel(_root.GetComponent<RectTransform>());
        }

        private void BuildMainPanel(RectTransform parent)
        {
            _mainPanel = NewUi("PausePanel", parent);
            var rt = _mainPanel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(520f, 560f);

            Header(rt, "PAUSED", 64f);
            Button(rt, "RESUME", new Vector2(0f, 90f), () => ApplyOpen(false), true);
            Button(rt, "SETTINGS", new Vector2(0f, -20f), () => ShowSettings(true));
            Button(rt, "QUIT TO MENU", new Vector2(0f, -130f), Quit);
        }

        private void BuildSettingsPanel(RectTransform parent)
        {
            _settingsPanel = NewUi("PauseSettings", parent);
            var rt = _settingsPanel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(760f, 720f);
            AddImage(_settingsPanel, MenuStyle.Panel);

            Header(rt, "SETTINGS", 48f);
            Slider(rt, "Look Sensitivity", new Vector2(0f, 210f), 0.25f, 3f,
                GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v);
            Slider(rt, "Master Volume", new Vector2(0f, 120f), 0f, 1f,
                GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; });

            Text gfx = null;
            gfx = Selector(rt, "GRAPHICS", new Vector2(0f, 30f),
                () => { GameSettings.GraphicsQuality--; gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality]; GameSettings.ApplyGraphics(); },
                () => { GameSettings.GraphicsQuality++; gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality]; GameSettings.ApplyGraphics(); });
            gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality];

            Text fps = null;
            fps = Selector(rt, "MAX FPS", new Vector2(0f, -60f),
                () => { GameSettings.FpsIndex = (GameSettings.FpsIndex + GameSettings.FpsOptions.Length - 1) % GameSettings.FpsOptions.Length; fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex]; GameSettings.ApplyGraphics(); },
                () => { GameSettings.FpsIndex = (GameSettings.FpsIndex + 1) % GameSettings.FpsOptions.Length; fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex]; GameSettings.ApplyGraphics(); });
            fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex];

            Toggle(rt, "Invert Look Y", new Vector2(0f, -150f), GameSettings.InvertY, v => GameSettings.InvertY = v);
            Button(rt, "BACK", new Vector2(0f, -270f), () => { GameSettings.Apply(); ShowSettings(false); });
        }

        // ---- compact uGUI builders -------------------------------------------------------

        private void Header(RectTransform parent, string label, float size)
        {
            var t = Text(parent, label, (int)size, FontStyle.Bold, MenuStyle.Accent);
            Anchor(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(640f, 70f));
            t.alignment = TextAnchor.MiddleCenter;
        }

        private void Button(RectTransform parent, string label, Vector2 pos, System.Action onClick, bool primary = false)
        {
            var go = NewUi(label, parent);
            var img = AddImage(go, primary ? MenuStyle.Accent : MenuStyle.ButtonIdle);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(420f, 84f);
            rt.anchoredPosition = pos;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            var t = Text(rt, label, 34, FontStyle.Bold, primary ? Color.black : MenuStyle.Text);
            Stretch(t.rectTransform);
            t.alignment = TextAnchor.MiddleCenter;
        }

        private void Slider(RectTransform parent, string label, Vector2 pos, float min, float max, float value, System.Action<float> onChanged)
        {
            var row = NewUi(label, parent);
            var rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.sizeDelta = new Vector2(620f, 80f);
            rrt.anchoredPosition = pos;

            var cap = Text(rrt, label, 24, FontStyle.Normal, MenuStyle.Muted);
            Anchor(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(620f, 26f));
            cap.alignment = TextAnchor.MiddleCenter;

            var ctl = NewUi("Control", rrt);
            var crt = ctl.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(460f, 30f);
            crt.anchoredPosition = new Vector2(-40f, -16f);
            AddImage(ctl, new Color(0.22f, 0.24f, 0.28f, 1f)).rectTransform.sizeDelta = crt.sizeDelta;

            var fill = AddImage(NewUi("Fill", crt), MenuStyle.Accent);
            Stretch(fill.rectTransform);
            var handle = AddImage(NewUi("Handle", crt), Color.white);
            handle.rectTransform.sizeDelta = new Vector2(24f, 38f);

            var s = ctl.AddComponent<Slider>();
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max; s.value = value;
            var readout = Text(rrt, value.ToString("0.00"), 24, FontStyle.Bold, MenuStyle.Text);
            Anchor(readout.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, -16f), new Vector2(96f, 38f));
            readout.alignment = TextAnchor.MiddleRight;
            s.onValueChanged.AddListener(v => { readout.text = v.ToString("0.00"); onChanged(v); });
        }

        private Text Selector(RectTransform parent, string label, Vector2 pos, System.Action onLeft, System.Action onRight)
        {
            var row = NewUi(label, parent);
            var rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.sizeDelta = new Vector2(560f, 80f);
            rrt.anchoredPosition = pos;
            var cap = Text(rrt, label, 24, FontStyle.Normal, MenuStyle.Muted);
            Anchor(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(560f, 26f));
            cap.alignment = TextAnchor.MiddleCenter;
            Arrow(rrt, "<", new Vector2(-230f, -12f), onLeft);
            Arrow(rrt, ">", new Vector2(230f, -12f), onRight);
            var val = Text(rrt, "", 32, FontStyle.Bold, MenuStyle.Text);
            Anchor(val.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(360f, 50f));
            val.alignment = TextAnchor.MiddleCenter;
            return val;
        }

        private void Arrow(RectTransform parent, string glyph, Vector2 pos, System.Action onClick)
        {
            var go = NewUi("Arrow" + glyph, parent);
            var img = AddImage(go, MenuStyle.ButtonIdle);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(60f, 60f);
            rt.anchoredPosition = pos;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            var t = Text(rt, glyph, 36, FontStyle.Bold, MenuStyle.Accent);
            Stretch(t.rectTransform);
            t.alignment = TextAnchor.MiddleCenter;
        }

        private void Toggle(RectTransform parent, string label, Vector2 pos, bool value, System.Action<bool> onChanged)
        {
            var row = NewUi(label, parent);
            var rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.sizeDelta = new Vector2(620f, 64f);
            rrt.anchoredPosition = pos;
            var cap = Text(rrt, label, 28, FontStyle.Normal, MenuStyle.Text);
            Anchor(cap.rectTransform, new Vector2(0f, 0.5f), new Vector2(180f, 0f), new Vector2(320f, 48f));
            cap.alignment = TextAnchor.MiddleLeft;
            var box = NewUi("Box", rrt);
            var boxImg = AddImage(box, new Color(0.22f, 0.24f, 0.28f, 1f));
            var brt = boxImg.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 0.5f);
            brt.sizeDelta = new Vector2(46f, 46f);
            brt.anchoredPosition = new Vector2(-170f, 0f);
            var check = AddImage(NewUi("Check", brt), MenuStyle.Accent);
            Stretch(check.rectTransform, 8f);
            var tg = box.AddComponent<Toggle>();
            tg.targetGraphic = boxImg; tg.graphic = check; tg.isOn = value;
            tg.onValueChanged.AddListener(v => onChanged(v));
        }

        // ---- low-level helpers -----------------------------------------------------------

        private static GameObject NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image AddImage(GameObject go, Color color)
        {
            var img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private Text Text(Transform parent, string content, int size, FontStyle style, Color color)
        {
            var go = NewUi("Text", parent);
            var t = go.AddComponent<Text>();
            t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = style; t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding); rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.sizeDelta = size; rt.anchoredPosition = anchoredPos;
        }
    }
}
