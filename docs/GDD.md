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

### 3.1 What makes missions dynamic

Mission variety comes from several systems layered together:

- **AI Director (top priority).** A runtime system that watches the mission
  and decides when, where and how threats appear, to keep every mission
  dynamic, tense and high-stakes. Must be extremely dynamic and fun; it gets
  dedicated design and iteration time. **Approved**
- **VIP personalities.** Each client/VIP has traits that change how they
  behave under pressure (e.g. panicky, stubborn, secretive, celebrity).
  One input among many, not the only source of variety. **Approved**
- **Pre-mission intel phase (advance recon).** Before mission day, the
  player physically walks the mission location, either as their own
  character with a team of scouts or by sending scouts alone. They can:
  - spot security concerns along possible routes,
  - choose the route to the objective/destination,
  - plan contingencies and backup plans for mission day.

  **Approved** (concept); mechanics still being designed.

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
- Which region kits ship first.
- Intel phase details (costs, risks, how findings carry into mission day).
- Working title (codename: Muse).
