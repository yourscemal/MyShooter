# MyShooter

A cross-platform, Call of Duty Mobile–style multiplayer FPS built in **Unity 6** — designed from
day one to run on **desktop (keyboard/mouse + gamepad) and mobile (touch)** from a single codebase.

> **Status:** Phases 1–2 complete; Phase 3 (characters & feel) in progress. Single-player, local.
> Multiplayer is deliberately deferred to a later phase (see [Roadmap](#roadmap)). The playground
> scene lets you move/look on every platform and shoot a data-driven hitscan weapon (visible
> viewmodel, ADS, recoil, reload, ammo) at respawning targets and **enemy bots that chase and shoot
> back**, with a crosshair + ammo + hitmarker + health HUD — plus **camera feel** (headbob, sprint
> FOV kick, landing dip, recoil shake), **procedurally-generated sound** (gunfire, footsteps, reload,
> landings, hits), and a **code-built greybox arena** (walls, cover, platform, skybox, fog, lighting).

---

## Tech stack

| Area | Choice |
|------|--------|
| Engine | Unity `6000.4.9f1` (Unity 6.4) |
| Render pipeline | Universal Render Pipeline (URP) 17.4 — separate PC + Mobile quality assets |
| Input | Unity Input System 1.19 (`activeInputHandler = 1`, new system only) |
| UI | uGUI (runtime-built touch HUD) |
| Navigation | AI Navigation 2.0 (for later AI phases) |
| Multiplayer (later) | Multiplayer Center package present; Netcode for GameObjects planned |
| Language | C# across focused assemblies (`MyShooter.Core`, `.Input`, `.Player`, `.UI`, `.Tests.EditMode`) |
| Tests | Unity Test Framework (NUnit) — edit-mode tests for the input layer |

---

## Getting started

### Prerequisites
- **Unity 6000.4.9f1** (install via Unity Hub — match the version exactly to avoid asset upgrades).
- macOS, Windows, or Linux for the editor.

### Run it
1. Clone the repo and open the folder in **Unity Hub → Add → Open**.
2. Let Unity import (first import builds the `Library/`, which is git-ignored).
3. Open **`Assets/_Project/Scenes/MainMenu.unity`** (build index 0) and press **Play** — use the menu to
   pick a map (Playground / Alley) and start. To skip the menu, open
   **`Assets/_Project/Scenes/Playground.unity`** directly and press Play.

### Controls

| Action | Keyboard & Mouse | Gamepad | Touch |
|--------|------------------|---------|-------|
| Move | `WASD` / Arrows | Left stick | Left virtual joystick |
| Look | Mouse | Right stick | Right-half drag |
| Jump | `Space` | A / Cross | Button |
| Sprint | `Left Shift` | L3 | Button |
| Crouch | `Left Ctrl` | B / Circle | Button |
| Fire | `LMB` | RT | Button |
| Aim | `RMB` | LT | Button |
| Reload | `R` | X / Square | Button |
| Swap weapon | `Q` | North | Button |
| Grenade | `G` | RB | Button |
| Interact / pick up | `E` | D-pad ↑ | Button |
| **Revive squadmate** | hold `E` near a downed ally | hold D-pad ↑ | hold Button |
| Use item (heal/armour) | `H` | D-pad ↓ | Button |
| Map (tactical screen + inventory) | `M` | D-pad ← | `MAP` button |
| **Scoreboard** (hold) | `Tab` | Select | hold `SCORE` button |
| **Scorestreak** (fire next reward) | `X` | LB | `STRK` button |
| **Ping** (enemy / loot / location) | `Z` / `MMB` | D-pad → | Button |

> **Revive & downed:** in battle royale you and your bot squadmates form a squad — a lethal hit while a
> squadmate is alive **knocks** you (crawl + bleed out) instead of killing; a squadmate revives you by
> holding `E`, and enemies finish a downed target. The squad is only out when every member is eliminated.

> **Scorestreaks:** kills without dying bank rewards — a **UAV** (`X`) lights up every enemy on the radar
> across the whole map, and an **Airstrike** walks a line of explosions across where you're looking. Banked
> rewards are lost if you die. Hold `Tab` for the live **scoreboard** (kills / deaths / damage) in any mode.

> **Enemy variety:** bots roll a weapon archetype on spawn — SMG rushers, riflemen, LMG suppressors,
> shotgun corner-campers, and snipers holding long lanes — each with its own damage, range, cadence and
> accuracy, plus a per-bot skill roll, so firefights aren't uniform.

> **Customisation:** the **LOADOUT** screen sets your primary weapon, its **attachments** (optic /
> magazine / barrel / grip, each with real stat trade-offs, carried into TDM & FFA — battle royale stays
> scavenge-only), and your **operator skin** (six colour schemes, previewed live on the menu character and
> worn by your in-game body). The crosshair is **dynamic** — it blooms with hip spread, movement, airtime
> and sustained fire, and snaps tight when aiming — so the reticle reads your real accuracy.

> **Preview the mobile touch HUD on desktop:** select `GameSystems` in the Hierarchy and tick
> **Always Show** on the `Mobile Controls HUD` component, then press Play. On real touch devices
> the HUD appears automatically and is hidden on desktop.

---

## Project layout

```
Assets/
  _Project/                       # all game-authored content (underscore keeps it sorted to the top)
    Scripts/
      Core/    [MyShooter.Core]     # PlatformService — device/platform queries (touch vs desktop)
      Input/   [MyShooter.Input]    # InputReader (SO) — the single cross-platform input source
      Combat/  [MyShooter.Combat]   # Health / IDamageable / DamageInfo / TargetDummy
      Weapons/ [MyShooter.Weapons]  # WeaponConfig (SO) + Weapon — data-driven hitscan
      AI/      [MyShooter.AI]       # EnemyBot — senses/chases/shoots, killable + respawns
      Audio/   [MyShooter.Audio]    # ProceduralSfx — runtime-synthesized placeholder SFX (no assets)
      Level/   [MyShooter.Level]    # ArenaBuilder + Atmosphere — runtime greybox map, sky/fog/lighting
      Player/  [MyShooter.Player]   # FirstPersonController + PlayerWeapons + WeaponViewmodel + PlayerRespawn
                                    #   + CameraFeel (headbob/shake/dip) + PlayerAudio (fire/steps/land/hurt)
      UI/      [MyShooter.UI]       # MainMenuController + MobileControlsHUD + CombatHUD/MatchHUD + Virtual{Joystick,TouchLook,Button}
    Tests/
      EditMode/ [MyShooter.Tests.EditMode]   # NUnit edit-mode tests (input + health)
    Settings/ InputReader.asset      # shared input asset referenced by player + HUD
              Weapons/AssaultRifle.asset    # WeaponConfig instance
    Scenes/   MainMenu.unity         # entry point (build 0): play/map-select, settings, quit
              Playground.unity       # gameplay level (player, weapon, bots, targets)
              Alley.unity            # alternate map
  Materials/                        # Red / Gray test materials
  Settings/                         # URP pipeline + renderer assets (template)
docs/
  ROADMAP.md                        # phased plan + architecture decisions
CLAUDE.md                           # guidance for AI assistants working in this repo
```

Each folder in brackets is its own **assembly definition** (`.asmdef`). Namespaces mirror the folders:
`MyShooter.Core`, `MyShooter.GameInput`, `MyShooter.Combat`, `MyShooter.Weapons`, `MyShooter.AI`, `MyShooter.Audio`, `MyShooter.Level`, `MyShooter.Player`, `MyShooter.UI`.

### Assembly dependency graph

```
MyShooter.Core      (foundation: no game dependencies)
MyShooter.Input     (input abstraction)
MyShooter.Combat    (health / damage)
MyShooter.Weapons ──► Combat
MyShooter.AI      ──► Combat                 (enemy bots; finds player by tag, no Player dep)
MyShooter.Audio   (foundation: no game dependencies; runtime SFX synthesis)
MyShooter.Level   (foundation: no game dependencies; runtime greybox arena + atmosphere)
MyShooter.Player  ──► Core, Input, Combat, Weapons, Audio
MyShooter.UI      ──► Core, Input, Combat, Weapons
MyShooter.Tests.EditMode ──► references all of the above (Editor-only)
```

Dependencies flow one direction (a DAG): `Core`/`Input`/`Combat`/`AI` know nothing about `Player`/`UI`.
This keeps compile times down, makes boundaries explicit (the UI literally cannot be referenced by core
systems), and gives future features (`Net`) clean, isolated homes.

---

## How input works (the core of "one codebase, every platform")

```
Keyboard / Mouse ─┐
Gamepad          ─┼─► Unity Input System ─┐
                                           ├─► InputReader ─► FirstPersonController
On-screen touch UI ─► Virtual* API ───────┘        ▲
                                                   └─ MobileControlsHUD feeds touch input
```

Gameplay code **never** branches on platform or talks to the Input System directly. It reads simple
properties (`MoveInput`, `LookInput`, `FireHeld`, …) and subscribes to events (`JumpPerformed`,
`ReloadPerformed`) on a single shared `InputReader` ScriptableObject. Two providers feed it
transparently — the Input System (keyboard/mouse + gamepad) and the on-screen touch HUD — so the same
`FirstPersonController` runs identically everywhere.

### Two deliberate Phase 1 decisions
Both were chosen so the foundation is correct and reproducible, and both are isolated behind the
`InputReader` API so later migration touches no gameplay code (full detail in `docs/ROADMAP.md`):

1. **Input actions are built in C#** (not a `.inputactions` asset) — avoids depending on
   editor-generated asset GUIDs.
2. **The mobile HUD is constructed at runtime** (not an authored prefab) — keeps it dependency-free
   and restyleable in one place.

---

## Roadmap

| Phase | Scope | Status |
|-------|-------|--------|
| **1 — Foundation** | Architecture, cross-platform input, FPS controller, mobile touch UI, test scene | ✅ Done |
| **2 — Weapons & combat** | Data-driven hitscan weapon, ADS, recoil, reload, ammo, damage/health, pooled VFX, combat HUD, targets | ✅ Done |
| 3 — Characters & feel | Camera feel (headbob, sprint FOV kick, landing dip, recoil shake) + procedural audio ✅; animated arms & third-person rig deferred | 🚧 In progress |
| 4 — Multiplayer | Netcode for GameObjects, server-authoritative state, prediction/reconciliation, lobbies | Deferred (by design) |
| 5 — Game modes & content | TDM / FFA / objective modes, maps, loadouts, progression, menus | Planned |
| 6 — Mobile polish & shipping | Touch tuning, perf budgets, Android/iOS + desktop build pipelines, settings | Planned |

Full detail, including per-phase tasks and architecture notes, lives in **[`docs/ROADMAP.md`](docs/ROADMAP.md)**.

---

## Contributing / working in this repo

If you use an AI coding assistant (Claude Code, Copilot, etc.), read **[`CLAUDE.md`](CLAUDE.md)** — it
captures the conventions, the build/verify workflow, and the rules this project is held to.

The short version:
- Follow production-grade Unity patterns; keep input decoupled from gameplay via `InputReader`.
- Every asset needs its `.meta` committed; never commit `Library/`, `Temp/`, `Logs/`, `Build/`.
- Keep `docs/ROADMAP.md` current when you make an architectural change.
