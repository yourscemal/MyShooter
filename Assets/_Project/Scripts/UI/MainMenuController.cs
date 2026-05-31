using System;
using System.Collections.Generic;
using MyShooter.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Runtime-built main menu: a title banner plus three swappable panels — Main (Play / Settings /
    /// Quit), Play-select (map + mode → Start), and Settings (sensitivity / volume / invert-Y). Built in
    /// code rather than authored as a prefab to match the project's other UIs (<see cref="MobileControlsHUD"/>,
    /// <see cref="MatchHUD"/>) — no external asset dependencies, restyled in one place.
    ///
    /// <para>Selections and settings persist via <see cref="GameSettings"/>; Start loads the chosen scene.
    /// The chosen scenes must be present in Build Settings.</para>
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Serializable]
        private struct MapOption
        {
            public string DisplayName;
            public string SceneName;
        }

        [Header("Maps offered on the Play screen (scene must be in Build Settings)")]
        [SerializeField]
        private MapOption[] _maps =
        {
            new() { DisplayName = "Playground", SceneName = "Playground" },
            new() { DisplayName = "Alley", SceneName = "Alley" },
        };

        [Header("Game modes (cosmetic until more modes exist)")]
        [SerializeField] private string[] _modes = { "Team Deathmatch" };

        private static readonly Color Background = new(0.06f, 0.07f, 0.09f, 1f);
        private static readonly Color Accent = new(0.95f, 0.55f, 0.15f, 1f);
        private static readonly Color Panel = new(0.12f, 0.13f, 0.16f, 0.92f);
        private static readonly Color ButtonIdle = new(0.18f, 0.2f, 0.24f, 1f);
        private static readonly Color TextColor = new(0.92f, 0.93f, 0.95f, 1f);

        private Font _font;
        private GameObject _mainPanel;
        private GameObject _playPanel;
        private GameObject _settingsPanel;

        private int _mapIndex;
        private int _modeIndex;
        private Text _mapValueText;
        private Text _modeValueText;

        private void Start()
        {
            GameSettings.ApplyAtStartup();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
                _font = Font.CreateDynamicFontFromOSFont("Arial", 28);

            // Restore last map selection if it still exists.
            string lastScene = GameSettings.SelectedScene;
            for (int i = 0; i < _maps.Length; i++)
                if (_maps[i].SceneName == lastScene) _mapIndex = i;

            EnsureEventSystem();
            BuildUI();
            ShowPanel(_mainPanel);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("MainMenuCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvas.GetComponent<RectTransform>();

            // Full-screen background + title banner.
            Image bg = AddImage(NewUi("Background", root), Background);
            Stretch(bg.rectTransform);

            Text title = AddText(NewUi("Title", root), "MYSHOOTER", 96, FontStyle.Bold, Accent);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1200f, 140f));
            title.alignment = TextAnchor.MiddleCenter;

            _mainPanel = BuildMainPanel(root);
            _playPanel = BuildPlayPanel(root);
            _settingsPanel = BuildSettingsPanel(root);
        }

        // ---- panels ----------------------------------------------------------------------

        private GameObject BuildMainPanel(RectTransform root)
        {
            GameObject panel = BuildPanelContainer(root, "MainPanel", 520f, 560f);
            var col = panel.GetComponent<RectTransform>();

            CreateButton(col, "PLAY", new Vector2(0f, 150f), () => ShowPanel(_playPanel));
            CreateButton(col, "SETTINGS", new Vector2(0f, 40f), () => ShowPanel(_settingsPanel));
            CreateButton(col, "QUIT", new Vector2(0f, -70f), Quit);

            Text credits = AddText(NewUi("Credits", col), "A cross-platform FPS demo • Built in Unity 6", 24,
                FontStyle.Normal, new Color(0.6f, 0.62f, 0.66f));
            Anchor(credits.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(480f, 40f));
            credits.alignment = TextAnchor.MiddleCenter;
            return panel;
        }

        private GameObject BuildPlayPanel(RectTransform root)
        {
            GameObject panel = BuildPanelContainer(root, "PlayPanel", 640f, 560f);
            var col = panel.GetComponent<RectTransform>();

            AddHeader(col, "SELECT MATCH");

            _mapValueText = CreateSelector(col, "Map", new Vector2(0f, 150f),
                () => CycleMap(-1), () => CycleMap(1));
            _modeValueText = CreateSelector(col, "Mode", new Vector2(0f, 50f),
                () => CycleMode(-1), () => CycleMode(1));
            RefreshSelectors();

            CreateButton(col, "START", new Vector2(0f, -90f), StartMatch, Accent);
            CreateButton(col, "BACK", new Vector2(0f, -200f), () => ShowPanel(_mainPanel));
            return panel;
        }

        private GameObject BuildSettingsPanel(RectTransform root)
        {
            GameObject panel = BuildPanelContainer(root, "SettingsPanel", 700f, 600f);
            var col = panel.GetComponent<RectTransform>();

            AddHeader(col, "SETTINGS");

            CreateSlider(col, "Look Sensitivity", new Vector2(0f, 150f), 0.25f, 3f,
                GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v);
            CreateSlider(col, "Master Volume", new Vector2(0f, 50f), 0f, 1f,
                GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; });
            CreateToggle(col, "Invert Look Y", new Vector2(0f, -40f),
                GameSettings.InvertY, v => GameSettings.InvertY = v);

            CreateButton(col, "BACK", new Vector2(0f, -200f), () =>
            {
                GameSettings.Apply();
                ShowPanel(_mainPanel);
            });
            return panel;
        }

        private GameObject BuildPanelContainer(RectTransform root, string name, float width, float height)
        {
            GameObject panel = NewUi(name, root);
            Image img = AddImage(panel, Panel);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(0f, -40f);
            return panel;
        }

        private void ShowPanel(GameObject panel)
        {
            _mainPanel.SetActive(panel == _mainPanel);
            _playPanel.SetActive(panel == _playPanel);
            _settingsPanel.SetActive(panel == _settingsPanel);
        }

        // ---- selectors / actions ---------------------------------------------------------

        private void CycleMap(int delta)
        {
            if (_maps.Length == 0) return;
            _mapIndex = (_mapIndex + delta + _maps.Length) % _maps.Length;
            RefreshSelectors();
        }

        private void CycleMode(int delta)
        {
            if (_modes.Length == 0) return;
            _modeIndex = (_modeIndex + delta + _modes.Length) % _modes.Length;
            RefreshSelectors();
        }

        private void RefreshSelectors()
        {
            if (_mapValueText != null && _maps.Length > 0)
                _mapValueText.text = _maps[_mapIndex].DisplayName;
            if (_modeValueText != null && _modes.Length > 0)
                _modeValueText.text = _modes[_modeIndex];
        }

        private void StartMatch()
        {
            if (_maps.Length == 0) return;
            GameSettings.SelectedScene = _maps[_mapIndex].SceneName;
            GameSettings.SelectedMode = _modes.Length > 0 ? _modes[_modeIndex] : "Team Deathmatch";
            GameSettings.Apply();
            SceneManager.LoadScene(_maps[_mapIndex].SceneName);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- uGUI builders ---------------------------------------------------------------

        private void AddHeader(RectTransform parent, string label)
        {
            Text header = AddText(NewUi("Header", parent), label, 40, FontStyle.Bold, Accent);
            Anchor(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(560f, 60f));
            header.alignment = TextAnchor.MiddleCenter;
        }

        private void CreateButton(RectTransform parent, string label, Vector2 pos, Action onClick, Color? tint = null)
        {
            GameObject go = NewUi(label + "Button", parent);
            Image img = AddImage(go, tint ?? ButtonIdle);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(360f, 84f);
            rt.anchoredPosition = pos;

            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());

            Text text = AddText(NewUi("Label", rt), label, 34, FontStyle.Bold,
                (tint.HasValue ? Color.black : TextColor));
            Stretch(text.rectTransform);
            text.alignment = TextAnchor.MiddleCenter;
        }

        private Text CreateSelector(RectTransform parent, string label, Vector2 pos, Action onLeft, Action onRight)
        {
            GameObject row = NewUi(label + "Selector", parent);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(540f, 84f);
            rt.anchoredPosition = pos;

            Text caption = AddText(NewUi("Caption", rt), label, 26, FontStyle.Normal,
                new Color(0.7f, 0.72f, 0.76f));
            Anchor(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(540f, 28f));
            caption.alignment = TextAnchor.MiddleCenter;

            CreateArrow(rt, "<", new Vector2(-230f, -12f), onLeft);
            CreateArrow(rt, ">", new Vector2(230f, -12f), onRight);

            Text value = AddText(NewUi("Value", rt), "", 34, FontStyle.Bold, TextColor);
            Anchor(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(360f, 56f));
            value.alignment = TextAnchor.MiddleCenter;
            return value;
        }

        private void CreateArrow(RectTransform parent, string glyph, Vector2 pos, Action onClick)
        {
            GameObject go = NewUi("Arrow" + glyph, parent);
            Image img = AddImage(go, ButtonIdle);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(64f, 64f);
            rt.anchoredPosition = pos;
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            Text t = AddText(NewUi("Glyph", rt), glyph, 36, FontStyle.Bold, TextColor);
            Stretch(t.rectTransform);
            t.alignment = TextAnchor.MiddleCenter;
        }

        private void CreateSlider(RectTransform parent, string label, Vector2 pos,
            float min, float max, float value, Action<float> onChanged)
        {
            GameObject row = NewUi(label + "Slider", parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(600f, 84f);
            rowRt.anchoredPosition = pos;

            Text caption = AddText(NewUi("Caption", rowRt), label, 26, FontStyle.Normal,
                new Color(0.7f, 0.72f, 0.76f));
            Anchor(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(600f, 28f));
            caption.alignment = TextAnchor.MiddleCenter;

            GameObject sliderGo = NewUi("Control", rowRt);
            RectTransform sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = sRt.pivot = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(440f, 30f);
            sRt.anchoredPosition = new Vector2(-40f, -14f);

            Image bg = AddImage(sliderGo, new Color(0.25f, 0.27f, 0.3f, 1f));
            bg.rectTransform.sizeDelta = sRt.sizeDelta;

            GameObject fillArea = NewUi("Fill", sRt);
            Image fill = AddImage(fillArea, Accent);
            Stretch(fill.rectTransform);

            GameObject handle = NewUi("Handle", sRt);
            Image handleImg = AddImage(handle, Color.white);
            handleImg.rectTransform.sizeDelta = new Vector2(26f, 40f);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handleImg.rectTransform;
            slider.targetGraphic = handleImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;

            Text readout = AddText(NewUi("Readout", rowRt), value.ToString("0.00"), 26, FontStyle.Bold, TextColor);
            Anchor(readout.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30f, -14f), new Vector2(90f, 40f));
            readout.alignment = TextAnchor.MiddleRight;

            slider.onValueChanged.AddListener(v =>
            {
                readout.text = v.ToString("0.00");
                onChanged(v);
            });
        }

        private void CreateToggle(RectTransform parent, string label, Vector2 pos, bool value, Action<bool> onChanged)
        {
            GameObject row = NewUi(label + "Toggle", parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(600f, 70f);
            rowRt.anchoredPosition = pos;

            Text caption = AddText(NewUi("Caption", rowRt), label, 30, FontStyle.Normal, TextColor);
            Anchor(caption.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f, 0f), new Vector2(300f, 50f));
            caption.alignment = TextAnchor.MiddleLeft;

            GameObject box = NewUi("Box", rowRt);
            Image boxImg = AddImage(box, new Color(0.25f, 0.27f, 0.3f, 1f));
            RectTransform bRt = boxImg.rectTransform;
            bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(1f, 0.5f);
            bRt.sizeDelta = new Vector2(48f, 48f);
            bRt.anchoredPosition = new Vector2(-150f, 0f);

            GameObject check = NewUi("Check", bRt);
            Image checkImg = AddImage(check, Accent);
            Stretch(checkImg.rectTransform, 8f);

            var toggle = box.AddComponent<Toggle>();
            toggle.targetGraphic = boxImg;
            toggle.graphic = checkImg;
            toggle.isOn = value;
            toggle.onValueChanged.AddListener(v => onChanged(v));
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

        private Text AddText(GameObject go, string content, int size, FontStyle style, Color color)
        {
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
        }
    }
}
