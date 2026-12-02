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
- Mission generator in `Muse.Core`: seed → route, threat level, ambush points, modifiers
- Ambush director (pacing of threats, Left 4 Dead–style "AI director")
- Squad: 2–4 friendly AI bodyguards with simple orders
- Injuries, bleed-out, and VIP health as a fail state
- **Exit test:** play the same contract type 10 times; are the runs meaningfully different?

## M3 — Vehicles & convoys
- Drivable vehicle (Godot `VehicleBody3D`), AI drivers following a route
- Convoy formation, roadblocks, vehicle damage, bail-out to on-foot combat
- **Exit test:** a convoy ambush that transitions to on-foot evac

## M4 — Company layer v1
- Roster: recruit, name, customize looks, stats/traits, injuries, death
- The Leader character + permadeath option
- Contract board → pick mission → debrief with pay, XP, casualties
- Save/load
- **Exit test:** a full loop: hire → deploy → lose someone → hire again

## M5 — Base, research, logistics
- Base facilities with soldier benefits
- Research tree
- Logistics: armory, ammo/gear packing, motor pool for vehicles
- **Exit test:** meaningful choices between missions

## M6 — Content & polish
- meshy.ai asset pass (characters, vehicles, props), animation, audio, UI
- More maps, contract types, enemy factions
- Balancing, performance, first external playtest

## Decisions pending (director to approve)
_Tracked in conversation; approved items move into GDD.md._
