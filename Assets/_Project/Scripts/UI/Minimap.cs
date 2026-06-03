using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.Game;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// A runtime, top-right radar/minimap: the player sits at the centre facing up, other living
    /// <see cref="Combatant"/>s show as blips (red enemies / green allies, edge-clamped when off-radar),
    /// and the battle-royale safe zone is drawn as a ring that tracks the storm. Rotates with the player so
    /// "up" is always forward. Built from code-generated sprites (disc / ring / arrow) — no image assets — and
    /// auto-spawned next to the <see cref="PauseMenu"/> in any gameplay scene.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        [SerializeField] private float _radiusPx = 105f;
        [Tooltip("World metres from the player to the edge of the radar.")]
        [SerializeField] private float _rangeMeters = 95f;

        private Transform _player;
        private Combatant _playerCombatant;
        private RectTransform _rotor;     // holds blips + zone, kept unrotated (we rotate positions ourselves)
        private RectTransform _zoneRing;
        private ZoneController _zone;
        private Sprite _disc, _ring;
        private readonly List<Image> _blips = new();

        private static readonly Color EnemyColor = new(0.95f, 0.25f, 0.2f, 1f);
        private static readonly Color UavEnemyColor = new(1f, 0.85f, 0.2f, 1f); // bright while a UAV reveals
        private static readonly Color AllyColor = new(0.35f, 0.8f, 0.45f, 1f);
        private static readonly Color ZoneColor = new(1f, 0.3f, 0.25f, 0.9f);

        private void Start()
        {
            _player = GameObject.FindGameObjectWithTag("Player")?.transform;
            _zone = FindFirstObjectByType<ZoneController>();
            _disc = Circle(64, 0f);
            _ring = Circle(128, 0.86f);
            Build();
        }

        private void Update()
        {
            if (_player == null)
                return;
            if (_playerCombatant == null) _playerCombatant = _player.GetComponent<Combatant>();
            if (_zone == null) _zone = FindFirstObjectByType<ZoneController>();

            float yaw = _player.eulerAngles.y * Mathf.Deg2Rad;
            float cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw);
            Vector3 p = _player.position;
            float scale = _radiusPx / Mathf.Max(1f, _rangeMeters);

            // Storm zone ring (battle royale): position + size it relative to the player, rotated to match.
            if (_zoneRing != null)
            {
                bool show = _zone != null && _zone.CurrentRadius > 0.1f;
                _zoneRing.gameObject.SetActive(show);
                if (show)
                {
                    Vector2 rel = Project(_zone.Center - p, cos, sin) * scale;
                    _zoneRing.anchoredPosition = rel;
                    float d = _zone.CurrentRadius * 2f * scale;
                    _zoneRing.sizeDelta = new Vector2(d, d);
                }
            }

            // Combatant blips. A UAV sweep reveals enemies across the WHOLE map: their blips use an
            // expanded range (true position instead of being pinned to the radar edge) and read brighter.
            bool uav = Scorestreaks.UavActive;
            float enemyScale = uav ? _radiusPx / 600f : scale;
            var all = Combatant.All;
            int used = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Combatant c = all[i];
                if (c == null || !c.IsAlive || c.transform == _player)
                    continue;
                bool ally = !MatchState.FriendlyFire && _playerCombatant != null && c.Team == _playerCombatant.Team;
                Vector2 rel = Project(c.transform.position - p, cos, sin) * (ally ? scale : enemyScale);
                if (rel.magnitude > _radiusPx) rel = rel.normalized * _radiusPx; // clamp to the radar edge
                Image blip = BlipAt(used++);
                blip.rectTransform.anchoredPosition = rel;
                blip.color = ally ? AllyColor : (uav ? UavEnemyColor : EnemyColor);
            }
            for (int i = used; i < _blips.Count; i++)
                _blips[i].enabled = false;
        }

        /// <summary>World XZ offset → radar-local (x = player-right, y = player-forward).</summary>
        private static Vector2 Project(Vector3 worldOffset, float cos, float sin) =>
            new(worldOffset.x * cos - worldOffset.z * sin, worldOffset.x * sin + worldOffset.z * cos);

        private Image BlipAt(int index)
        {
            while (_blips.Count <= index)
            {
                var go = new GameObject("Blip", typeof(RectTransform));
                go.transform.SetParent(_rotor, false);
                var img = go.AddComponent<Image>();
                img.sprite = _disc;
                img.raycastTarget = false;
                img.rectTransform.sizeDelta = new Vector2(11f, 11f);
                _blips.Add(img);
            }
            _blips[index].enabled = true;
            return _blips[index];
        }

        // ---- construction ----------------------------------------------------------------

        private void Build()
        {
            var canvasGo = new GameObject("MinimapCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 48; // under the combat HUD / pause menu
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var rootGo = new GameObject("Minimap", typeof(RectTransform));
            rootGo.transform.SetParent(canvas.transform, false);
            var root = rootGo.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 1f);
            root.anchoredPosition = new Vector2(-48f, -48f);
            root.sizeDelta = new Vector2(_radiusPx * 2f, _radiusPx * 2f);

            // Dark disc background ON the root, with a Mask so blips/zone are clipped to the circle.
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.10f, 0.78f);
            bg.sprite = _disc; bg.raycastTarget = false;
            var mask = root.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            // Accent ring border (drawn over, never clipped).
            var border = AddImage(root, "Border", new Color(1f, 0.45f, 0.12f, 0.85f), _ring);
            Stretch(border.rectTransform);
            border.maskable = false;

            var rotorGo = new GameObject("Contents", typeof(RectTransform));
            rotorGo.transform.SetParent(root, false);
            _rotor = rotorGo.GetComponent<RectTransform>();
            _rotor.anchorMin = _rotor.anchorMax = _rotor.pivot = new Vector2(0.5f, 0.5f);
            _rotor.sizeDelta = root.sizeDelta;

            // Storm ring (added first so blips draw over it).
            var zoneGo = new GameObject("ZoneRing", typeof(RectTransform));
            zoneGo.transform.SetParent(_rotor, false);
            _zoneRing = zoneGo.GetComponent<RectTransform>();
            _zoneRing.anchorMin = _zoneRing.anchorMax = _zoneRing.pivot = new Vector2(0.5f, 0.5f);
            var zoneImg = zoneGo.AddComponent<Image>();
            zoneImg.sprite = _ring; zoneImg.color = ZoneColor; zoneImg.raycastTarget = false;
            _zoneRing.gameObject.SetActive(false);

            // Player marker (centre): a small accent diamond. Drawn on the root so it's always centred & on top.
            var me = AddImage(root, "Self", MenuStyle.Accent, _disc);
            me.rectTransform.anchorMin = me.rectTransform.anchorMax = me.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            me.rectTransform.sizeDelta = new Vector2(14f, 14f);
            me.maskable = false;

            // North tick.
            var n = new GameObject("N", typeof(RectTransform));
            n.transform.SetParent(root, false);
            var nt = n.AddComponent<Text>();
            nt.text = "N"; nt.alignment = TextAnchor.MiddleCenter; nt.fontStyle = FontStyle.Bold;
            nt.color = new Color(1f, 1f, 1f, 0.85f); nt.fontSize = 22; nt.raycastTarget = false;
            nt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nt.maskable = false;
            var nrt = nt.rectTransform;
            nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -2f);
            nrt.sizeDelta = new Vector2(28f, 28f);
        }

        private static Image AddImage(Transform parent, string name, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color; img.sprite = sprite; img.raycastTarget = false;
            return img;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Generates a soft-edged disc (innerFraction 0) or ring (innerFraction &gt; 0) sprite.</summary>
        private static Sprite Circle(int size, float innerFraction)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 c = new(size * 0.5f, size * 0.5f);
            float outer = size * 0.5f - 1f;
            float inner = outer * innerFraction;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(outer - d);                 // soft outer edge
                if (innerFraction > 0f) a *= Mathf.Clamp01(d - inner); // hollow centre for a ring
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
