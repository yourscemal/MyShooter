using MyShooter.Core;
using MyShooter.GameInput;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MyShooter.UI
{
    /// <summary>
    /// Builds the on-screen touch controls (movement stick, look pad, action buttons) at runtime
    /// and wires them to the shared <see cref="InputReader"/>. Only activates on touch devices, so
    /// the very same scene runs natively on desktop (keyboard/mouse/gamepad) and mobile.
    ///
    /// The HUD is constructed in code rather than authored as a prefab so it has no external asset
    /// dependencies and is trivial to restyle in one place; a later phase can swap it for a designed
    /// UI Toolkit / prefab layout without touching gameplay.
    /// </summary>
    public class MobileControlsHUD : MonoBehaviour
    {
        [SerializeField] private InputReader _input;
        [Tooltip("Build the touch UI even on non-touch devices (handy for previewing in the editor).")]
        [SerializeField] private bool _alwaysShow;

        [Header("Look")]
        [SerializeField] private float _lookSensitivity = 0.6f;

        private Font _font;
        private Sprite _knob;

        private void Start()
        {
            if (_input == null)
            {
                Debug.LogError($"{nameof(MobileControlsHUD)} on '{name}' has no InputReader assigned.", this);
                return;
            }

            if (!_alwaysShow && !PlatformService.ShouldUseTouchControls)
                return;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
                _font = Font.CreateDynamicFontFromOSFont("Arial", 28);
            _knob = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");

            EnsureEventSystem();
            BuildCanvas();
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // Added in code, the module has no actions assigned, so pointer/touch events would
            // never fire. AssignDefaultActions() wires up the standard UI pointer actions.
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("MobileControlsCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvas.GetComponent<RectTransform>();

            BuildLookPad(root);   // added first => sits behind the buttons for raycast priority
            BuildJoystick(root);
            BuildButtons(root);
        }

        // ----------------------------------------------------------------------------------

        private void BuildLookPad(RectTransform parent)
        {
            GameObject pad = NewUiObject("LookPad", parent);
            RectTransform rt = pad.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f); // right half of the screen
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = pad.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f); // invisible but raycast-able
            img.raycastTarget = true;

            pad.AddComponent<VirtualTouchLook>().Initialise(_input, _lookSensitivity);
        }

        private void BuildJoystick(RectTransform parent)
        {
            const float bgSize = 320f;
            const float handleSize = 140f;

            GameObject bg = NewUiObject("MoveJoystick", parent);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            AnchorBottomLeft(bgRt, new Vector2(260f, 260f), new Vector2(bgSize, bgSize));
            AddSprite(bg, new Color(1f, 1f, 1f, 0.22f), raycast: true);

            GameObject handle = NewUiObject("Handle", bgRt);
            RectTransform handleRt = handle.GetComponent<RectTransform>();
            handleRt.anchorMin = handleRt.anchorMax = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(handleSize, handleSize);
            handleRt.anchoredPosition = Vector2.zero;
            AddSprite(handle, new Color(1f, 1f, 1f, 0.45f), raycast: false);

            float radius = (bgSize - handleSize) * 0.5f;
            bg.AddComponent<VirtualJoystick>().Initialise(_input, bgRt, handleRt, radius);
        }

        private void BuildButtons(RectTransform parent)
        {
            // Right-thumb action cluster (anchored to the bottom-right corner).
            CreateHeldButton(parent, "Fire", new Vector2(-180f, 300f), 180f,
                new Color(0.85f, 0.25f, 0.25f, 0.55f), HeldButton.Fire);
            CreateHeldButton(parent, "Aim", new Vector2(-390f, 360f), 130f,
                new Color(1f, 1f, 1f, 0.4f), HeldButton.Aim);
            CreateMomentaryButton(parent, "Jump", new Vector2(-180f, 520f), 150f,
                new Color(1f, 1f, 1f, 0.4f), _input.TriggerVirtualJump);
            CreateMomentaryButton(parent, "Reload", new Vector2(-400f, 200f), 120f,
                new Color(1f, 1f, 1f, 0.4f), _input.TriggerVirtualReload);
            CreateHeldButton(parent, "Crouch", new Vector2(-180f, 130f), 120f,
                new Color(1f, 1f, 1f, 0.4f), HeldButton.Crouch);

            // Left-thumb helper next to the move stick.
            CreateHeldButton(parent, "Sprint", new Vector2(500f, 200f), 120f,
                new Color(1f, 1f, 1f, 0.4f), HeldButton.Sprint, anchorRight: false);

            // Loadout / loot / utility cluster (right side, above the fire group).
            CreateMomentaryButton(parent, "Swap", new Vector2(-560f, 360f), 110f,
                new Color(1f, 1f, 1f, 0.4f), _input.TriggerVirtualSwapWeapon);
            CreateMomentaryButton(parent, "Loot", new Vector2(-560f, 480f), 120f,
                new Color(0.4f, 0.7f, 1f, 0.5f), _input.TriggerVirtualInteract);
            CreateMomentaryButton(parent, "Nade", new Vector2(-560f, 200f), 110f,
                new Color(0.5f, 0.6f, 0.4f, 0.5f), _input.TriggerVirtualGrenade);
            CreateMomentaryButton(parent, "Heal", new Vector2(-700f, 280f), 110f,
                new Color(0.4f, 0.85f, 0.45f, 0.5f), _input.TriggerVirtualUse);

            // Scorestreak trigger (fires the next banked reward).
            CreateMomentaryButton(parent, "STRK", new Vector2(-700f, 420f), 110f,
                new Color(0.95f, 0.6f, 0.2f, 0.55f), _input.TriggerVirtualStreak);

            // Top-right system buttons (no Esc on a phone, so the pause + map + scoreboard live here).
            CreateTopRightButton(parent, "II", new Vector2(-40f, -40f), 90f,
                new Color(1f, 1f, 1f, 0.45f), _input.TriggerVirtualMenu);
            CreateTopRightButton(parent, "MAP", new Vector2(-150f, -40f), 90f,
                new Color(1f, 0.7f, 0.3f, 0.5f), _input.TriggerVirtualMap);
            CreateTopRightHeldButton(parent, "SCORE", new Vector2(-260f, -40f), 90f,
                new Color(0.5f, 0.7f, 1f, 0.45f), held => _input.SetVirtualScoreboard(held));
        }

        private void CreateTopRightHeldButton(RectTransform parent, string label, Vector2 pos, float size,
            Color color, System.Action<bool> onHeld)
        {
            GameObject go = NewUiObject(label, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = pos;
            AddSprite(go, color, raycast: true);
            if (_font != null)
            {
                GameObject text = NewUiObject("Label", rt);
                RectTransform trt = text.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
                var t = text.AddComponent<Text>();
                t.text = label; t.font = _font; t.fontSize = 22; t.alignment = TextAnchor.MiddleCenter;
                t.color = Color.white; t.raycastTarget = false;
            }
            go.AddComponent<VirtualButton>().InitialiseHeld(onHeld);
        }

        private void CreateTopRightButton(RectTransform parent, string label, Vector2 pos, float size,
            Color color, System.Action onPress)
        {
            GameObject go = NewUiObject(label, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = pos;
            AddSprite(go, color, raycast: true);
            if (_font != null)
            {
                GameObject text = NewUiObject("Label", rt);
                RectTransform trt = text.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
                var t = text.AddComponent<Text>();
                t.text = label; t.font = _font; t.fontSize = 26; t.alignment = TextAnchor.MiddleCenter;
                t.color = Color.white; t.raycastTarget = false;
            }
            go.AddComponent<VirtualButton>().InitialiseMomentary(onPress);
        }

        private void CreateHeldButton(RectTransform parent, string label, Vector2 pos, float size,
            Color color, HeldButton button, bool anchorRight = true)
        {
            GameObject go = CreateButtonBase(parent, label, pos, size, color, anchorRight);
            go.AddComponent<VirtualButton>().InitialiseHeld(pressed => _input.SetVirtualButton(button, pressed));
        }

        private void CreateMomentaryButton(RectTransform parent, string label, Vector2 pos, float size,
            Color color, System.Action onPress, bool anchorRight = true)
        {
            GameObject go = CreateButtonBase(parent, label, pos, size, color, anchorRight);
            go.AddComponent<VirtualButton>().InitialiseMomentary(onPress);
        }

        private GameObject CreateButtonBase(RectTransform parent, string label, Vector2 pos, float size,
            Color color, bool anchorRight)
        {
            GameObject go = NewUiObject(label, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            if (anchorRight)
                AnchorBottomRight(rt, pos, new Vector2(size, size));
            else
                AnchorBottomLeft(rt, pos, new Vector2(size, size));
            AddSprite(go, color, raycast: true);

            // Only add a label when a usable font is available — a fontless Text spams
            // "Can't Generate Mesh, No Font Asset has been assigned" every frame.
            if (_font != null)
            {
                GameObject text = NewUiObject("Label", rt);
                RectTransform trt = text.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = trt.offsetMax = Vector2.zero;
                var t = text.AddComponent<Text>();
                t.text = label;
                t.font = _font;
                t.fontSize = 28;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = Color.white;
                t.raycastTarget = false;
            }

            return go;
        }

        // ---- small UGUI helpers ----------------------------------------------------------

        private static GameObject NewUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private void AddSprite(GameObject go, Color color, bool raycast)
        {
            var img = go.AddComponent<Image>();
            img.sprite = _knob;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
        }

        private static void AnchorBottomLeft(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
        }

        private static void AnchorBottomRight(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
        }
    }
}
