using MyShooter.Player;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Minimal heads-up overlay shown only during the parachute drop-in: a large altitude readout and a
    /// state prompt ("PRESS [JUMP] TO DIVE" / "FREEFALL" / "PARACHUTE — WASD TO STEER"). Polls the player's
    /// <see cref="SkydiveController"/>; hides itself once landed. Spawned with the rest of the gameplay
    /// overlay (see <see cref="PauseMenu"/>'s bootstrap).
    /// </summary>
    public class DropHud : MonoBehaviour
    {
        private SkydiveController _sky;
        private Font _font;
        private GameObject _root;
        private Text _prompt;
        private Text _altitude;

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            _root.SetActive(false);
        }

        private void Update()
        {
            if (_sky == null) _sky = FindFirstObjectByType<SkydiveController>();
            bool show = _sky != null && _sky.IsDropping;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            _prompt.text = _sky.Prompt;
            _altitude.text = $"{Mathf.RoundToInt(_sky.AltitudeAboveGround)} <size=34><color=#9AA0A8>m</color></size>";
        }

        private void Build()
        {
            var canvasGo = new GameObject("DropHudCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 58;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _root = new GameObject("DropHud", typeof(RectTransform));
            _root.transform.SetParent(canvas.transform, false);
            var rrt = _root.GetComponent<RectTransform>();
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;

            _altitude = Make("Altitude", new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(600f, 110f), 90);
            _altitude.fontStyle = FontStyle.Bold;
            _prompt = Make("Prompt", new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(1200f, 50f), 38);
            _prompt.color = new Color(1f, 0.8f, 0.3f);
            _prompt.fontStyle = FontStyle.Bold;
        }

        private Text Make(string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = fontSize; t.color = Color.white; t.supportRichText = true;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.sizeDelta = size; rt.anchoredPosition = pos;
            return t;
        }
    }
}
