# Production roadmap

Principle: **build the vertical slice first.** Prove one escort mission is fun
before building the company layer around it. Every milestone ends with a
playable build merged `preview → main`.

## M0 — Foundations ✅ (this commit)
- Godot 4.7.2 C# project, core logic library, xUnit tests
- CI: tests + Godot build + headless boot
- main / preview / feature branch workflow, design doc, roadmap

## M1 — "Walk the principal" (on-foot prototype, grey boxes)
- Third-person character controller + over-the-shoulder camera
- Shooting: hitscan weapons, aiming, reload, cover (basic)
- VIP AI that follows the bodyguard, reacts to fire (crouch / flee to cover)
- Hostile AI: spawn, approach, shoot, use cover
- One grey-box street map; mission = get VIP from A to B alive
- Win / lose screens
- **Exit test:** is a 5-minute escort fun with cubes?

## M2 — Dynamic missions (the roguelike core)
- **AI Director v1** (top design priority): intensity tracking, threat budget,
  varied ambush tactics. Iterated on in every milestone after this.
- Mission generator in `Muse.Core`: seed → route, threat level, ambush points, modifiers
- VIP personalities v1
- Second mission type (e.g. hostage extraction) to prove mission types are modular
- Intel phase v1: on-foot recon of the mission area, route choice, contingency plans
- Squad: 2–4 friendly AI bodyguards with simple orders
- Injuries, bleed-out, and VIP health as a fail state
- **Exit test:** play the same contract type 10 times; are the runs meaningfully different?

## M3 — Vehicles & convoys
- Drivable vehicle (Godot `VehicleBody3D`), AI drivers following a route
- Convoy formation, roadblocks, vehicle damage, bail-out to on-foot combat
- **Exit test:** a convoy ambush that transitions to on-foot evac

## M4 — Company layer v1
- Roster: recruit, name, customize looks, stats, injuries, death
- Traits, quirks and stress earned from combat (good and bad outcomes)
- The Leader: playable in the field, early game built around deploying them
- Permadeath mode, incl. Leader-death game over variant
- Reputation v1
- Contract board → pick mission → debrief with pay, XP, casualties
- Save/load
- **Exit test:** a full loop: hire → deploy → lose someone → hire again

## M5 — World map, bases, research, logistics
- World map: choose base location anywhere, contracts worldwide, multiple bases
- Region kits v1: Western USA, Europe, Africa or South America (urban + rural buildings, vegetation, layout style, local feel)
- Landmarks with placement rules
- Base facilities with soldier benefits
- Research tree
- Corporate front office: civilian staff who bring in contracts and clients
- Logistics back end: gear storage, motor pool, shipping equipment worldwide
- **Exit test:** meaningful choices between missions

## M6 — Content & polish
- meshy.ai asset pass (characters, vehicles, props), animation, audio, UI
- More maps, contract types, enemy factions
- Balancing, performance, first external playtest

## M7 — Toward 1.0
- Rival PMCs
- Remaining mission types, regions, polish, release prep

## Post-1.0 (not scheduled)
- Co-op
- Versus: a player runs an opposing PMC or takes over as the AI Director


## Decisions pending (director to approve)
- Mission type list (director researching real-world PMC work)
- Time period / setting
- Third launch kit: Africa or South America
- Working title
