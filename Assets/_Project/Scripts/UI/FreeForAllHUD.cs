using System.Collections.Generic;
using MyShooter.Game;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Runtime-built free-for-all HUD: your kill score and the current leader at the top, a kill feed, a
    /// start countdown, and a centre Victory/Defeat banner with a restart timer. Driven by
    /// <see cref="FreeForAll"/> events, matching the project's other code-built HUDs.
    /// </summary>
    public class FreeForAllHUD : MonoBehaviour
    {
        [SerializeField] private FreeForAll _match;

        private Font _font;
        private Text _scoreText;
        private Text _centerText;
        private Text _footerText;
        private readonly List<Text> _feed = new();
        private readonly List<float> _feedExpiry = new();
        private RectTransform _feedRoot;

        private void Awake()
        {
            if (_match == null) _match = FindFirstObjectByType<FreeForAll>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
        }

        private void OnEnable()
        {
            if (_match == null) return;
            _match.ScoreChanged += OnScore;
            _match.CountdownChanged += OnCountdown;
            _match.MatchStarted += OnStarted;
            _match.MatchEnded += OnEnded;
            _match.RestartCountdown += OnRestart;
            _match.Killed += OnKilled;
        }

        private void OnDisable()
        {
            if (_match == null) return;
            _match.ScoreChanged -= OnScore;
            _match.CountdownChanged -= OnCountdown;
            _match.MatchStarted -= OnStarted;
            _match.MatchEnded -= OnEnded;
            _match.RestartCountdown -= OnRestart;
            _match.Killed -= OnKilled;
        }

        private void Update()
        {
            for (int i = _feed.Count - 1; i >= 0; i--)
                if (Time.time >= _feedExpiry[i]) { Destroy(_feed[i].gameObject); _feed.RemoveAt(i); _feedExpiry.RemoveAt(i); }
        }

        private void OnScore(int playerKills, int leaderKills, string leader)
        {
            int limit = _match != null ? _match.KillLimit : 0;
            _scoreText.text =
                $"<size=46><color=#FFFFFF>{playerKills}</color></size> <size=24><color=#9AA0A8>/ {limit} KILLS</color></size>\n" +
                $"<size=22><color=#FF8A3D>LEADER</color>  {leader}  {leaderKills}</size>";
        }

        private void OnCountdown(int seconds)
        {
            _centerText.enabled = true; _centerText.color = Color.white;
            _centerText.text = seconds > 0 ? seconds.ToString() : "FIGHT!";
        }

        private void OnStarted()
        {
            _centerText.text = "FIGHT!";
            CancelInvoke(nameof(HideCenter));
            Invoke(nameof(HideCenter), 0.8f);
        }

        private void HideCenter() => _centerText.enabled = false;

        private void OnEnded(bool won)
        {
            CancelInvoke(nameof(HideCenter));
            _centerText.enabled = true;
            _centerText.text = won ? "VICTORY" : "DEFEAT";
            _centerText.color = won ? new Color(1f, 0.6f, 0.25f) : new Color(1f, 0.4f, 0.35f);
        }

        private void OnRestart(float seconds)
        {
            if (_footerText == null) return;
            _footerText.enabled = true;
            _footerText.text = $"Next match in {Mathf.CeilToInt(seconds)}...";
        }

        private void OnKilled(string killer, string victim)
        {
            var line = MakeText(_feedRoot, "Kill", new Vector2(1f, 1f), Vector2.zero, new Vector2(440f, 28f), 22, TextAnchor.UpperRight);
            line.rectTransform.pivot = new Vector2(1f, 1f);
            line.text = $"<color=#FF8A3D>{killer}</color>  ▶  {victim}";
            _feed.Insert(0, line); _feedExpiry.Insert(0, Time.time + 4f);
            for (int i = 0; i < _feed.Count; i++) _feed[i].rectTransform.anchoredPosition = new Vector2(0f, -i * 30f);
            if (_feed.Count > 5) { Destroy(_feed[^1].gameObject); _feed.RemoveAt(_feed.Count - 1); _feedExpiry.RemoveAt(_feedExpiry.Count - 1); }
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("FreeForAllHUD Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvas.transform;

            _scoreText = MakeText(root, "Score", new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(900f, 90f), 46, TextAnchor.UpperCenter);
            _scoreText.fontStyle = FontStyle.Bold;

            _centerText = MakeText(root, "Center", new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1100f, 200f), 110, TextAnchor.MiddleCenter);
            _centerText.fontStyle = FontStyle.Bold; _centerText.enabled = false;

            _footerText = MakeText(root, "Footer", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(700f, 40f), 28, TextAnchor.LowerCenter);
            _footerText.color = new Color(0.9f, 0.9f, 0.9f); _footerText.enabled = false;

            var feedGo = new GameObject("KillFeed", typeof(RectTransform));
            feedGo.transform.SetParent(root, false);
            _feedRoot = feedGo.GetComponent<RectTransform>();
            _feedRoot.anchorMin = _feedRoot.anchorMax = new Vector2(1f, 1f);
            _feedRoot.pivot = new Vector2(1f, 1f);
            _feedRoot.anchoredPosition = new Vector2(-30f, -150f);
            _feedRoot.sizeDelta = new Vector2(460f, 200f);
        }

        private Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = fontSize; t.alignment = align; t.color = Color.white;
            t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = size; rt.anchoredPosition = pos;
            return t;
        }
    }
}
