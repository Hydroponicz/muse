# Game Design Document — Muse (codename)

> Living document. Only ideas the director has approved go in here.
> Each feature carries a status:
> **Approved** (build it) · **Parked** (liked, needs more design before building) ·
> **Near 1.0** (planned, scheduled late) · **Post-1.0** (after release).
> Proposals are discussed first, then added.

Target: **1.0 release in roughly two years.** Single-player.

## 1. Pitch

A third-person roguelike shooter where you run a **private military
contracting company (PMC)** specializing in **bodyguarding, VIP escort and
other believable real-world security contracts**, on foot and in vehicles.
Every mission is dynamic and high-stakes (inspiration: Hitman's sandbox
replayability), wrapped in an XCOM-style company-management layer played
across a world map.

## 2. Pillars

**Design priority order:** fun comes first; right after it come
**consistency, attention to detail and refinement**. When two choices
conflict, pick the more fun one, then the more consistent and polished one.

1. **Protect the principal.** The core verb is keeping someone or something else alive.
2. **Every contract is dynamic and high-stakes.** No two runs of a mission play the same.
3. **Your company, your people.** Deep customization and attachment to soldiers who can die.
4. **Built to grow.** Missions, traits, facilities, factions and regions are
   modular content, so the game can keep expanding up to 1.0 and beyond
   (see `ARCHITECTURE.md`).

## 3. Mission layer (real-time)

- Third-person, real-time combat, on foot and in vehicles. **Approved**
- **Mission variety:** a range of believable real-world contract types, not
  only escorts: VIP escort (on foot / vehicle convoy), bodyguarding,
  **hostage extraction**, and more to be defined (director is researching
  real PMC / security work). **Approved**, list of types TBD
- Convoys and VIPs can be **ambushed** dynamically. **Approved**

### 3.0 Combat feel
- **Gunplay inspired by Max Payne 3**: weighty, punchy, cinematic shooting.
  **Approved**
- **Physics-driven ragdolls and hit reactions inspired by GTA IV**: bodies
  react to where and how hard they are hit, stumble and fall believably.
  **Approved**
  - **Hit reactions apply to the player too** (director): the body jolts, the camera
    shakes, the aim is thrown off, the controller rumbles, leg hits make you stumble.
    **Approved**
  - **Bodies are a player setting** (director): how many bodies stay in the level and
    for how long (options menu later; presets Low / Medium / High, default High:
    40 bodies, 10 minutes). Settled bodies freeze, so they cost no physics.
    **Approved**
- **Shots come from the gun barrel, not the camera.** The crosshair chooses the
  target point, but bullets travel from the weapon's muzzle to it, so the
  over-the-shoulder camera can never let a player shoot around corners or
  through walls the gun can't clear. The crosshair shows where a blocked shot
  would actually land. **Approved**
- **Weapon obstruction.** When the barrel would poke into a wall, the character
  pulls the weapon in and up (high ready) and can't fire until there's room.
  **Approved**
- **Modular weapons.** Weapons are made bare (no optic, light, laser, suppressor,
  foregrip); every attachment is a separate model mounted on the weapon's mount
  points (rails, muzzle). Attachments are gear: customisable per soldier, tracked by
  logistics, and can change handling (e.g. optics change aim zoom, suppressors change
  noise). Magazines are separate models (reloads). **Approved**
- **Snap-to-cover like GTA.** Movement and shooting outside of cover must
  stay fluid. **Approved**
- **Universal death rules.** The same rules apply to every character in
  the game (VIP, soldiers, the Leader, enemies, civilians):
  - a shot to the **head or heart**, or an **explosion** (bomb, rocket),
    kills instantly and permanently;
  - other wounds put the character **down**, bleeding out until stabilised.

  There are **no warning signs or gamey timers** before lethal threats.
  Survival comes down to how well the player scouted and planned the
  contract and how well they execute and keep control under stress,
  especially when the plan falls apart. **Approved**
- **Anatomical wounds (organ model).** Bodies contain invisible organ and vessel
  volumes attached to the skeleton (brain, upper/lower spine, heart, lungs, liver,
  kidneys, neck arteries, femoral arteries). A shot's path decides what it hit and
  so its effect: brain / upper spine / heart = instant death; lungs, liver, kidneys,
  arteries = fast bleeding; lower spine = collapse; muscle/bone only = slow bleeding.
  Stabilising stops the bleeding. Clear hit feedback so outcomes feel fair.
  Plate carriers will cover vital organs (gear). **Approved**
- **Movement:** fluid on-foot movement including **sliding out of a
  sprint**. **Approved**
- **Prone** (director, 2026-12): tap Crouch (Circle / C) = crouch, **hold** = drop to prone
  (crouches at once, goes prone if still held); hold again to get up. Crawl while prone,
  shoot prone with both weapons. **Approved**. Diving to prone out of a sprint: **Parked**.

### 3.0.1 Controls and input
- Full support for **keyboard & mouse, PlayStation (DualSense/DualShock),
  Xbox and Steam controllers**, plus other common gamepads. **Approved**
- **Button prompts switch automatically** to the symbols of the device the
  player is currently using. **Approved**
- **DualSense features** (director plays on a USB-connected PS5
  controller): rumble/haptics, and where technically possible adaptive
  triggers and lightbar. **Approved**; basic rumble first, advanced
  DualSense feedback designed and refined later.

### 3.1 What makes missions dynamic

Mission variety comes from several systems layered together:

- **AI Director (top priority).** A runtime system that watches the mission
  and decides when, where and how threats appear, to keep every mission
  dynamic, tense and high-stakes. Must be extremely dynamic and fun; it gets
  dedicated design and iteration time. **Approved**
- **VIP personalities.** Each client/VIP has traits that change how they
  behave under pressure (e.g. panicky, stubborn, secretive, celebrity).
  One input among many, not the only source of variety. **Approved**
- **Squad of AI teammates.** Added once enemy AI exists (planned M2). **Approved**
- **Pre-mission intel phase (advance recon).** Before mission day, the
  player physically walks the mission location, either as their own
  character with a team of scouts or by sending scouts alone. They can:
  - spot security concerns along possible routes,
  - choose the route to the objective/destination,
  - plan contingencies and backup plans for mission day.

  Starting ideas (all approved as a starting point; to be playtested,
  refined and expanded when the phase is built):
  - **Recon reveals part of the Director's plan.** The Director prepares
    its threats when the contract is generated; scouting uncovers some of
    them, and on mission day it plays out the rest and adapts.
  - **Scouting carries risk.** Suspicious scouts can be noticed, raising
    the threat level or making the Director change its plan.
  - **Contingencies placed on the map:** alternate routes, rally points,
    a backup vehicle, a hospital for evacuation, a safe house. Each costs
    money or people.
  - **Limited recon days** per contract (e.g. 1–3): more time reveals
    more, but costs money and keeps people from other work.

  **Approved** (concept); mechanics designed and tuned through playtesting.

## 4. Company layer (meta)

### 4.1 World map and bases
- XCOM-style world map: the player chooses anywhere in the world for their
  base of operations, can later build **multiple bases**, and runs missions
  for clients all over the world. **Approved**
- **Region kits.** Mission maps are generated, not real-world map data.
  Each region (e.g. Western USA for an HQ in LA, Eastern Europe for Moscow)
  has a kit of region-appropriate buildings for **urban and rural** areas
  and region-correct trees and vegetation. Missions in that region are
  built from its kit. New regions = new kits. **Approved**
- Each kit also defines:
  - **Street layout style** (e.g. US grid with wide boulevards, large
    European blocks, narrow winding old-city streets), which shapes
    sightlines, ambush spots and escape routes. **Approved**
  - **Local feel:** civilian clothing, traffic vehicles, sign language,
    crowd density. **Approved**
- **Hand-built landmarks** (embassy, airport terminal, gated compound,
  hotel, …) are placed into generated maps as mission centrepieces.
  They must always fit their surroundings: each landmark has placement
  rules (urban vs rural, nearby road types, space needed), so no airport
  terminal in the middle of nowhere. **Approved**
- **First region kits:** Western USA, Europe, and one of Africa or South
  America. **Approved**
- Time period. **Open**

### 4.2 Company structure
- **Corporate front office.** Build it out and hire **civilian office
  workers** who bring in contracts and clients. **Approved**
- **Back end / logistics.** Where soldiers' gear and equipment is stored and
  **shipped around the world** to where clients' contracts need it; includes
  the motor pool for escort vehicles. **Approved**
- **Research & upgrades** (XCOM-style). **Approved**
- **Base facilities** that give soldiers unique benefits. **Approved**

### 4.3 Reputation
- Company reputation responds to how contracts are carried out.
  A **bad reputation can unlock shadier clients**. Details to be designed
  when built. **Approved** (concept)

### 4.4 Rival PMCs
- Rival companies competing in the same world. **Near 1.0**. Core systems
  should leave room for them (factions are data, not hard-coded).

## 5. Soldiers

- Recruitment and customization down to names and looks. **Approved**
- **Skill tree** for player-controlled characters (incl. the Leader) and AI
  teammates. Skill points come from levelling up and surviving contracts.
  Example skills: bullet time, diving while shooting. **Approved**
- **Stress, quirks and traits.** Soldiers gain traits and perks from what
  happens to them in combat, both when things go wrong (e.g. lasting
  trauma) and when they go right. **Approved**

## 6. The Leader

- The player's company leader is a character in their own right and can die. **Approved**
- **The Leader deploys into the field** and is playable. Early game
  encourages it: the player goes in as the Leader to train new recruits
  and earn money without paying extra soldiers. **Approved**
- **Permadeath mode**, including a variant where the Leader's death is
  **game over**. **Approved**

## 7. Scope

- **1.0: single-player.**
- **Post-1.0:** co-op, and a versus mode where one player runs an opposing
  PMC or takes over as the AI Director. Not built before 1.0, but the AI
  Director's design should keep this possible (see `ARCHITECTURE.md`).

## 8. Tech & art

- Godot 4.7.2, C#. Engine-independent rules in `Muse.Core`, unit-tested.
- Seeded randomness for all procedural content (reproducible runs).
- Placeholder 3D assets from meshy.ai; may be replaced with hand-made models later.

## 9. Open questions

- Full list of mission types (director researching real-world PMC work).
- Time period / setting.
- Third launch kit: Africa or South America.
- Intel phase tuning, decided through playtesting.
- Working title (codename: Muse).
