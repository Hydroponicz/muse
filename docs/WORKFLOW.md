# Branch & release workflow

```
feature/<name>  ──PR──▶  preview  ──PR (release)──▶  main
```

| Branch | Purpose | Rule |
|---|---|---|
| `main` | Stable, tested build. Anything here should be playable. | Only updated by PR from `preview`. CI must pass. No direct pushes. |
| `preview` | Integration branch for features in progress. | Feature branches merge here via PR once CI passes. |
| `feature/<name>` | One feature or fix each (e.g. `feature/third-person-controller`). | Branch from `preview`, PR back into `preview`. |

## Day to day

1. `git checkout preview && git pull`
2. `git checkout -b feature/my-thing`
3. Commit, push, open a PR into `preview`. CI runs automatically.
4. When `preview` has a set of features that are tested and playable, open a
   **release PR** `preview → main`, playtest it, merge, and tag (`v0.1.0`, …).

## Definition of done (every feature)

- CI green (tests + Godot build + headless boot).
- Rules logic in `Muse.Core` has unit tests.
- **Relevant debug commands added**, usable from both keyboard and controller.
- Works with keyboard & mouse and with a gamepad, with correct button prompts.
- Design doc updated if the feature changed the design.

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
