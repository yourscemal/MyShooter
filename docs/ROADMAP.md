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
    Combat/  [MyShooter.Combat]    Health / IDamageable / DamageInfo / TargetDummy
                                   Combatant (teams + squads) / MatchState / CombatEvents (global hit/kill bus)
    Weapons/ [MyShooter.Weapons]   WeaponConfig (SO) / Weapon  # data-driven hitscan weapon
                                   WeaponDatabase (SO, Resources) — code-resolved weapon registry
    AI/      [MyShooter.AI]        EnemyBot  # senses / chases / shoots back, killable + respawns
    Audio/   [MyShooter.Audio]     ProceduralSfx  # runtime-synthesized placeholder SFX (no assets)
    Level/   [MyShooter.Level]     ArenaBuilder / Atmosphere  # runtime greybox map + sky/fog/light
    Player/  [MyShooter.Player]    FirstPersonController / PlayerWeapons / WeaponViewmodel / PlayerRespawn
                                   CameraFeel (headbob/shake/dip) / PlayerAudio / DownedController (squad DBNO)
    Game/    [MyShooter.Game]      BattleRoyale (squads) / FreeForAll / TeamDeathmatch / ZoneController …
    UI/      [MyShooter.UI]        MainMenuController (3D char front-end) / CombatHUD / CombatFeedHUD (juice)
                                   DownedHud / PingHud / FullMap (+ inventory) / GameplayOverlaySpawner / Virtual{…}
  Tests/
    EditMode/[MyShooter.Tests.EditMode] InputReaderTests / HealthTests  # NUnit edit-mode tests
  Settings/  InputReader.asset     # shared input asset referenced by player + HUD
             Weapons/AssaultRifle.asset  # WeaponConfig instance
  Scenes/    Playground.unity      # Phase 1/2 test level
```

Each `[bracketed]` folder is its own **assembly definition** (`.asmdef`). They form a one-directional
dependency graph (DAG):

```
MyShooter.Core      (foundation: no game deps)
MyShooter.Input     (input abstraction)
MyShooter.Combat    (health/damage)
MyShooter.Weapons ──► Combat
MyShooter.AI      ──► Combat                 (enemy bots; finds player by tag, no Player dep)
MyShooter.Audio   (foundation: no game deps; runtime SFX synthesis)
MyShooter.Level   (foundation: no game deps; runtime greybox arena + atmosphere)
MyShooter.Player  ──► Core, Input, Combat, Weapons, Audio
MyShooter.UI      ──► Core, Input, Combat, Weapons
MyShooter.Tests.EditMode ──► references all of the above (Editor-only)
```

This is how larger Unity codebases are structured: small single-responsibility assemblies, dependencies
flowing one way, so compile times stay low, boundaries are enforced by the compiler (Core *cannot*
depend on UI), and new features (`MyShooter.Net`, AI) get clean isolated homes.

**Namespaces:** `MyShooter.Core`, `MyShooter.GameInput`, `MyShooter.Combat`, `MyShooter.Weapons`, `MyShooter.AI`, `MyShooter.Audio`, `MyShooter.Level`, `MyShooter.Player`, `MyShooter.UI`.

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

## Deliberate "build it in code" engineering decisions

These were chosen so the project is correct and reproducible even though it is authored without an
interactive editor session (no binary assets to generate by hand). Each is isolated and easy to
migrate later — the call sites don't change when authored assets replace the generated ones.

1. **Input actions are built in C#** (`InputReader.BuildActions`) rather than a `.inputactions`
   asset. This avoids depending on editor-generated asset GUIDs. Migration path: create a
   `.inputactions` asset in the Input Actions editor and have `InputReader` consume it — the
   public API of `InputReader` does not change, so no gameplay code is affected.

2. **The mobile HUD is constructed at runtime** (`MobileControlsHUD`) instead of an authored UI
   prefab. This keeps it dependency-free and restyleable in one place. Migration path: a designed
   prefab / UI Toolkit layout can replace it later; the `Virtual*` components and `InputReader`
   API stay the same.

3. **SFX are synthesized at runtime** (`ProceduralSfx`, Phase 3) instead of committing `.wav`/`.ogg`
   binaries. The game ships audible feedback with zero binary assets and stays diffable. Migration
   path: assign authored `AudioClip`s to `PlayerAudio` (or hand them to the same `AudioSource.PlayOneShot`
   calls); nothing else changes.

4. **The map is a code-built greybox** (`MyShooter.Level`: `ArenaBuilder` + `Atmosphere`) instead of
   imported map meshes/textures/skybox. Layout, materials, skybox, fog and lighting are all generated
   at runtime, so the playable space needs no binary art and edits stay diffable. Migration path:
   disable the builder on the `Environment` object and drop authored geometry (a modular kit) into the
   scene; gameplay code is independent of how the geometry is produced.

---

## Phases

### ✅ Phase 1 — Foundation (this milestone)
- [x] Project architecture: folders, **layered assembly graph** (Core/Input/Player/UI + Tests), namespaces, scene organisation.
- [x] Cross-platform input: code-built action set (KBM + gamepad + touch) + device detection.
- [x] First-person controller: walk / sprint / crouch / jump / gravity / ground check / look.
- [x] Mobile touch UI: virtual joystick, look pad, action buttons (auto-shown on touch devices).
- [x] `Playground` test scene + build-settings entry.
- [x] Edit-mode test suite (`MyShooter.Tests.EditMode`) covering the input layer's contract.

### ✅ Phase 2 — Weapons & combat (this milestone)
- [x] `MyShooter.Combat` assembly: `IDamageable`, `DamageInfo`, `Health`, `TargetDummy`.
- [x] `MyShooter.Weapons` assembly: data-driven `WeaponConfig` (SO) + runtime `Weapon` (hitscan).
- [x] Hitscan raycast → `IDamageable` damage; fire rate, semi/auto fire modes.
- [x] Ammo + reload (magazine/reserve), aim-down-sights FOV, per-shot recoil with recovery.
- [x] Object-pooled tracers + impacts (`UnityEngine.Pool`).
- [x] `CombatHUD`: crosshair, ammo readout, hitmarker (all platforms).
- [x] `PlayerWeapons` wires `InputReader` Fire/Aim/Reload → weapon + camera recoil/FOV.
- [x] Three respawning shooting-range targets in `Playground`.
- [x] `HealthTests` edit-mode suite.
- [x] **Enemy bots** (`MyShooter.AI`): line-of-sight sensing, chase, hitscan return fire, killable + respawn.
- [x] **Player survivability:** player `Health` + `PlayerRespawn`; HUD health readout + red damage flash.
- [x] **Placeholder weapon viewmodel** (`WeaponViewmodel`) with hip↔ADS pose + fire kick (proper animated arms come in Phase 3).
- [ ] Deferred to later: projectile (non-hitscan) weapons, audio/SFX, muzzle flash, weapon switching, NavMesh pathfinding for bots.

### 🚧 Phase 3 — Characters & feel (in progress)
- [x] **Camera feel** (`CameraFeel`, Player): procedural headbob (with view roll), spring landing dip,
  and decaying per-shot recoil shake. Exposed as additive offsets the controller composites, so the
  controller stays the single writer of the camera transform (no two-system tug-of-war over FOV/pose).
- [x] **Sprint FOV kick** (`PlayerWeapons`): additive FOV while sprinting, suppressed while aiming —
  FOV stays owned by one component.
- [x] **Audio** (`MyShooter.Audio` + `PlayerAudio`): runtime-synthesized SFX (gunshot, footsteps,
  reload, impact, hurt) wired to weapon/controller/health events; distance-based footstep cadence,
  impact-scaled landing thuds, hit feedback. No audio assets committed (see decision 3 below).
- [x] Controller exposes motion state (`IsGrounded/IsMoving/IsSprinting/IsCrouching/PlanarSpeed/
  NormalizedSpeed`) + `Landed`/`Jumped` events so feel/audio read state without coupling to internals.
- [x] `ProceduralSfxTests` edit-mode suite (valid mono clips, in-range samples, deterministic output).
- [x] **Animated third-person Soldier rig** (`PlayerAnimator` Player, `BotAnimator`/`EnemyBot` AI) on a
  shared Mixamo-humanoid `Soldier.controller` with a **two-layer structure**: a *Base* layer with a 2D
  Cartesian locomotion blend tree (idle / walk / run / walk-back / run-back / strafe L-R driven by
  `MoveX`/`MoveY`) plus full-body Jump and Death; and a masked *UpperBody* override layer
  (`UpperBody.mask` — spine/arms/head, legs excluded) that plays Fire/Reload so the legs keep running
  while the upper body shoots or reloads. Both the player and the bots drive the **same** parameter set
  (`Speed, MoveX, MoveY, Grounded, Aiming, Firing, Reloading, Jump, Dead`), so one controller serves all
  characters. Mixamo clips that imported as *Generic* are converted to *Humanoid* (avatar copied from the
  Eve rig) so they retarget; locomotion clips are forced to loop. The aiming-idle clip is the locomotion
  centre and the upper-body idle, so the body holds the rifle aimed (the FP ADS pose is driven by
  `Aiming` on `WeaponViewmodel`). Controller + mask are built in-code in the editor (preserving the
  controller's asset GUID so the prefab reference stays valid) rather than hand-authored.
- [x] **First-person presence** — the player carries the rigged `SoldierBody` rendered **shadows-only**
  (`ShadowCastingMode.ShadowsOnly`): it never draws into the player's own camera (no body clipping the
  view), but casts a full animated shadow, and is the visible mesh other cameras/players will see later.
  The `WeaponViewmodel` provides the actual first-person view — placeholder **arms/hands** on the gun
  (rear grip + forward support hand) that animate hip↔ADS + fire kick. A fully skinned authored arms mesh
  remains a later polish item (the single-submesh Soldier mesh can't be carved into FP arms without art).
- [x] **Surface-typed footsteps** — `SurfaceType` enum + `SurfaceTag` component (Audio, foundation-level);
  `ArenaBuilder` tags metal cover/dais as Metal and crates as Wood (concrete is the default). `PlayerAudio`
  probes the ground each step and plays a per-surface `ProceduralSfx.Footstep(surface)` variant (bright
  ringing metal, hollow wood, dull concrete, soft dirt). Impacts can adopt the same tag later.

### ✅ Main menu (Phase 5 content, landed alongside Phase 3)
- [x] **`MainMenuController`** (UI) builds a runtime menu (title banner + credits, three swappable panels):
  **Play** → map (Playground / Alley) + mode select → Start; **Settings** (look sensitivity, master
  volume, invert-Y); **Quit**. Selections and settings persist via **`GameSettings`** (Core, PlayerPrefs)
  and are consumed at gameplay startup — `FirstPersonController` reads sensitivity/invert-Y, audio reads
  master volume. New `MainMenu.unity` scene is build-index 0 (entry point); Playground = 1, Alley = 2.
- [ ] Third-person rig polish for networked other-players (pairs with the Phase 4 networking work).
- [ ] Surface-typed footsteps/impacts (different sounds per material) — needs a surface tagging system.

### 🚧 Battle-royale depth pass (loot / zone / map / match-flow — pending compile-verify)
- [x] **Loot rarity** — `Rarity` enum + `RarityPalette` (Weapons); `WeaponConfig.Rarity` colours the pickup
  glow + HUD name; pickups glow brighter per tier.
- [x] **Consumables** — `ConsumableConfig` (heal/armour SO) + `ConsumablePickup`; `PlayerInventory` carries
  stacks and the **Use** key (H) channels a heal (when hurt) or armour plate. `Health.Heal` added. HUD shows
  MEDS / ARMOR counts + a "USING…" banner.
- [x] **Attachments** — `WeaponAttachment` SO (optic/mag/barrel/grip, stat multipliers) + `AttachmentPickup`;
  the runtime `Weapon` folds them into **effective** damage/fire-rate/spread/recoil/ADS/magazine; per-slot
  storage in `PlayerLoadout.FitAttachment`. HUD shows a `+N` indicator.
- [x] **Two weapon slots** — `PlayerLoadout` now carries 2 guns + the knife (picks fill an empty slot, else
  swap the held gun and drop it).
- [x] **Death loot + supply drops** — fallen combatants scatter their gear at the kill spot; `SupplyDrop`
  airdrops a parachuted crate of high-tier loot on a timer.
- [x] **Zone polish** — storm damage escalates each shrink phase, and the **next circle is previewed** (yellow
  ring) during the hold so you can pre-rotate.
- [x] **Full map** — `FullMap` (`M`): north-up arena map with player heading, enemy blips, current + next
  storm circles. Spawned by the gameplay-overlay bootstrap.
- [x] **Match flow** — the match no longer ends the instant you die: you get a **placement** (#N of total),
  a `SpectateController` orbits a living player (Fire = next target), and the round resolves to a final
  placement / victory screen.
- Loot content (consumable/attachment types) is built at runtime in `BattleRoyale` when `Resources/Loot` is
  empty, so the systems have content with no authored SO assets required.
- New inputs: **H** = use item, **Tab** = map (gamepad: dpad-down / select). New mobile buttons: pause, map,
  swap, loot, grenade, heal. Landscape orientation locked for mobile.
- ⚠️ **Verification pending:** the editor restarted mid-implementation (dropping the MCP bridge) before these
  changes were recompiled — needs a compile-check + playtest once the editor/bridge is back.

### 🚧 Battle-royale "feels like a real BR" pass
- [x] **Bots survive the storm + funnel into fights** — the single biggest fun fix. Previously bots had no
  storm awareness and idled when no target was in range (45 m), so a shrinking circle wiped the whole lobby
  in ~15 s → instant default victory. Now the storm publishes its safe circle to `MatchState`
  (`StormActive`/`SafeZoneCenter`/`SafeZoneRadius`, reset on play start; AI reads it with no AI→Game dep) and
  `EnemyBot` **sprints to the centre when caught outside** and **drifts inward when idle**, so the match
  attrits gradually (verified: 25 → 24 @12s → 7 @32s with the circle tightening) into a real endgame with
  placement (#N of 25) + spectate. War FX bullet impacts (via `VfxBank`) and real Komposite gunfire (via
  `SfxBank`) land on every shot.
- [x] **Match-over screen (no auto-restart)** — battle royale used to reload the scene on a timer. Now
  `Phase.Over` just holds, and `BattleRoyaleHUD` shows a choice screen under the VICTORY/placement banner with
  **PLAY AGAIN** (reload scene) and **QUIT TO MENU** (load MainMenu) buttons, freeing the cursor (and creating
  an Input-System `EventSystem` if the scene lacks one). Verified: Quit returns to MainMenu.
- [ ] Next BR-feel items: cinematic post-processing in all gameplay scenes (currently Alley-only), Exo Gray
  textured soldiers for bots, drop-zone/map readability from altitude. (Kill feed + hitmarkers + damage
  numbers ✅ — see the AAA front-end + BR depth pass below.)

### ✅ AAA front-end + BR depth pass (menu, loadout, juice, squads/DBNO, ping, inventory)
A large pass bringing the front-end and battle royale up to genre-standard feel. All built in code (no
prefabs), data-driven, and verified in Play via the MCP bridge.

- [x] **Warzone/CS-style front-end** (`MainMenuController`, UI) — replaces the flat panel selector with a
  3D character front-end: the rigged `Resources/Soldier` posed on a lit studio stage (key/rim/fill lights +
  a dark pedestal + fog), framed by the menu camera and tinted olive-drab to match in-game bots. Over it: an
  editable **callsign** plate + avatar chip (top-left, persisted), the **MYSHOOTER** brand, a row of
  **game-mode cards** (BATTLE ROYALE / FREE-FOR-ALL / TEAM DEATHMATCH; TDM reveals a map-card row), a big
  **PLAY**, and **LOADOUT / SETTINGS / QUIT**. The soldier holds — and live-swaps — the selected primary.
- [x] **Loadout screen + `WeaponDatabase`** — a LOADOUT overlay lists selectable primaries (from a new
  code-resolved `Resources/WeaponDatabase.asset`, the same "one diffable asset" pattern as `SfxBank`) with
  rarity accents and DMG/RPM/MAG stat bars. The choice persists (`GameSettings.SelectedWeapon`) and
  `PlayerLoadout` seeds it as the starting primary at spawn in TDM/FFA (battle-royale stays scavenge-only).
  `GameSettings` gained `PlayerName` + `SelectedWeapon`.
- [x] **Combat juice** (`CombatEvents` bus in Combat + `CombatFeedHUD` in UI) — `Health` raises a global
  `CombatEvents.Hit`/`Kill` on every applied hit (allocation-free struct), so feedback needs no per-target
  wiring. The auto-spawned `CombatFeedHUD` renders **floating damage numbers** over enemies you hit, a
  top-right **kill feed** (your kills in green, your deaths in red, names resolved via `Combatant`/your
  callsign), a **kill-confirm** marker + ascending ding, and a **damage-direction** indicator that arcs
  toward whoever is shooting you. (The base per-shot hitmarker stays on `CombatHUD`.)
- [x] **Squads + down-but-not-out** (Combat + Player + AI + Game + UI) — battle royale is now **squads**
  (`Combatant.SquadId`; the player + bot teammates form squad 0, the field fills squads of `_squadSize`).
  Squadmates can't damage each other and AI never targets them. A would-be-lethal hit on someone with a
  living squadmate **knocks** them instead of killing (`MatchState.AllowDownState`): `Health` enters a
  revivable **downed** state with a bleed-out pool that drains over ~30 s. The player crawls
  (`FirstPersonController.Downed` → low speed/height, no sprint/slide/jump/fire) and sees a **DOWNED** HUD
  (`DownedHud`: banner + bleed bar + blood vignette). A standing squadmate **revives** by holding Interact
  (`DownedController` for the player; `EnemyBot` does the same for bots — moves to a downed squadmate and
  channels a revive). Enemies **finish** a downed target by chipping the bleed pool to zero. Win/placement
  now resolve on **squads remaining** (`Combatant.SquadsAlive()`), and being knocked never ends the round.
- [x] **Ping system** (`PingHud`, UI + `InputReader.Ping`) — a contextual ping (middle-mouse / Z / gamepad
  dpad-right, or `TriggerVirtualPing` for mobile) ray-casts from the view and drops a marker classified by
  what it hits: red **ENEMY**, blue **LOOT**, or a neutral location ping. Markers are screen-tracked (visible
  through walls), show distance, edge-clamp with an "off-screen" tag when out of view, auto-expire, and blip.
- [x] **Tactical-map inventory** (`FullMap`) — the `M` map gained a right-hand **loadout/inventory** sidebar:
  carried weapons (rarity-coloured, active marked, attachment count) and MEDS / ARMOR / GRENADES counts,
  alongside the existing north-up map with current+next storm circles and blips.
- [x] **Robust overlay spawn** (`GameplayOverlaySpawner`) — the gameplay overlay (pause, minimap, full map,
  drop HUD, combat feed, downed HUD, ping) previously did a one-shot `Player`-tag check at `sceneLoaded` and
  bailed if the player wasn't active yet — which **missed battle royale**, where the player activates a few
  frames late (into the skydive). It now waits for the player (timing out on front-end scenes), so the
  overlay reliably appears in every gameplay mode.
- New input: **Z / middle-mouse / dpad-right** = ping; **hold E** (Interact) near a downed squadmate = revive.

### ✅ Combat/UX systems pass (landed alongside Phase 3)
- [x] **Knife is a real melee** — `WeaponConfig.Class` (Ranged/Melee); melee carries no ammo, fires no
  tracer, swings at short reach on a cooldown (sphere-cast), plays a swish + procedural stab (no gunshot),
  and the HUD shows "MELEE" with no ammo count.
- [x] **Friendly fire is team-aware** — `MatchState.FriendlyFire` gates `Health.TakeDamage`: same-team hits
  are ignored in team modes (you can't kill teammates), while battle-royale sets it true (free-for-all).
  You can still hurt yourself. The mode managers set the flag in `Start`.
- [x] **Pause menu** — `PauseMenu` (UI), Esc / gamepad Start (`InputReader.MenuTogglePerformed`): freezes the
  round (`Time.timeScale` 0 + `MatchState.Paused`, which gates the controller/weapons), frees the cursor, and
  offers Resume / Settings / Quit-to-menu. Settings edit the shared `GameSettings`.
- [x] **Minimap** — `Minimap` (UI): top-right radar, player-centred & rotated to forward, enemy/ally blips
  (edge-clamped), and the battle-royale storm ring. Code-generated sprites, no assets.
  Both pause menu + minimap are auto-spawned into any gameplay scene (one with a tagged Player) by a
  `sceneLoaded` bootstrap in `PauseMenu` — no per-scene wiring (the scenes carry baked runtime junk, so we
  avoid resaving them).
- [x] **Graphics + FPS settings** — `GameSettings` adds a graphics preset (Performance/Balanced/Max → global
  texture/aniso/shadow/LOD knobs, since the project ships one URP tier) and an FPS cap (30/60/120/Unlimited,
  vSync off). Exposed in both the main menu and the pause Settings; applied at startup.
- [x] **Audio + AI polish** — bots play spatial gunfire on each shot (`MyShooter.AI` → `MyShooter.Audio`), a
  low looping wind bed gives map ambience (mode managers), the storm wall is a visible double-sided red
  cylinder, and bots got smarter *without better aim*: a short reaction delay before the first shot,
  per-bot personality (preferred range / cadence), and hunting the target's **last-seen** position instead
  of its live position (no wall-hacking).
- [x] **Looter input fallback** — `PlayerLooter` resolves its `InputReader` from `PlayerLoadout` when unwired
  (the per-scene reference was missing, which blocked picking up / switching weapons).
- [x] **Battle-royale drop-in** — `SkydiveController` (Player) is a runtime-added state machine: ride the
  code-built dropship across the map (~18 s window), dive on jump, steer the freefall, auto/manual-deploy a
  parachute, and land — handing control back to `FirstPersonController` (which now resyncs yaw on re-enable
  so the view doesn't snap). It owns body-yaw + camera-pitch and moves the shared `CharacterController`
  while the FPS controller is disabled; the storm (`ZoneController`) is gated on `CombatEnabled` so it's
  harmless mid-drop. Bots parachute in too via `ParachuteDescent` (Game) — inert (no AI/collisions) until
  they touch down — reusing `SkydiveController.BuildCanopy`, so the sky fills with drops. `DropHud` (UI,
  spawned by the overlay bootstrap) shows altitude + a state prompt; new procedural audio (plane engine,
  wind rush, chute deploy). `BattleRoyale` gained a `Dropping` phase that holds combat off until the player
  lands (with a time-out failsafe). Needs `MyShooter.Game` → `MyShooter.Player` (acyclic) so the mode can
  drive the drop.

### ✅ Scorestreaks, scoreboard & bot variety (early Phase 5 content, landed alongside Phase 3)
- [x] **Match stats** — `MatchStats` (Combat) subscribes once to the global `CombatEvents` bus and
  attributes kills / deaths / damage / current streak onto each `Combatant` (no per-target wiring), the
  same pattern the kill feed uses. Foundation for the scoreboard and scorestreaks.
- [x] **Scoreboard** — `ScoreboardHud` (UI), hold **Tab** (gamepad Select / mobile `SCORE`): a ranked
  table of every combatant by kills (K / D / damage), highlighting the local player, in every mode. The
  map toggle moved off Tab to **M** / D-pad ← to free the conventional hold-Tab scoreboard.
- [x] **Scorestreaks** — `ScorestreakController` (Player, attached by the modes like `DownedController`)
  banks rewards from the player's own kill streak (UAV @ 4, Airstrike @ 7) and fires the next with **X** /
  gamepad LB / mobile `STRK`; dying forfeits un-used rewards. **UAV** reveals every enemy across the whole
  map on the radar (the minimap reads the shared `Scorestreaks` state in Combat); **Airstrike** walks a
  line of falloff-damage explosions across where the player is looking, credited to the player. HUD chip +
  earned/fired banner via `ScorestreakHud` (UI), which reads the shared `Scorestreaks` model so UI never
  reaches into the Player-side controller.
- [x] **Bot weapon archetypes** — `EnemyBot` rolls a `WeaponClass` (SMG / Rifle / LMG / Shotgun / Sniper)
  on spawn that drives damage, range, cadence, spread and preferred spacing (tracer tinted per class), plus
  a per-bot skill roll that tightens aim & reactions — so firefights vary instead of every bot playing the
  same. The existing tactical steering (strafe / retreat / last-seen hunt) is unchanged.

### ✅ Customisation & feel pass (early Phase 5 content, landed alongside Phase 3)
- [x] **Operator skins** — `OperatorSkins` (Core): six named colour schemes for the textureless Soldier rig,
  persisted via `GameSettings.OperatorSkin`. Selected from swatches in the Loadout screen (the 3D menu hero
  re-tints live) and worn in-game by the player's third-person body (`PlayerAnimator` applies it at spawn).
  Replaced the menu's hardcoded olive `TintTactical`. Skinned-renderer-only so mounted weapons keep their look.
- [x] **Pre-match attachments** — `AttachmentCatalog` (Weapons) is the single source of attachment truth
  (authored `Resources/Loot` assets when present, else a built-in set of 8 across Optic/Magazine/Barrel/Grip);
  battle royale's ground-loot pool now draws from it instead of a private duplicate. The Loadout screen gained
  per-slot **cyclers** for the equipped primary, persisted as names (`GameSettings.Get/SetWeaponAttachments` —
  Core stays free of Weapons types) and fitted at spawn by `PlayerLoadout.ApplyPersistedAttachments` through
  the existing effective-stats pipeline. BR is unaffected (spawns gunless; scavenged weapons arrive bare).
- [x] **Dynamic crosshair** — `CombatHUD`'s four arms slide with effective hip spread, movement speed,
  airtime and a per-shot fire bloom, tighten while crouched, and snap in at 8 px while aiming — the reticle
  now communicates real accuracy. Driven by controller/weapon public state; no new wiring.
- [x] **Viewmodel look sway** — `FpViewmodel.PoseMountedModel` lags the mounted gun a few degrees behind
  camera turns (with a hint of roll) and recentres when the view settles, normalised to a 60 fps reference so
  it is framerate-independent and damped ~80 % while aiming. The rigged AR arms already sway via the head bone.

**Environment greybox (early Phase 5 content, landed alongside Phase 3):** `MyShooter.Level` —
`ArenaBuilder` builds a designed arena (perimeter walls, cover, pillars, a platform with climbable
steps, emissive accents) from primitives + colour-blocked URP materials, reskinning the ground and
hiding the placeholder obstacles; `Atmosphere` sets a procedural skybox, skybox ambient, distance fog,
and a tuned sun via `RenderSettings`. All built in code (no imported art) on the scene's `Environment`
object — the first pass at "maps", to be replaced by authored map art later.

### Phase 4 — Multiplayer (deferred by design)
- Netcode for GameObjects (or chosen transport) — the Multiplayer Center package is already present.
- Client-authoritative input → server-authoritative state; client prediction + reconciliation.
- `InputReader` was kept as a serialisable input source precisely so it can drive networked input.
- Lobbies/matchmaking, spawn system, scoreboard.

### Phase 5 — Game modes & content
- TDM / FFA / objective modes, maps, loadouts, progression, UI/menus.

### 🚧 Phase 6 — Mobile polish & shipping (in progress)
- [x] **Build pipeline** — `GameBuilder` (`MyShooter.Editor`) drives reproducible standalone builds from the
  `EditorBuildSettings` scene list into a git-ignored `Build/<platform>/`, with consistent product metadata.
  Menu: **MyShooter ▸ Build ▸ macOS / Windows / Android / Open Build Folder**; also batch-mode callable
  (`-executeMethod MyShooter.EditorTools.GameBuilder.BuildMacFromCommandLine`). Each target is guarded:
  if the platform's build-support module isn't installed, it logs an actionable "install via Unity Hub"
  error instead of throwing. **macOS** build verified; **Windows/Android/iOS** modules not yet installed.
- [x] **Platform-aware quality defaults** — `GameSettings.EnsurePlatformDefaults` seeds first-launch
  graphics/FPS to suit the device (mobile → Performance + 60 FPS for battery/thermal budget; desktop →
  Max + 60 FPS), runs once so it never overrides an explicit user choice. Called from `ApplyAtStartup`.
- [x] **Player Settings hygiene** — company `Shabinas`, landscape-locked orientation (all platforms),
  Linear colour space (URP), windowed-fullscreen 1080p desktop default, run-in-background. Android
  pre-configured (IL2CPP + ARM64, `com.shabinas.myshooter`, minSdk 24) so an APK build is one module away.
- [x] **Windows build support installed** (Mono) via Unity Hub CLI — the running editor recognises
  `StandaloneWindows64`; **MyShooter ▸ Build ▸ Windows** is now functional. Android/iOS modules still pending.
- [ ] Remaining: touch HUD tuning, per-frame perf budgets / profiling pass, Android/iOS device
  builds (need the build-support modules installed via Unity Hub), in-game settings for sensitivity curve.

### 🚧 Asset integration (authored assets replacing placeholders)
The project ships several licensed packs (DelthorGames MP7, Infima Low Poly Shooter Pack, Leartes NYCAlley,
an industrial kit). Wiring follows the established **data-driven + code-resolved** patterns — no fragile
per-scene serialized references (the player isn't a prefab).
- [x] **Authored SFX** — `SfxBank` (SO in `Resources/SfxBank.asset`, `MyShooter.Audio`) holds real clips;
  `PlayerAudio` resolves each sound **serialized-override → bank → procedural fallback**, and now plays a
  distinct empty-reload clip. Wired the Infima recordings for gunshot / reload / reload-empty / impact /
  explosion; hurt, melee and footsteps stay procedural (no better clips in the pack). This is the migration
  path promised for decision 3 — one diffable asset, zero per-scene wiring.
- [x] **MP7 weapon** — `WeaponConfig.Model` for the AR now points at the DelthorGames **MP7** (realistic PBR),
  shown consistently in first-person (mounted in the animated Infima hands) **and** third-person / bots /
  world pickups. Added `WeaponConfig.UseRiggedFpArms`: when false the FP rig mounts the config's own `Model`
  instead of the pack's rigged AR mesh — so a weapon with its own art shows correctly in FP with no per-scene
  edits. MP7 material emission calmed; scale/pose tuned on the single config asset (verified in Play).
- [x] **MP7 shows everywhere** — `FpViewmodel` now falls back to the weapon's own `Config` when the loadout
  isn't slot-seeded (test scenes), so the real MP7 mounts in FP universally (previously such scenes showed the
  rigged Infima AR). Added a **FP muzzle flash** (combat juice) on the mounted gun.
- [x] **Bots no longer white** — Eve/`SpacePirate_M` (no skin texture on disk) given an olive-drab tactical
  colour via the shared material, so every bot + the 3rd-person body reads as a soldier.
- [ ] Remaining: maps (kit geometry vs greybox), build-size / texture-compression pass (NYCAlley dominates the
  819 MB build), a *detailed* soldier skin (needs a download — the Mixamo rig shipped textureless).

### 🚧 Feel, sync & traversal fixes
- [x] **First-person weapon sync** — a mounted (non-rigged) weapon like the MP7 has no animator, so `FpViewmodel`
  now poses it procedurally: a decaying fire kick, eased aim-in, reload dip, and an airborne low-ready — keeping
  the on-screen gun in sync with firing / ADS / reload / jumping (fixes the "static, unsynced gun" feel).
- [x] **No gun pose for melee / falling** — the FP arms relax out of the aim pose for melee and while airborne
  (you can't ADS a knife, and the weapon drops to low-ready in the air).
- [x] **Rooftop parkour** — `FirstPersonController` gains an **air-jump (double-jump)** for height + crossing
  gaps, a higher base jump, and code-side mantle minimums (ledge-grab now reaches ~2.3 m) so traversal works in
  every scene without resaving the per-scene player. New fields take code defaults; existing serialized values
  are floored in code.
- [x] **Support-hand IK (frame-perfect grip)** — `Unity.Animation.Rigging` Two-Bone IK on the left arm
  (`upperarm_l → lowerarm_l → hand_l`) welds the support hand to the held weapon's foregrip. Only the left
  arm is IK'd — the gun is parented to the right hand, so IK-ing the right would feed back. The foregrip
  point is data-driven (`WeaponConfig.LeftHandGripLocal` + `UseLeftHandIK`); the persistent IK target is
  reparented onto each mounted model (survives weapon swaps), weight 0 for melee/none. The foregrip is
  computed in the model's **local-bounds space** (world-AABB corners → local), so it's identical whether the
  weapon is equipped at spawn or **picked up mid-match** — an earlier world-space calc baked a wrong spot on
  pickup because the viewmodel hadn't been positioned that frame. Verified hip, ADS, and the pickup path:
  hand→target distance 0 and the hand sits on the handguard. `MyShooter.Player.asmdef` refs `Unity.Animation.Rigging`.
- [ ] Remaining polish (requested): more **combat juice** (bullet decals, hitmarker / damage numbers / kill
  confirm), **UI/HUD** (killfeed, damage-direction indicator, prompts), **world/atmosphere** (post-processing
  in every gameplay scene, ambient, lighting/grade). Optional: a right-hand IK + per-frame target update if a
  future weapon isn't parented to the hand.

---

## How to run
1. Open **`Assets/_Project/Scenes/Playground.unity`**.
2. Press **Play**.
   - **Move/look:** WASD + mouse (Space jump, Shift sprint, Ctrl crouch). Cursor locks on desktop.
     The view headbobs while moving, the FOV widens while sprinting, dips on landing, and shakes on
     fire; footsteps, gunfire, reloads, landings and hits play procedurally-generated sound.
   - **Combat:** Left-click fires, right-click aims (ADS), `R` reloads. A placeholder gun is visible.
     Crosshair + ammo + HP show on screen; shoot the green targets (grey out, respawn) or the two red
     **enemy bots** down-range — they chase and shoot back (your screen flashes red; you respawn on death).
     A hitmarker flashes when you connect.
   - **Mobile / Device Simulator:** the touch HUD appears automatically (fire/aim/reload buttons included).
   - To preview the touch HUD on desktop, tick **`Always Show`** on the `MobileControlsHUD`
     component (on the `GameSystems` object), or set `PlatformService.ForceTouchControls = true`.
3. Run the tests via **Window → General → Test Runner → EditMode → Run All**.
