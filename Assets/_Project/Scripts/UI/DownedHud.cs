using MyShooter.Combat;
using MyShooter.Player;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Squad down-but-not-out HUD, auto-spawned with the gameplay overlay. While the local player is knocked
    /// it shows a red <b>DOWNED</b> banner with a bleed-out bar; while standing it shows a <b>revive prompt</b>
    /// ("Hold [E] to revive NAME") with a fill ring when a downed squadmate is in reach. Reads the player's
    /// <see cref="Health"/> and <see cref="DownedController"/> — no-ops in modes without the downed mechanic.
    /// </summary>
    public class DownedHud : MonoBehaviour
    {
        private Health _health;
        private DownedController _downed;
        private Font _font;

        private GameObject _downedGroup;
        private GameObject _bloodVignette;
        private RectTransform _bleedFill;
        private Combatant _lastReviveTarget;
        private float _resolveDeadline;
        private GameObject _reviveGroup;
        private Text _reviveText;
        private RectTransform _reviveFill;

        private const float BleedWidth = 420f;
        private const float ReviveWidth = 520f;

        private void Start()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _health = player.GetComponent<Health>();
                _downed = player.GetComponent<DownedController>();
            }
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            _resolveDeadline = Time.unscaledTime + 3f; // bound the late-resolve retry (see Update)

            Build();
        }

        private void Update()
        {
            // DownedController is attached at runtime by the BR mode and may not exist the instant this HUD
            // spawns. Retry for a bounded window only — never a per-frame Find storm in modes without it (TDM).
            if (_downed == null && Time.unscaledTime < _resolveDeadline)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    _downed = player.GetComponent<DownedController>();
                    if (_health == null) _health = player.GetComponent<Health>();
                }
            }

            bool isDowned = _health != null && _health.IsDowned;
            if (_downedGroup.activeSelf != isDowned) _downedGroup.SetActive(isDowned);
            if (_bloodVignette.activeSelf != isDowned) _bloodVignette.SetActive(isDowned);
            if (isDowned && _bleedFill != null)
                _bleedFill.sizeDelta = new Vector2(BleedWidth * _health.BleedNormalised, _bleedFill.sizeDelta.y);

            // Revive prompt (only while standing, with a downed squadmate in reach).
            Combatant target = !isDowned && _downed != null ? _downed.ReviveTarget : null;
            bool showRevive = target != null;
            if (_reviveGroup.activeSelf != showRevive) _reviveGroup.SetActive(showRevive);
            if (showRevive)
            {
                // The target's name doesn't change frame-to-frame — only rebuild the string when it does.
                if (target != _lastReviveTarget)
                {
                    _reviveText.text = $"HOLD <color=#FF8A1E>[E]</color> TO REVIVE  {target.DisplayName.ToUpperInvariant()}";
                    _lastReviveTarget = target;
                }
                if (_reviveFill != null)
                    _reviveFill.sizeDelta = new Vector2(ReviveWidth * Mathf.Clamp01(_downed.ReviveProgress), _reviveFill.sizeDelta.y);
            }
            else
            {
                _lastReviveTarget = null;
            }
        }

        private void Build()
        {
            var canvasGo = new GameObject("DownedHudCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvas.GetComponent<RectTransform>();

            // Full-screen blood vignette: the radial sprite is clear in the centre and red at the edges, so
            // it frames the view without washing it out. Toggled with the downed state.
            var blood = AddImage(NewUi("BloodVignette", root), new Color(0.55f, 0f, 0f, 0.9f));
            Stretch(blood.rectTransform);
            blood.sprite = MenuStyle.Vignette();
            _bloodVignette = blood.gameObject;

            BuildDowned(root);
            BuildRevive(root);
            _downedGroup.SetActive(false);
            _bloodVignette.SetActive(false);
            _reviveGroup.SetActive(false);
        }

        private void BuildDowned(RectTransform root)
        {
            _downedGroup = NewUi("DownedGroup", root);
            var grt = _downedGroup.GetComponent<RectTransform>();
            grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = new Vector2(0f, 220f);
            grt.sizeDelta = new Vector2(900f, 200f);

            var banner = AddText(NewUi("Banner", _downedGroup.transform), "DOWNED", 80, FontStyle.Bold, new Color(1f, 0.2f, 0.15f));
            Anchor(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(900f, 90f));
            banner.alignment = TextAnchor.MiddleCenter;

            var sub = AddText(NewUi("Sub", _downedGroup.transform), "BLEEDING OUT — a squadmate can revive you", 26, FontStyle.Normal, new Color(0.95f, 0.7f, 0.6f));
            Anchor(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(900f, 32f));
            sub.alignment = TextAnchor.MiddleCenter;

            var track = AddImage(NewUi("BleedTrack", _downedGroup.transform), new Color(0.2f, 0.05f, 0.05f, 0.9f));
            Anchor(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(BleedWidth, 16f));
            var fill = AddImage(NewUi("BleedFill", track.rectTransform), new Color(1f, 0.25f, 0.2f, 1f));
            _bleedFill = fill.rectTransform;
            _bleedFill.anchorMin = _bleedFill.anchorMax = _bleedFill.pivot = new Vector2(0f, 0.5f);
            _bleedFill.anchoredPosition = Vector2.zero;
            _bleedFill.sizeDelta = new Vector2(BleedWidth, 16f);
        }

        private void BuildRevive(RectTransform root)
        {
            _reviveGroup = NewUi("ReviveGroup", root);
            var grt = _reviveGroup.GetComponent<RectTransform>();
            grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = new Vector2(0f, -190f);
            grt.sizeDelta = new Vector2(700f, 90f);

            _reviveText = AddText(NewUi("ReviveText", _reviveGroup.transform), "", 32, FontStyle.Bold, MenuStyle.Text);
            Anchor(_reviveText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(700f, 40f));
            _reviveText.alignment = TextAnchor.MiddleCenter;

            var track = AddImage(NewUi("ReviveTrack", _reviveGroup.transform), new Color(0.1f, 0.12f, 0.16f, 0.9f));
            Anchor(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(ReviveWidth, 14f));
            var fill = AddImage(NewUi("ReviveFill", track.rectTransform), MenuStyle.Accent);
            _reviveFill = fill.rectTransform;
            _reviveFill.anchorMin = _reviveFill.anchorMax = _reviveFill.pivot = new Vector2(0f, 0.5f);
            _reviveFill.anchoredPosition = Vector2.zero;
            _reviveFill.sizeDelta = new Vector2(0f, 14f);
        }

        // ---- helpers ----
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
            img.raycastTarget = false;
            return img;
        }

        private Text AddText(GameObject go, string content, int size, FontStyle style, Color color)
        {
            var t = go.AddComponent<Text>();
            t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = style; t.color = color;
            t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.sizeDelta = size; rt.anchoredPosition = pos;
        }
    }
}
