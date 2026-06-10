using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.Player;
using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// The in-match player HUD, built at runtime: centre crosshair + hitmarker, a bottom-left
    /// health (and armour) bar with numbers and a low-health pulse, and a bottom-right block with the
    /// active weapon's ammo / name / fire-mode, a weapon-slot strip showing the whole loadout (active
    /// highlighted), and a grenade-equipment slot with its count. Binds to the player's <see cref="Weapon"/>,
    /// <see cref="Health"/>, <see cref="PlayerLoadout"/>, and <see cref="GrenadeThrower"/> events so it stays
    /// in sync without polling. Shared by every mode (team deathmatch and battle royale).
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [SerializeField] private Weapon _weapon;
        [SerializeField] private Health _playerHealth;
        [SerializeField] private PlayerLoadout _loadout;
        [SerializeField] private GrenadeThrower _grenades;
        [SerializeField] private PlayerLooter _looter;
        [SerializeField] private PlayerInventory _inventory;
        [SerializeField] private Color _crosshairColor = new(1f, 1f, 1f, 0.8f);
        [SerializeField] private Color _hitmarkerColor = new(1f, 0.3f, 0.3f, 1f);

        private const float HealthBarWidth = 360f;
        private static readonly Color Healthy = new(0.45f, 0.85f, 0.4f, 1f);
        private static readonly Color Hurt = new(0.9f, 0.25f, 0.2f, 1f);
        private static readonly Color ArmorColor = new(0.4f, 0.7f, 1f, 1f);

        private Font _font;
        private Text _ammoText;
        private Text _weaponNameText;
        private Text _grenadeCountText;
        private Text _consumableText;
        private Text _usingText;
        private Text _healthNumber;
        private RectTransform _healthFill;
        private RectTransform _armorFill;
        private GameObject _armorRow;
        private Image _healthFillImg;
        private CanvasGroup _hitmarker;
        private Image _damageFlash;
        private Text _promptText;
        private RectTransform _slotsRoot;
        private readonly List<Image> _slotBoxes = new();
        private readonly List<Text> _slotLabels = new();

        private float _hitmarkerAlpha;
        private float _damageFlashAlpha;
        private float _healthNorm = 1f;

        // Dynamic crosshair: the four arms breathe with effective spread, movement, airtime and fire bloom,
        // and snap tight while aiming — so the reticle communicates real accuracy instead of sitting static.
        private readonly List<RectTransform> _crossBars = new();
        private readonly List<Vector2> _crossDirs = new();
        private FirstPersonController _playerController;
        private PlayerWeapons _playerWeapons;
        private float _crossBloom;
        private float _crossOffset = 16f;

        private void Start()
        {
            if (_weapon == null) { Debug.LogError($"{nameof(CombatHUD)} on '{name}' has no Weapon assigned.", this); return; }
            if (_playerHealth != null)
            {
                if (_loadout == null) _loadout = _playerHealth.GetComponent<PlayerLoadout>();
                if (_grenades == null) _grenades = _playerHealth.GetComponent<GrenadeThrower>();
            }
            if (_loadout == null) _loadout = FindFirstObjectByType<PlayerLoadout>();
            if (_grenades == null) _grenades = FindFirstObjectByType<GrenadeThrower>();
            if (_looter == null) _looter = FindFirstObjectByType<PlayerLooter>();
            if (_inventory == null && _playerHealth != null) _inventory = _playerHealth.GetComponent<PlayerInventory>();
            if (_inventory == null) _inventory = FindFirstObjectByType<PlayerInventory>();
            if (_playerHealth != null)
            {
                _playerController = _playerHealth.GetComponent<FirstPersonController>();
                _playerWeapons = _playerHealth.GetComponent<PlayerWeapons>();
            }
            if (_playerController == null) _playerController = FindFirstObjectByType<FirstPersonController>();
            if (_playerWeapons == null) _playerWeapons = FindFirstObjectByType<PlayerWeapons>();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 24);

            BuildCanvas();

            _weapon.AmmoChanged += OnAmmoChanged;
            _weapon.HitRegistered += OnHitRegistered;
            _weapon.ReloadStarted += OnReloadStarted;
            _weapon.Fired += OnFiredBloom;
            OnAmmoChanged(_weapon.Magazine, _weapon.Reserve);

            if (_playerHealth != null)
            {
                _playerHealth.Changed += OnHealthChanged;
                _playerHealth.ArmorChanged += OnArmorChanged;
                _playerHealth.Damaged += OnPlayerDamaged;
                OnHealthChanged(_playerHealth.Current, _playerHealth.Max);
                OnArmorChanged(_playerHealth.Armor, _playerHealth.MaxArmor);
            }
            if (_loadout != null)
            {
                _loadout.ActiveSlotChanged += OnActiveSlotChanged;
                _loadout.LoadoutReady += RebuildSlots;
                RebuildSlots();
            }
            if (_grenades != null)
            {
                _grenades.CountChanged += OnGrenadeCount;
                OnGrenadeCount(_grenades.Count);
            }
            if (_looter != null)
                _looter.PromptChanged += OnPrompt;
            if (_inventory != null)
            {
                _inventory.Changed += OnInventoryChanged;
                _inventory.UsingChanged += OnUsing;
                OnInventoryChanged();
            }
        }

        private void OnDestroy()
        {
            if (_weapon != null)
            {
                _weapon.AmmoChanged -= OnAmmoChanged;
                _weapon.HitRegistered -= OnHitRegistered;
                _weapon.ReloadStarted -= OnReloadStarted;
                _weapon.Fired -= OnFiredBloom;
            }
            if (_playerHealth != null)
            {
                _playerHealth.Changed -= OnHealthChanged;
                _playerHealth.ArmorChanged -= OnArmorChanged;
                _playerHealth.Damaged -= OnPlayerDamaged;
            }
            if (_loadout != null)
            {
                _loadout.ActiveSlotChanged -= OnActiveSlotChanged;
                _loadout.LoadoutReady -= RebuildSlots;
            }
            if (_grenades != null)
                _grenades.CountChanged -= OnGrenadeCount;
            if (_looter != null)
                _looter.PromptChanged -= OnPrompt;
            if (_inventory != null)
            {
                _inventory.Changed -= OnInventoryChanged;
                _inventory.UsingChanged -= OnUsing;
            }
        }

        private void OnInventoryChanged()
        {
            if (_consumableText == null || _inventory == null) return;
            _consumableText.text =
                $"<color=#73D96B>MEDS {_inventory.HealCount}</color>   <color=#5FB0FF>ARMOR {_inventory.ArmorCount}</color>   <size=18><color=#9AA0A8>[H] use</color></size>";
        }

        private void OnUsing(bool using_)
        {
            if (_usingText != null) _usingText.enabled = using_;
        }

        private void OnPrompt(string text)
        {
            if (_promptText == null) return;
            _promptText.text = text ?? "";
            _promptText.enabled = !string.IsNullOrEmpty(text);
        }

        private void Update()
        {
            if (_hitmarker != null)
            {
                _hitmarkerAlpha = Mathf.MoveTowards(_hitmarkerAlpha, 0f, 6f * Time.deltaTime);
                _hitmarker.alpha = _hitmarkerAlpha;
            }
            if (_damageFlash != null)
            {
                _damageFlashAlpha = Mathf.MoveTowards(_damageFlashAlpha, 0f, 2.5f * Time.deltaTime);
                var c = _damageFlash.color; c.a = _damageFlashAlpha; _damageFlash.color = c;
            }
            if (_healthFillImg != null && _healthNorm <= 0.3f)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                _healthFillImg.color = Color.Lerp(Hurt, new Color(1f, 0.5f, 0.3f), p);
            }
            TickCrosshair(Time.deltaTime);
        }

        /// <summary>Eases the crosshair arms toward an offset that reflects current real accuracy.</summary>
        private void TickCrosshair(float dt)
        {
            if (_crossBars.Count == 0) return;
            _crossBloom = Mathf.MoveTowards(_crossBloom, 0f, 4.5f * dt);

            bool aiming = _playerWeapons != null && _playerWeapons.IsAiming;
            bool melee = _weapon != null && _weapon.Config != null && _weapon.Config.IsMelee;
            float spread01 = !melee && _weapon != null && _weapon.Config != null
                ? Mathf.Clamp01(_weapon.EffectiveSpread / 5f) : 0f;
            float move01 = _playerController != null ? _playerController.NormalizedSpeed : 0f;
            float air = _playerController != null && !_playerController.IsGrounded ? 1f : 0f;
            float crouch = _playerController != null && _playerController.IsCrouching ? -4f : 0f;

            float target = aiming
                ? 8f // sights are up — the reticle pulls in tight
                : 14f + 18f * spread01 + 12f * move01 + 10f * air + crouch + 20f * _crossBloom;
            _crossOffset = Mathf.Lerp(_crossOffset, target, 1f - Mathf.Exp(-14f * dt));

            for (int i = 0; i < _crossBars.Count; i++)
                _crossBars[i].anchoredPosition = _crossDirs[i] * _crossOffset;
        }

        private void OnFiredBloom() => _crossBloom = Mathf.Min(1f, _crossBloom + 0.5f);

        // ---- event handlers --------------------------------------------------------------

        private void OnAmmoChanged(int magazine, int reserve)
        {
            if (_ammoText != null)
            {
                bool melee = _weapon != null && _weapon.Config != null && _weapon.Config.IsMelee;
                _ammoText.text = melee ? "" : $"{magazine} <size=30><color=#9AA0A8>/ {reserve}</color></size>";
            }
            RefreshWeaponName();
        }

        private void OnReloadStarted()
        {
            if (_ammoText != null) _ammoText.text = "<color=#FFB000>RELOADING</color>";
        }

        private void OnHitRegistered(bool damageable)
        {
            if (damageable) _hitmarkerAlpha = 1f;
        }

        private void OnHealthChanged(float current, float max)
        {
            _healthNorm = max > 0f ? current / max : 0f;
            if (_healthFill != null) _healthFill.sizeDelta = new Vector2(HealthBarWidth * _healthNorm, _healthFill.sizeDelta.y);
            if (_healthNumber != null) _healthNumber.text = Mathf.CeilToInt(current).ToString();
            if (_healthFillImg != null && _healthNorm > 0.3f)
                _healthFillImg.color = Color.Lerp(Hurt, Healthy, Mathf.InverseLerp(0.3f, 1f, _healthNorm));
        }

        private void OnArmorChanged(float current, float max)
        {
            if (_armorRow != null) _armorRow.SetActive(max > 0f);
            if (_armorFill != null && max > 0f)
                _armorFill.sizeDelta = new Vector2(HealthBarWidth * (current / max), _armorFill.sizeDelta.y);
        }

        private void OnPlayerDamaged(DamageInfo _) => _damageFlashAlpha = 0.5f;

        private void OnGrenadeCount(int count)
        {
            if (_grenadeCountText != null) _grenadeCountText.text = count.ToString();
        }

        private void OnActiveSlotChanged(int slot) => RefreshSlotHighlight(slot);

        private void RefreshWeaponName()
        {
            if (_weaponNameText == null) return;
            WeaponConfig cfg = _weapon != null ? _weapon.Config : null;
            if (cfg == null) { _weaponNameText.text = ""; return; }
            string mode = cfg.IsMelee ? "MELEE" : cfg.FireMode == FireMode.Auto ? "AUTO" : "SEMI";
            string rarity = RarityPalette.Hex(cfg.Rarity);
            int atts = _loadout != null && _loadout.ActiveAttachments != null ? _loadout.ActiveAttachments.Count : 0;
            string attStr = atts > 0 ? $"  <size=18><color=#FFB000>+{atts}</color></size>" : "";
            _weaponNameText.text =
                $"<color=#{rarity}>{cfg.DisplayName.ToUpperInvariant()}</color>  <size=20><color=#9AA0A8>{mode}</color></size>{attStr}";
        }

        // ---- weapon slots ----------------------------------------------------------------

        private void RebuildSlots()
        {
            foreach (var b in _slotBoxes) if (b != null) Destroy(b.gameObject);
            _slotBoxes.Clear(); _slotLabels.Clear();
            if (_loadout == null || _loadout.Weapons == null || _slotsRoot == null) return;

            var weapons = _loadout.Weapons;
            for (int i = 0; i < weapons.Length; i++)
            {
                var boxGo = new GameObject($"Slot{i}", typeof(RectTransform), typeof(Image));
                boxGo.transform.SetParent(_slotsRoot, false);
                var box = boxGo.GetComponent<Image>();
                box.color = MenuStyle.Panel;
                box.raycastTarget = false;
                var rt = box.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
                rt.sizeDelta = new Vector2(230f, 52f);
                rt.anchoredPosition = new Vector2(0f, i * 60f);

                var label = MakeText(rt, "Label", $"{i + 1}  {(weapons[i] != null ? weapons[i].DisplayName : "—")}",
                    24, TextAnchor.MiddleLeft, MenuStyle.Text);
                label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(16f, 0f); label.rectTransform.offsetMax = new Vector2(-10f, 0f);

                _slotBoxes.Add(box);
                _slotLabels.Add(label);
            }
            RefreshSlotHighlight(_loadout.ActiveSlot);
            RefreshWeaponName();
        }

        private void RefreshSlotHighlight(int active)
        {
            for (int i = 0; i < _slotBoxes.Count; i++)
            {
                bool on = i == active;
                _slotBoxes[i].color = on ? MenuStyle.Accent : MenuStyle.Panel;
                _slotLabels[i].color = on ? Color.black : MenuStyle.Text;
            }
        }

        // ---- construction ----------------------------------------------------------------

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("CombatHUDCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvas.GetComponent<RectTransform>();

            BuildDamageFlash(root);
            BuildCrosshair(root);
            BuildHitmarker(root);
            BuildHealth(root);
            BuildAmmo(root);
            BuildWeaponSlots(root);
            BuildGrenade(root);
            BuildConsumables(root);
            BuildPrompt(root);
        }

        private void BuildConsumables(RectTransform parent)
        {
            _consumableText = MakeText(parent, "Consumables", "", 30, TextAnchor.LowerLeft, Color.white);
            var rt = _consumableText.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(56f, 190f);
            rt.sizeDelta = new Vector2(460f, 40f);

            _usingText = MakeText(parent, "Using", "USING…", 40, TextAnchor.MiddleCenter, new Color(0.7f, 0.95f, 0.7f));
            _usingText.fontStyle = FontStyle.Bold;
            var urt = _usingText.rectTransform;
            urt.anchorMin = urt.anchorMax = urt.pivot = new Vector2(0.5f, 0.5f);
            urt.anchoredPosition = new Vector2(0f, -160f);
            urt.sizeDelta = new Vector2(500f, 50f);
            _usingText.enabled = false;
        }

        private void BuildPrompt(RectTransform parent)
        {
            _promptText = MakeText(parent, "LootPrompt", "", 34, TextAnchor.MiddleCenter, Color.white);
            _promptText.fontStyle = FontStyle.Bold;
            var rt = _promptText.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -120f);
            rt.sizeDelta = new Vector2(900f, 44f);
            _promptText.enabled = false;
        }

        private void BuildDamageFlash(RectTransform parent)
        {
            var go = new GameObject("DamageFlash", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>());
            _damageFlash = go.GetComponent<Image>();
            _damageFlash.color = new Color(0.7f, 0f, 0f, 0f);
            _damageFlash.raycastTarget = false;
        }

        private void BuildHealth(RectTransform parent)
        {
            var panel = new GameObject("HealthPanel", typeof(RectTransform));
            panel.transform.SetParent(parent, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = new Vector2(56f, 56f);
            prt.sizeDelta = new Vector2(HealthBarWidth + 90f, 120f);

            _armorRow = new GameObject("ArmorRow", typeof(RectTransform));
            _armorRow.transform.SetParent(prt, false);
            var art = _armorRow.GetComponent<RectTransform>();
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 0f);
            art.anchoredPosition = new Vector2(0f, 72f);
            art.sizeDelta = new Vector2(HealthBarWidth, 12f);
            var armorBg = AddImage(art, "ArmorBg", new Color(0.1f, 0.12f, 0.16f, 0.9f));
            armorBg.rectTransform.anchorMin = armorBg.rectTransform.anchorMax = armorBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            armorBg.rectTransform.sizeDelta = new Vector2(HealthBarWidth, 12f);
            var armorFillImg = AddImage(art, "ArmorFill", ArmorColor);
            _armorFill = armorFillImg.rectTransform;
            _armorFill.anchorMin = _armorFill.anchorMax = _armorFill.pivot = new Vector2(0f, 0.5f);
            _armorFill.anchoredPosition = Vector2.zero;
            _armorFill.sizeDelta = new Vector2(HealthBarWidth, 12f);
            _armorRow.SetActive(false);

            var bg = AddImage(prt, "HealthBg", new Color(0.08f, 0.1f, 0.13f, 0.92f));
            var bgrt = bg.rectTransform;
            bgrt.anchorMin = bgrt.anchorMax = bgrt.pivot = new Vector2(0f, 0f);
            bgrt.anchoredPosition = new Vector2(0f, 36f);
            bgrt.sizeDelta = new Vector2(HealthBarWidth, 26f);

            _healthFillImg = AddImage(bgrt, "HealthFill", Healthy);
            _healthFill = _healthFillImg.rectTransform;
            _healthFill.anchorMin = _healthFill.anchorMax = _healthFill.pivot = new Vector2(0f, 0.5f);
            _healthFill.anchoredPosition = Vector2.zero;
            _healthFill.sizeDelta = new Vector2(HealthBarWidth, 26f);

            _healthNumber = MakeText(prt, "HealthNum", "100", 40, TextAnchor.LowerLeft, Color.white);
            _healthNumber.fontStyle = FontStyle.Bold;
            var hnrt = _healthNumber.rectTransform;
            hnrt.anchorMin = hnrt.anchorMax = hnrt.pivot = new Vector2(0f, 0f);
            hnrt.anchoredPosition = Vector2.zero;
            hnrt.sizeDelta = new Vector2(200f, 40f);
        }

        private void BuildAmmo(RectTransform parent)
        {
            _ammoText = MakeText(parent, "Ammo", "30 / 120", 56, TextAnchor.LowerRight, Color.white);
            _ammoText.fontStyle = FontStyle.Bold;
            var rt = _ammoText.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-56f, 56f);
            rt.sizeDelta = new Vector2(420f, 70f);

            _weaponNameText = MakeText(parent, "WeaponName", "", 26, TextAnchor.LowerRight, MenuStyle.Text);
            var wrt = _weaponNameText.rectTransform;
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(1f, 0f);
            wrt.anchoredPosition = new Vector2(-56f, 128f);
            wrt.sizeDelta = new Vector2(500f, 34f);
        }

        private void BuildWeaponSlots(RectTransform parent)
        {
            var go = new GameObject("WeaponSlots", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _slotsRoot = go.GetComponent<RectTransform>();
            _slotsRoot.anchorMin = _slotsRoot.anchorMax = _slotsRoot.pivot = new Vector2(1f, 0f);
            _slotsRoot.anchoredPosition = new Vector2(-56f, 180f);
            _slotsRoot.sizeDelta = new Vector2(230f, 130f);
        }

        private void BuildGrenade(RectTransform parent)
        {
            var box = AddImage(parent, "GrenadeSlot", MenuStyle.Panel);
            var rt = box.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-300f, 56f);
            rt.sizeDelta = new Vector2(64f, 64f);

            var pip = AddImage(rt, "Pip", new Color(0.4f, 0.5f, 0.35f, 1f));
            pip.rectTransform.anchorMin = pip.rectTransform.anchorMax = pip.rectTransform.pivot = new Vector2(0.5f, 0.62f);
            pip.rectTransform.sizeDelta = new Vector2(22f, 26f);

            var label = MakeText(rt, "GLabel", "G", 16, TextAnchor.UpperLeft, MenuStyle.Muted);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(6f, -4f);
            label.rectTransform.sizeDelta = new Vector2(30f, 22f);

            _grenadeCountText = MakeText(rt, "GCount", "2", 30, TextAnchor.LowerRight, Color.white);
            _grenadeCountText.fontStyle = FontStyle.Bold;
            _grenadeCountText.rectTransform.anchorMin = Vector2.zero; _grenadeCountText.rectTransform.anchorMax = Vector2.one;
            _grenadeCountText.rectTransform.offsetMin = new Vector2(0f, 2f); _grenadeCountText.rectTransform.offsetMax = new Vector2(-8f, 0f);
        }

        private void BuildCrosshair(RectTransform parent)
        {
            CreateBar(parent, "Dot", new Vector2(4f, 4f), Vector2.zero, _crosshairColor);
            AddCrossArm(parent, "Up", new Vector2(2f, 12f), Vector2.up);
            AddCrossArm(parent, "Down", new Vector2(2f, 12f), Vector2.down);
            AddCrossArm(parent, "Left", new Vector2(12f, 2f), Vector2.left);
            AddCrossArm(parent, "Right", new Vector2(12f, 2f), Vector2.right);
        }

        /// <summary>One crosshair arm, registered so <see cref="TickCrosshair"/> can slide it along its axis.</summary>
        private void AddCrossArm(RectTransform parent, string name, Vector2 size, Vector2 dir)
        {
            Image bar = CreateBar(parent, name, size, dir * _crossOffset, _crosshairColor);
            _crossBars.Add(bar.rectTransform);
            _crossDirs.Add(dir);
        }

        private void BuildHitmarker(RectTransform parent)
        {
            var go = new GameObject("Hitmarker", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
            _hitmarker = go.GetComponent<CanvasGroup>();
            _hitmarker.alpha = 0f;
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

        // ---- helpers ---------------------------------------------------------------------

        private static Image AddImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Text MakeText(Transform parent, string name, string content, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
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

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
