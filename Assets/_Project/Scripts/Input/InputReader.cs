using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MyShooter.GameInput
{
    /// <summary>
    /// Buttons that the on-screen touch UI can drive in a "held" fashion.
    /// (Named distinctly from the <c>VirtualButton</c> UI component to avoid ambiguity.)
    /// </summary>
    public enum HeldButton
    {
        Sprint,
        Crouch,
        Aim,
        Fire,
    }

    /// <summary>
    /// The single source of truth for player input across every platform.
    ///
    /// Gameplay code never touches Unity's Input System directly: it reads the simple
    /// properties (<see cref="MoveInput"/>, <see cref="LookInput"/>, <see cref="FireHeld"/> ...)
    /// and subscribes to the discrete events (<see cref="JumpPerformed"/>, <see cref="ReloadPerformed"/>).
    ///
    /// Two providers feed this reader and are merged transparently:
    ///   1. Unity Input System  -> keyboard &amp; mouse and gamepad bindings (built in code below).
    ///   2. The on-screen touch UI -> calls the <c>SetVirtual*</c> / <c>TriggerVirtual*</c> methods.
    ///
    /// It is a <see cref="ScriptableObject"/> so a single shared asset can be referenced by the
    /// player, the HUD, and (in a later phase) menus, decoupling them from each other. Building the
    /// action set in code keeps Phase 1 free of editor-generated asset GUIDs while remaining easy to
    /// migrate to a <c>.inputactions</c> asset later (see docs/ROADMAP.md).
    /// </summary>
    [CreateAssetMenu(menuName = "MyShooter/Input Reader", fileName = "InputReader")]
    public class InputReader : ScriptableObject
    {
        // ---- Discrete (momentary) events -------------------------------------------------
        public event Action JumpPerformed;
        public event Action ReloadPerformed;
        public event Action SwapWeaponPerformed;
        public event Action GrenadePerformed;
        public event Action InteractPerformed;
        /// <summary>Raised on Escape / gamepad Start — toggles the in-game pause menu.</summary>
        public event Action MenuTogglePerformed;
        /// <summary>Raised on the use-item key (heal/armour). </summary>
        public event Action UsePerformed;
        /// <summary>Raised on the map key (M) — toggles the full-screen map.</summary>
        public event Action MapTogglePerformed;
        /// <summary>Place a contextual ping (location / enemy / loot) where the player is looking.</summary>
        public event Action PingPerformed;
        /// <summary>Raised on the scorestreak key (X / gamepad left shoulder) — activates the next ready streak.</summary>
        public event Action StreakPerformed;

        // ---- Continuous axes (polled by gameplay each frame) -----------------------------

        /// <summary>Normalised movement intent. x = strafe, y = forward/back. Range [-1, 1].</summary>
        public Vector2 MoveInput => _virtualMoveActive ? _virtualMove : ReadVector(_move);

        /// <summary>
        /// Look intent for this frame. Mouse / touch report a per-frame pixel delta; gamepad
        /// sticks report a sustained [-1, 1] value. Use <see cref="IsLookDelta"/> to scale correctly.
        /// </summary>
        public Vector2 LookInput
        {
            get
            {
                if (_virtualLookActive)
                {
                    // Touch look is a delta accumulated since the last read: consume it.
                    Vector2 delta = _virtualLook;
                    _virtualLook = Vector2.zero;
                    return delta;
                }
                return ReadVector(_look);
            }
        }

        /// <summary>
        /// True when <see cref="LookInput"/> is a frame delta (mouse / touch drag), false when it is
        /// a sustained stick value. Controllers multiply stick look by Time.deltaTime, deltas not.
        /// </summary>
        public bool IsLookDelta => _virtualLookActive || _lookFromPointer;

        // ---- Held buttons (merged system OR virtual) -------------------------------------
        public bool SprintHeld => ReadButton(_sprint) || _virtualSprint;
        public bool CrouchHeld => ReadButton(_crouch) || _virtualCrouch;
        public bool AimHeld => ReadButton(_aim) || _virtualAim;
        public bool FireHeld => ReadButton(_fire) || _virtualFire;
        /// <summary>Interact held (E / gamepad west) — used to channel a squad revive.</summary>
        public bool InteractHeld => ReadButton(_interact);
        /// <summary>Scoreboard held (Tab / gamepad select) — shows the live scoreboard while held.</summary>
        public bool ScoreboardHeld => ReadButton(_scoreboard) || _virtualScoreboard;

        // ---- Backing input actions -------------------------------------------------------
        private InputActionAsset _asset;
        private InputActionMap _playerMap;
        private InputAction _move, _look, _jump, _sprint, _crouch, _fire, _aim, _reload, _swapWeapon, _grenade, _interact, _menu, _use, _map, _ping, _scoreboard, _streak;
        private bool _callbacksHooked;
        private bool _lookFromPointer;

        // ---- Virtual (touch) state -------------------------------------------------------
        private Vector2 _virtualMove;
        private bool _virtualMoveActive;
        private Vector2 _virtualLook;
        private bool _virtualLookActive;
        private bool _virtualSprint, _virtualCrouch, _virtualAim, _virtualFire, _virtualScoreboard;

        // =================================================================================
        //  Lifecycle
        // =================================================================================

        /// <summary>Builds the action set (if needed), wires callbacks and enables input.</summary>
        public void Enable()
        {
            if (_asset == null)
                BuildActions();
            if (!_callbacksHooked)
                HookCallbacks();
            _playerMap.Enable();
        }

        public void Disable()
        {
            if (_playerMap != null)
                _playerMap.Disable();
        }

        private void OnDisable()
        {
            // ScriptableObject teardown (domain reload / play-mode exit).
            if (_callbacksHooked)
                UnhookCallbacks();
            if (_asset != null)
            {
                Destroy(_asset);
                _asset = null;
            }
        }

        // =================================================================================
        //  Action set definition (keyboard & mouse + gamepad). Touch is layered on via the
        //  virtual API below so it stays independent of any specific input device.
        // =================================================================================

        private void BuildActions()
        {
            _asset = ScriptableObject.CreateInstance<InputActionAsset>();
            _playerMap = _asset.AddActionMap("Player");

            _move = _playerMap.AddAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _look = _playerMap.AddAction("Look", InputActionType.Value);
            _look.AddBinding("<Mouse>/delta");
            _look.AddBinding("<Gamepad>/rightStick");

            _jump = _playerMap.AddAction("Jump", InputActionType.Button);
            _jump.AddBinding("<Keyboard>/space");
            _jump.AddBinding("<Gamepad>/buttonSouth");

            _sprint = _playerMap.AddAction("Sprint", InputActionType.Button);
            _sprint.AddBinding("<Keyboard>/leftShift");
            _sprint.AddBinding("<Gamepad>/leftStickPress");

            _crouch = _playerMap.AddAction("Crouch", InputActionType.Button);
            _crouch.AddBinding("<Keyboard>/leftCtrl");
            _crouch.AddBinding("<Gamepad>/buttonEast");

            _fire = _playerMap.AddAction("Fire", InputActionType.Button);
            _fire.AddBinding("<Mouse>/leftButton");
            _fire.AddBinding("<Gamepad>/rightTrigger");

            _aim = _playerMap.AddAction("Aim", InputActionType.Button);
            _aim.AddBinding("<Mouse>/rightButton");
            _aim.AddBinding("<Gamepad>/leftTrigger");

            _reload = _playerMap.AddAction("Reload", InputActionType.Button);
            _reload.AddBinding("<Keyboard>/r");
            _reload.AddBinding("<Gamepad>/buttonWest");

            _swapWeapon = _playerMap.AddAction("SwapWeapon", InputActionType.Button);
            _swapWeapon.AddBinding("<Keyboard>/q");
            _swapWeapon.AddBinding("<Gamepad>/buttonNorth");

            _grenade = _playerMap.AddAction("Grenade", InputActionType.Button);
            _grenade.AddBinding("<Keyboard>/g");
            _grenade.AddBinding("<Gamepad>/rightShoulder");

            _interact = _playerMap.AddAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/e");
            _interact.AddBinding("<Gamepad>/dpad/up");

            _menu = _playerMap.AddAction("Menu", InputActionType.Button);
            _menu.AddBinding("<Keyboard>/escape");
            _menu.AddBinding("<Gamepad>/start");

            _use = _playerMap.AddAction("Use", InputActionType.Button);
            _use.AddBinding("<Keyboard>/h");
            _use.AddBinding("<Gamepad>/dpad/down");

            // Map moved off Tab (now the scoreboard) to M / gamepad d-pad left.
            _map = _playerMap.AddAction("Map", InputActionType.Button);
            _map.AddBinding("<Keyboard>/m");
            _map.AddBinding("<Gamepad>/dpad/left");

            _ping = _playerMap.AddAction("Ping", InputActionType.Button);
            _ping.AddBinding("<Mouse>/middleButton");
            _ping.AddBinding("<Keyboard>/z");
            _ping.AddBinding("<Gamepad>/dpad/right");

            // Held: shows the scoreboard while down (classic hold-Tab).
            _scoreboard = _playerMap.AddAction("Scoreboard", InputActionType.Button);
            _scoreboard.AddBinding("<Keyboard>/tab");
            _scoreboard.AddBinding("<Gamepad>/select");

            // Momentary: activate the next earned scorestreak.
            _streak = _playerMap.AddAction("Streak", InputActionType.Button);
            _streak.AddBinding("<Keyboard>/x");
            _streak.AddBinding("<Gamepad>/leftShoulder");
        }

        private void HookCallbacks()
        {
            _jump.performed += OnJump;
            _reload.performed += OnReload;
            _look.performed += OnLook;
            _swapWeapon.performed += OnSwapWeapon;
            _grenade.performed += OnGrenade;
            _interact.performed += OnInteract;
            _menu.performed += OnMenu;
            _use.performed += OnUse;
            _map.performed += OnMap;
            _ping.performed += OnPing;
            _streak.performed += OnStreak;
            _callbacksHooked = true;
        }

        private void UnhookCallbacks()
        {
            _jump.performed -= OnJump;
            _reload.performed -= OnReload;
            _look.performed -= OnLook;
            _swapWeapon.performed -= OnSwapWeapon;
            _grenade.performed -= OnGrenade;
            _interact.performed -= OnInteract;
            _menu.performed -= OnMenu;
            _use.performed -= OnUse;
            _map.performed -= OnMap;
            _ping.performed -= OnPing;
            _streak.performed -= OnStreak;
            _callbacksHooked = false;
        }

        private void OnJump(InputAction.CallbackContext _) => JumpPerformed?.Invoke();
        private void OnReload(InputAction.CallbackContext _) => ReloadPerformed?.Invoke();
        private void OnSwapWeapon(InputAction.CallbackContext _) => SwapWeaponPerformed?.Invoke();
        private void OnGrenade(InputAction.CallbackContext _) => GrenadePerformed?.Invoke();
        private void OnInteract(InputAction.CallbackContext _) => InteractPerformed?.Invoke();
        private void OnMenu(InputAction.CallbackContext _) => MenuTogglePerformed?.Invoke();
        private void OnUse(InputAction.CallbackContext _) => UsePerformed?.Invoke();
        private void OnMap(InputAction.CallbackContext _) => MapTogglePerformed?.Invoke();
        private void OnPing(InputAction.CallbackContext _) => PingPerformed?.Invoke();
        private void OnStreak(InputAction.CallbackContext _) => StreakPerformed?.Invoke();
        private void OnLook(InputAction.CallbackContext ctx) => _lookFromPointer = ctx.control.device is Pointer;

        private static Vector2 ReadVector(InputAction action) =>
            action != null ? action.ReadValue<Vector2>() : Vector2.zero;

        private static bool ReadButton(InputAction action) =>
            action != null && action.IsPressed();

        // =================================================================================
        //  Virtual input API — driven by the on-screen touch controls.
        // =================================================================================

        public void SetVirtualMove(Vector2 normalised)
        {
            _virtualMove = Vector2.ClampMagnitude(normalised, 1f);
            _virtualMoveActive = true;
        }

        public void ClearVirtualMove()
        {
            _virtualMove = Vector2.zero;
            _virtualMoveActive = false;
        }

        /// <summary>Adds a touch-drag delta (in the same units as a mouse delta) for this frame.</summary>
        public void AddVirtualLook(Vector2 delta)
        {
            _virtualLook += delta;
            _virtualLookActive = true;
        }

        public void EndVirtualLook() => _virtualLookActive = false;

        public void SetVirtualButton(HeldButton button, bool pressed)
        {
            switch (button)
            {
                case HeldButton.Sprint: _virtualSprint = pressed; break;
                case HeldButton.Crouch: _virtualCrouch = pressed; break;
                case HeldButton.Aim: _virtualAim = pressed; break;
                case HeldButton.Fire: _virtualFire = pressed; break;
            }
        }

        public void TriggerVirtualJump() => JumpPerformed?.Invoke();
        public void TriggerVirtualReload() => ReloadPerformed?.Invoke();
        public void TriggerVirtualSwapWeapon() => SwapWeaponPerformed?.Invoke();
        public void TriggerVirtualGrenade() => GrenadePerformed?.Invoke();
        public void TriggerVirtualInteract() => InteractPerformed?.Invoke();
        public void TriggerVirtualMenu() => MenuTogglePerformed?.Invoke();
        public void TriggerVirtualUse() => UsePerformed?.Invoke();
        public void TriggerVirtualMap() => MapTogglePerformed?.Invoke();
        public void TriggerVirtualPing() => PingPerformed?.Invoke();
        public void TriggerVirtualStreak() => StreakPerformed?.Invoke();

        /// <summary>Touch hold for the scoreboard (press in / release out).</summary>
        public void SetVirtualScoreboard(bool held) => _virtualScoreboard = held;
    }
}
