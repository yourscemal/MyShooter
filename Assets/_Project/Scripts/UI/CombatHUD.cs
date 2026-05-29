using MyShooter.Combat;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Minimal combat HUD built at runtime: a centre crosshair, an ammo readout, a hitmarker that
    /// flashes when a shot connects, a player health readout, and a red damage flash when the player is
    /// hit. Binds to the equipped <see cref="Weapon"/> and player <see cref="Health"/> events, so it
    /// stays in sync without polling. Shown on every platform (desktop and mobile).
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [SerializeField] private Weapon _weapon;
        [SerializeField] private Health _playerHealth;
        [SerializeField] private Color _crosshairColor = new(1f, 1f, 1f, 0.75f);
        [SerializeField] private Color _hitmarkerColor = new(1f, 0.3f, 0.3f, 1f);
        [SerializeField] private float _hitmarkerFadeSpeed = 6f;
        [SerializeField] private float _damageFlashFadeSpeed = 2.5f;

        private Font _font;
        private Text _ammoText;
        private Text _healthText;
        private CanvasGroup _hitmarker;
        private Image _damageFlash;
        private float _hitmarkerAlpha;
        private float _damageFlashAlpha;

        private void Start()
        {
            if (_weapon == null)
            {
                Debug.LogError($"{nameof(CombatHUD)} on '{name}' has no Weapon assigned.", this);
                return;
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
                _font = Font.CreateDynamicFontFromOSFont("Arial", 24);

            BuildCanvas();

            _weapon.AmmoChanged += OnAmmoChanged;
            _weapon.HitRegistered += OnHitRegistered;
            _weapon.ReloadStarted += OnReloadStarted;
            OnAmmoChanged(_weapon.Magazine, _weapon.Reserve);

            if (_playerHealth != null)
            {
                _playerHealth.Changed += OnPlayerHealthChanged;
                _playerHealth.Damaged += OnPlayerDamaged;
                OnPlayerHealthChanged(_playerHealth.Current, _playerHealth.Max);
            }
        }

        private void OnDestroy()
        {
            if (_weapon != null)
            {
                _weapon.AmmoChanged -= OnAmmoChanged;
                _weapon.HitRegistered -= OnHitRegistered;
                _weapon.ReloadStarted -= OnReloadStarted;
            }
            if (_playerHealth != null)
            {
                _playerHealth.Changed -= OnPlayerHealthChanged;
                _playerHealth.Damaged -= OnPlayerDamaged;
            }
        }

        private void Update()
        {
            if (_hitmarker != null)
            {
                _hitmarkerAlpha = Mathf.MoveTowards(_hitmarkerAlpha, 0f, _hitmarkerFadeSpeed * Time.deltaTime);
                _hitmarker.alpha = _hitmarkerAlpha;
            }
            if (_damageFlash != null)
            {
                _damageFlashAlpha = Mathf.MoveTowards(_damageFlashAlpha, 0f, _damageFlashFadeSpeed * Time.deltaTime);
                Color c = _damageFlash.color;
                c.a = _damageFlashAlpha;
                _damageFlash.color = c;
            }
        }

        private void OnAmmoChanged(int magazine, int reserve)
        {
            if (_ammoText != null)
                _ammoText.text = $"{magazine} / {reserve}";
        }

        private void OnHitRegistered(bool damageable)
        {
            if (damageable)
                _hitmarkerAlpha = 1f;
        }

        private void OnReloadStarted()
        {
            if (_ammoText != null)
                _ammoText.text = "RELOAD";
        }

        private void OnPlayerHealthChanged(float current, float max)
        {
            if (_healthText != null)
                _healthText.text = $"HP {Mathf.CeilToInt(current)}";
        }

        private void OnPlayerDamaged(DamageInfo _) => _damageFlashAlpha = 0.5f;

        // ---- construction ----------------------------------------------------------------

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("CombatHUDCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50; // under the touch HUD (100)

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvas.GetComponent<RectTransform>();
            BuildDamageFlash(root); // first => behind everything else
            BuildCrosshair(root);
            BuildHitmarker(root);
            BuildAmmo(root);
            BuildHealth(root);
        }

        private void BuildDamageFlash(RectTransform parent)
        {
            var go = new GameObject("DamageFlash", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _damageFlash = go.GetComponent<Image>();
            _damageFlash.color = new Color(0.7f, 0f, 0f, 0f);
            _damageFlash.raycastTarget = false;
        }

        private void BuildHealth(RectTransform parent)
        {
            var go = new GameObject("Health", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(48f, 36f);
            rt.sizeDelta = new Vector2(280f, 70f);

            _healthText = go.AddComponent<Text>();
            _healthText.font = _font;
            _healthText.fontSize = 44;
            _healthText.alignment = TextAnchor.LowerLeft;
            _healthText.color = new Color(1f, 1f, 1f, 0.9f);
            _healthText.raycastTarget = false;
            _healthText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _healthText.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private void BuildCrosshair(RectTransform parent)
        {
            // centre dot + four ticks
            CreateBar(parent, "Dot", new Vector2(4f, 4f), Vector2.zero, _crosshairColor);
            CreateBar(parent, "Up", new Vector2(2f, 12f), new Vector2(0f, 16f), _crosshairColor);
            CreateBar(parent, "Down", new Vector2(2f, 12f), new Vector2(0f, -16f), _crosshairColor);
            CreateBar(parent, "Left", new Vector2(12f, 2f), new Vector2(-16f, 0f), _crosshairColor);
            CreateBar(parent, "Right", new Vector2(12f, 2f), new Vector2(16f, 0f), _crosshairColor);
        }

        private void BuildHitmarker(RectTransform parent)
        {
            var go = new GameObject("Hitmarker", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            _hitmarker = go.GetComponent<CanvasGroup>();
            _hitmarker.alpha = 0f;

            // four diagonal ticks forming an X
            CreateRotatedTick(rt, new Vector2(14f, 0f), 45f);
            CreateRotatedTick(rt, new Vector2(-14f, 0f), 45f);
            CreateRotatedTick(rt, new Vector2(0f, 14f), -45f);
            CreateRotatedTick(rt, new Vector2(0f, -14f), -45f);
        }

        private void CreateRotatedTick(RectTransform parent, Vector2 pos, float angle)
        {
            Image img = CreateBar(parent, "Tick", new Vector2(3f, 12f), pos, _hitmarkerColor);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void BuildAmmo(RectTransform parent)
        {
            var go = new GameObject("Ammo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-48f, 36f);
            rt.sizeDelta = new Vector2(280f, 70f);

            _ammoText = go.AddComponent<Text>();
            _ammoText.font = _font;
            _ammoText.fontSize = 44;
            _ammoText.alignment = TextAnchor.LowerRight;
            _ammoText.color = new Color(1f, 1f, 1f, 0.9f);
            _ammoText.raycastTarget = false;
            _ammoText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _ammoText.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static Image CreateBar(RectTransform parent, string name, Vector2 size, Vector2 pos, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}
