using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.Game;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Runtime-built team-deathmatch HUD: the scoreline + live alive-counts at the top, a start
    /// countdown ("3 / 2 / 1 / FIGHT"), a fading kill feed top-right, and a centre Victory/Defeat banner
    /// with a restart timer when the match ends. Built entirely in code and driven by
    /// <see cref="TeamDeathmatch"/> events — matching the project's runtime-UI approach.
    /// </summary>
    public class MatchHUD : MonoBehaviour
    {
        [SerializeField] private TeamDeathmatch _match;

        private const string AllyHex = "#73B3FF";
        private const string EnemyHex = "#FF7370";
        private static readonly Color AllyColor = new(0.45f, 0.7f, 1f);
        private static readonly Color EnemyColor = new(1f, 0.45f, 0.42f);

        private Text _scoreText;
        private Text _centerText;
        private Text _footerText;
        private readonly List<Text> _killFeed = new();
        private readonly List<float> _killFeedExpiry = new();
        private RectTransform _killFeedRoot;
        private Font _font;

        private void Awake()
        {
            if (_match == null)
                _match = FindFirstObjectByType<TeamDeathmatch>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
        }

        private void OnEnable()
        {
            if (_match == null) return;
            _match.ScoreChanged += OnScoreChanged;
            _match.CountdownChanged += OnCountdown;
            _match.MatchStarted += OnMatchStarted;
            _match.MatchEnded += OnMatchEnded;
            _match.RestartCountdown += OnRestartCountdown;
            _match.Killed += OnKilled;
            OnScoreChanged(_match.ScoreA, _match.ScoreB);
        }

        private void OnDisable()
        {
            if (_match == null) return;
            _match.ScoreChanged -= OnScoreChanged;
            _match.CountdownChanged -= OnCountdown;
            _match.MatchStarted -= OnMatchStarted;
            _match.MatchEnded -= OnMatchEnded;
            _match.RestartCountdown -= OnRestartCountdown;
            _match.Killed -= OnKilled;
        }

        private void Update()
        {
            // Fade and retire kill-feed lines.
            for (int i = _killFeed.Count - 1; i >= 0; i--)
            {
                if (Time.time >= _killFeedExpiry[i])
                {
                    Destroy(_killFeed[i].gameObject);
                    _killFeed.RemoveAt(i);
                    _killFeedExpiry.RemoveAt(i);
                }
            }

            // Live alive-counts beside the score.
            if (_scoreText != null && _match != null)
                RefreshScoreline(_match.ScoreA, _match.ScoreB);
        }

        // ---- event handlers --------------------------------------------------------------

        private void OnScoreChanged(int a, int b) => RefreshScoreline(a, b);

        private void RefreshScoreline(int a, int b)
        {
            int aliveA = Combatant.AliveCount(Team.A);
            int aliveB = Combatant.AliveCount(Team.B);
            _scoreText.text =
                $"<color={AllyHex}>ALLIES {a}</color>   {a}:{b}   <color={EnemyHex}>{b} ENEMIES</color>\n" +
                $"<size=20><color={AllyHex}>{aliveA} alive</color>     <color={EnemyHex}>{aliveB} alive</color></size>";
        }

        private void OnCountdown(int secondsLeft)
        {
            _centerText.enabled = true;
            _centerText.color = Color.white;
            _centerText.text = secondsLeft > 0 ? secondsLeft.ToString() : "FIGHT!";
        }

        private void OnMatchStarted()
        {
            _centerText.text = "FIGHT!";
            CancelInvoke(nameof(HideCenter));
            Invoke(nameof(HideCenter), 0.8f);
        }

        private void HideCenter() => _centerText.enabled = false;

        private void OnMatchEnded(Team winner)
        {
            CancelInvoke(nameof(HideCenter));
            bool won = winner == Team.A;
            _centerText.enabled = true;
            _centerText.text = won ? "VICTORY" : "DEFEAT";
            _centerText.color = won ? AllyColor : EnemyColor;
        }

        private void OnRestartCountdown(float seconds)
        {
            if (_footerText == null) return;
            _footerText.enabled = true;
            _footerText.text = $"Next round in {Mathf.CeilToInt(seconds)}...";
        }

        private void OnKilled(string killer, string victim, Team killerTeam)
        {
            string hex = killerTeam == Team.A ? AllyHex : EnemyHex;
            var line = MakeText(_killFeedRoot, "Kill", new Vector2(1f, 1f), Vector2.zero,
                new Vector2(420f, 28f), 22, TextAnchor.UpperRight);
            line.text = $"<color={hex}>{killer}</color>  ▶  {victim}";
            line.rectTransform.pivot = new Vector2(1f, 1f);

            _killFeed.Insert(0, line);
            _killFeedExpiry.Insert(0, Time.time + 4f);

            // Re-stack newest at the top; cap at 5 lines.
            for (int i = 0; i < _killFeed.Count; i++)
                _killFeed[i].rectTransform.anchoredPosition = new Vector2(0f, -i * 30f);
            if (_killFeed.Count > 5)
            {
                Destroy(_killFeed[^1].gameObject);
                _killFeed.RemoveAt(_killFeed.Count - 1);
                _killFeedExpiry.RemoveAt(_killFeedExpiry.Count - 1);
            }
        }

        // ---- construction ----------------------------------------------------------------

        private void BuildUI()
        {
            var canvasGo = new GameObject("MatchHUD Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvas.transform;

            _scoreText = MakeText(root, "Score", new Vector2(0.5f, 1f), new Vector2(0f, -36f),
                new Vector2(1000f, 80f), 32, TextAnchor.UpperCenter);
            _scoreText.supportRichText = true;

            _centerText = MakeText(root, "Center", new Vector2(0.5f, 0.5f), new Vector2(0f, 80f),
                new Vector2(1000f, 200f), 110, TextAnchor.MiddleCenter);
            _centerText.fontStyle = FontStyle.Bold;
            _centerText.enabled = false;

            _footerText = MakeText(root, "Footer", new Vector2(0.5f, 0f), new Vector2(0f, 120f),
                new Vector2(700f, 40f), 28, TextAnchor.LowerCenter);
            _footerText.color = new Color(0.9f, 0.9f, 0.9f);
            _footerText.enabled = false;

            var feedGo = new GameObject("KillFeed", typeof(RectTransform));
            feedGo.transform.SetParent(root, false);
            _killFeedRoot = feedGo.GetComponent<RectTransform>();
            _killFeedRoot.anchorMin = _killFeedRoot.anchorMax = new Vector2(1f, 1f);
            _killFeedRoot.pivot = new Vector2(1f, 1f);
            _killFeedRoot.anchoredPosition = new Vector2(-30f, -120f);
            _killFeedRoot.sizeDelta = new Vector2(440f, 200f);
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
