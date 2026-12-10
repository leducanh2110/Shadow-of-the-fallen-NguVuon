# Asset attribution

## Ninja Adventure

Prepared sprites, character/boss animations, item and prop art, music and sound effects under `Assets/Prototype/` derive from **Ninja Adventure**, by **Pixel-boy and AAA**, under **CC0 1.0 Universal**. The unused bulk vendor art/audio is not part of this repository.

- [Asset pack](https://pixel-boy.itch.io/ninja-adventure-asset-pack)
- [Bundled author notice](<Assets/Ninja Adventure/README.md>)
- [Bundled CC0 license](<Assets/Ninja Adventure/LICENSE.txt>)

## Fonts

The interface uses **m5x7**, with **Tiny5** fallback coverage. Other fonts are retained only where referenced by included Unity assets. Source fonts and Unity bitmap/SDF atlases retain their original licensing.

| Font | Author / license | Notice |
| --- | --- | --- |
| m5x7 | Daniel Linssen; CC0 1.0 | [Author terms](Assets/CustomArt/Typography/FontComparison-NOTICES.txt), [CC0 text](Assets/CustomArt/Typography/PixelOperator-LICENSE.txt) |
| Tiny5 | Stefan Schmidt and the Tiny5 Project Authors; SIL OFL 1.1 | [OFL notice](Assets/CustomArt/Typography/Tiny5-OFL.txt) |
| Pixel Operator | Jayvee Enaguas (HarvettFox96); CC0 1.0 | [CC0 notice](Assets/CustomArt/Typography/PixelOperator-LICENSE.txt) |
| Cinzel | Cinzel Project Authors; SIL OFL 1.1 | [OFL notice](Assets/CustomArt/Typography/Cinzel-OFL.txt) |
| Inter | Inter Project Authors; SIL OFL 1.1 | [OFL notice](Assets/CustomArt/Typography/Inter-OFL.txt) |
| Silkscreen | Silkscreen Project Authors; SIL OFL 1.1 | [OFL notice](Assets/CustomArt/Typography/Silkscreen-OFL.txt) |
| Galmuri11 | Lee Minseo (quiple); SIL OFL 1.1 | [OFL notice](Assets/CustomArt/Typography/Galmuri-OFL.txt) |
| m6x11 | Daniel Linssen; use with attribution | [Author terms](Assets/CustomArt/Typography/FontComparison-NOTICES.txt) |

Notices for unused font candidates are retained even when their binaries are excluded. m5x7 and m6x11 are by [Daniel Linssen](https://managore.itch.io/); [Galmuri](https://github.com/quiple/galmuri) is by quiple.

## Unity shaders and dependencies

The TextMeshPro mobile bitmap/SDF shaders and shared include under `Assets/CustomArt/Typography/Shaders/` derive from Unity uGUI TMP Essential Resources, copyright Unity Technologies ApS, under the **Unity Companion License for Unity-dependent projects**. Preserve the [bundled notice](Assets/CustomArt/Typography/Shaders/Unity-uGUI-LICENSE.txt).

Packages are restored using `Packages/manifest.json` and `Packages/packages-lock.json`; their own license files remain part of their upstream distributions. The existing Unity MCP Editor dependency is retained in the manifest; personal MCP/Codex configuration is excluded.

## Project-authored work

Dungeon tiles, ward motifs, interface frames/icons, menu compositions, combat telegraphs/effects and synthesized stone footsteps under `Assets/CustomArt/` were created locally for Shadow of the Fallen. Vendor-derived sprites/audio remain covered by the licenses above. Repository preparation does not assign a new license to the original project code or artwork.
