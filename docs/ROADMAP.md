# MyShooter — Cross-Platform FPS Roadmap

A Call of Duty Mobile–style multiplayer FPS targeting **desktop and mobile** from one codebase.
Built on Unity 6 (6000.4.x) + URP + the new Input System.

---

## Architecture overview

```
Assets/_Project/
  Scripts/
    Core/    [MyShooter.Core]      PlatformService      # device/platform queries (touch vs desktop)
    Input/   [MyShooter.Input]     InputReader (SO)     # single cross-platform input source of truth
    Player/  [MyShooter.Player]    FirstPersonController# CharacterController movement + look
    UI/      [MyShooter.UI]        MobileControlsHUD    # runtime-built on-screen touch controls
                                   VirtualJoystick / VirtualTouchLook / VirtualButton
  Tests/
    EditMode/[MyShooter.Tests.EditMode] InputReaderTests # NUnit edit-mode tests
  Settings/  InputReader.asset     # shared input asset referenced by player + HUD
  Scenes/    Playground.unity      # Phase 1 test level
```

Each `[bracketed]` folder is its own **assembly definition** (`.asmdef`). They form a one-directional
dependency graph (DAG):

```
MyShooter.Core ───────┐   (foundation: no game deps)
MyShooter.Input ──────┤   (input abstraction)
                      ├──► MyShooter.Player   (gameplay — future: Weapons, Health, Net, …)
                      └──► MyShooter.UI       (touch HUD)
MyShooter.Tests.EditMode ──► references all of the above (Editor-only)
```

This is how larger Unity codebases are structured: small single-responsibility assemblies, dependencies
flowing one way, so compile times stay low, boundaries are enforced by the compiler (Core *cannot*
depend on UI), and new features (`MyShooter.Weapons`, `MyShooter.Net`) get clean isolated homes.

**Namespaces:** `MyShooter.Core`, `MyShooter.GameInput`, `MyShooter.Player`, `MyShooter.UI`.

### Input flow (the heart of "works on desktop and mobile")

```
Keyboard/Mouse ─┐
Gamepad        ─┼──► Unity Input System ─┐
                                          ├──► InputReader ──► FirstPersonController
On-screen touch UI ──► Virtual* API ─────┘        ▲
                                                  └── MobileControlsHUD feeds touch input
```

Gameplay code only ever talks to `InputReader`. It never branches on platform, so the same
controller runs identically with keyboard & mouse, a gamepad, or the touch HUD.

| Action | Keyboard & Mouse | Gamepad | Touch |
|--------|------------------|---------|-------|
| Move   | WASD / Arrows | Left stick | Left virtual joystick |
| Look   | Mouse delta | Right stick | Right-half drag pad |
| Jump   | Space | A / Cross | Button |
| Sprint | Left Shift | L3 | Button |
| Crouch | Left Ctrl | B / Circle | Button |
| Fire   | LMB | RT | Button |
| Aim    | RMB | LT | Button |
| Reload | R | X / Square | Button |

---

## Two deliberate Phase 1 engineering decisions

These were chosen so the foundation is correct and reproducible even though it was authored
without an interactive editor session. Both are isolated and easy to migrate later.

1. **Input actions are built in C#** (`InputReader.BuildActions`) rather than a `.inputactions`
   asset. This avoids depending on editor-generated asset GUIDs. Migration path: create a
   `.inputactions` asset in the Input Actions editor and have `InputReader` consume it — the
   public API of `InputReader` does not change, so no gameplay code is affected.

2. **The mobile HUD is constructed at runtime** (`MobileControlsHUD`) instead of an authored UI
   prefab. This keeps it dependency-free and restyleable in one place. Migration path: a designed
   prefab / UI Toolkit layout can replace it later; the `Virtual*` components and `InputReader`
   API stay the same.

---

## Phases

### ✅ Phase 1 — Foundation (this milestone)
- [x] Project architecture: folders, **layered assembly graph** (Core/Input/Player/UI + Tests), namespaces, scene organisation.
- [x] Cross-platform input: code-built action set (KBM + gamepad + touch) + device detection.
- [x] First-person controller: walk / sprint / crouch / jump / gravity / ground check / look.
- [x] Mobile touch UI: virtual joystick, look pad, action buttons (auto-shown on touch devices).
- [x] `Playground` test scene + build-settings entry.
- [x] Edit-mode test suite (`MyShooter.Tests.EditMode`) covering the input layer's contract.

### Phase 2 — Weapons & combat
- Weapon base (hitscan + projectile), ADS, recoil, reload, ammo.
- Raycast hit detection, damage/health system, hitmarkers, crosshair.
- Object-pooled VFX/SFX. Input already exposes Fire / Aim / Reload.

### Phase 3 — Characters & feel
- Animated viewmodel (arms + weapon), third-person rig for other players.
- Camera feel: FOV kick on sprint/ADS, headbob, recoil shake.
- Footsteps, surface materials, basic audio mix.

### Phase 4 — Multiplayer (deferred by design)
- Netcode for GameObjects (or chosen transport) — the Multiplayer Center package is already present.
- Client-authoritative input → server-authoritative state; client prediction + reconciliation.
- `InputReader` was kept as a serialisable input source precisely so it can drive networked input.
- Lobbies/matchmaking, spawn system, scoreboard.

### Phase 5 — Game modes & content
- TDM / FFA / objective modes, maps, loadouts, progression, UI/menus.

### Phase 6 — Mobile polish & shipping
- Touch HUD tuning, performance budgets (URP Mobile renderer is already configured),
  build pipelines for Android/iOS and desktop, settings (sensitivity, graphics, audio).

---

## How to run Phase 1
1. Open **`Assets/_Project/Scenes/Playground.unity`**.
2. Press **Play**.
   - **Desktop:** mouse looks, WASD moves, Space jumps, Shift sprints, Ctrl crouches. Cursor locks.
   - **Mobile / Device Simulator:** the touch HUD appears automatically.
   - To preview the touch HUD on desktop, tick **`Always Show`** on the `MobileControlsHUD`
     component (on the `GameSystems` object), or set `PlatformService.ForceTouchControls = true`.
