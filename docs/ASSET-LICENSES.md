# Asset licences

Every third-party asset in the game, where it came from, its licence, and where it's used.
Add a row whenever an asset is imported.

| Asset | Source | Licence | Used for | Path in project |
| --- | --- | --- | --- | --- |
| Oswald (Regular, Medium, SemiBold) | [Google Fonts repo](https://github.com/google/fonts/tree/main/ofl/oswald), The Oswald Project Authors | SIL Open Font License 1.1 | UI headers (since 2026-12-20). Static weights cut from the repo's variable font `Oswald[wght].ttf` with fontTools (the OFL allows modified versions; no Reserved Font Name) | `Assets/_Project/UI/Resources/HazardPayUI/Fonts/` |
| Roboto Condensed (Regular, Medium) | [Google Fonts repo](https://github.com/google/fonts/tree/main/ofl/robotocondensed), The Roboto Project Authors | SIL Open Font License 1.1 | UI body text, menus, prompts (since 2026-12-20). Static weights cut from `RobotoCondensed[wght].ttf` with fontTools | `Assets/_Project/UI/Resources/HazardPayUI/Fonts/` |
| Saira Stencil One | [Google Fonts repo](https://github.com/google/fonts/tree/main/ofl/sairastencilone), Omnibus-Type | SIL Open Font License 1.1 | Painted signs and plates in the world | `Assets/_Project/UI/Fonts/World/` |
| VT323 | [Google Fonts repo](https://github.com/google/fonts/tree/main/ofl/vt323), The VT323 Project Authors (Peter Hull) | SIL Open Font License 1.1 | Screens in the world (terminal, quota board, clock), since 2026-12-20 | `Assets/_Project/UI/Fonts/World/` |
| Special Elite | [Google Fonts repo](https://github.com/google/fonts/tree/main/apache/specialelite), Astigmatic | Apache License 2.0 | Paper in the world (notice board); UI files, notes and the loading screen (typewriter) | `Assets/_Project/UI/Fonts/World/` |

## Made by us
- 3D props: generated in code (`LowPoly`, `PropKit`, `WorldBuilder`) and Blender-built models from our own scripts (`tools/blender`). No third-party meshes yet.
- Sound effects are generated in code (`Sfx`). No third-party audio yet.

## Removed
- Chakra Petch (OFL), the UI font from 2026-12-19, retired from the UI on 2026-12-20 (replaced by Oswald + Roboto Condensed for the Resident Evil 2 style UI, docs/DESIGN-V2.md 13.2). Its files are still in `Assets/_Project/UI/Fonts/`, unused.
- Rajdhani and Share Tech Mono (OFL), replaced by Chakra Petch on 2026-12-19. Share Tech Mono was then used for in-world screens until 2026-12-20 (replaced by VT323: too close to the UI font); its file is still in the project, unused.

## Notes
- OFL fonts may be bundled in a commercial game; the licence text ships alongside them (`*-OFL.txt`). They may not be sold on their own.
