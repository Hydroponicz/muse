# Playtest checklist: ragdolls & hit reactions (M1 task 1.7)

Pull `preview` in GitHub Desktop, open Godot, **Build**, Play (MovementTest).
Quick way to the dummies: Debug → Level → **Teleport: firing range (dummies)**.

## A. Ragdolls
- [ ] Shoot a dummy dead (head or heart): it goes limp and falls, pushed away from the shot.
- [ ] Knees and elbows bend the right way (no backward knees).
- [ ] The body settles in a few seconds and then stays completely still (no twitching or sliding).
- [ ] A dummy that is downed and then bleeds out (or is finished off) goes limp from the lying pose.
- [ ] Explosion (Debug → Combat → Explosion at crosshair) near dummies: bodies are thrown away from the blast.
- [ ] Shooting a body that is still falling pushes it; after it has settled it stays put.
- [ ] Debug → Combat → Reset dummies: everyone stands up again, normal animation.
- [ ] Kill yourself (Debug → Player → Kill player): your body ragdolls too; Revive player brings you back up normally.

## B. Bodies setting (Debug → Bodies)
- [ ] Default is the high preset: 40 bodies, 10 minutes, freeze after 4 s.
- [ ] Spawn & kill 10 dummies a few times: frame rate stays fine with many bodies lying around.
- [ ] Max bodies lowered (e.g. 5): the oldest bodies disappear right away, newest stay.
- [ ] Body lifetime short (e.g. 20 s): bodies disappear after that time.
- [ ] Presets Low / Medium / High change the three values.
- [ ] Remove all bodies / Delete spawned dummies work.
- [ ] Ragdolls off: the dead play the old collapse animation instead.

## C. Hit reactions on characters (Debug → Hit reactions)
- [ ] Shoot a dummy in the arm / chest / leg without killing it: the hit part visibly jolts and recovers.
- [ ] Hit dummies: chest = stagger, arm = flinch, leg = knee buckle (the meshy clips, mixed in). Look OK as placeholders?
- [ ] "Reaction clip mix" at 0 = only the quick procedural jolt. Which do you prefer (try 0, 0.5, 0.7, 1)?
- [ ] Jolt strength 0 turns jolts off; 2 is exaggerated.

## D. Hit reactions on the player (Debug → Player → Hit player: leg / arm / chest)
- [ ] Chest: body jolts, camera shakes (never pokes through walls), DualSense rumbles.
- [ ] Arm: aim is thrown off a little.
- [ ] Leg: knee buckles and you stumble: slow and can't sprint for about a second.
- [ ] Camera shake and aim kick sliders (Hit reactions) work; 0 turns them off.
- [ ] It feels immersive, not annoying.

## E. Controls
- [ ] All the new debug commands work on DualSense and on keyboard/mouse.
