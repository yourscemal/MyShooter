# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) and other AI assistants when working
with code in this repository — a cross-platform (desktop + mobile) Call of Duty Mobile–style
multiplayer FPS built in Unity 6.

## Global Instructions

### Documentation (always active)

- Before starting any task, read **`docs/ROADMAP.md`** (architecture, phase plan, and the rationale
  behind key decisions) and skim this file. Understand which phase the work belongs to before writing code.

### Code Quality (always active)

- Follow production-grade patterns used by well-built Unity games. Every implementation —
  architecture, decoupling, naming, folder/assembly structure, performance — should reflect what
  you'd see in a respected, maintained Unity codebase, not a tutorial project.
- Keep gameplay decoupled from input and platform: gameplay reads the shared `InputReader`, never the
  Input System directly and never `#if UNITY_ANDROID`-style platform branches outside `PlatformService`.
- Mind per-frame cost: no allocations in `Update`/`FixedUpdate` hot paths, pool anything spawned
  frequently (bullets, VFX, audio), cache component lookups in `Awake`.
- One public `MonoBehaviour`/`ScriptableObject` per file, file name == type name (Unity requirement).

### Documentation Maintenance (always active)

- After any significant change (new system, new input action, architectural decision, a phase
  completing), update **`docs/ROADMAP.md`** to reflect it — keep the phase checklist and architecture
  overview accurate, and bump any "last updated" / status lines.
- Keep **`README.md`** in sync when the controls table, project layout, or tech stack changes.
- If a decision is non-obvious or a tradeoff (like the code-built input actions or runtime-built HUD),
  document *why* in `docs/ROADMAP.md`, not just *what*.
- **Keep `CLAUDE.md` and `.github/copilot-instructions.md` in sync.** They must be byte-identical
  except the title line (`# CLAUDE.md` vs `# Copilot Instructions`) and the one-sentence intro under
  it. Any change to one MUST be mirrored into the other in the same commit — they target different AI
  assistants reading the same repo, so divergence produces inconsistent behaviour. After editing
  either, run `diff CLAUDE.md .github/copilot-instructions.md` and confirm only the header lines differ.

### Asset & Meta-File Safety (always active)

- **Every asset and folder under `Assets/` must have a committed `.meta` file**, and every `.meta`
  must have its asset. A missing or orphaned `.meta` corrupts the project for anyone who clones it.
  When you add files, add their `.meta`; when you delete, delete the `.meta` too.
- When authoring `.asset` / `.unity` / `.prefab` YAML by hand, only reference `fileID`s you control or
  that are stable/known. Do **not** reference editor-generated sub-asset `fileID`s you can't predict
  (e.g. `.inputactions` sub-assets) — that's why input actions are built in C# (see `docs/ROADMAP.md`).
- Never edit files under `Library/`, `Temp/`, `Obj/`, `Logs/`, `Build/` — they are generated and git-ignored.
- GUIDs in `.meta` files are identity. Never duplicate a GUID across two assets; never change an
  existing asset's GUID (it breaks every reference to it).

### Asset Integration — authored content (always active)

- The project **bootstrapped** with code-built greybox + procedural content (runtime arena, synthesized
  SFX, primitive viewmodel) because it was first authored without an interactive editor. That constraint
  is gone: the live editor and the licensed packs under `Assets/` are the **production** path now. For new
  content, prefer **authored assets** over procedural/greybox — the code-built versions are fallbacks to be
  replaced, not the goal. Keep the procedural code working as a zero-asset fallback (`ProceduralSfx`,
  `ArenaBuilder`) so the project still runs with nothing imported.
- Wire authored assets **data-drivenly and code-resolved**, never through per-scene serialized references
  on the player (it is **not a prefab** — those refs break silently). Established patterns: a weapon's art
  and feel live on its `WeaponConfig` (`Model`, FP pose offsets, `UseRiggedFpArms`); authored SFX live in one
  `Resources/SfxBank` that `PlayerAudio` reads with a per-clip procedural fallback. Add new authored content
  the same way (one diffable asset, resolved in code).
- On import, match what shipped games do: convert pack materials to **URP** (Built-in/HDRP materials render
  wrong — flat/over-bright); set sane **texture compression and max-size budgets** (the mobile target is
  tight and the uncompressed NYCAlley kit alone bloats the build); **retarget** humanoid animations to the
  shared rig (Generic → Humanoid, copy the avatar) so one controller drives all characters; and give every
  weapon its own first-person viewmodel data via `WeaponConfig` so the FP rig shows the correct gun. Tune
  visual fit (scale/offset/pose) on the **config asset**, not in scenes.

### Git Workflow (always active)

- **Never** automatically commit or push on my behalf. Always leave staging, committing, and pushing
  to me, or ask for explicit permission before running `git commit` or `git push`.
- Never commit generated/ignored directories (`Library/`, `Temp/`, `Logs/`, `Build/`, `UserSettings/`).
  The repo already has the standard Unity `.gitignore`; respect it.

### Running Code / Driving the Editor (always active)

- **The Unity MCP bridge may be online.** It is exposed under two server names — `mcp__unityMCP__*`
  (lowercase) and `mcp__UnityMCP__*` (capital U); the **capital-`UnityMCP`** one is the live bridge
  (HTTP `http://127.0.0.1:8080/mcp`). The lowercase server returns "No Unity Editor instances found" for
  everything except `telemetry_status`, so always drive the editor through **`mcp__UnityMCP__*`**. Confirm
  it's live by calling `mcp__UnityMCP__execute_code` (action `execute`, `return` a value); a green
  "Session Active" dot in the MCP-for-Unity window alone is not proof the case you're calling is right.
- **When the bridge is online, you have full control without asking** — drive the editor, rebuild
  `.controller`/scene/asset state via `execute_code`, wire components, **and enter Play mode** (and stop
  it) to verify behaviour and screenshot results. Prefer the bridge over hand-authoring fragile YAML.
  `execute_code` runs as a method body: no top-level `using` directives — fully-qualify types
  (`System.Text.StringBuilder`, `UnityEditor.Animations.AnimatorController`, `UnityEngine.Object.…`).
- **When the bridge is offline**, fall back to authoring files (C#, `.meta`, scene/asset YAML) and do
  **not** assume you can enter Play mode, run builds, or run tests — ask first and wait. Verify C#
  compiles from the editor log (see [Verifying changes](#verifying-changes)).
- Still **never** commit or push on my behalf (see Git Workflow) regardless of bridge state.

---

## Verifying changes

The Unity Editor is usually running and auto-recompiles when files are saved. Verify a compile from
the editor log (don't assume success):

```bash
LOG="$HOME/Library/Logs/Unity/Editor.log"      # macOS path

# Each assembly produces its own DLL; a successful compile ends with a CopyFiles line per assembly:
grep -nE "CopyFiles Library/ScriptAssemblies/MyShooter\.[A-Za-z.]+\.dll" "$LOG" | tail -6

# Check for errors AFTER the latest build activity (errors in the log are cumulative/historical):
LASTBUILD=$(grep -nE "CopyFiles Library/ScriptAssemblies/MyShooter\." "$LOG" | tail -1 | cut -d: -f1)
awk -v n="$LASTBUILD" 'NR>n && /error CS/' "$LOG"   # empty = clean
```

- Built assemblies land in `Library/ScriptAssemblies/` — one DLL per asmdef
  (`MyShooter.Core.dll`, `MyShooter.Input.dll`, `MyShooter.Player.dll`, `MyShooter.UI.dll`, …).
- Recompilation can lag a few seconds after a save — poll the log.
- Scene/asset YAML errors (bad `fileID`, wrong component type) only surface when the scene is
  **loaded**, not at compile time — they appear in the Console as `PPtr cast failed` / similar. If you
  hand-author scene YAML, cross-check every `fileID` reference against the anchor it points to.

---

## Architecture

Unity 6 (`6000.4.9f1`) + URP, new Input System only (`activeInputHandler = 1`). All game-authored
content lives under `Assets/_Project/`, split into focused **assembly definitions** that form a
one-directional dependency graph (a DAG):

```
MyShooter.Core      (foundation: no game deps; refs Unity.InputSystem)
MyShooter.Input     (input abstraction; refs Unity.InputSystem)
MyShooter.Combat    (health/damage: IDamageable, DamageInfo, Health; no game deps)
MyShooter.Weapons ──► Combat                      (data-driven weapons; hitscan)
MyShooter.AI      ──► Combat                       (enemy bots; finds player by tag, no Player dep)
MyShooter.Audio    (foundation: no game deps)       (runtime-synthesized placeholder SFX)
MyShooter.Level    (foundation: no game deps)       (runtime greybox arena + atmosphere)
MyShooter.Player  ──► Core, Input, Combat, Weapons, Audio (player composition: movement, weapons, health, feel/sfx)
MyShooter.UI      ──► Core, Input, Combat, Weapons; + Unity.InputSystem, UnityEngine.UI
MyShooter.Tests.EditMode ──► all of the above (Editor-only, NUnit)
```

**Assembly rules (keep the graph clean):**
- Dependencies flow one way. `Core`/`Input` must never reference `Player`/`UI`. If you need shared
  code lower down, push it into `Core`, don't add an upward reference.
- A new gameplay feature (e.g. weapons, health, AI, networking) gets its **own** assembly
  (`MyShooter.Weapons`, `MyShooter.Net`, …) referencing only what it needs — not a dumping ground in `Player`.
- An assembly that needs editor-only code gets a sibling `*.Editor` asmdef (`includePlatforms: [Editor]`).
- Tests live in `*.Tests.EditMode` / `*.Tests.PlayMode` assemblies, never mixed with runtime code.

### Folders & namespaces

```
Assets/_Project/
  Scripts/
    Core/    PlatformService.cs       # [MyShooter.Core]    namespace MyShooter.Core
    Input/   InputReader.cs (SO)      # [MyShooter.Input]   namespace MyShooter.GameInput
    Combat/  Health / IDamageable     # [MyShooter.Combat]  namespace MyShooter.Combat
             DamageInfo / TargetDummy
    Weapons/ WeaponConfig (SO)        # [MyShooter.Weapons] namespace MyShooter.Weapons
             Weapon.cs
    AI/      EnemyBot.cs              # [MyShooter.AI]      namespace MyShooter.AI
    Audio/   ProceduralSfx.cs         # [MyShooter.Audio]   namespace MyShooter.Audio
    Level/   ArenaBuilder.cs          # [MyShooter.Level]   namespace MyShooter.Level
             Atmosphere.cs
    Player/  FirstPersonController.cs  # [MyShooter.Player]  namespace MyShooter.Player
             PlayerWeapons / WeaponViewmodel / PlayerRespawn
             CameraFeel / PlayerAudio
    UI/      MobileControlsHUD.cs      # [MyShooter.UI]      namespace MyShooter.UI
             CombatHUD.cs / VirtualJoystick / VirtualTouchLook / VirtualButton
  Tests/
    EditMode/ InputReaderTests.cs      # [MyShooter.Tests.EditMode]
              HealthTests.cs / ProceduralSfxTests.cs
  Settings/  InputReader.asset         # shared SO instance, referenced by player + HUD by GUID
             Weapons/AssaultRifle.asset # WeaponConfig instance
  Scenes/    Playground.unity          # Phase 1/2 test level (player, targets, weapon)
```

### Input flow (the heart of "works on desktop and mobile")

```
Keyboard/Mouse ─┐
Gamepad        ─┼─► Unity Input System ─┐
                                         ├─► InputReader ─► gameplay (FirstPersonController)
On-screen touch UI ─► Virtual* API ─────┘
```

- `InputReader` is a `ScriptableObject` — the single source of truth. Gameplay reads properties
  (`MoveInput`, `LookInput`, `SprintHeld`, `FireHeld`, …) and subscribes to events (`JumpPerformed`,
  `ReloadPerformed`). It never exposes raw `InputAction`s to gameplay.
- The action set (keyboard/mouse + gamepad bindings) is **built in C#** in `InputReader.BuildActions`.
  Migration path to a `.inputactions` asset is documented in `docs/ROADMAP.md`; the public API
  wouldn't change.
- Touch input is layered on via the `SetVirtual*` / `TriggerVirtual*` methods, driven by the on-screen
  HUD. It is independent of any specific input device.
- New input (e.g. a weapon-swap action in Phase 2): add the action + bindings in `BuildActions`,
  expose a property/event on `InputReader`, and (if needed on mobile) add a control in `MobileControlsHUD`.
  **Do not** read input anywhere else.

### Player

- `FirstPersonController` uses a `CharacterController` (kinematic, deterministic — the standard FPS
  choice). Yaw is applied to the body, pitch to the camera child (keeps the collider upright and is
  the split netcode expects in Phase 4).
- It auto-resolves its camera from children and reads everything through the injected `InputReader`.

### Mobile UI

- `MobileControlsHUD` builds the canvas, joystick, look pad, and buttons **at runtime**, and only when
  `PlatformService.ShouldUseTouchControls` is true (or the `Always Show` flag is set for editor preview).
- `VirtualJoystick` → movement, `VirtualTouchLook` → look delta, `VirtualButton` → held or momentary
  actions. All feed `InputReader`.

### Weapons & combat

- **Data-driven:** a weapon's tunables live in a `WeaponConfig` ScriptableObject (damage, fire rate,
  spread, ammo, recoil, ADS). The runtime `Weapon` holds only mutable state (ammo, timers) and reads
  the config. Create new weapons as new `WeaponConfig` assets — don't hardcode stats.
- **`Weapon` is input/camera-agnostic:** the caller supplies the ray origin/direction and decides when
  to fire (`TryFire`). `PlayerWeapons` (Player assembly) is the player-specific glue: input → fire,
  recoil → `FirstPersonController.AddRecoil`, aim → camera FOV. This keeps `Weapon` reusable for AI later.
- **Damage flows through `IDamageable`** (Combat). Weapons never reference `Health` directly.
- **Combat feedback is a global bus:** `Health` raises `CombatEvents.Hit`/`Kill` (Combat) on every applied
  hit (allocation-free struct). UI juice — kill feed, floating damage numbers, kill-confirm, damage-direction
  in `CombatFeedHUD` — subscribes to that bus, never to each `Health`, so a new damageable feeds it for free.
- **Selectable weapons are code-resolved:** they live in `WeaponDatabase` (`Resources/WeaponDatabase.asset`);
  the menu loadout and `PlayerLoadout` resolve a `WeaponConfig` by name from it (the same "one diffable asset"
  pattern as `SfxBank`). Don't hardcode weapon lists or per-scene-wire them on the player.
- **Pooling:** tracers and impacts use `UnityEngine.Pool.ObjectPool` — never `Instantiate`/`Destroy` per shot.
- **Self-hit:** shots ray-cast from the camera, which sits inside the player's `CharacterController`
  capsule; Unity ignores colliders the ray starts inside, so no explicit self-exclusion is needed.
- **Viewmodel:** `WeaponViewmodel` (Player) builds a placeholder gun from primitives on the weapon
  object and animates hip↔ADS pose + a fire kick. Phase-3 work replaces it with an animated arms+weapon.

### Enemies & player survivability

- `EnemyBot` (`MyShooter.AI`) is a self-contained hostile: `CharacterController` + `Health`, builds its
  own capsule visuals, senses the player by line-of-sight, chases, and hitscan-shoots back. It finds the
  player via the **`Player` tag** and damages it through `IDamageable` — so **AI has no dependency on
  the Player assembly** (keep it that way; don't reference player types from AI).
- The player has its own `Health` + `PlayerRespawn` (Player). Bots kill the player → respawn at spawn.
  `CombatHUD` shows player HP and flashes red on damage.
- Both bots and targets are killable `IDamageable`s; the same weapon raycast damages either. New
  damageable entities just need a `Health` (or any `IDamageable`) on/above a collider.
- **Squads & down-but-not-out (battle royale):** `Combatant.SquadId` groups the player + bot teammates;
  squadmates can't damage each other (checked in `Health` before the team rule) and AI never targets them.
  With `MatchState.AllowDownState`, a would-be-lethal hit on someone who still has a living squadmate
  **knocks** them into a revivable bleed-out (`Health.IsDowned`) instead of killing. The player crawls via
  `FirstPersonController.Downed`; `DownedController` (player) and `EnemyBot` (bots) channel revives by holding
  Interact near a downed squadmate; enemies finish a downed target by draining its bleed pool. Win/placement
  resolve on `Combatant.SquadsAlive()` — being knocked never ends the round. Keep AI free of Player deps.
- **Gameplay overlay** (pause, minimap, full map + inventory, drop HUD, combat feed, downed HUD, ping) is
  auto-spawned by `GameplayOverlaySpawner`, which **waits** for a `Player`-tagged object before building (BR
  activates the player a few frames late into the skydive) and times out on front-end scenes. Add new HUDs there.

### Camera feel & audio (Phase 3)

- **`FirstPersonController` is the single writer of the camera transform.** It computes a base pose
  (pitch + crouch eye-height) and composites `CameraFeel`'s additive `PositionOffset`/`RotationOffset`
  on top in `ApplyCameraPose`. Never have a second component write the camera transform — feed the
  controller offsets instead. The controller exposes read-only motion state (`IsGrounded`, `IsMoving`,
  `IsSprinting`, `IsCrouching`, `PlanarSpeed`, `NormalizedSpeed`) and `Landed`/`Jumped` events; feel
  and audio read those rather than reaching into movement internals.
- **`CameraFeel` (Player)** is a pure offset provider (headbob + view roll, spring landing dip,
  decaying recoil shake). It owns no transform and reads `Time` only via the `dt` the controller passes
  to `Advance`, so update order is deterministic. It must **not** touch field of view.
- **FOV has one owner: `PlayerWeapons`** (ADS target + sprint kick). Don't add a second FOV writer.
- **Audio is synthesized at runtime** (`ProceduralSfx`, `MyShooter.Audio`) — no `.wav`/`.ogg` assets are
  committed. `PlayerAudio` (Player) wires weapon/controller/health events to runtime `AudioSource`s.
  New sounds: add a generator to `ProceduralSfx` and play it via an existing source; swapping in authored
  `AudioClip`s later means assigning them to `PlayerAudio`, nothing else. `MyShooter.Audio` is
  foundation-level (no game deps) — keep it that way.

### Environment / level (greybox)

- **`MyShooter.Level` builds the playable space in code** — `ArenaBuilder` lays out perimeter walls,
  cover, pillars, a platform with climbable steps, and emissive accents from primitives with
  colour-blocked URP materials (reskinning the scene's ground, hiding the placeholder obstacles);
  `Atmosphere` sets a procedural skybox, skybox ambient, distance fog, and a tuned directional sun via
  `RenderSettings` at runtime. Both live on the scene's **`Environment`** object. This is a deliberate
  "build it in code" greybox (no imported art) — keep layout changes data-driven in `ArenaBuilder`
  rather than hand-authoring scene geometry. Real map art (modular meshes / a kit) replaces it later by
  disabling the builder and dropping authored geometry in; `MyShooter.Level` has no game deps — keep it so.
- Keep step rises within the `CharacterController` step offset (~0.3&#160;m) so geometry stays
  walkable, and lay structures clear of the player/enemy/target spawn points.

---

## Phases

Work is organised into phases (see `docs/ROADMAP.md` for the full plan):

1. **Foundation** ✅ — architecture, cross-platform input, FPS controller, mobile HUD, test scene.
2. **Weapons & combat** ✅ — data-driven hitscan weapon, ADS, recoil, reload, ammo, damage/health,
   pooled tracers/impacts, crosshair + ammo + hitmarker HUD, shooting-range targets.
3. **Characters & feel** 🚧 — camera feel (headbob, sprint FOV kick, landing dip, recoil shake) +
   procedural audio (gunfire, footsteps, reload, landings, hits) ✅; animated arms viewmodel and a
   third-person rig for other players remain (the latter pairs with Phase 4 networking).
4. Multiplayer (deferred) — Netcode for GameObjects, server-authoritative state, prediction/reconciliation.
5. Game modes & content — TDM/FFA/objective, maps, loadouts, progression, menus.
6. Mobile polish & shipping — touch tuning, perf budgets, build pipelines, settings.

**Multiplayer is deliberately deferred**, but keep code netcode-friendly: separate input from state,
prefer authoritative-friendly patterns, don't bake assumptions of a single local player into core systems.

---

## Key conventions

- **Decoupling:** gameplay ← `InputReader` (never the Input System directly); platform checks ←
  `PlatformService` (never scattered `#if`/`Application.platform`).
- **Data-driven:** Phase 2+ — weapons, characters, and tunables should be `ScriptableObject` configs,
  not hardcoded fields, so design can iterate without code changes.
- **Pooling:** anything spawned frequently (projectiles, impact VFX, shell casings, audio one-shots)
  must be pooled, not `Instantiate`/`Destroy`d per use.
- **Assemblies:** the project is split into focused assemblies forming a DAG (see Architecture). Add a
  new assembly per new feature area rather than growing one; never introduce an upward/circular
  reference. Run tests via **Window → General → Test Runner** (EditMode tab).
- **Naming:** PascalCase types/methods/properties; `_camelCase` for private serialized/instance fields
  (matches existing code); namespaces mirror folders under `MyShooter.*`.
- **Editor noise:** scene/asset references are validated at load — keep the Console clean; a recurring
  per-frame error (e.g. `PPtr cast failed`) means a bad reference in a scene/asset and must be fixed.
