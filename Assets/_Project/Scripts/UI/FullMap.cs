using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.Game;
using MyShooter.GameInput;
using MyShooter.Player;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// A full-screen tactical map toggled with the Map key (Tab): a north-up top-down view of the arena with
    /// the player (heading arrow), enemy/ally blips, and the storm's current + next circles. Code-generated,
    /// spawned with the gameplay overlay. Doesn't pause — it's a quick glance like the genre standard.
    /// </summary>
    public class FullMap : MonoBehaviour
    {
        [SerializeField] private float _mapPixels = 820f;

        private InputReader _input;
        private Transform _player;
        private ZoneController _zone;
        private Vector3 _worldCenter;
        private float _worldExtent = 160f;
        private Font _font;
        private Sprite _disc, _ring;

        private GameObject _root;
        private RectTransform _area;
        private RectTransform _self;
        private RectTransform _zoneRing, _nextRing;
        private readonly List<Image> _blips = new();
        private bool _open;

        private void Start()
        {
            var loadout = FindFirstObjectByType<PlayerLoadout>();
            _input = loadout != null ? loadout.Input : null;
            _player = GameObject.FindGameObjectWithTag("Player")?.transform;
            _zone = FindFirstObjectByType<ZoneController>();
            if (_zone != null) { _worldCenter = _zone.Center; _worldExtent = Mathf.Max(80f, _zone.CurrentRadius * 1.25f); }
            else if (_player != null) _worldCenter = _player.position;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _disc = Circle(64, 0f);
            _ring = Circle(128, 0.9f);
            Build();
            _root.SetActive(false);
            if (_input != null) _input.MapTogglePerformed += Toggle;
        }

        private void OnDestroy() { if (_input != null) _input.MapTogglePerformed -= Toggle; }

        private void Toggle()
        {
            _open = !_open;
            _root.SetActive(_open);
        }

        private void Update()
        {
            if (!_open || _player == null) return;
            if (_zone == null) _zone = FindFirstObjectByType<ZoneController>();
            float scale = (_mapPixels * 0.5f) / Mathf.Max(1f, _worldExtent);

            // Player arrow.
            _self.anchoredPosition = ToMap(_player.position, scale);
            _self.localRotation = Quaternion.Euler(0f, 0f, -_player.eulerAngles.y);

            // Storm circles.
            if (_zone != null)
            {
                Place(_zoneRing, _zone.Center, _zone.CurrentRadius, scale);
                Place(_nextRing, _zone.Center, _zone.TargetRadius, scale);
                _nextRing.gameObject.SetActive(_zone.TargetRadius < _zone.CurrentRadius - 0.5f);
            }

            // Blips.
            var all = Combatant.All;
            int used = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Combatant c = all[i];
                if (c == null || !c.IsAlive || c.transform == _player) continue;
                Image b = BlipAt(used++);
                b.rectTransform.anchoredPosition = ToMap(c.transform.position, scale);
                b.color = new Color(0.95f, 0.3f, 0.25f, 0.95f);
            }
            for (int i = used; i < _blips.Count; i++) _blips[i].enabled = false;
        }

        private Vector2 ToMap(Vector3 world, float scale) =>
            new((world.x - _worldCenter.x) * scale, (world.z - _worldCenter.z) * scale);

        private void Place(RectTransform ring, Vector3 center, float radius, float scale)
        {
            ring.anchoredPosition = ToMap(center, scale);
            float d = radius * 2f * scale;
            ring.sizeDelta = new Vector2(d, d);
        }

        // ---- build -----------------------------------------------------------------------

        private void Build()
        {
            var canvasGo = new GameObject("FullMapCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70; // above HUD, below pause (100)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _root = new GameObject("FullMap", typeof(RectTransform));
            _root.transform.SetParent(canvas.transform, false);
            var rrt = _root.GetComponent<RectTransform>();
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.7f);

            var areaGo = new GameObject("Area", typeof(RectTransform), typeof(Image));
            areaGo.transform.SetParent(_root.transform, false);
            _area = areaGo.GetComponent<RectTransform>();
            _area.anchorMin = _area.anchorMax = _area.pivot = new Vector2(0.5f, 0.5f);
            _area.sizeDelta = new Vector2(_mapPixels, _mapPixels);
            var bg = areaGo.GetComponent<Image>();
            bg.color = new Color(0.1f, 0.13f, 0.16f, 0.96f);

            var title = MakeText("MAP", 34, new Vector2(0.5f, 1f), new Vector2(0f, -24f));
            title.color = new Color(1f, 0.7f, 0.3f);

            _zoneRing = MakeRing(new Color(1f, 0.25f, 0.2f, 0.5f));
            _nextRing = MakeRing(new Color(1f, 0.95f, 0.35f, 0.6f));

            _self = MakeIcon("Self", new Color(0.4f, 0.8f, 1f), new Vector2(0f, 18f), _disc);
            _self.sizeDelta = new Vector2(18f, 18f);
            // little forward nub on the player marker
            var nub = MakeChild(_self, new Color(0.4f, 0.8f, 1f), _disc);
            nub.sizeDelta = new Vector2(8f, 14f);
            nub.anchoredPosition = new Vector2(0f, 12f);
        }

        private RectTransform MakeRing(Color c)
        {
            var go = new GameObject("Ring", typeof(RectTransform));
            go.transform.SetParent(_area, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.AddComponent<Image>();
            img.sprite = _ring; img.color = c; img.raycastTarget = false;
            return rt;
        }

        private RectTransform MakeIcon(string name, Color c, Vector2 pos, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_area, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.color = c; img.raycastTarget = false;
            return rt;
        }

        private RectTransform MakeChild(RectTransform parent, Color c, Sprite sprite)
        {
            var go = new GameObject("Nub", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.color = c; img.raycastTarget = false;
            return rt;
        }

        private Image BlipAt(int index)
        {
            while (_blips.Count <= index)
            {
                var go = new GameObject("Blip", typeof(RectTransform));
                go.transform.SetParent(_area, false);
                var img = go.AddComponent<Image>();
                img.sprite = _disc; img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.rectTransform.sizeDelta = new Vector2(12f, 12f);
                _blips.Add(img);
            }
            _blips[index].enabled = true;
            return _blips[index];
        }

        private Text MakeText(string content, int size, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(_area, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(300f, 44f);
            return t;
        }

        private static Sprite Circle(int size, float innerFraction)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 c = new(size * 0.5f, size * 0.5f);
            float outer = size * 0.5f - 1f, inner = outer * innerFraction;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(outer - d);
                if (innerFraction > 0f) a *= Mathf.Clamp01(d - inner);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
