# Architecture: built to expand

Goal: adding a new mission type, trait, VIP personality, facility, faction or
region should mostly mean **adding data plus a small focused class**, not
editing core systems. That is what makes a 2-year road to 1.0 (and DLC/modes
after it) manageable.

## Two layers

| Layer | Project | Knows about Godot? | Holds |
|---|---|---|---|
| Rules | `core/Muse.Core` | No | Mission generation, AI Director decisions, company sim, roster, traits, economy, save data |
| Presentation | `Muse.csproj` (`scripts/`, `scenes/`) | Yes | Physics, rendering, animation, input, navigation, UI |

The rules layer makes decisions; the Godot layer carries them out and reports
back what happened. Rules are unit-tested in CI without launching the engine.

## Principles

1. **Content is data.** Mission types, VIP personalities, traits, weapons,
   facilities, factions and regions are definitions (data files) with a
   stable string id, loaded into registries at startup. Code looks things up
   by id; it never hard-codes a list of them.
2. **Small interfaces at extension points.** Where behaviour differs
   per content (an objective's win condition, a trait's effect, a Director
   tactic), the definition names a behaviour class implementing a small
   interface. New content = new class + data entry.
3. **Systems talk through events.** e.g. `VipInjured`, `ConvoyStopped`,
   `SoldierKilled`. Traits, reputation, stress and the Director subscribe
   to what they care about instead of being called directly.
4. **Everything procedural draws from `SeededRandom`.** A run is reproducible
   from its seed.
5. **Factions are data from day one.** The player's company, hostiles and
   (near 1.0) rival PMCs all go through the same faction model.
6. **The AI Director is behind an interface.** Its inputs (mission state)
   and outputs (threat actions with a budget) are explicit, so post-1.0 a
   human player could replace it (versus mode) without rewriting missions.
7. **Saves are versioned** from the first save file, so updates do not
   break old campaigns.

## Planned module map (filled in milestone by milestone)

```
Muse.Core/
  Random/      SeededRandom
  Content/     registries + definition loading
  Events/      event bus + event types
  Missions/    mission types, objectives, generator
  Director/    AI Director: intensity tracking, threat budget, tactics
  Actors/      soldiers, VIPs, personalities, traits, stress
  Company/     offices, staff, logistics, research, reputation, finances
  World/       regions, bases, contracts on the world map
  Save/        versioned save data
```

Folders are created when the first real code for them lands.
