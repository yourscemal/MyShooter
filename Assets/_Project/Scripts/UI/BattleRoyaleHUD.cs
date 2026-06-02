using MyShooter.Game;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Runtime-built battle-royale HUD: a players-remaining counter and zone-timer at the top, a
    /// drop-in countdown, a pulsing "return to the zone" warning (with a red screen edge) while the player
    /// is caught in the storm, and a centre Winner/Eliminated banner with a restart timer. Driven entirely
    /// by <see cref="BattleRoyale"/> events, matching the project's runtime-UI approach.
    /// </summary>
    public class BattleRoyaleHUD : MonoBehaviour
    {
        [SerializeField] private BattleRoyale _match;

        private static readonly Color Accent = new(0.25f, 0.7f, 1f);
        private static readonly Color Warn = new(1f, 0.35f, 0.3f);

        private Font _font;
        private Text _aliveText;
        private Text _zoneText;
        private Text _centerText;
        private Text _footerText;
        private Text _warnText;
        private Image _stormEdge;
        private bool _outside;
        private GameObject _endScreen;

        private void Awake()
        {
            if (_match == null)
                _match = FindFirstObjectByType<BattleRoyale>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
        }

        private void OnEnable()
        {
            if (_match == null) return;
            _match.AliveChanged += OnAlive;
            _match.CountdownChanged += OnCountdown;
            _match.MatchStarted += OnStarted;
            _match.ZoneStatus += OnZone;
            _match.PlayerOutsideChanged += OnOutside;
            _match.MatchEnded += OnEnded;
            _match.RestartCountdown += OnRestart;
            _match.PlayerEliminated += OnEliminated;
        }

        private void OnDisable()
        {
            if (_match == null) return;
            _match.AliveChanged -= OnAlive;
            _match.CountdownChanged -= OnCountdown;
            _match.MatchStarted -= OnStarted;
            _match.ZoneStatus -= OnZone;
            _match.PlayerOutsideChanged -= OnOutside;
            _match.MatchEnded -= OnEnded;
            _match.RestartCountdown -= OnRestart;
            _match.PlayerEliminated -= OnEliminated;
        }

        private void Update()
        {
            if (_stormEdge != null)
            {
                // Pulse the red storm edge while outside.
                float target = _outside ? 0.35f + Mathf.PingPong(Time.time * 0.6f, 0.25f) : 0f;
                Color c = _stormEdge.color;
                c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 2.5f);
                _stormEdge.color = c;
            }
        }

        // ---- event handlers --------------------------------------------------------------

        private void OnAlive(int n)
        {
            if (_aliveText != null)
                _aliveText.text = $"<color=#FFFFFF>{n}</color> <size=26><color=#9AA0A8>ALIVE</color></size>";
        }

        private void OnCountdown(int seconds)
        {
            _centerText.enabled = true;
            _centerText.color = Color.white;
            _centerText.text = seconds > 0 ? seconds.ToString() : "DROP IN";
        }

        private void OnStarted()
        {
            _centerText.text = "DROP IN";
            CancelInvoke(nameof(HideCenter));
            Invoke(nameof(HideCenter), 0.8f);
        }

        private void HideCenter() => _centerText.enabled = false;

        private void OnZone(bool shrinking, float seconds)
        {
            if (_zoneText == null) return;
            _zoneText.text = shrinking
                ? "<color=#FF5A4D>● ZONE CLOSING</color>"
                : $"<color=#40B3FF>● Zone shrinks in {Mathf.CeilToInt(seconds)}s</color>";
        }

        private void OnOutside(bool outside)
        {
            _outside = outside;
            if (_warnText != null)
                _warnText.enabled = outside;
        }

        private void OnEliminated(int placement, int total)
        {
            // You died but the match plays on — show your placement and a spectate hint.
            CancelInvoke(nameof(HideCenter));
            _centerText.enabled = true;
            _centerText.text = $"ELIMINATED\n<size=64><color=#FFB000>#{placement}</color> <color=#9AA0A8>of {total}</color></size>";
            _centerText.color = Warn;
            if (_warnText != null)
            {
                _warnText.enabled = true;
                _warnText.text = "SPECTATING — FIRE TO CHANGE VIEW";
                _warnText.color = new Color(0.8f, 0.85f, 0.9f);
            }
            _outside = false;
        }

        private void OnEnded(bool won)
        {
            CancelInvoke(nameof(HideCenter));
            _centerText.enabled = true;
            int place = _match != null ? _match.PlayerPlacement : 0;
            int total = _match != null ? _match.TotalPlayers : 0;
            _centerText.text = won
                ? $"#1  VICTORY\n<size=48><color=#9AA0A8>WINNER WINNER</color></size>"
                : $"MATCH OVER\n<size=64><color=#FFB000>#{(place > 0 ? place : 1)}</color> <color=#9AA0A8>of {total}</color></size>";
            _centerText.color = won ? Accent : Warn;
            if (_warnText != null) _warnText.enabled = false;
            if (_footerText != null) _footerText.enabled = false; // no auto-restart countdown
            _outside = false;

            BuildEndScreen();
            // Free the cursor so the player can click Play Again / Quit.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnRestart(float seconds) { /* auto-restart removed — see the end-screen buttons */ }

        /// <summary>Builds (once) the match-over choice screen: Play Again (reload this scene) / Quit to Menu.</summary>
        private void BuildEndScreen()
        {
            if (_endScreen != null) { _endScreen.SetActive(true); return; }

            // Gameplay scenes may not ship an EventSystem; create an Input-System one so the buttons click.
            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

            Transform canvas = _centerText.canvas.transform;
            _endScreen = new GameObject("EndScreen", typeof(RectTransform));
            var rt = (RectTransform)_endScreen.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -130f);

            MakeButton(rt, "PLAY AGAIN", new Vector2(-115f, 0f), Accent,
                () => UnityEngine.SceneManagement.SceneManager.LoadScene(
                          UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex));
            MakeButton(rt, "QUIT TO MENU", new Vector2(115f, 0f), Warn,
                () => UnityEngine.SceneManagement.SceneManager.LoadScene(0)); // MainMenu = build index 0
        }

        private void MakeButton(Transform parent, string label, Vector2 pos, Color tint, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(210f, 58f);
            rt.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            img.color = new Color(0.08f, 0.1f, 0.14f, 0.95f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.18f, 0.28f, 0.4f);
            colors.pressedColor = new Color(0.3f, 0.4f, 0.55f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var trt = (RectTransform)txtGo.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var txt = txtGo.GetComponent<Text>();
            txt.font = _font; txt.text = label; txt.alignment = TextAnchor.MiddleCenter;
            txt.color = tint; txt.fontSize = 22; txt.fontStyle = FontStyle.Bold;
        }

        // ---- construction ----------------------------------------------------------------

        private void BuildUI()
        {
            var canvasGo = new GameObject("BattleRoyaleHUD Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvas.transform;

            // Red storm edge (full-screen tint, alpha pulsed while outside).
            var edgeGo = new GameObject("StormEdge", typeof(RectTransform), typeof(Image));
            edgeGo.transform.SetParent(root, false);
            var ert = edgeGo.GetComponent<RectTransform>();
            ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one; ert.offsetMin = ert.offsetMax = Vector2.zero;
            _stormEdge = edgeGo.GetComponent<Image>();
            _stormEdge.color = new Color(0.7f, 0.05f, 0.05f, 0f);
            _stormEdge.raycastTarget = false;

            _aliveText = MakeText(root, "Alive", new Vector2(0.5f, 1f), new Vector2(0f, -34f),
                new Vector2(500f, 70f), 48, TextAnchor.UpperCenter);
            _aliveText.fontStyle = FontStyle.Bold;

            _zoneText = MakeText(root, "Zone", new Vector2(0.5f, 1f), new Vector2(0f, -104f),
                new Vector2(700f, 36f), 26, TextAnchor.UpperCenter);

            _centerText = MakeText(root, "Center", new Vector2(0.5f, 0.5f), new Vector2(0f, 90f),
                new Vector2(1100f, 200f), 110, TextAnchor.MiddleCenter);
            _centerText.fontStyle = FontStyle.Bold;
            _centerText.enabled = false;

            _warnText = MakeText(root, "Warn", new Vector2(0.5f, 0.5f), new Vector2(0f, -160f),
                new Vector2(900f, 50f), 40, TextAnchor.MiddleCenter);
            _warnText.color = Warn;
            _warnText.fontStyle = FontStyle.Bold;
            _warnText.text = "RETURN TO THE ZONE";
            _warnText.enabled = false;

            _footerText = MakeText(root, "Footer", new Vector2(0.5f, 0f), new Vector2(0f, 120f),
                new Vector2(700f, 40f), 28, TextAnchor.LowerCenter);
            _footerText.color = new Color(0.9f, 0.9f, 0.9f);
            _footerText.enabled = false;
        }

        private Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 anchoredPos,
            Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Color.white;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            var rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return text;
        }
    }
}
