using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.GameInput;
using MyShooter.Player;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Hold-Tab scoreboard, auto-spawned with the gameplay overlay. While the Scoreboard input is held it
    /// fades in a ranked table of every <see cref="Combatant"/> by kills (K / D / damage), highlighting the
    /// local player. Reads the per-combatant stats <see cref="MatchStats"/> maintains off the combat bus, so
    /// it works in every mode (BR / FFA / TDM) with no per-mode wiring.
    /// </summary>
    public class ScoreboardHud : MonoBehaviour
    {
        private const int MaxRows = 16;

        private sealed class Row
        {
            public RectTransform Rt;
            public Image Bg;
            public Text Rank, Name, Kills, Deaths, Damage;
        }

        private InputReader _input;
        private Combatant _playerCombatant;
        private Font _font;
        private CanvasGroup _group;
        private RectTransform _table;
        private Text _subtitle;
        private readonly List<Row> _rows = new();
        private readonly List<Combatant> _sorted = new();
        private float _alpha;

        private static readonly Color PlayerRow = new(0.95f, 0.55f, 0.12f, 0.85f);
        private static readonly Color EvenRow = new(0.10f, 0.12f, 0.16f, 0.85f);
        private static readonly Color OddRow = new(0.07f, 0.09f, 0.12f, 0.85f);

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            Build();
            ResolvePlayer();
        }

        private void ResolvePlayer()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            var loadout = player.GetComponent<PlayerLoadout>();
            _input = loadout != null ? loadout.Input : null;
            _playerCombatant = player.GetComponent<Combatant>();
        }

        private void Update()
        {
            if (_input == null || _playerCombatant == null) ResolvePlayer();

            bool show = _input != null && _input.ScoreboardHeld && !MatchState.Paused;
            _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            _group.alpha = _alpha;
            _group.blocksRaycasts = false;
            if (_alpha <= 0.001f) return;
            Refresh();
        }

        private void Refresh()
        {
            _sorted.Clear();
            var all = Combatant.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null) _sorted.Add(all[i]);
            // Most kills first; break ties on fewest deaths, then more damage.
            _sorted.Sort((a, b) =>
            {
                int k = b.Kills.CompareTo(a.Kills);
                if (k != 0) return k;
                int d = a.Deaths.CompareTo(b.Deaths);
                if (d != 0) return d;
                return b.DamageDealt.CompareTo(a.DamageDealt);
            });

            if (_subtitle != null)
                _subtitle.text = $"{Combatant.AliveTotal()} ALIVE  ·  {_sorted.Count} PLAYERS";

            int count = Mathf.Min(_sorted.Count, MaxRows);
            for (int i = 0; i < count; i++)
            {
                Combatant c = _sorted[i];
                Row row = RowAt(i);
                row.Rt.gameObject.SetActive(true);
                bool isPlayer = c == _playerCombatant;
                row.Bg.color = isPlayer ? PlayerRow : (i % 2 == 0 ? EvenRow : OddRow);
                Color text = isPlayer ? Color.black : MenuStyle.Text;
                row.Rank.color = row.Name.color = row.Kills.color = row.Deaths.color = row.Damage.color = text;
                row.Rank.text = (i + 1).ToString();
                row.Name.text = string.IsNullOrEmpty(c.DisplayName) ? c.name : c.DisplayName;
                if (!c.IsAlive) row.Name.text += "  ☠";
                row.Kills.text = c.Kills.ToString();
                row.Deaths.text = c.Deaths.ToString();
                row.Damage.text = Mathf.RoundToInt(c.DamageDealt).ToString();
            }
            for (int i = count; i < _rows.Count; i++)
                _rows[i].Rt.gameObject.SetActive(false);
        }

        // ---- construction ----------------------------------------------------------------

        private void Build()
        {
            var canvasGo = new GameObject("ScoreboardCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90; // above the gameplay HUD, below the pause menu
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = canvasGo.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            var root = canvas.GetComponent<RectTransform>();

            var dim = AddImage(root, "Dim", new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);

            var panel = AddImage(root, "Panel", new Color(0.05f, 0.06f, 0.09f, 0.96f));
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            panel.rectTransform.sizeDelta = new Vector2(1180f, 880f);

            var stripe = AddImage(panel.rectTransform, "Stripe", MenuStyle.Accent);
            stripe.rectTransform.anchorMin = new Vector2(0f, 1f); stripe.rectTransform.anchorMax = new Vector2(1f, 1f);
            stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripe.rectTransform.sizeDelta = new Vector2(0f, 6f); stripe.rectTransform.anchoredPosition = Vector2.zero;

            Text title = AddText(panel.rectTransform, "SCOREBOARD", 46, FontStyle.Bold, MenuStyle.Text);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -34f), new Vector2(700f, 56f));
            title.alignment = TextAnchor.UpperLeft;

            _subtitle = AddText(panel.rectTransform, "", 24, FontStyle.Normal, MenuStyle.Muted);
            Anchor(_subtitle.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -44f), new Vector2(600f, 30f));
            _subtitle.alignment = TextAnchor.UpperRight;

            // Column headers.
            var head = NewRow(panel.rectTransform, -110f, "headerRow");
            head.Bg.color = new Color(0f, 0f, 0f, 0f);
            head.Rank.text = "#"; head.Name.text = "PLAYER"; head.Kills.text = "K"; head.Deaths.text = "D"; head.Damage.text = "DMG";
            foreach (var t in new[] { head.Rank, head.Name, head.Kills, head.Deaths, head.Damage })
            { t.color = MenuStyle.Muted; t.fontStyle = FontStyle.Bold; t.fontSize = 24; }

            _table = NewUi("Table", panel.rectTransform).GetComponent<RectTransform>();
            _table.anchorMin = _table.anchorMax = _table.pivot = new Vector2(0.5f, 1f);
            _table.anchoredPosition = new Vector2(0f, -150f);
            _table.sizeDelta = new Vector2(1100f, 700f);
        }

        private Row RowAt(int index)
        {
            while (_rows.Count <= index)
                _rows.Add(NewRow(_table, -index * 42f - 4f, "Row"));
            return _rows[index];
        }

        private Row NewRow(RectTransform parent, float y, string name)
        {
            var row = new Row();
            var go = NewUi(name, parent);
            row.Bg = go.AddComponent<Image>();
            row.Rt = row.Bg.rectTransform;
            row.Rt.anchorMin = row.Rt.anchorMax = row.Rt.pivot = new Vector2(0.5f, 1f);
            row.Rt.sizeDelta = new Vector2(1100f, 40f);
            row.Rt.anchoredPosition = new Vector2(0f, y);

            row.Rank = Cell(row.Rt, -505f, 70f, TextAnchor.MiddleCenter);
            row.Name = Cell(row.Rt, -210f, 560f, TextAnchor.MiddleLeft);
            row.Kills = Cell(row.Rt, 270f, 110f, TextAnchor.MiddleCenter);
            row.Deaths = Cell(row.Rt, 380f, 110f, TextAnchor.MiddleCenter);
            row.Damage = Cell(row.Rt, 500f, 150f, TextAnchor.MiddleCenter);
            return row;
        }

        private Text Cell(RectTransform parent, float x, float w, TextAnchor align)
        {
            Text t = AddText(parent, "", 26, FontStyle.Bold, MenuStyle.Text);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(w, 38f);
            t.rectTransform.anchoredPosition = new Vector2(x, 0f);
            t.alignment = align;
            return t;
        }

        // ---- low-level helpers -----------------------------------------------------------

        private static GameObject NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image AddImage(Transform parent, string name, Color color)
        {
            var go = NewUi(name, parent);
            var img = go.AddComponent<Image>();
            img.color = color; img.raycastTarget = false;
            return img;
        }

        private Text AddText(Transform parent, string content, int size, FontStyle style, Color color)
        {
            var go = NewUi("Text", parent);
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

        private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.sizeDelta = size; rt.anchoredPosition = pos;
        }
    }
}
