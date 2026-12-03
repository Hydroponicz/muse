# CLAUDE.md: standing instructions for this project

Read this first, then `docs/STATUS.md` (where we are), `docs/GDD.md` (approved design),
`docs/ROADMAP.md` (plan) and `docs/WORKFLOW.md`.

## Roles and how we work
- The user is the **director**. Claude acts as **game producer + lead developer**: plans
  steps, proposes ideas, builds, tests, reports.
- **Run every new design idea by the director before adding it to the GDD or the code.**
  Ideas the director states themselves can go in. Mark features Approved / Parked /
  Near 1.0 / Post-1.0 in the GDD.
- Design priority: **fun first**, then consistency, attention to detail and refinement.
- The director is new to git/GitHub and game tooling: explain in plain language, give
  click-by-click steps, keep answers short.
- Use subagents only when genuinely useful (research, review, parallel independent systems);
  the director cares about token/usage cost.

## Branches
- Work **directly on `preview`**. No feature branches.
- Merge `preview` -> `main` **only when the director says so**, then return to `preview`.
- Tags can't be created from Claude's environment (director can via GitHub Releases).

## Definition of done for every feature
- CI green: `dotnet test tests/Muse.Core.Tests` + Godot build + headless boot + gameplay self-test.
- Rules logic lives in `core/Muse.Core` (no Godot) with unit tests.
- **Debug commands** for the feature (debug menu + console; controller AND keyboard usable).
- Works on **keyboard & mouse and gamepad** with correct button prompts (DualSense is the
  director's main controller).
- **Whenever an input/action is added or changed, update the on-screen button prompts too**
  (the bottom-left prompt list in the test level now; the game HUD later).
- Playtest checklist in `docs/playtests/` **and as a GitHub issue with clickable boxes**.
  Wait for the director's playtest before moving on. When closing a playtest issue, copy
  unchecked items into the **"Polish backlog & open concerns"** issue (#3).
- Update `docs/STATUS.md` (and the GDD/roadmap if the design changed).

## Commands
- Logic tests: `dotnet test tests/Muse.Core.Tests`
- Build game: `dotnet build Muse.csproj`
- Godot 4.7.2 .NET (download `Godot_v4.7.2-stable_mono_linux_x86_64.zip` from the godotengine
  GitHub releases into the scratchpad if missing). Then:
  - import: `godot --headless --path . --import`
  - gameplay self-test: `godot --headless --path . res://scenes/debug/MovementTest.tscn -- --self-test`
  - screenshot: `xvfb-run -a -s "-screen 0 1920x1080x24" godot --path . --rendering-driver opengl3 --audio-driver Dummy --fixed-fps 60 res://scenes/debug/MovementTest.tscn -- --screenshot=out.png --screenshot-frames=90 [--debug-cmd='...'] [--hold=aim,move_left] [--press-at=60:crouch]`
- Blender 4.x (`apt-get install blender python3-numpy`) for the asset pipeline: see
  `docs/ASSET_PIPELINE.md` and `assets/animations/soldier/RECIPE.md`.
- GitHub: only `gh api` REST works (no `gh pr`/`gh issue`).

## Code conventions and hard-won lessons
- Godot-side namespaces must not be `Muse.Input` (shadows `Godot.Input`); use `Muse.InputSystem`.
- Every new C# script gets a `.uid` from Godot import: **run the import and commit the .uid**,
  otherwise the director's Godot creates a different one and GitHub Desktop shows a change.
- Keep `project.godot` in the exact format Godot writes (standard header, no default values).
- Skeleton modifiers: bone poses read **outside** a `SkeletonModifier3D` are the un-animated
  pose; record positions inside modifiers for tests (see `FootGroundingModifier.ToeWorld`).
- `AnimationNodeTransition` outputs nothing until its first `transition_request`.
- `AnimationNodeBlendSpace2D` with only collinear points can't triangulate and outputs nothing.
- Reuse physics query objects (per-frame allocations leak warnings at exit).
- Camera must never clip walls: director prefers slight jitter over any clipping.
- Placeholder art comes from meshy.ai; **check meshy presets before generating** (presets beat
  generated clips every time so far). Mixamo-named rigs import directly (auto-rename).
- **Writing prompts for the director (meshy / image prompts): follow `docs/PROMPTS.md`**, and add
  any new lesson to it (e.g. weapons are generated bare, attachments separate).
