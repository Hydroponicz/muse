# Muse (working title)

Third-person roguelike shooter about running a private military company that
specializes in bodyguarding and VIP escort — on foot and in vehicles.

- Engine: **Godot 4.7.2 (.NET / C#)**, .NET 8 SDK
- Art: placeholder models from meshy.ai (`assets/models/`)

## Layout

| Path | What lives there |
|---|---|
| `project.godot`, `Muse.csproj` | Godot project + C# game assembly |
| `scenes/`, `scripts/` | Godot scenes and node scripts (engine-facing code) |
| `core/Muse.Core/` | Engine-independent game logic (mission gen, economy, roster, research). Unit-testable without Godot. |
| `tests/Muse.Core.Tests/` | xUnit tests for `Muse.Core` |
| `assets/` | Game-ready models, textures, audio (`assets/raw/` = untouched originals) |
| `tools/blender/` | Model cleanup pipeline (Blender scripts) |
| `docs/` | Design doc, roadmap, workflow |

## Getting started

1. Install the .NET 8 SDK and Godot 4.7.2 **.NET** edition.
2. Open `project.godot` in Godot, press **Build**, then **Play**.
3. Run logic tests: `dotnet test tests/Muse.Core.Tests`

## Debug menu

Press **F1** (keyboard) or **Create / View / Back** (gamepad) in any scene.
Navigate with D-pad / stick / arrows, Cross/A/Enter to press, left/right to
change sliders. Keyboard users get a console at the bottom (`help` lists commands,
Up/Down for history). Every feature registers its own commands (see `docs/WORKFLOW.md`).

## Debug scenes

| Scene | What it's for |
|---|---|
| `scenes/debug/MovementTest.tscn` | Grey-box range for the third-person controller and camera: cover blocks, walls, low tunnel, ramp, stairs, sprint lane. `-- --self-test` runs an automated movement check (used by CI). |
| `scenes/debug/InputTest.tscn` | Live view of every action, the active device, button prompts for each controller family, and rumble test. |

Dev command-line options (after `--`): `--screenshot=out.png` saves a screenshot and quits;
`--open-debug-menu` opens the debug menu on start; `--debug-cmd='player.show_skeleton on'` runs console commands;
`--hold=move_forward,sprint`, `--press-at=60:crouch`, `--release-at=90:sprint` script inputs (screenshots of poses);
`--prompt-family=PlayStation` starts the input test on that controller's prompts.

See [docs/STATUS.md](docs/STATUS.md) for where the project is right now, [CLAUDE.md](CLAUDE.md) for
standing working rules, [docs/WORKFLOW.md](docs/WORKFLOW.md) for branching, [docs/GDD.md](docs/GDD.md)
for the design, [docs/ROADMAP.md](docs/ROADMAP.md) for the production plan,
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for how the code is structured,
[docs/ASSET_PIPELINE.md](docs/ASSET_PIPELINE.md) for getting models into the game.
