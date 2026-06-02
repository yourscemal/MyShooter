# Re-importing third-party assets

To keep the repo lean and respect Asset Store / publisher EULAs (which forbid redistributing their
content), the licensed asset packs are **git-ignored** — they live on disk but are not committed. After a
fresh clone, re-import these from the **Unity Asset Store** (Package Manager ▸ My Assets ▸ Import) so the
project's references (weapon model, SFX/VFX banks, materials, scenes) resolve.

| Pack | Folder (under `Assets/`) | Used for |
|------|--------------------------|----------|
| **Leartes Studios — NYCAlley** | `LeartesStudios/` | The `Alley` map geometry |
| **RPG/FPS Game Assets (Industrial)** | `RPG_FPS_game_assets_industrial/` | Industrial map kit |
| **Infima — Low Poly Shooter Pack (Free Sample)** | `Infima Games/` | First-person rigged arms/weapon, SFX, fonts |
| **DelthorGames — MP7** | `DelthorGames/` | The MP7 weapon model (`WeaponConfig.Model`) |
| **JMO Assets — War FX** | `JMO Assets/` | Bullet impacts (referenced by `Resources/VfxBank.asset`) |
| **Komposite Sound — Weapons of Choice (Free)** | `Weapons of Choice FREE - Komposite Sound/` | Gun SFX (referenced by `Resources/SfxBank.asset`) |
| **Demigiant — DOTween** | `Plugins/Demigiant/` | UI/feel tweening (run its setup panel after import) |

**Unity Registry packages** (auto-restored from `Packages/manifest.json`, no manual step): Animation
Rigging, Cinemachine, URP, Input System, TextMeshPro.

> **Note on history:** these packs were committed in earlier history, so `git rm --cached` stops *future*
> tracking but the existing history still contains them. If a lean clone is needed, purge them from history
> with `git filter-repo`/BFG (destructive — rewrites history, requires a force-push). Not done automatically.
