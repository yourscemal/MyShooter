using MyShooter.Combat;
using MyShooter.Game;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Runtime-built team-deathmatch HUD: a top-centre scoreline (Team A : Team B), an optional match
    /// timer, and a centre banner when the match ends. Built entirely in code (no canvas prefab),
    /// subscribing to <see cref="TeamDeathmatch"/> events — matching the project's runtime-UI approach.
    /// </summary>
    public class MatchHUD : MonoBehaviour
    {
        [SerializeField] private TeamDeathmatch _match;

        private static readonly Color TeamAColor = new(0.45f, 0.7f, 1f);
        private static readonly Color TeamBColor = new(1f, 0.45f, 0.42f);

        private Text _scoreText;
        private Text _timerText;
        private Text _bannerText;

        private void Awake()
        {
            if (_match == null)
                _match = FindFirstObjectByType<TeamDeathmatch>();
            BuildUI();
        }

        private void OnEnable()
        {
            if (_match == null)
                return;
            _match.ScoreChanged += OnScoreChanged;
            _match.MatchEnded += OnMatchEnded;
            OnScoreChanged(_match.ScoreA, _match.ScoreB);
        }

        private void OnDisable()
        {
            if (_match == null)
                return;
            _match.ScoreChanged -= OnScoreChanged;
            _match.MatchEnded -= OnMatchEnded;
        }

        private void Update()
        {
            if (_match == null || _timerText == null)
                return;
            if (_match.HasTimeLimit && !_match.MatchOver)
            {
                int t = Mathf.CeilToInt(_match.TimeRemaining);
                _timerText.text = $"{t / 60:0}:{t % 60:00}";
            }
            else
            {
                _timerText.text = string.Empty;
            }
        }

        private void OnScoreChanged(int a, int b)
        {
            if (_scoreText != null)
                _scoreText.text = $"<color=#73B3FF>ALLIES {a}</color>   :   <color=#FF7370>{b} ENEMIES</color>";
        }

        private void OnMatchEnded(Team winner)
        {
            if (_bannerText == null)
                return;
            bool playerWon = winner == Team.A;
            _bannerText.text = playerWon ? "VICTORY" : "DEFEAT";
            _bannerText.color = playerWon ? TeamAColor : TeamBColor;
            _bannerText.enabled = true;
        }

        // ---- UI construction -------------------------------------------------------------

        private void BuildUI()
        {
            var canvasGo = new GameObject("MatchHUD Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            _scoreText = MakeText(canvas.transform, "Score", new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(900f, 60f), 34, TextAnchor.MiddleCenter);
            _scoreText.supportRichText = true;

            _timerText = MakeText(canvas.transform, "Timer", new Vector2(0.5f, 1f),
                new Vector2(0f, -88f), new Vector2(300f, 40f), 26, TextAnchor.MiddleCenter);
            _timerText.color = new Color(0.9f, 0.9f, 0.9f);

            _bannerText = MakeText(canvas.transform, "Banner", new Vector2(0.5f, 0.5f),
                new Vector2(0f, 60f), new Vector2(900f, 140f), 96, TextAnchor.MiddleCenter);
            _bannerText.fontStyle = FontStyle.Bold;
            _bannerText.enabled = false;
        }

        private static Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 anchoredPos,
            Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Color.white;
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
