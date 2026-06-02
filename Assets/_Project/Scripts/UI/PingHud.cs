using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.GameInput;
using MyShooter.Player;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Warzone-style contextual ping, auto-spawned with the gameplay overlay. Pressing Ping (middle mouse /
    /// Z / gamepad dpad-right, or the mobile button) ray-casts from where the player looks and drops a marker
    /// that's <b>classified</b> by what it hits — red ENEMY, blue LOOT, or a neutral location ping. Markers
    /// are screen-tracked (always visible through walls), show the distance, edge-clamp with an arrow when
    /// off-screen, and auto-expire. A short blip confirms the ping.
    /// </summary>
    public class PingHud : MonoBehaviour
    {
        private enum PingKind { Location, Enemy, Loot }

        private sealed class Ping
        {
            public Vector3 World;
            public PingKind Kind;
            public float Expire;
            public RectTransform Rt;
            public Image Icon;
            public Text Label;
            public int LastDist = int.MinValue; // cache so the label string is only rebuilt when it changes
            public bool LastOff;
        }

        private const float Lifetime = 7f;
        private const float MaxRange = 500f;
        private const int MaxPings = 8;
        private const float EdgeMargin = 60f;

        private GameObject _player;
        private Transform _playerT;
        private Camera _camera;
        private InputReader _input;
        private Font _font;
        private RectTransform _root;
        private AudioSource _audio;
        private AudioClip _blip;

        private readonly List<Ping> _pings = new();
        private bool _subscribed;

        private static readonly Color LocationColor = new(0.95f, 0.85f, 0.3f, 1f);
        private static readonly Color EnemyColor = new(1f, 0.3f, 0.25f, 1f);
        private static readonly Color LootColor = new(0.4f, 0.7f, 1f, 1f);

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);

            BuildCanvas();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false; _audio.spatialBlend = 0f;
            _blip = BuildBlip();

            ResolvePlayer();
        }

        private void OnDestroy()
        {
            if (_input != null) _input.PingPerformed -= PlacePing;
        }

        private void ResolvePlayer()
        {
            _player = GameObject.FindGameObjectWithTag("Player");
            if (_player == null) return;
            _playerT = _player.transform;
            _camera = Camera.main;
            var loadout = _player.GetComponent<PlayerLoadout>();
            _input = loadout != null ? loadout.Input : null;
            if (_input != null && !_subscribed) { _input.PingPerformed += PlacePing; _subscribed = true; }
        }

        private void PlacePing()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || MatchState.Paused) return;

            Transform view = _camera.transform;
            PingKind kind = PingKind.Location;
            Vector3 point;
            if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, MaxRange, ~0, QueryTriggerInteraction.Collide))
            {
                point = hit.point;
                var combatant = hit.collider.GetComponentInParent<Combatant>();
                if (combatant != null && combatant.gameObject != _player
                    && !Combatant.SameSquad(combatant.gameObject, _player) && combatant.IsAlive)
                    kind = PingKind.Enemy;
                else if (IsLoot(hit.collider))
                    kind = PingKind.Loot;
            }
            else
            {
                point = view.position + view.forward * 60f; // ping the skyline / far point
            }

            AddPing(point, kind);
            if (_audio != null && _blip != null) _audio.PlayOneShot(_blip, 0.5f);
        }

        private static bool IsLoot(Collider col) =>
            col.GetComponentInParent<WeaponPickup>() != null
            || col.GetComponentInParent<AmmoPickup>() != null
            || col.GetComponentInParent<ConsumablePickup>() != null
            || col.GetComponentInParent<AttachmentPickup>() != null;

        private void AddPing(Vector3 world, PingKind kind)
        {
            while (_pings.Count >= MaxPings)
            {
                Destroy(_pings[0].Rt.gameObject);
                _pings.RemoveAt(0);
            }
            Ping p = BuildPing();
            p.World = world;
            p.Kind = kind;
            p.Expire = Time.unscaledTime + Lifetime;
            Color c = kind == PingKind.Enemy ? EnemyColor : kind == PingKind.Loot ? LootColor : LocationColor;
            p.Icon.color = c;
            p.Label.color = c;
            p.Rt.gameObject.SetActive(true);
            _pings.Add(p);
        }

        private void Update()
        {
            if (_input == null) ResolvePlayer();
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || _playerT == null) return;

            float now = Time.unscaledTime;
            int w = Screen.width, h = Screen.height;
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                Ping p = _pings[i];
                if (now >= p.Expire) { Destroy(p.Rt.gameObject); _pings.RemoveAt(i); continue; }

                Vector3 sp = _camera.WorldToScreenPoint(p.World);
                bool behind = sp.z < 0f;
                if (behind) { sp.x = w - sp.x; sp.y = h - sp.y; }
                bool off = behind || sp.x < EdgeMargin || sp.x > w - EdgeMargin || sp.y < EdgeMargin || sp.y > h - EdgeMargin;
                sp.x = Mathf.Clamp(sp.x, EdgeMargin, w - EdgeMargin);
                sp.y = Mathf.Clamp(sp.y, EdgeMargin, h - EdgeMargin);
                p.Rt.position = new Vector3(sp.x, sp.y, 0f);

                // Only rebuild the label string when the rounded distance or off-screen state changes
                // (not every frame) — keeps the per-frame path allocation-free while standing still.
                int rounded = Mathf.RoundToInt(Vector3.Distance(_playerT.position, p.World));
                if (rounded != p.LastDist || off != p.LastOff)
                {
                    p.Label.text = off ? rounded + "m  ‹off-screen›" : rounded + "m";
                    p.LastDist = rounded;
                    p.LastOff = off;
                }

                // Fade out over the final second.
                float a = Mathf.Clamp01(p.Expire - now);
                var ic = p.Icon.color; ic.a = a; p.Icon.color = ic;
                var lc = p.Label.color; lc.a = a; p.Label.color = lc;
            }
        }

        // ---- construction ---------------------------------------------------------------------

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("PingCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 65;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = canvas.GetComponent<RectTransform>();
        }

        private Ping BuildPing()
        {
            var go = new GameObject("Ping", typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(60f, 60f);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rt, false);
            var icon = iconGo.GetComponent<Image>();
            icon.raycastTarget = false;
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(26f, 26f);
            irt.localRotation = Quaternion.Euler(0f, 0f, 45f); // diamond

            var labelGo = new GameObject("Dist", typeof(RectTransform));
            labelGo.transform.SetParent(rt, false);
            var label = labelGo.AddComponent<Text>();
            label.font = _font; label.fontSize = 22; label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            var lrt = label.rectTransform;
            lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -18f);
            lrt.sizeDelta = new Vector2(160f, 26f);
            var outline = labelGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            return new Ping { Rt = rt, Icon = icon, Label = label };
        }

        private static AudioClip BuildBlip()
        {
            int rate = 44100, len = (int)(rate * 0.12f);
            var s = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                s[i] = Mathf.Sin(2f * Mathf.PI * 1500f * t) * Mathf.Exp(-t * 22f) * 0.45f;
            }
            var clip = AudioClip.Create("Ping", len, 1, rate, false);
            clip.SetData(s, 0);
            return clip;
        }
    }
}
