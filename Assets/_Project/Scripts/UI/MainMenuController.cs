using System;
using System.Collections;
using MyShooter.Core;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Modern-shooter front-end (Warzone / CS-style): a 3D character posed on a lit studio stage with the
    /// menu laid over it — an editable player-name plate top-left, a row of game-mode cards, a big PLAY
    /// button, and LOADOUT / SETTINGS / QUIT. The character and its weapon are real scene geometry framed by
    /// the menu camera (not an image), and the LOADOUT screen swaps the gun the soldier holds live.
    ///
    /// <para>Built in code (like the project's other UIs) and fully self-staged: it spawns the
    /// <c>Resources/Soldier</c> rig, builds key/rim lighting and a stage floor, and frames the scene camera —
    /// so the <c>MainMenu</c> scene only needs a camera + this component. Selections persist via
    /// <see cref="GameSettings"/> and are consumed at gameplay startup; PLAY hands off to
    /// <see cref="LoadingScreen"/>.</para>
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        // A game mode: a label, the scene(s) that host it, and whether the player picks a map.
        private struct ModeOption
        {
            public string Name;
            public string Tagline;
            public string[] Scenes;      // one entry = no map pick; many = a map row appears
            public string[] MapNames;    // display names, index-aligned with Scenes
        }

        private static readonly ModeOption[] Modes =
        {
            new() { Name = "BATTLE ROYALE", Tagline = "Drop in. Loot up. Last one standing.",
                    Scenes = new[] { "BattleRoyale" }, MapNames = new[] { "Isle" } },
            new() { Name = "FREE-FOR-ALL", Tagline = "Everyone for themselves. Frag out.",
                    Scenes = new[] { "FreeForAll" }, MapNames = new[] { "Arena" } },
            new() { Name = "TEAM DEATHMATCH", Tagline = "Two squads. Most kills wins.",
                    Scenes = new[] { "Playground", "Alley", "Industrial" },
                    MapNames = new[] { "Playground", "Alley", "Industrial" } },
        };

        private Font _font;
        private CanvasGroup _group;
        private RectTransform _root;
        private RectTransform _content;

        private GameObject _settingsPanel;
        private GameObject _loadoutPanel;

        private int _modeIndex;
        private int _mapIndex;
        private Text _modeTagline;
        private RectTransform _mapRow;
        private readonly System.Collections.Generic.List<(RectTransform card, int index)> _modeCards = new();
        private readonly System.Collections.Generic.List<(RectTransform card, int index)> _mapCards = new();
        private Text _nameLabel;
        private Text _avatarInitial;

        // 3D stage
        private Transform _character;
        private WeaponMount _characterMount;
        private Transform _turntable;

        private void Start()
        {
            GameSettings.ApplyAtStartup();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
                _font = Font.CreateDynamicFontFromOSFont("Arial", 28);

            // Restore the last-played mode.
            string lastMode = GameSettings.SelectedMode;
            for (int i = 0; i < Modes.Length; i++)
                if (Modes[i].Name.Equals(lastMode, StringComparison.OrdinalIgnoreCase)) _modeIndex = i;

            BuildStage();
            EnsureEventSystem();
            BuildUI();
            SelectMode(_modeIndex, persist: false);
            StartCoroutine(Intro());
        }

        private void Update()
        {
            if (_turntable != null)
                _turntable.Rotate(0f, 6f * Time.deltaTime, 0f, Space.World); // slow hero turntable
        }

        // ---- 3D stage -----------------------------------------------------------------------

        private void BuildStage()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.025f, 0.035f, 1f);
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.05f;

            // Character on the right third; camera frames it from a slight 3/4 angle.
            _turntable = new GameObject("CharacterStage").transform;
            _turntable.position = new Vector3(1.55f, 0f, 0f);

            var soldierPrefab = Resources.Load<GameObject>("Soldier");
            if (soldierPrefab != null)
            {
                GameObject soldier = Instantiate(soldierPrefab, _turntable);
                soldier.transform.localPosition = Vector3.zero;
                soldier.transform.localRotation = Quaternion.Euler(0f, -155f, 0f); // face camera, angled
                _character = soldier.transform;
                _characterMount = soldier.GetComponentInChildren<WeaponMount>();
                ApplyLoadoutToCharacter();
                OperatorSkins.ApplyTo(soldier, GameSettings.OperatorSkin);

                // Keep the animator in a calm idle (no movement) so it reads as a hero pose.
                var anim = soldier.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    anim.applyRootMotion = false;
                    SetParamSafe(anim, "Speed", 0f);
                    SetParamSafe(anim, "Aiming", false);
                }
            }

            // Pull back and aim at mid-torso so the full body + pedestal frame on wide/short screens too.
            cam.transform.position = new Vector3(0.5f, 1.15f, 4.2f);
            cam.transform.LookAt(new Vector3(1.42f, 0.95f, 0f));

            // Lighting: a warm key, a cool rim from behind for separation, low ambient.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.12f, 0.16f, 1f);

            MakeLight("KeyLight", new Vector3(40f, 35f, 0f), new Color(1f, 0.93f, 0.82f), 1.15f);
            MakeLight("RimLight", new Vector3(15f, -150f, 0f), new Color(0.45f, 0.6f, 1f), 1.3f);
            MakeLight("FillLight", new Vector3(20f, 80f, 0f), new Color(0.5f, 0.55f, 0.7f), 0.3f);

            // A dark stage disc under the character (a low pedestal, not a glossy dome).
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "StageFloor";
            Destroy(floor.GetComponent<Collider>());
            floor.transform.position = new Vector3(_turntable.position.x, -0.04f, 0f);
            floor.transform.localScale = new Vector3(2.4f, 0.04f, 2.4f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.035f, 0.04f, 0.05f, 1f) };
            if (floorMat.HasProperty("_BaseColor")) floorMat.SetColor("_BaseColor", new Color(0.035f, 0.04f, 0.05f, 1f));
            floorMat.SetFloat("_Smoothness", 0.5f);
            floorMat.SetFloat("_Metallic", 0.2f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.035f, 1f);
            RenderSettings.fogStartDistance = 2.5f;
            RenderSettings.fogEndDistance = 9f;
        }

        private static void SetParamSafe(Animator anim, string name, float v)
        {
            foreach (var p in anim.parameters)
                if (p.name == name && p.type == AnimatorControllerParameterType.Float) { anim.SetFloat(name, v); return; }
        }

        private static void SetParamSafe(Animator anim, string name, bool v)
        {
            foreach (var p in anim.parameters)
                if (p.name == name && p.type == AnimatorControllerParameterType.Bool) { anim.SetBool(name, v); return; }
        }

        private static Light MakeLight(string name, Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.rotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = name == "KeyLight" ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        private void ApplyLoadoutToCharacter()
        {
            if (_characterMount == null) return;
            WeaponConfig cfg = WeaponDatabase.Find(GameSettings.SelectedWeapon);
            if (cfg == null && WeaponDatabase.Instance != null)
                foreach (var w in WeaponDatabase.Instance.All) if (w != null && !w.IsMelee) { cfg = w; break; }
            if (cfg != null) _characterMount.SetWeapon(cfg);
        }

        // ---- UI scaffolding -----------------------------------------------------------------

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
            const float dur = 0.5f;
            Vector2 from = new(-40f, 0f);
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
            _root = canvas.GetComponent<RectTransform>();

            // Cinematic letterbox + vignette + a left-side darkening so the menu text stays readable
            // over the 3D character.
            Image vig = AddImage(NewUi("Vignette", _root), Color.white);
            Stretch(vig.rectTransform);
            vig.sprite = MenuStyle.Vignette();

            Image leftScrim = AddImage(NewUi("LeftScrim", _root), Color.white);
            Anchor(leftScrim.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1100f, 1200f));
            leftScrim.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            leftScrim.sprite = MenuStyle.HorizontalGradient(new Color(0.02f, 0.025f, 0.04f, 0.92f), new Color(0f, 0f, 0f, 0f));

            LetterboxBar(1f, -24f);   // top
            LetterboxBar(0f, 24f);    // bottom

            _content = NewUi("Content", _root).GetComponent<RectTransform>();
            Stretch(_content);

            BuildTopBar(_content);
            BuildBrand(_content);
            BuildModeRow(_content);
            BuildMapRow(_content);
            BuildBottomBar(_content);

            _settingsPanel = BuildSettingsPanel(_root);
            _loadoutPanel = BuildLoadoutPanel(_root);
            _settingsPanel.SetActive(false);
            _loadoutPanel.SetActive(false);
        }

        private void LetterboxBar(float anchorY, float yPos)
        {
            Image bar = AddImage(NewUi("Letterbox", _root), new Color(0f, 0f, 0f, 0.85f));
            Anchor(bar.rectTransform, new Vector2(0.5f, anchorY), new Vector2(0f, yPos), new Vector2(4000f, 64f));
            bar.rectTransform.anchorMin = new Vector2(0f, anchorY);
            bar.rectTransform.anchorMax = new Vector2(1f, anchorY);
            bar.rectTransform.sizeDelta = new Vector2(0f, 56f);
        }

        // ---- top bar: player name plate + currency-style flair --------------------------------

        private void BuildTopBar(RectTransform parent)
        {
            // Avatar chip.
            Image chip = AddImage(NewUi("AvatarChip", parent), MenuStyle.Accent);
            Anchor(chip.rectTransform, new Vector2(0f, 1f), new Vector2(70f, -70f), new Vector2(64f, 64f));

            _avatarInitial = AddText(NewUi("Initial", chip.rectTransform), "", 38, FontStyle.Bold, Color.black);
            Stretch(_avatarInitial.rectTransform);
            _avatarInitial.alignment = TextAnchor.MiddleCenter;

            // Name plate (click to edit).
            GameObject plate = NewUi("NamePlate", parent);
            Image plateBg = AddImage(plate, new Color(0f, 0f, 0f, 0.0f));
            Anchor(plateBg.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -78f), new Vector2(420f, 44f));

            _nameLabel = AddText(NewUi("Name", plate.transform), GameSettings.PlayerName.ToUpperInvariant(),
                34, FontStyle.Bold, MenuStyle.Text);
            Anchor(_nameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -2f), new Vector2(420f, 40f));
            _nameLabel.alignment = TextAnchor.MiddleLeft;
            _avatarInitial.text = GameSettings.PlayerName.Length > 0 ? GameSettings.PlayerName.Substring(0, 1).ToUpperInvariant() : "?";

            Text edit = AddText(NewUi("EditHint", plate.transform), "✎ EDIT", 18, FontStyle.Normal, MenuStyle.Muted);
            Anchor(edit.rectTransform, new Vector2(0f, 0f), new Vector2(2f, 4f), new Vector2(120f, 22f));
            edit.alignment = TextAnchor.MiddleLeft;

            // Make the plate clickable to open the rename field.
            var btn = plate.AddComponent<Button>();
            plateBg.raycastTarget = true;
            btn.targetGraphic = plateBg;
            btn.onClick.AddListener(OpenRename);

            Text level = AddText(NewUi("Status", parent), "ONLINE  •  v0.4", 20, FontStyle.Normal, MenuStyle.Muted);
            Anchor(level.rectTransform, new Vector2(0f, 1f), new Vector2(332f, -120f), new Vector2(420f, 24f));
            level.alignment = TextAnchor.MiddleLeft;
        }

        private void OpenRename()
        {
            GameObject overlay = NewUi("RenameOverlay", _root);
            Image dim = AddImage(overlay, new Color(0f, 0f, 0f, 0.7f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            GameObject panel = NewUi("RenamePanel", overlay.transform);
            Image pbg = AddImage(panel, MenuStyle.Panel);
            Anchor(pbg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 280f));

            Text title = AddText(NewUi("Title", panel.transform), "CALLSIGN", 36, FontStyle.Bold, MenuStyle.Accent);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(600f, 44f));
            title.alignment = TextAnchor.MiddleCenter;

            GameObject fieldGo = NewUi("Field", panel.transform);
            Image fbg = AddImage(fieldGo, new Color(0.16f, 0.17f, 0.21f, 1f));
            Anchor(fbg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(520f, 64f));

            Text fieldText = AddText(NewUi("Text", fieldGo.transform), "", 34, FontStyle.Bold, MenuStyle.Text);
            Stretch(fieldText.rectTransform, 16f);
            fieldText.alignment = TextAnchor.MiddleLeft;

            var input = fieldGo.AddComponent<InputField>();
            input.textComponent = fieldText;
            input.text = GameSettings.PlayerName;
            input.characterLimit = 16;
            input.targetGraphic = fbg;

            CreateButton(panel.GetComponent<RectTransform>(), "CONFIRM", new Vector2(0f, -90f), () =>
            {
                GameSettings.PlayerName = input.text;
                GameSettings.Apply();
                RefreshNamePlate();
                Destroy(overlay);
            }, true, 360f, 72f);

            EventSystem.current?.SetSelectedGameObject(fieldGo);
            input.ActivateInputField();
        }

        private void RefreshNamePlate()
        {
            string n = GameSettings.PlayerName;
            if (_nameLabel != null) _nameLabel.text = n.ToUpperInvariant();
            if (_avatarInitial != null) _avatarInitial.text = n.Length > 0 ? n.Substring(0, 1).ToUpperInvariant() : "?";
        }

        // ---- brand / mode tagline -------------------------------------------------------------

        private void BuildBrand(RectTransform parent)
        {
            // Stack vertically with explicit gaps so nothing overlaps: title text grows DOWN from its top
            // edge (UpperLeft), then the accent stripe, then the mode tagline. The old layout used a tall
            // LowerLeft box that pushed the title down onto the stripe and tagline.
            Text title = AddText(NewUi("Title", parent), "MYSHOOTER", 92, FontStyle.Bold, MenuStyle.Text);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(70f, -156f), new Vector2(1000f, 104f));
            title.alignment = TextAnchor.UpperLeft;

            Image stripe = AddImage(NewUi("Stripe", parent), MenuStyle.Accent);
            Anchor(stripe.rectTransform, new Vector2(0f, 1f), new Vector2(74f, -262f), new Vector2(220f, 6f));

            _modeTagline = AddText(NewUi("Tagline", parent), "", 26, FontStyle.Normal, MenuStyle.Muted);
            Anchor(_modeTagline.rectTransform, new Vector2(0f, 1f), new Vector2(76f, -282f), new Vector2(900f, 32f));
            _modeTagline.alignment = TextAnchor.UpperLeft;
        }

        // ---- mode cards -----------------------------------------------------------------------

        private void BuildModeRow(RectTransform parent)
        {
            Text label = AddText(NewUi("ModesLabel", parent), "GAME MODE", 22, FontStyle.Bold, MenuStyle.Muted);
            Anchor(label.rectTransform, new Vector2(0f, 1f), new Vector2(76f, -330f), new Vector2(400f, 26f));
            label.alignment = TextAnchor.UpperLeft;

            _modeCards.Clear();
            float x = 76f;
            for (int i = 0; i < Modes.Length; i++)
            {
                int idx = i;
                float w = i == 0 ? 320f : 250f; // BR card is the hero, slightly wider
                RectTransform card = BuildCard(parent, Modes[i].Name, new Vector2(x, -370f), w, 130f, () => SelectMode(idx, true));
                _modeCards.Add((card, idx));
                x += w + 18f;
            }
        }

        private RectTransform BuildCard(RectTransform parent, string title, Vector2 topLeft, float w, float h, Action onClick)
        {
            GameObject go = NewUi(title + "Card", parent);
            Image bg = AddImage(go, MenuStyle.ButtonIdle);
            Anchor(bg.rectTransform, new Vector2(0f, 1f), topLeft, new Vector2(w, h));
            bg.rectTransform.pivot = new Vector2(0f, 1f);

            Image accent = AddImage(NewUi("Accent", bg.rectTransform), MenuStyle.Accent);
            Anchor(accent.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(w, 6f));
            accent.rectTransform.pivot = new Vector2(0f, 1f);

            Text t = AddText(NewUi("Label", bg.rectTransform), title, 30, FontStyle.Bold, MenuStyle.Text);
            Stretch(t.rectTransform, 16f);
            t.alignment = TextAnchor.LowerLeft;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick());
            return bg.rectTransform;
        }

        private void SelectMode(int index, bool persist)
        {
            _modeIndex = Mathf.Clamp(index, 0, Modes.Length - 1);
            _mapIndex = 0;
            ModeOption m = Modes[_modeIndex];
            if (_modeTagline != null) _modeTagline.text = m.Tagline;

            // Highlight the selected mode card.
            foreach (var (card, i) in _modeCards)
                HighlightCard(card, i == _modeIndex);

            // The map row only appears when a mode has multiple maps.
            RebuildMapRow(m);

            if (persist)
            {
                GameSettings.SelectedMode = m.Name;
                GameSettings.Apply();
            }
        }

        private static void HighlightCard(RectTransform card, bool on)
        {
            var img = card.GetComponent<Image>();
            if (img != null) img.color = on ? new Color(0.22f, 0.24f, 0.30f, 1f) : MenuStyle.ButtonIdle;
            var accent = card.Find("Accent")?.GetComponent<Image>();
            if (accent != null) accent.color = on ? MenuStyle.Accent : new Color(1f, 1f, 1f, 0.15f);
        }

        // ---- map row (only for multi-map modes) ----------------------------------------------

        private void BuildMapRow(RectTransform parent)
        {
            _mapRow = NewUi("MapRow", parent).GetComponent<RectTransform>();
            Anchor(_mapRow, new Vector2(0f, 1f), new Vector2(76f, -520f), new Vector2(1000f, 110f));
            _mapRow.pivot = new Vector2(0f, 1f);
        }

        private void RebuildMapRow(ModeOption m)
        {
            _mapCards.Clear();
            if (_mapRow == null) return;
            for (int i = _mapRow.childCount - 1; i >= 0; i--) Destroy(_mapRow.GetChild(i).gameObject);

            bool multi = m.Scenes != null && m.Scenes.Length > 1;
            _mapRow.gameObject.SetActive(multi);
            if (!multi) return;

            var labelGo = AddText(NewUi("MapLabel", _mapRow), "MAP", 22, FontStyle.Bold, MenuStyle.Muted);
            Anchor(labelGo.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(300f, 24f));
            labelGo.rectTransform.pivot = new Vector2(0f, 1f);
            labelGo.alignment = TextAnchor.UpperLeft;

            float x = 0f;
            for (int i = 0; i < m.Scenes.Length; i++)
            {
                int idx = i;
                RectTransform card = BuildCard(_mapRow, m.MapNames[i], new Vector2(x, -34f), 200f, 64f, () =>
                {
                    _mapIndex = idx;
                    foreach (var (c, j) in _mapCards) HighlightCard(c, j == _mapIndex);
                });
                // shrink the label inside small map cards
                var lbl = card.Find("Label")?.GetComponent<Text>();
                if (lbl != null) { lbl.fontSize = 24; lbl.alignment = TextAnchor.MiddleCenter; }
                _mapCards.Add((card, idx));
                x += 218f;
            }
            foreach (var (c, j) in _mapCards) HighlightCard(c, j == _mapIndex);
        }

        // ---- bottom action bar ----------------------------------------------------------------

        private void BuildBottomBar(RectTransform parent)
        {
            CreateButton(parent, "PLAY", new Vector2(0f, 0f), StartMatch, true, 420f, 110f,
                anchor: new Vector2(0f, 0f), anchoredPos: new Vector2(76f, 70f));

            CreateButton(parent, "LOADOUT", new Vector2(0f, 0f), () => _loadoutPanel.SetActive(true), false, 300f, 80f,
                anchor: new Vector2(0f, 0f), anchoredPos: new Vector2(516f, 85f));

            CreateButton(parent, "SETTINGS", new Vector2(0f, 0f), () => _settingsPanel.SetActive(true), false, 300f, 80f,
                anchor: new Vector2(0f, 0f), anchoredPos: new Vector2(836f, 85f));

            CreateButton(parent, "QUIT", new Vector2(0f, 0f), Quit, false, 200f, 80f,
                anchor: new Vector2(0f, 0f), anchoredPos: new Vector2(1156f, 85f));
        }

        private void StartMatch()
        {
            ModeOption m = Modes[_modeIndex];
            int mi = Mathf.Clamp(_mapIndex, 0, m.Scenes.Length - 1);
            string scene = m.Scenes[mi];
            GameSettings.SelectedScene = scene;
            GameSettings.SelectedMode = m.Name;
            GameSettings.Apply();
            LoadingScreen.Show(scene, m.MapNames[mi] + "  —  " + m.Name);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- loadout panel --------------------------------------------------------------------

        private GameObject BuildLoadoutPanel(RectTransform root)
        {
            GameObject overlay = NewUi("LoadoutOverlay", root);
            Image dim = AddImage(overlay, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            GameObject panel = NewUi("LoadoutPanel", overlay.transform);
            Image pbg = AddImage(panel, MenuStyle.Panel);
            // Left-side panel so the 3D soldier (right) stays visible as a live preview.
            Anchor(pbg.rectTransform, new Vector2(0f, 0.5f), new Vector2(560f, 0f), new Vector2(880f, 820f));

            Text header = AddText(NewUi("Header", panel.transform), "LOADOUT", 48, FontStyle.Bold, MenuStyle.Accent);
            Anchor(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(820f, 56f));
            header.alignment = TextAnchor.MiddleCenter;

            Text sub = AddText(NewUi("Sub", panel.transform), "PRIMARY WEAPON   ·   carried into Team Deathmatch & Free-For-All", 22,
                FontStyle.Normal, MenuStyle.Muted);
            Anchor(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(820f, 28f));
            sub.alignment = TextAnchor.MiddleCenter;

            // Weapon list (selectable primaries from the database).
            RectTransform panelRt = panel.GetComponent<RectTransform>();
            float y = -180f;
            var db = WeaponDatabase.Instance;
            if (db != null)
            {
                foreach (var w in db.All)
                {
                    if (w == null || w.IsMelee) continue;
                    WeaponConfig cfg = w;
                    BuildWeaponRow(panelRt, cfg, new Vector2(0f, y));
                    y -= 150f;
                }
            }

            y = BuildAttachmentSection(panelRt, y);
            BuildOperatorSection(panelRt, y);

            CreateButton(panelRt, "BACK", new Vector2(0f, 0f), () => _loadoutPanel.SetActive(false),
                false, 300f, 76f, anchor: new Vector2(0.5f, 0f), anchoredPos: new Vector2(0f, 60f));
            return overlay;
        }

        /// <summary>Destroys and rebuilds the loadout panel so every row/cycler/swatch reflects fresh state.</summary>
        private void RebuildLoadoutPanel()
        {
            bool wasActive = _loadoutPanel.activeSelf;
            Destroy(_loadoutPanel);
            _loadoutPanel = BuildLoadoutPanel(_root);
            _loadoutPanel.SetActive(wasActive);
        }

        // ---- attachment fitting (per equipped primary) ------------------------------------------

        private static readonly AttachmentSlot[] FitSlots =
            { AttachmentSlot.Optic, AttachmentSlot.Magazine, AttachmentSlot.Barrel, AttachmentSlot.Grip };

        /// <summary>Builds the per-slot attachment cyclers for the equipped primary. Returns the next free y.</summary>
        private float BuildAttachmentSection(RectTransform panel, float y)
        {
            string weapon = GameSettings.SelectedWeapon;
            Text label = AddText(NewUi("AttachLabel", panel), "ATTACHMENTS  ·  " + weapon.ToUpperInvariant(),
                22, FontStyle.Bold, MenuStyle.Muted);
            Anchor(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - 6f), new Vector2(780f, 26f));
            label.alignment = TextAnchor.MiddleCenter;

            float cy = y - 40f;
            float cx = -292.5f; // 4 cyclers of 185 + 10 gaps, centred in the 780 content width
            foreach (AttachmentSlot slot in FitSlots)
            {
                BuildFitCycler(panel, weapon, slot, new Vector2(cx, cy));
                cx += 195f;
            }
            return cy - 96f;
        }

        /// <summary>One attachment-slot cycler: slot caption, current fit (or —), and &lt; &gt; arrows.</summary>
        private void BuildFitCycler(RectTransform panel, string weapon, AttachmentSlot slot, Vector2 pos)
        {
            GameObject box = NewUi(slot + "Cycler", panel);
            Image bg = AddImage(box, new Color(0.11f, 0.12f, 0.16f, 1f));
            Anchor(bg.rectTransform, new Vector2(0.5f, 1f), pos, new Vector2(185f, 76f));

            Text cap = AddText(NewUi("Cap", bg.rectTransform), slot.ToString().ToUpperInvariant(),
                16, FontStyle.Bold, MenuStyle.Muted);
            Anchor(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(180f, 18f));
            cap.alignment = TextAnchor.MiddleCenter;

            string current = CurrentFit(weapon, slot);
            Text value = AddText(NewUi("Value", bg.rectTransform), current ?? "—",
                18, FontStyle.Bold, current != null ? MenuStyle.Accent : MenuStyle.Text);
            Anchor(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(120f, 40f));
            value.alignment = TextAnchor.MiddleCenter;

            BuildFitArrow(bg.rectTransform, "<", new Vector2(-72f, -10f), () => { CycleFit(weapon, slot, -1); RebuildLoadoutPanel(); });
            BuildFitArrow(bg.rectTransform, ">", new Vector2(72f, -10f), () => { CycleFit(weapon, slot, +1); RebuildLoadoutPanel(); });
        }

        private void BuildFitArrow(RectTransform parent, string glyph, Vector2 pos, Action onClick)
        {
            GameObject go = NewUi("Arrow" + glyph, parent);
            Image img = AddImage(go, MenuStyle.ButtonIdle);
            Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(32f, 32f));
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick());
            Text t = AddText(NewUi("Glyph", img.rectTransform), glyph, 22, FontStyle.Bold, MenuStyle.Accent);
            Stretch(t.rectTransform);
            t.alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>The display name fitted to this weapon's slot (from settings), or null when bare.</summary>
        private static string CurrentFit(string weapon, AttachmentSlot slot)
        {
            foreach (string n in GameSettings.GetWeaponAttachments(weapon))
            {
                WeaponAttachment a = AttachmentCatalog.Find(n);
                if (a != null && a.Slot == slot) return a.DisplayName;
            }
            return null;
        }

        /// <summary>Steps the slot's fit through [none, option0, option1, …] and persists the new set.</summary>
        private static void CycleFit(string weapon, AttachmentSlot slot, int dir)
        {
            var options = AttachmentCatalog.OptionsFor(slot);
            string current = CurrentFit(weapon, slot);
            int index = -1; // -1 = none
            for (int i = 0; i < options.Count; i++)
                if (options[i].DisplayName == current) { index = i; break; }

            int count = options.Count + 1;
            index = ((index + 1 + dir) % count + count) % count - 1;
            string next = index < 0 ? null : options[index].DisplayName;

            var keep = new System.Collections.Generic.List<string>();
            foreach (string n in GameSettings.GetWeaponAttachments(weapon))
            {
                WeaponAttachment a = AttachmentCatalog.Find(n);
                if (a != null && a.Slot != slot) keep.Add(a.DisplayName);
            }
            if (next != null) keep.Add(next);
            GameSettings.SetWeaponAttachments(weapon, keep.ToArray());
            GameSettings.Apply();
        }

        // ---- operator skin ---------------------------------------------------------------------

        /// <summary>Skin swatch row: click a colour to wear it — the 3D hero re-tints live.</summary>
        private void BuildOperatorSection(RectTransform panel, float y)
        {
            Text label = AddText(NewUi("OperatorLabel", panel), "OPERATOR SKIN", 22, FontStyle.Bold, MenuStyle.Muted);
            Anchor(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - 6f), new Vector2(780f, 26f));
            label.alignment = TextAnchor.MiddleCenter;

            float sy = y - 40f;
            float sx = -310f; // 6 swatches of 116 + 8 gaps, centred in the 780 content width
            for (int i = 0; i < OperatorSkins.All.Length; i++)
            {
                int idx = i;
                OperatorSkins.Skin skin = OperatorSkins.All[i];
                bool selected = GameSettings.OperatorSkin == i;

                GameObject go = NewUi(skin.Name + "Swatch", panel);
                Image img = AddImage(go, skin.Body);
                Anchor(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(sx, sy), new Vector2(116f, 56f));

                Image edge = AddImage(NewUi("Edge", img.rectTransform), selected ? MenuStyle.Accent : new Color(1f, 1f, 1f, 0.12f));
                Anchor(edge.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(108f, 4f));

                Text name = AddText(NewUi("Name", img.rectTransform), skin.Name, 16,
                    FontStyle.Bold, selected ? MenuStyle.Accent : new Color(1f, 1f, 1f, 0.85f));
                Stretch(name.rectTransform);
                name.alignment = TextAnchor.MiddleCenter;

                var btn = go.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() =>
                {
                    GameSettings.OperatorSkin = idx;
                    GameSettings.Apply();
                    if (_character != null)
                        OperatorSkins.ApplyTo(_character.gameObject, idx); // re-tint the hero live
                    RebuildLoadoutPanel();
                });
                sx += 124f;
            }
        }

        private void BuildWeaponRow(RectTransform parent, WeaponConfig cfg, Vector2 pos)
        {
            GameObject row = NewUi(cfg.name + "Row", parent);
            Image bg = AddImage(row, new Color(0.13f, 0.14f, 0.18f, 1f));
            Anchor(bg.rectTransform, new Vector2(0.5f, 1f), pos, new Vector2(780f, 132f));

            // Rarity accent bar.
            Image accent = AddImage(NewUi("Rarity", bg.rectTransform), RarityPalette.Of(cfg.Rarity));
            Anchor(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(8f, 132f));

            Text name = AddText(NewUi("Name", bg.rectTransform), cfg.DisplayName.ToUpperInvariant(), 34, FontStyle.Bold, MenuStyle.Text);
            Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(34f, -14f), new Vector2(460f, 40f));
            name.alignment = TextAnchor.UpperLeft;

            // Stat bars: damage / fire rate / mag.
            StatBar(bg.rectTransform, "DMG", Mathf.InverseLerp(0f, 60f, cfg.Damage), new Vector2(34f, -64f));
            StatBar(bg.rectTransform, "RPM", Mathf.InverseLerp(0f, 1000f, cfg.FireRate), new Vector2(34f, -92f));
            StatBar(bg.rectTransform, "MAG", Mathf.InverseLerp(0f, 60f, cfg.MagazineSize), new Vector2(34f, -120f));

            bool selected = string.Equals(GameSettings.SelectedWeapon, cfg.name, StringComparison.OrdinalIgnoreCase);
            Text tick = AddText(NewUi("Tick", bg.rectTransform), selected ? "EQUIPPED" : "SELECT", 24, FontStyle.Bold,
                selected ? MenuStyle.Accent : MenuStyle.Muted);
            Anchor(tick.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(200f, 40f));
            tick.alignment = TextAnchor.MiddleRight;

            var btn = row.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                GameSettings.SelectedWeapon = cfg.name;
                GameSettings.Apply();
                ApplyLoadoutToCharacter();   // swap the gun the menu soldier is holding, live
                RebuildLoadoutPanel();       // refresh EQUIPPED markers + the attachment section's weapon
            });
        }

        private void StatBar(RectTransform parent, string label, float fill01, Vector2 pos)
        {
            Text cap = AddText(NewUi(label + "Cap", parent), label, 18, FontStyle.Bold, MenuStyle.Muted);
            Anchor(cap.rectTransform, new Vector2(0f, 1f), pos, new Vector2(60f, 22f));
            cap.alignment = TextAnchor.MiddleLeft;

            Image track = AddImage(NewUi(label + "Track", parent), new Color(0.22f, 0.24f, 0.28f, 1f));
            Anchor(track.rectTransform, new Vector2(0f, 1f), new Vector2(pos.x + 70f, pos.y - 2f), new Vector2(360f, 14f));
            track.rectTransform.pivot = new Vector2(0f, 1f);

            Image fill = AddImage(NewUi("Fill", track.rectTransform), MenuStyle.Accent);
            fill.rectTransform.anchorMin = new Vector2(0f, 0f);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fill01), 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
        }

        // ---- settings panel (carried over) ----------------------------------------------------

        private GameObject BuildSettingsPanel(RectTransform root)
        {
            GameObject overlay = NewUi("SettingsOverlay", root);
            Image dim = AddImage(overlay, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            GameObject panel = NewUi("SettingsPanel", overlay.transform);
            Image img = AddImage(panel, MenuStyle.Panel);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(760f, 820f);
            rt.anchoredPosition = Vector2.zero;

            Image edge = AddImage(NewUi("Edge", rt), MenuStyle.Accent);
            Anchor(edge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(760f, 4f));

            AddHeader(rt, "SETTINGS");
            CreateSlider(rt, "Look Sensitivity", new Vector2(0f, 260f), 0.25f, 3f,
                GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v);
            CreateSlider(rt, "Master Volume", new Vector2(0f, 160f), 0f, 1f,
                GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; });

            Text gfx = null;
            gfx = CreateSelector(rt, "GRAPHICS", new Vector2(0f, 60f),
                () => { GameSettings.GraphicsQuality--; gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality]; GameSettings.ApplyGraphics(); },
                () => { GameSettings.GraphicsQuality++; gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality]; GameSettings.ApplyGraphics(); });
            gfx.text = GameSettings.GraphicsLabels[GameSettings.GraphicsQuality];

            Text fps = null;
            fps = CreateSelector(rt, "MAX FPS", new Vector2(0f, -40f),
                () => { GameSettings.FpsIndex = (GameSettings.FpsIndex + GameSettings.FpsOptions.Length - 1) % GameSettings.FpsOptions.Length; fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex]; GameSettings.ApplyGraphics(); },
                () => { GameSettings.FpsIndex = (GameSettings.FpsIndex + 1) % GameSettings.FpsOptions.Length; fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex]; GameSettings.ApplyGraphics(); });
            fps.text = GameSettings.FpsLabels[GameSettings.FpsIndex];

            CreateToggle(rt, "Invert Look Y", new Vector2(0f, -150f),
                GameSettings.InvertY, v => GameSettings.InvertY = v);

            CreateButton(rt, "BACK", new Vector2(0f, -290f), () =>
            {
                GameSettings.Apply();
                _settingsPanel.SetActive(false);
            }, false, 360f, 76f);
            return overlay;
        }

        // ---- uGUI builders --------------------------------------------------------------------

        private void AddHeader(RectTransform parent, string label)
        {
            Text header = AddText(NewUi("Header", parent), label, 44, FontStyle.Bold, MenuStyle.Accent);
            Anchor(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(600f, 60f));
            header.alignment = TextAnchor.MiddleCenter;
        }

        private void CreateButton(RectTransform parent, string label, Vector2 pos, Action onClick, bool primary = false,
            float width = 440f, float height = 92f, Vector2? anchor = null, Vector2? anchoredPos = null)
        {
            GameObject go = NewUi(label + "Button", parent);
            Image img = AddImage(go, primary ? MenuStyle.Accent : MenuStyle.ButtonIdle);
            RectTransform rt = img.rectTransform;
            Vector2 a = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = rt.anchorMax = rt.pivot = a;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = anchoredPos ?? pos;

            if (!primary)
            {
                Image bar = AddImage(NewUi("Bar", rt), MenuStyle.Accent);
                Anchor(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(6f, height * 0.6f));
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

            Text text = AddText(NewUi("Label", rt), label, primary ? 42 : 34, FontStyle.Bold,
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

        // ---- low-level helpers ----------------------------------------------------------------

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
