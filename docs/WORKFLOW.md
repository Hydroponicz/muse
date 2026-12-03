# Branch & release workflow

```
preview  ──(director says "merge to main")──▶  main
```

| Branch | Purpose | Rule |
|---|---|---|
| `main` | Stable, tested build. Anything here should be playable. | Only updated from `preview`, and only when the director asks. CI must pass. |
| `preview` | All day-to-day development happens here directly. | Every change is committed and pushed to `preview`; CI must stay green. |

No feature branches. After a merge to `main`, work continues on `preview`.

## Releasing to main

1. Director asks for a merge to `main`.
2. Confirm CI is green on `preview`, merge `preview → main`, tag (`v0.1.0`, …).
3. Switch back to `preview`.

## Definition of done (every feature)

- CI green (tests + Godot build + headless boot).
- Rules logic in `Muse.Core` has unit tests.
- **Relevant debug commands added**, usable from both keyboard and controller:
  register them with `DebugCommands.Registry.Register(DebugCommand.Toggle/Slider/Action(...))`
  in `_Ready` and dispose the handle in `_ExitTree`. They appear in the debug menu and console automatically.
- Works with keyboard & mouse and with a gamepad, with correct button prompts.
- Any new or changed input also updates the on-screen button prompts.
- Design doc updated if the feature changed the design.
- For every major addition that needs playtesting: a checklist in `docs/playtests/`
  (and a GitHub issue with clickable boxes) for the director to verify in Godot
  **before moving to the next step**.
- When a playtest issue is closed, any **unchecked** items are copied into the
  "Polish backlog & open concerns" issue (#3) so nothing is lost.

## CI (`.github/workflows/ci.yml`)

1. **Core logic tests** — `dotnet test` on `Muse.Core` (pure C#, no engine).
2. **Godot build + headless boot** — downloads Godot 4.7.2 .NET, builds the C#
   solution, imports the project, boots the main scene headless and fails on
   any script error.

## Recommended GitHub settings (repo owner does this once)

Settings → Branches → add rules for `main` (and optionally `preview`):
- Require a pull request before merging
- Require status checks to pass: `Core logic tests (xUnit)`, `Godot 4.7.2 build + headless boot`
- Block force pushes
