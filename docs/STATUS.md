# Project status (living document: update at the end of every task)

_Last updated: 2026-12-04_

## Where we are
**Milestone M1 "Walk the principal"**: tasks 1.0–1.6 done and playtested (weapons playtest #5 closed; reload look on the polish backlog #3). **1.6b Prone done and playtested (#6 closed).** Merged to `main` on 2026-12-04. **1.7 Ragdolls & hit reactions: built, waiting for the director's playtest.**
`main` = merged at commit 287c0db (everything through task 1.4, signed off in playtest #2).
`preview` = `main` + any new work (merge to `main` only when the director asks; last merge 2026-12-04, through 1.6b prone).

## Done
| Task | What exists |
|---|---|
| 1.0 Input | Device detection (PS/Xbox/Nintendo/Steam Deck/Steam Controller/generic), auto-switching code-drawn button prompts, rumble, input test scene |
| 1.1 Debug | Controller-friendly debug menu (F1 / Create), console with history, hold-to-scroll, `--debug-cmd` startup option, level teleports |
| 1.2 Movement | Analog walk→run curve, hold/click sprint, crouch toggle with headroom check, slide, stairs step-up, aiming speed caps (side 1.2 / back 1.1 m/s) |
| 1.3 Camera | Over-the-shoulder, aim zoom, shoulder swap, swept collision + line-of-sight safety net (never clips walls) |
| 1.4 Character | meshy soldier (cleaned in Blender pipeline), AnimationTree: speed-synced idle/walk/run/sprint, crouch idle/walk, slide, directional set while aiming (walk/backpedal/strafes + lower-body twist); procedural: head duck under low ceilings, foot grounding, stair leg IK, foot locking |
| Pipeline | `tools/blender/`: model cleanup (spikes, fragments, face smoothing, normals), animation extraction (bone renaming, root-motion removal, loop repair, auto-trim, posture offsets, arm swing, foot-gap guard, fore/aft damping), mirroring, retiming, stride-speed measurement, contact-sheet renders |
| Tests | xUnit (input, debug registry, movement) + headless gameplay self-test (movement, stairs, tunnel, camera vs walls, feet on ground, sprint contact, moonwalk check) in CI |

## Approved design decisions to remember (details in GDD)
- Universal death rules: head/heart/explosion = instant death; otherwise downed + bleed-out
  until stabilised; no warning signs/telegraphs for lethal threats. Applies to every character.
- Shots come from the **gun barrel**, not the camera; weapon pulls in (high ready) and can't
  fire when the barrel is against a wall (task 1.6).
- Snap-to-cover like GTA; Max Payne 3 gunplay feel; GTA IV-style physics hit reactions/ragdolls.
- Skill tree (bullet time, shoot-dive...); Leader can deploy; permadeath incl. Leader-death game over.
- Region kits (Western USA, Europe, Africa or South America first) with layout style, local
  feel, landmarks with placement rules; intel/recon phase ideas 1–4 approved as a starting point.
- Modular weapons: generate weapons bare; optics/lights/suppressors/grips/magazines are separate
  attachment models on mount points (asset rule for all future weapon generation).
- Single-player for 1.0; co-op / versus (player as AI Director or rival PMC) post-1.0.

## 1.7 Ragdolls & hit reactions: built (awaiting playtest)
- Rules (`core/Muse.Core/Combat/Bodies.cs`, `HitReactions.cs`, `MovementModel.Stumble`): body limit +
  lifetime + settle time (`BodySettings`, Low / Medium / High presets; default High = 40 bodies,
  10 minutes, freeze after 4 s), oldest removed first (`BodyTracker`); what each hit zone does
  (strength, stumble, aim kick, camera shake). Unit tested.
- Ragdoll (`scripts/Characters/RagdollModifier.cs`): 12 rigid bodies + joints (hinged knees/elbows),
  built from the pose the character died in, pushed by the killing shot / blast. The soldier skeleton is
  scaled ~0.01, so Godot's PhysicalBone3D can't be used; bodies live in world space and a skeleton
  modifier poses the bones. After settling it **freezes**: the pose is written into the skeleton and the
  bodies are deleted (a lying body costs no physics). `BodyManager` enforces the limits.
- Hit reactions (everyone): `HitReactionModifier` (spring jolt of the hit part: torso, head, arm, leg
  buckle) + the three meshy clips (flinch / leg hit / stagger) mixed in at 70% on NPCs on their feet.
  Player: camera shake (rotation only, never clips walls), aim kick, rumble, leg hits = stumble (slow,
  no sprint).
- Debug → Bodies, Debug → Hit reactions, Player → Hit player, Level → Teleport: firing range.
  Self-test: limp on death, settles and freezes, on the ground, body limit removes the oldest,
  reset, NPC jolt, player stumble.

## 1.6b Prone: done (playtested)
- Rules (`MovementModel`): stances GoingProne / Prone / GettingUp (timed); tap crouch = crouch / stand
  (standing up from a crouch now happens on release), hold (0.35 s) = prone / get up; prone tap = up to a
  crouch; room checks (lie down, crouch, stand); crawl 0.6 m/s; aiming prone = turn only. Unit tested.
- Player: lying collision (long low capsule), slow turning that won't swing the body into walls, camera low.
- Model: going_prone / prone_idle / prone_crawl / exiting_prone clips (grounded), timed to gameplay,
  longer blend in and out.
- Weapons: prone carry poses (rifle at the shoulder along the ground, pistol held out), rifle rides in the
  right hand while crawling, holsters lie down with the body, no firing while getting down or up.
- Debug → Prone. Self-test covers drop, shoot, crawl, get up, no room at a wall.
- Fixed: NaN when crawling right after a shot (aim speed limit divided by zero).
- Playtest fixes: the button that closes the debug menu (Circle = Crouch on a controller) no longer
  reaches the game; "Show room-to-lie check" writes to the debug menu log; less popping (going prone
  starts the clip at crouch height; lying / standing poses blend in before the clips end, tunable).

## 1.6 Weapons: done (playtested)
- Rules: `core/Muse.Core/Combat/Weapons.cs` (WeaponDefinition data, WeaponState: fire modes, rate of fire,
  ammo, reload with magazine seated at 70%, chambered round, spread/bloom; RecoilModel), unit tested.
- Assets: `assets/weapons/rifle.glb` + `pistol.glb` (real size, magazine and red dot as separate parts,
  named points Muzzle/GripR/GripL/MagWell/OpticMount/Stock), `tools/blender/prepare_weapon.py`.
- `scripts/Combat/WeaponRig.cs` (skeleton modifier, runs last): weapon placement per carry mode
  (low ready / aim / high ready / sprint, blended), holsters (rifle on the back, pistol on the right
  thigh), bladed stance with the rifle, spine follows aim pitch, two-bone arm IK onto the grips
  (collarbone reaches when needed), procedural reload choreography and draw/holster.
- `scripts/Combat/PlayerWeapons.cs`: input, shots from the muzzle (`PlayerCharacter.ShotPath`),
  hip fire raises the weapon and waits until facing the crosshair, recoil, obstruction (barrel
  reach + 8 cm margin -> high ready, can't fire), blocked-shot red ✕, effects (flash, tracer,
  impacts, bullet holes, dropped magazines), rumble, ammo HUD, Debug → Weapons.
- `scripts/Combat/Ballistics.cs`: hitscan + organ resolution shared by weapons and tests.
- Weapon clips (rifle idle/aim/high ready, pistol aim) are imported but not used: poses are
  procedural with hand IK; the reload clips were unusable (procedural reload instead).
- Playtest fixes: trigger pulls are buffered for 0.3 s (a pull while stopping a sprint, between
  pistol shots or while turning fires as soon as possible instead of being lost); the debug laser
  goes straight out of the barrel; the red ✕ also shows while the barrel is against a wall; the new
  magazine slides into the well instead of snapping.
- Not yet: sounds, finger poses (no finger bones), attachments switching, enemy weapons.

## 1.5 Health & damage: built
- `core/Muse.Core/Combat/Health.cs`: universal death rules, downed + bleed-out (60 s), stabilise (4 s hold), hits while downed cost 15 s and undo stabilisation; unit tested.
- Hitboxes on skeleton bones (laid out on the REST pose, so they follow animation): head, heart (inside chest), chest, abdomen, arms, legs.
- Firing range: 3 dummies (z = -22) with status labels; placeholder poses (crouch = downed, tipped over = dead) until animations/ragdolls.
- Debug: (test gun replaced by the real weapons in 1.6), show hitboxes, explosion at crosshair, reset/down dummies, bleed-out seconds, player god mode/hurt/down/kill/revive. Hold Interact near a downed character to stabilise.
- Player: has health + hitboxes; can't move while downed/dead.
- **Organ model (approved)**: `core/Muse.Core/Combat/Organs.cs` effects table (brain/upper spine/heart
  instant; neck artery 12/s, femoral 8/s, liver 5/s, lung 3.5/s, kidney 3/s bleed; lower spine =
  collapse; flesh 0.4/s). Organ spheres/chains on the skeleton (`HitBoxRig`), bullets traced 0.45 m
  through the body. Stabilising stops bleeding. Plate carriers covering organs: later (gear).

## Original 1.5 plan
- Hit zones per character (head, heart/chest, torso, limbs), explosions.
- Universal death rules + downed state with bleed-out timer and stabilising (by a teammate/player).
- Animations needed (prompts already given to the director): downed (lying wounded), going down
  (one-shot), stabilising a casualty, optional wounded crawl.
- Debug: god mode, damage self/target, kill, down, stabilise, show hit zones.

## Open questions for the director
- Third launch region kit: Africa or South America?
- Time period / setting; working title (codename "Muse"; ideas: Principal, Protective Detail,
  Duty of Care, Contractor, Close Protection).
- Whether downed characters can crawl.

## Known issues / polish
Tracked in GitHub issue **#3 "Polish backlog & open concerns"** (strafe quality, stair IK at
speed, sprint contact, animation quality, items carried over from playtest #2).
