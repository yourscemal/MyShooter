using MyShooter.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Compact scorestreak readout, auto-spawned with the gameplay overlay. Shows progress toward the next
    /// streak, flashes a "FIRE [X]" chip when a reward is banked, counts down an active UAV, and pops a short
    /// banner when a reward is earned or fired. Reads the shared <see cref="Scorestreaks"/> model so it stays
    /// decoupled from the Player-side controller that owns the logic.
    /// </summary>
    public class ScorestreakHud : MonoBehaviour
    {
        private Font _font;
        private Image _chipBg;
        private Text _chipText;
        private Text _banner;
        private float _bannerTimer;

        private static readonly Color ReadyColor = new(0.95f, 0.55f, 0.12f, 0.95f);
        private static readonly Color GoalColor = new(0.10f, 0.12f, 0.16f, 0.85f);
        private static readonly Color UavColor = new(0.15f, 0.45f, 0.85f, 0.95f);

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            Build();
            Scorestreaks.Changed += Refresh;
            Scorestreaks.Announced += ShowBanner;
            Refresh();
        }

        private void OnDestroy()
        {
            Scorestreaks.Changed -= Refresh;
            Scorestreaks.Announced -= ShowBanner;
        }

        private void Update()
        {
            // Live UAV countdown + banner fade.
            if (Scorestreaks.UavActive)
            {
                int secs = Mathf.CeilToInt(Scorestreaks.UavActiveUntil - Time.time);
                _chipBg.color = UavColor;
                _chipText.color = Color.white;
                _chipText.text = $"UAV  {secs}s";
            }
            else
            {
                Refresh();
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                _banner.color = new Color(1f, 0.82f, 0.3f, Mathf.Clamp01(_bannerTimer / 0.6f));
                if (_bannerTimer <= 0f) _banner.text = "";
            }
        }

        private void Refresh()
        {
            if (_chipText == null) return;
            if (Scorestreaks.UavActive) return; // handled in Update

            if (Scorestreaks.ReadyCount > 0)
            {
                _chipBg.color = ReadyColor;
                _chipText.color = Color.black;
                string extra = Scorestreaks.ReadyCount > 1 ? $"  (+{Scorestreaks.ReadyCount - 1})" : "";
                _chipText.text = $"[X] {Scorestreaks.NextReadyName}{extra}";
            }
            else if (!string.IsNullOrEmpty(Scorestreaks.GoalName))
            {
                _chipBg.color = GoalColor;
                _chipText.color = new Color(1f, 1f, 1f, 0.85f);
                _chipText.text = $"{Scorestreaks.GoalName}  {Scorestreaks.GoalHave}/{Scorestreaks.GoalNeed}";
            }
            else
            {
                _chipBg.color = new Color(0f, 0f, 0f, 0f);
                _chipText.text = "";
            }
        }

        private void ShowBanner(string message)
        {
            _banner.text = message;
            _bannerTimer = 2.6f;
        }

        private void Build()
        {
            var canvasGo = new GameObject("ScorestreakCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvas.GetComponent<RectTransform>();

            // Streak chip: bottom-centre, clear of the mobile action buttons.
            var chipGo = new GameObject("StreakChip", typeof(RectTransform));
            chipGo.transform.SetParent(root, false);
            _chipBg = chipGo.AddComponent<Image>();
            _chipBg.raycastTarget = false;
            var crt = _chipBg.rectTransform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(240f, 48f);
            crt.anchoredPosition = new Vector2(0f, 150f);

            _chipText = AddText(crt, "", 26, FontStyle.Bold, Color.white);
            Stretch(_chipText.rectTransform);
            _chipText.alignment = TextAnchor.MiddleCenter;

            // Earned / fired banner: centre, above the crosshair.
            _banner = AddText(root, "", 40, FontStyle.Bold, new Color(1f, 0.82f, 0.3f, 0f));
            _banner.rectTransform.anchorMin = _banner.rectTransform.anchorMax = _banner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _banner.rectTransform.sizeDelta = new Vector2(900f, 60f);
            _banner.rectTransform.anchoredPosition = new Vector2(0f, 230f);
            _banner.alignment = TextAnchor.MiddleCenter;
        }

        private Text AddText(Transform parent, string content, int size, FontStyle style, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.text = content; t.font = _font; t.fontSize = size; t.fontStyle = style; t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
