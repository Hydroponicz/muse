# Game Design Document — Muse (working title)

> Living document. Only ideas the director has approved go in here.
> Proposals are discussed first, then added.

## 1. Pitch

A third-person roguelike shooter where you run a **private military
contracting company (PMC)** specializing in **bodyguarding and VIP escort**,
on foot and in vehicles. Missions are dynamic and highly replayable
(inspiration: Hitman's sandbox replayability), wrapped in an XCOM-style
company-management meta layer.

## 2. Pillars

1. **Protect the principal** — the core verb is keeping someone else alive.
2. **Every contract plays differently** — roguelike, procedurally varied missions and ambushes.
3. **Your company, your people** — deep customization and attachment to soldiers who can die.

## 3. Mission layer (real-time)

- Third-person, real-time combat.
- Contract types: VIP escort **on foot** and **in vehicle convoys**; bodyguarding.
- Convoys and VIPs can be **ambushed** dynamically.

## 4. Company layer (meta)

- **Research & upgrades** for the PMC (XCOM-style).
- **Base building** — facilities give soldiers unique benefits.
- **Logistics** — e.g. soldiers packing ammo and gear for upcoming missions;
  a motor pool / garage storing the vehicles used for escorts.
- **Recruitment & customization** — everything down to soldier names and looks.

## 5. The Leader

- The player's company leader is a character in their own right and can die.
- **Permadeath mode** available.

## 6. Tech & art

- Godot 4.7.2, C#. Engine-independent rules in `Muse.Core`, unit-tested.
- Seeded randomness for all procedural content (reproducible runs).
- Placeholder 3D assets from meshy.ai; may be replaced with hand-made models later.

## 7. Open questions

_See the "Decisions pending" list in ROADMAP.md._
