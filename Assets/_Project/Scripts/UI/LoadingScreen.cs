using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Full-screen async loading overlay shown between the menu and a match: the map name, an animated
    /// progress bar with a percentage, and rotating gameplay tips. Persists across the scene change
    /// (<see cref="Object.DontDestroyOnLoad"/>), holds the incoming scene until the bar fills (so the player
    /// always sees a real loading beat instead of a hitch), then fades out. Built in code and spawned via
    /// <see cref="Show"/> — no prefab, matching the project's runtime-UI approach.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        private static readonly string[] Tips =
        {
            "Tap crouch while sprinting to slide into cover.",
            "Sprint straight at a low ledge to vault over it.",
            "Hold sprint to build up into a tactical sprint.",
            "Aim down sights to tighten your spread.",
            "Reload behind cover — not out in the open.",
            "Read the kill feed to track where the fight is.",
            "Strafe while shooting to be a harder target.",
        };

        private const float TrackWidth = 760f;

        private RectTransform _barFill;
        private Text _percentText;

        /// <summary>Spawns the loader and begins an async load of <paramref name="sceneName"/>.</summary>
        public static void Show(string sceneName, string displayName)
        {
            var go = new GameObject("LoadingScreen");
            DontDestroyOnLoad(go);
            go.AddComponent<LoadingScreen>().StartCoroutine(
                go.GetComponent<LoadingScreen>().Run(sceneName, displayName));
        }

        private IEnumerator Run(string sceneName, string displayName)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CanvasGroup group = Build(font, displayName);

            yield return Fade(group, 0f, 1f, 0.25f);

            float startTime = Time.unscaledTime;
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;
            float shown = 0f;

            while (!op.isDone)
            {
                float target = Mathf.Clamp01(op.progress / 0.9f);
                shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 0.7f);
                SetProgress(shown);
                // Keep the screen up for a minimum beat so it never just flashes.
                if (op.progress >= 0.9f && shown >= 0.999f && Time.unscaledTime - startTime > 1.4f)
                    op.allowSceneActivation = true;
                yield return null;
            }

            SetProgress(1f);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Fade(group, 1f, 0f, 0.35f);
            Destroy(gameObject);
        }

        private void SetProgress(float t)
        {
            if (_barFill != null)
                _barFill.sizeDelta = new Vector2(TrackWidth * t, _barFill.sizeDelta.y);
            if (_percentText != null)
                _percentText.text = Mathf.RoundToInt(t * 100f) + "%";
        }

        // ---- construction ----------------------------------------------------------------

        private CanvasGroup Build(Font font, string displayName)
        {
            var canvasGo = new GameObject("LoadingCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // above everything
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var group = canvasGo.AddComponent<CanvasGroup>();
            RectTransform root = canvas.GetComponent<RectTransform>();

            // Dark gradient backdrop.
            Image bg = AddImage(root, "BG", MenuStyle.BgTop);
            Stretch(bg.rectTransform);
            bg.sprite = MenuStyle.VerticalGradient(MenuStyle.BgTop, MenuStyle.BgBottom);
            bg.type = Image.Type.Simple;
            bg.color = Color.white;

            // "LOADING" label.
            Text loading = AddText(root, "Loading", font, "LOADING", 40, FontStyle.Bold, MenuStyle.Muted);
            Anchor(loading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(900f, 60f));
            loading.alignment = TextAnchor.MiddleCenter;

            // Map name (big).
            Text map = AddText(root, "Map", font, displayName.ToUpperInvariant(), 110, FontStyle.Bold, MenuStyle.Text);
            Anchor(map.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1400f, 160f));
            map.alignment = TextAnchor.MiddleCenter;

            // Progress track + fill + percent.
            Image track = AddImage(root, "Track", new Color(0.18f, 0.19f, 0.22f, 1f));
            Anchor(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(TrackWidth, 10f));

            var fillGo = AddImage(track.rectTransform, "Fill", MenuStyle.Accent);
            _barFill = fillGo.rectTransform;
            _barFill.anchorMin = _barFill.anchorMax = _barFill.pivot = new Vector2(0f, 0.5f);
            _barFill.anchoredPosition = Vector2.zero;
            _barFill.sizeDelta = new Vector2(0f, 10f);

            _percentText = AddText(root, "Pct", font, "0%", 28, FontStyle.Bold, MenuStyle.Accent);
            Anchor(_percentText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(200f, 40f));
            _percentText.alignment = TextAnchor.MiddleCenter;

            // Rotating tip near the bottom.
            Text tip = AddText(root, "Tip", font, "TIP:  " + Tips[Random.Range(0, Tips.Length)], 28,
                FontStyle.Normal, MenuStyle.Muted);
            Anchor(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1400f, 40f));
            tip.alignment = TextAnchor.MiddleCenter;

            return group;
        }

        private IEnumerator Fade(CanvasGroup g, float from, float to, float dur)
        {
            float t = 0f;
            g.alpha = from;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                g.alpha = Mathf.Lerp(from, to, t / dur);
                yield return null;
            }
            g.alpha = to;
        }

        // ---- small UI helpers (shared style with the menu via MenuStyle) -----------------

        private static Image AddImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Text AddText(Transform parent, string name, Font font, string content, int size,
            FontStyle style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }
    }
}
