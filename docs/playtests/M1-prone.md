# Playtest checklist: prone (M1 task 1.6b)

Pull `preview` in GitHub Desktop, open Godot, **Build**, Play (MovementTest).
Crouch button: **Circle** (DualSense) / **C** (keyboard).

## A. Getting down and up
- [ ] Tap Circle: crouch at once (no delay). Tap again: stand up.
- [ ] Hold Circle (about half a second): crouches first, then drops to the ground.
- [ ] Holding Circle past the drop does NOT make you stand straight back up.
- [ ] Prone, hold Circle: gets all the way up to standing.
- [ ] Prone, tap Circle: gets up to a crouch.
- [ ] The drop and the get-up feel quick enough, and blend smoothly into lying / standing / crouching (no pops).
- [ ] Facing a wall right in front: holding Circle only crouches (no room to lie down).
- [ ] Prone under something low (e.g. in the tunnel), hold Circle: gets up to a crouch only.

## B. Moving while prone
- [ ] Left stick / WASD crawls forward slowly; the character turns toward the stick slowly.
- [ ] Crawling: the rifle rides in the right hand; the arms do the crawl.
- [ ] Sprint does nothing while prone.
- [ ] Turning near a wall doesn't push the body through it.
- [ ] Camera drops low while prone and comes back up when getting up.

## C. Shooting while prone
- [ ] Lying still: rifle stock at the shoulder, pointing forward along the ground, both hands on it.
- [ ] Aim (L2): the character turns slowly toward the crosshair, rifle points at it; no crawling while aiming.
- [ ] Fire works while prone (rifle and pistol); no firing while dropping down or getting up.
- [ ] Reload while prone works.
- [ ] Switch to the pistol: rifle lies on the back, pistol held out in front with both hands.

## D. Debug menu (Debug → Prone), on controller and keyboard
- [ ] Go prone now / Stand up now.
- [ ] Sliders: crawl speed, turn speed while prone, hold time, going prone / getting up times, blend time.
- [ ] Show room-to-lie check (prints whether there's room to lie / crouch / stand here).

## E. Nothing broke
- [ ] Crouch, slide out of a sprint, the tunnel, stairs and weapons behave as before.
- [ ] On-screen prompt for Crouch reads "Tap: crouch / stand · Hold: prone / get up".

## Notes
Placeholder: the crawl lifts the hips high; the drop ends in a push-up that blends into lying.
