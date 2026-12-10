# Shadow of the Fallen — Expanded Edition

A single-player, top-down pixel-art action game featuring an Adventure campaign, endless Survival and a three-guardian Boss Rush. Adventure spans three dungeons and 24 rooms. Each mode offers Normal, Hard and Nightmare difficulty.

## Requirements and setup

1. Install **Unity 6000.3.28f1** through Unity Hub and install Git for Git-based package resolution.
2. Clone the repository and add its root folder to Unity Hub. Keep `Assets/`, `Packages/` and `ProjectSettings/` together.
3. Open with the specified Editor version and let Unity Package Manager restore dependencies. Initial package restoration requires internet access. The manifest and lockfile are included.
4. Open `Assets/Scenes/MainMenu.unity` and enter Play Mode.

The project uses URP's 2D Renderer, the Input System, 16 PPU artwork and a 320 × 180 reference resolution. Unity generates its local caches on first open.

## Controls

| Input | Action |
| --- | --- |
| WASD / arrows | Move |
| Left mouse / Enter | Attack and chain combos |
| Space | Dodge roll |
| E / hold E | Interact / heal at a shrine |
| Q | Use a healing potion |
| I | Open or close inventory |
| II button / Esc | Pause; Esc also closes interfaces or resumes |
| Arrows / WASD / Tab, Enter | Navigate and confirm menus |

**Play** selects a mode. **Continue** resumes Adventure saves only. Survival and Boss Rush use separate local records. Saves, records and local settings are not included in this repository.

## Tests and attribution

Open **Window → General → Test Runner → EditMode** and run `ShadowOfTheFallen.ReleaseTests`. Test source is included; generated results and internal automation are excluded.

See [asset attribution and licenses](ATTRIBUTION.md). Preserve Unity `.meta` files when moving or adding assets.
