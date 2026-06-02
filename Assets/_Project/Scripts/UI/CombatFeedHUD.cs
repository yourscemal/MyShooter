using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Combat "juice" overlay shared by every mode and auto-spawned with the gameplay overlay: a top-right
    /// <b>kill feed</b>, <b>floating damage numbers</b> over enemies the local player hits, a <b>kill-confirm</b>
    /// marker + ascending ding when the local player downs someone, and a <b>damage-direction indicator</b>
    /// that arcs toward whoever is shooting the player. Everything is driven off the global
    /// <see cref="CombatEvents"/> bus, so it needs no per-target wiring — any new <see cref="Health"/> feeds it.
    ///
    /// <para>Built at runtime (no prefab) like the project's other HUDs. The basic per-shot hitmarker lives on
    /// <see cref="CombatHUD"/>; this adds the kill-confirm on top so the two don't double up.</para>
    /// </summary>
    public class CombatFeedHUD : MonoBehaviour
    {
        private sealed class FloatingNumber
        {
            public RectTransform Rt;
            public Text Text;
            public Vector2 Velocity;
            public float Age;
            public float Life;
            public bool Active;
        }

        private sealed class FeedLine
        {
            public RectTransform Rt;
            public Text Text;
            public float Age;
        }

        private const float NumberLife = 0.9f;
        private const float FeedLife = 5f;
        private const int MaxFeed = 5;

        private Font _font;
        private RectTransform _root;
        private RectTransform _feedRoot;
        private GameObject _player;
        private Transform _playerView;       // camera transform for facing maths
        private Camera _camera;

        private readonly List<FloatingNumber> _numbers = new();
        private readonly List<FeedLine> _feed = new();

        private CanvasGroup _killConfirm;
        private float _killConfirmAlpha;

        private RectTransform _dirIndicator;
        private CanvasGroup _dirGroup;
        private float _dirAlpha;
        private Vector3 _lastAttackerPos;

        private AudioSource _audio;
        private AudioClip _confirmClip;

        private void Start()
        {
            _player = GameObject.FindGameObjectWithTag("Player");
            _camera = Camera.main;
            if (_player != null)
                _playerView = _camera != null ? _camera.transform : _player.transform;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);

            BuildCanvas();
            BuildKillConfirm();
            BuildDirectionIndicator();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _confirmClip = BuildConfirmClip();

            CombatEvents.Hit += OnHit;
            CombatEvents.Kill += OnKill;
        }

        private void OnDestroy()
        {
            CombatEvents.Hit -= OnHit;
            CombatEvents.Kill -= OnKill;
        }

        // ---- bus handlers ---------------------------------------------------------------------

        private void OnHit(CombatHitEvent e)
        {
            bool localIsAttacker = IsLocalPlayer(e.Attacker);
            bool localIsVictim = IsLocalPlayer(e.Victim);

            // Floating damage number over enemies the local player hits (skip self-damage / hits we didn't deal).
            if (localIsAttacker && !localIsVictim && e.TotalDamage >= 1f)
                SpawnNumber(e.HitPoint, Mathf.RoundToInt(e.TotalDamage), e.WasKill, e.ArmorDamage > e.HealthDamage);

            // Damage-direction indicator when the local player is being hit by someone off-screen-ish.
            if (localIsVictim && e.Attacker != null && !localIsAttacker)
            {
                _lastAttackerPos = e.Attacker.transform.position;
                _dirAlpha = 1f;
            }
        }

        private void OnKill(CombatHitEvent e)
        {
            // Kill feed for every death in the match.
            AddFeed(NameOf(e.Attacker), NameOf(e.Victim), IsLocalPlayer(e.Attacker), IsLocalPlayer(e.Victim));

            // Kill-confirm marker + ding only when the local player got the kill.
            if (IsLocalPlayer(e.Attacker) && !IsLocalPlayer(e.Victim))
            {
                _killConfirmAlpha = 1f;
                if (_audio != null && _confirmClip != null) _audio.PlayOneShot(_confirmClip, 0.6f);
            }
        }

        private bool IsLocalPlayer(GameObject go)
        {
            if (go == null || _player == null) return false;
            return go.transform.root == _player.transform.root || go == _player;
        }

        private string NameOf(GameObject go)
        {
            if (go == null) return "THE STORM";
            if (IsLocalPlayer(go)) return GameSettings.PlayerName.ToUpperInvariant();
            var c = go.GetComponentInParent<Combatant>();
            string n = c != null && !string.IsNullOrEmpty(c.DisplayName) ? c.DisplayName : go.name;
            return n.Replace("(Clone)", "").Trim().ToUpperInvariant();
        }

        // ---- per-frame --------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Floating numbers rise and fade.
            for (int i = 0; i < _numbers.Count; i++)
            {
                var n = _numbers[i];
                if (!n.Active) continue;
                n.Age += dt;
                if (n.Age >= n.Life) { n.Active = false; n.Rt.gameObject.SetActive(false); continue; }
                float k = n.Age / n.Life;
                n.Rt.anchoredPosition += n.Velocity * dt;
                var col = n.Text.color; col.a = 1f - k * k; n.Text.color = col;
                float scale = Mathf.Lerp(1.15f, 0.9f, k);
                n.Rt.localScale = new Vector3(scale, scale, 1f);
            }

            // Kill feed lines age out.
            for (int i = _feed.Count - 1; i >= 0; i--)
            {
                var line = _feed[i];
                line.Age += dt;
                if (line.Age >= FeedLife)
                {
                    Destroy(line.Rt.gameObject);
                    _feed.RemoveAt(i);
                    continue;
                }
                if (line.Age > FeedLife - 0.6f)
                {
                    var col = line.Text.color; col.a = (FeedLife - line.Age) / 0.6f; line.Text.color = col;
                }
                line.Rt.anchoredPosition = new Vector2(0f, -i * 40f);
            }

            // Kill-confirm fades.
            if (_killConfirm != null)
            {
                _killConfirmAlpha = Mathf.MoveTowards(_killConfirmAlpha, 0f, 2.2f * dt);
                _killConfirm.alpha = _killConfirmAlpha;
                _killConfirm.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.3f, _killConfirmAlpha);
            }

            // Damage-direction indicator rotates to face the last attacker and fades.
            if (_dirIndicator != null)
            {
                _dirAlpha = Mathf.MoveTowards(_dirAlpha, 0f, 0.6f * dt);
                if (_dirGroup != null) _dirGroup.alpha = _dirAlpha;
                if (_dirAlpha > 0f && _playerView != null)
                {
                    Vector3 to = _lastAttackerPos - _playerView.position;
                    to.y = 0f;
                    Vector3 fwd = _playerView.forward; fwd.y = 0f;
                    float signed = Vector3.SignedAngle(fwd, to, Vector3.up); // 0 = directly ahead
                    _dirIndicator.localRotation = Quaternion.Euler(0f, 0f, -signed);
                }
            }
        }

        // ---- spawning ---------------------------------------------------------------------------

        private void SpawnNumber(Vector3 worldPoint, int amount, bool kill, bool mostlyArmor)
        {
            if (_camera == null) return;
            Vector3 sp = _camera.WorldToScreenPoint(worldPoint);
            if (sp.z <= 0f) return; // behind camera

            FloatingNumber n = GetPooledNumber();
            n.Rt.gameObject.SetActive(true);
            n.Rt.position = new Vector3(sp.x, sp.y, 0f);
            n.Rt.anchoredPosition += new Vector2(Random.Range(-18f, 18f), 0f);
            n.Velocity = new Vector2(Random.Range(-10f, 10f), 70f);
            n.Age = 0f;
            n.Life = kill ? NumberLife * 1.3f : NumberLife;
            n.Active = true;
            n.Text.text = kill ? amount + "  ✖" : amount.ToString();
            n.Text.fontSize = kill ? 52 : amount >= 40 ? 44 : 36;
            n.Text.color = kill ? new Color(1f, 0.25f, 0.2f, 1f)
                : mostlyArmor ? new Color(0.55f, 0.8f, 1f, 1f)
                : new Color(1f, 0.95f, 0.85f, 1f);
        }

        private FloatingNumber GetPooledNumber()
        {
            for (int i = 0; i < _numbers.Count; i++)
                if (!_numbers[i].Active) return _numbers[i];

            var go = new GameObject("DamageNumber", typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 60f);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            var n = new FloatingNumber { Rt = rt, Text = t };
            _numbers.Add(n);
            return n;
        }

        private void AddFeed(string attacker, string victim, bool localAttacker, bool localVictim)
        {
            // Shift existing lines down; cap the count.
            while (_feed.Count >= MaxFeed)
            {
                Destroy(_feed[_feed.Count - 1].Rt.gameObject);
                _feed.RemoveAt(_feed.Count - 1);
            }

            var go = new GameObject("FeedLine", typeof(RectTransform));
            go.transform.SetParent(_feedRoot, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(560f, 36f);
            rt.anchoredPosition = Vector2.zero;

            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = 26;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleRight;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            string aCol = localAttacker ? "#7ED957" : "#D8DCE2";
            string vCol = localVictim ? "#FF5247" : "#D8DCE2";
            t.text = $"<color={aCol}>{attacker}</color>  <color=#FF8A1E>✖</color>  <color={vCol}>{victim}</color>";

            _feed.Insert(0, new FeedLine { Rt = rt, Text = t, Age = 0f });
        }

        // ---- construction -----------------------------------------------------------------------

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("CombatFeedCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60; // above the base CombatHUD (50), below the pause menu
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = canvas.GetComponent<RectTransform>();

            // Kill-feed anchor (top-right).
            var feedRoot = new GameObject("KillFeed", typeof(RectTransform));
            feedRoot.transform.SetParent(_root, false);
            var frt = feedRoot.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(1f, 1f);
            frt.anchoredPosition = new Vector2(-40f, -280f); // clear of the top-right minimap
            frt.sizeDelta = new Vector2(560f, 220f);
            _feedRoot = frt;
        }

        private void BuildKillConfirm()
        {
            var go = new GameObject("KillConfirm", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(_root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            _killConfirm = go.GetComponent<CanvasGroup>();
            _killConfirm.alpha = 0f;
            var col = new Color(1f, 0.2f, 0.15f, 1f);
            MakeTick(rt, new Vector2(20f, 20f), 45f, col);
            MakeTick(rt, new Vector2(-20f, 20f), -45f, col);
            MakeTick(rt, new Vector2(20f, -20f), -45f, col);
            MakeTick(rt, new Vector2(-20f, -20f), 45f, col);
        }

        private void MakeTick(RectTransform parent, Vector2 pos, float angle, Color col)
        {
            var go = new GameObject("Tick", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(5f, 18f);
            rt.anchoredPosition = pos;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
        }

        private void BuildDirectionIndicator()
        {
            var go = new GameObject("DamageDirection", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(_root, false);
            _dirIndicator = go.GetComponent<RectTransform>();
            _dirIndicator.anchorMin = _dirIndicator.anchorMax = new Vector2(0.5f, 0.5f);
            _dirIndicator.anchoredPosition = Vector2.zero;
            _dirIndicator.sizeDelta = new Vector2(260f, 260f);
            _dirGroup = go.GetComponent<CanvasGroup>();
            _dirGroup.alpha = 0f;

            // A red wedge sitting above centre; rotation points it at the attacker (0° = straight ahead).
            var wedge = new GameObject("Wedge", typeof(RectTransform), typeof(Image));
            wedge.transform.SetParent(_dirIndicator, false);
            var wrt = wedge.GetComponent<RectTransform>();
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(120f, 22f);
            wrt.anchoredPosition = new Vector2(0f, 120f);
            var img = wedge.GetComponent<Image>();
            img.color = new Color(1f, 0.2f, 0.15f, 0.9f);
            img.raycastTarget = false;
        }

        // A short two-blip ascending "ding" so the kill-confirm has audio without a dependency on the
        // Audio assembly (UI does not reference it). Generated once.
        private static AudioClip BuildConfirmClip()
        {
            int rate = 44100;
            int len = (int)(rate * 0.18f);
            var samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float freq = t < 0.08f ? 900f : 1350f;
                float env = Mathf.Exp(-t * 14f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
            }
            var clip = AudioClip.Create("KillConfirm", len, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
