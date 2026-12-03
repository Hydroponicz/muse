# Production roadmap

Principle: **build the vertical slice first.** Prove one escort mission is fun
before building the company layer around it. Every milestone ends with a
playable build merged `preview → main`.

## M0 — Foundations ✅ (this commit)
- Godot 4.7.2 C# project, core logic library, xUnit tests
- CI: tests + Godot build + headless boot
- main / preview / feature branch workflow, design doc, roadmap

## M1 — "Walk the principal" (on-foot prototype, grey boxes)
Order is top to bottom. Each item is one `feature/*` branch → PR into `preview`.
- ✅ 1.0 Input foundation: action map for KB&M + gamepads, device detection,
  automatic button-prompt switching (KB&M, PlayStation, Xbox, generic).
  Basic rumble. (Advanced DualSense feedback: later milestone.)
- ✅ 1.1 Debug framework: controller-friendly debug menu + keyboard console.
- ✅ 1.2 Third-person controller (first pass, capsule): walk, sprint, crouch, slide from sprint, fluid movement.
- ✅ 1.3 Over-the-shoulder camera (first pass): aim zoom, shoulder swap, wall collision.
- 🔶 1.4 Placeholder rigged humanoid + animation set (needed for ragdolls).
  Soldier + idle/sprint/crouch/crouch-walk/slide in; waiting on walk, run (and strafe/backpedal).
  Director supplies a meshy.ai or CC0 character.
- 1.5 Health & damage: universal death rules (head/heart/explosion = instant death,
  otherwise downed + bleed-out), hit zones, explosions.
- 🔶 1.6 Weapons v1 (built, in playtest): hitscan rifle + pistol, recoil, reload, ammo, data-driven stats,
  rumble feedback. Max Payne 3–style weight as the target.
  - Shots trace from the **muzzle** to the crosshair's target point (no shooting
    around corners / through walls the gun can't clear); crosshair marks a blocked shot.
  - **Weapon obstruction**: barrel near a wall -> raise/retract the gun (high ready),
    firing disabled until clear.
- 1.6b Prone: hold Crouch to go prone, crawl, shoot prone (clips imported, after the weapons playtest).
- 1.7 Ragdolls & hit reactions v1 (GTA IV–style target).
- 1.8 Snap-to-cover v1 (GTA-style): enter/exit, peek, blind fire, move between cover.
- 1.9 Grey-box street map (2–3 blocks, ~3-minute route).
- 1.10 VIP AI + commands (Follow, Hold, Get down); stabilising a downed VIP.
- 1.11 Enemy AI v1: advance, cover, shoot, target the VIP.
- 1.12 Mission flow: hand-placed ambushes, win/lose, retry.
- 1.13 Minimal UI: crosshair, ammo, health, VIP state, objective, prompts.
- **Exit test:** is a 5-minute escort fun with grey boxes, on controller and KB&M?

## M2 — Dynamic missions (the roguelike core)
- **AI Director v1** (top design priority): intensity tracking, threat budget,
  varied ambush tactics. Iterated on in every milestone after this.
- Mission generator in `Muse.Core`: seed → route, threat level, ambush points, modifiers
- VIP personalities v1
- Second mission type (e.g. hostage extraction) to prove mission types are modular
- Intel phase v1: on-foot recon of the mission area, route choice, contingency plans
- Squad: 2–4 AI teammates with simple orders (reuses enemy AI from M1)
- Injuries, bleed-out, and VIP health as a fail state
- **Exit test:** play the same contract type 10 times; are the runs meaningfully different?

## M3 — Vehicles & convoys
- Drivable vehicle (Godot `VehicleBody3D`), AI drivers following a route
- Convoy formation, roadblocks, vehicle damage, bail-out to on-foot combat
- **Exit test:** a convoy ambush that transitions to on-foot evac

## M4 — Company layer v1
- Roster: recruit, name, customize looks, stats, injuries, death
- Traits, quirks and stress earned from combat (good and bad outcomes)
- Skill tree (player characters + AI teammates): bullet time, shoot-dive, …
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
- Advanced DualSense feedback (adaptive triggers, lightbar, haptics)
- meshy.ai asset pass (characters, vehicles, props), animation, audio, UI
- More maps, contract types, enemy factions
- Balancing, performance, first external playtest

## M7 — Toward 1.0
- Rival PMCs
- Remaining mission types, regions, polish, release prep

## Post-1.0 (not scheduled)
- Co-op
- Versus: a player runs an opposing PMC or takes over as the AI Director


## Polish backlog
Tracked in the GitHub issue **"Polish backlog & open concerns"** (Hydroponicz/muse#3).

## Decisions pending (director to approve)
- Mission type list (director researching real-world PMC work)
- Time period / setting
- Third launch kit: Africa or South America
- Working title
