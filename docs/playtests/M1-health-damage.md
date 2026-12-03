# Playtest: health & damage (M1 task 1.5, part 1)

Pull `preview`, Build, Play. Firing range: three dummies straight ahead behind the cover blocks.
Fire (R2 / LMB) uses the semi-auto **debug pistol** (shots come from the chest toward the crosshair;
real weapons come in 1.6). Debug → Combat / Player for the tools below.

- [ ] Shooting a dummy in the head kills it instantly (label: DEAD (shot to the head)).
- [ ] A heart shot (centre-left of the chest) kills instantly.
- [ ] Body/limb shots lower health; enough of them put the dummy DOWNED with a bleed-out countdown.
- [ ] Downed dummies die when the countdown runs out (Debug → Combat → Bleed-out seconds to shorten).
- [ ] Holding Interact (✕ / E) next to a downed dummy stabilises it (progress shown; letting go resets it).
- [ ] Shooting a downed dummy shortens its countdown; a headshot kills it.
- [ ] Debug → Combat → Show hitboxes shows coloured zones following the body (player and dummies).
- [ ] Explosion at crosshair: close dummies die, farther ones get hurt, far ones are fine.
- [ ] Debug → Player → Down / Kill / Revive / God mode work; you can't move while downed or dead.
- [ ] Shots stop at walls and cover (no shooting through the cover blocks).

## Organ model
- [ ] Debug → Combat → **Show organs** shows colour-coded organs inside the bodies: red = brain/heart (instant death), purple = spine, orange = arteries, yellow = lungs/liver/kidneys.
- [ ] The "Last hit" readout (bottom right) names the organs a shot passed through.
- [ ] Lung / liver / artery hits: the dummy stays up but its label shows bleeding, and it goes down after a while (arteries fastest).
- [ ] A shot through the lower back (lower spine) drops the dummy (DOWNED, spine injury) without killing it.
- [ ] Grazing the side of the head can miss the brain and not kill.
- [ ] Stabilising a downed dummy stops the bleeding.
