using System;
using System.Collections;
using MyShooter.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Runtime-built main menu styled like a modern shooter front-end: a dark gradient backdrop with a
    /// vignette, a big accented title + tagline, and three swappable panels — Main (Play / Settings / Quit),
    /// Play-select (map + mode → Start), and Settings (sensitivity / volume / invert-Y). Built in code
    /// rather than authored as a prefab to match the project's other UIs (<see cref="MobileControlsHUD"/>,
    /// <see cref="MatchHUD"/>), sharing its palette with <see cref="MenuStyle"/> and the
    /// <see cref="LoadingScreen"/>.
    ///
    /// <para>Selections and settings persist via <see cref="GameSettings"/>; Start hands off to
    /// <see cref="LoadingScreen"/> which async-loads the chosen scene. The chosen scenes must be present in
    /// Build Settings.</para>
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

        private Font _font;
        private CanvasGroup _group;
        private RectTransform _content;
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

            string lastScene = GameSettings.SelectedScene;
            for (int i = 0; i < _maps.Length; i++)
                if (_maps[i].SceneName == lastScene) _mapIndex = i;

            EnsureEventSystem();
            BuildUI();
            ShowPanel(_mainPanel);
            StartCoroutine(Intro());
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private IEnumerator Intro()
        {
            float t = 0f;
            const float dur = 0.45f;
            Vector2 from = new(0f, -34f);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                _group.alpha = k;
                _content.anchoredPosition = Vector2.Lerp(from, Vector2.zero, k);
                yield return null;
            }
            _group.alpha = 1f;
            _content.anchoredPosition = Vector2.zero;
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
            _group = canvasGo.AddComponent<CanvasGroup>();
            RectTransform root = canvas.GetComponent<RectTransform>();

            // Gradient backdrop + vignette frame (non-interactive).
            Image bg = AddImage(NewUi("Background", root), MenuStyle.BgTop);
            Stretch(bg.rectTransform);
            bg.sprite = MenuStyle.VerticalGradient(MenuStyle.BgTop, MenuStyle.BgBottom);
            bg.color = Color.white;

            Image vig = AddImage(NewUi("Vignette", root), Color.white);
            Stretch(vig.rectTransform);
            vig.sprite = MenuStyle.Vignette();

            // Content container (animated in by Intro()).
            _content = NewUi("Content", root).GetComponent<RectTransform>();
            Stretch(_content);

            // Accent stripe + title + tagline.
            Image stripe = AddImage(NewUi("Stripe", _content), MenuStyle.Accent);
            Anchor(stripe.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(360f, 6f));

            Text title = AddText(NewUi("Title", _content), "MYSHOOTER", 140, FontStyle.Bold, MenuStyle.Text);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1500f, 170f));
            title.alignment = TextAnchor.MiddleCenter;

            Text tag = AddText(NewUi("Tagline", _content), "FAST  •  CROSS-PLATFORM  •  MULTIPLAYER FPS",
                28, FontStyle.Normal, MenuStyle.Muted);
            Anchor(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(1200f, 36f));
            tag.alignment = TextAnchor.MiddleCenter;

            _mainPanel = BuildMainPanel(_content);
            _playPanel = BuildPlayPanel(_content);
            _settingsPanel = BuildSettingsPanel(_content);

            Text footer = AddText(NewUi("Footer", _content), "v0.3  •  Built in Unity 6  •  © 2026", 22,
                FontStyle.Normal, MenuStyle.Muted);
            Anchor(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(900f, 30f));
            footer.alignment = TextAnchor.MiddleCenter;
        }

        // ---- panels ----------------------------------------------------------------------

        private GameObject BuildMainPanel(RectTransform root)
        {
            GameObject panel = BuildPanelContainer(root, "MainPanel", 540f, 520f);
            var col = panel.GetComponent<RectTransform>();

            CreateButton(col, "PLAY", new Vector2(0f, 140f), () => ShowPanel(_playPanel), true);
            CreateButton(col, "SETTINGS", new Vector2(0f, 30f), () => ShowPanel(_settingsPanel));
            CreateButton(col, "QUIT", new Vector2(0f, -80f), Quit);
            return panel;
        }

        private GameObject BuildPlayPanel(RectTransform root)
        {
            GameObject panel = BuildPanelContainer(root, "PlayPanel", 660f, 560f);
            var col = panel.GetComponent<RectTransform>();

            AddHeader(col, "SELECT MATCH");
            _mapValueText = CreateSelector(col, "MAP", new Vector2(0f, 150f), () => CycleMap(-1), () => CycleMap(1));
            _modeValueText = CreateSelector(col, "MODE", new Vector2(0f, 50f), () => CycleMode(-1), () => CycleMode(1));
            RefreshSelectors();

            CreateButton(col, "START", new Vector2(0f, -90f), StartMatch, true);
            CreateButton(col, "BACK", new Vector2(0f, -200f), () => ShowPanel(_mainPanel));
            return panel;
        }

        private GameObject BuildSettingsPanel(RectTransform root)
        {
            GameObject panel = BuildPanelContainer(root, "SettingsPanel", 760f, 780f);
            var col = panel.GetComponent<RectTransform>();

            AddHeader(col, "SETTINGS");
            CreateSlider(col, "Look Sensitivity", new Vector2(0f, 240f), 0.25f, 3f,
                GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v);
            CreateSlider(col, "Master Volume", new Vector2(0f, 140f), 0f, 1f,
                GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; });

            Text gfx = null;
            gfx = CreateSelector(col, "GRAPHICS", new Vector2(0f, 40f),
                () => { GameSettings.GraphicsQuality--; gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality]; GameSettings.ApplyGraphics(); },
                () => { GameSettings.GraphicsQuality++; gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality]; GameSettings.ApplyGraphics(); });
            gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality];

            Text fps = null;
            fps = CreateSelector(col, "MAX FPS", new Vector2(0f, -60f),
                () => { GameSettings.FpsIndex = (GameSettings.FpsIndex + GameSettings.FpsOptions.Length - 1) % GameSettings.FpsOptions.Length; fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex]; GameSettings.ApplyGraphics(); },
                () => { GameSettings.FpsIndex = (GameSettings.FpsIndex + 1) % GameSettings.FpsOptions.Length; fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex]; GameSettings.ApplyGraphics(); });
            fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex];

            CreateToggle(col, "Invert Look Y", new Vector2(0f, -160f),
                GameSettings.InvertY, v => GameSettings.InvertY = v);

            CreateButton(col, "BACK", new Vector2(0f, -270f), () =>
            {
                GameSettings.Apply();
                ShowPanel(_mainPanel);
            });
            return panel;
        }

        private GameObject BuildPanelContainer(RectTransform root, string name, float width, float height)
        {
            GameObject panel = NewUi(name, root);
            Image img = AddImage(panel, MenuStyle.Panel);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(0f, -70f);

            // Accent top edge for a paneled, HUD-like feel.
            Image edge = AddImage(NewUi("Edge", rt), MenuStyle.Accent);
            Anchor(edge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(width, 4f));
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
            MapOption chosen = _maps[_mapIndex];
            GameSettings.SelectedScene = chosen.SceneName;
            GameSettings.SelectedMode = _modes.Length > 0 ? _modes[_modeIndex] : "Team Deathmatch";
            GameSettings.Apply();
            LoadingScreen.Show(chosen.SceneName, chosen.DisplayName);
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
            Text header = AddText(NewUi("Header", parent), label, 42, FontStyle.Bold, MenuStyle.Accent);
            Anchor(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(600f, 60f));
            header.alignment = TextAnchor.MiddleCenter;
        }

        private void CreateButton(RectTransform parent, string label, Vector2 pos, Action onClick, bool primary = false)
        {
            GameObject go = NewUi(label + "Button", parent);
            Image img = AddImage(go, primary ? MenuStyle.Accent : MenuStyle.ButtonIdle);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(440f, 92f);
            rt.anchoredPosition = pos;

            // Left accent bar on non-primary buttons.
            if (!primary)
            {
                Image bar = AddImage(NewUi("Bar", rt), MenuStyle.Accent);
                Anchor(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(6f, 60f));
            }

            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());

            Text text = AddText(NewUi("Label", rt), label, 36, FontStyle.Bold,
                primary ? Color.black : MenuStyle.Text);
            Stretch(text.rectTransform);
            text.alignment = TextAnchor.MiddleCenter;
        }

        private Text CreateSelector(RectTransform parent, string label, Vector2 pos, Action onLeft, Action onRight)
        {
            GameObject row = NewUi(label + "Selector", parent);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 88f);
            rt.anchoredPosition = pos;

            Text caption = AddText(NewUi("Caption", rt), label, 24, FontStyle.Normal, MenuStyle.Muted);
            Anchor(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(560f, 28f));
            caption.alignment = TextAnchor.MiddleCenter;

            CreateArrow(rt, "<", new Vector2(-240f, -12f), onLeft);
            CreateArrow(rt, ">", new Vector2(240f, -12f), onRight);

            Text value = AddText(NewUi("Value", rt), "", 36, FontStyle.Bold, MenuStyle.Text);
            Anchor(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(380f, 56f));
            value.alignment = TextAnchor.MiddleCenter;
            return value;
        }

        private void CreateArrow(RectTransform parent, string glyph, Vector2 pos, Action onClick)
        {
            GameObject go = NewUi("Arrow" + glyph, parent);
            Image img = AddImage(go, MenuStyle.ButtonIdle);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(66f, 66f);
            rt.anchoredPosition = pos;
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            Text t = AddText(NewUi("Glyph", rt), glyph, 38, FontStyle.Bold, MenuStyle.Accent);
            Stretch(t.rectTransform);
            t.alignment = TextAnchor.MiddleCenter;
        }

        private void CreateSlider(RectTransform parent, string label, Vector2 pos,
            float min, float max, float value, Action<float> onChanged)
        {
            GameObject row = NewUi(label + "Slider", parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(620f, 84f);
            rowRt.anchoredPosition = pos;

            Text caption = AddText(NewUi("Caption", rowRt), label, 26, FontStyle.Normal, MenuStyle.Muted);
            Anchor(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(620f, 28f));
            caption.alignment = TextAnchor.MiddleCenter;

            GameObject sliderGo = NewUi("Control", rowRt);
            RectTransform sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = sRt.pivot = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(460f, 30f);
            sRt.anchoredPosition = new Vector2(-40f, -14f);

            Image bg = AddImage(sliderGo, new Color(0.22f, 0.24f, 0.28f, 1f));
            bg.rectTransform.sizeDelta = sRt.sizeDelta;

            GameObject fillArea = NewUi("Fill", sRt);
            Image fill = AddImage(fillArea, MenuStyle.Accent);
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

            Text readout = AddText(NewUi("Readout", rowRt), value.ToString("0.00"), 26, FontStyle.Bold, MenuStyle.Text);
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
            rowRt.sizeDelta = new Vector2(620f, 70f);
            rowRt.anchoredPosition = pos;

            Text caption = AddText(NewUi("Caption", rowRt), label, 30, FontStyle.Normal, MenuStyle.Text);
            Anchor(caption.rectTransform, new Vector2(0f, 0.5f), new Vector2(170f, 0f), new Vector2(320f, 50f));
            caption.alignment = TextAnchor.MiddleLeft;

            GameObject box = NewUi("Box", rowRt);
            Image boxImg = AddImage(box, new Color(0.22f, 0.24f, 0.28f, 1f));
            RectTransform bRt = boxImg.rectTransform;
            bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(1f, 0.5f);
            bRt.sizeDelta = new Vector2(48f, 48f);
            bRt.anchoredPosition = new Vector2(-160f, 0f);

            GameObject check = NewUi("Check", bRt);
            Image checkImg = AddImage(check, MenuStyle.Accent);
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
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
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
