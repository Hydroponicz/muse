# Playtest checklist: weapons (M1 task 1.6)

Pull `preview` in GitHub Desktop, open Godot, **Build**, Play (MovementTest). You start with the
**carbine** in your hands and the **pistol** in a thigh holster. Placeholder look: the hands are
open (the model has no finger bones), and there is no sound yet.

Controls: **Fire** R2 / left mouse · **Aim** L2 / right mouse · **Reload** □ / R ·
**Switch weapon** △ / mouse wheel up.

## A. Holding the weapons
- [ ] Standing and walking: rifle held low in front (low ready), right hand on the grip, left hand on the handguard.
- [ ] Aiming: rifle shouldered, pointing where the crosshair is; looking up/down bends the upper body too.
- [ ] Sprinting: rifle lowered across the body.
- [ ] Switch weapon: the rifle is slung on the back, the pistol drawn from the right thigh (and back again).
- [ ] Pistol: held low with both hands; aiming raises it in front of the face with arms extended.
- [ ] The left hand stays on the weapon while turning and moving (no wild arm flips).

## B. Shooting
- [ ] Rifle: full auto while the trigger is held (~12 shots a second); pistol: one shot per pull.
- [ ] Shots come from the muzzle: muzzle flash at the barrel, tracer from the barrel to the hit.
- [ ] Each shot kicks the view up; part of the kick settles back on its own. Feels weighty, but controllable?
- [ ] Firing without aiming: the character raises the weapon and turns toward the crosshair first.
- [ ] Hits on the dummies still follow the death rules (head / heart = dead, body = down, organ bleeding).
- [ ] Bullet holes stay on walls; impact puffs on hits.
- [ ] Controller: each shot gives a short rumble (stronger "thump" on the pistol).

## C. Ammo and reloading
- [ ] HUD bottom right: weapon name, rounds in the magazine / spare rounds, AUTO for the rifle.
- [ ] Reload: left hand pulls the magazine out (it drops and falls to the floor), goes to the
      belt for a new one and puts it in; the ammo count fills when the new magazine is seated.
- [ ] Reload with rounds left gives 30 + 1 (one stays in the chamber); from empty gives 30 and the hand also slaps the bolt / racks the slide.
- [ ] Pulling the trigger on an empty weapon: click, then it reloads automatically.
- [ ] Switching weapons in the middle of a reload cancels it (no free ammo).

## D. Walls and corners
- [ ] Debug → Level → **Teleport: facing a wall (weapon test)**: aiming at the wall right in front
      pulls the rifle in and up (high ready), HUD says BLOCKED and it won't fire. Step back: normal again.
- [ ] Peeking past a corner where the camera sees past it but the gun doesn't: a **red ✕** marks
      where the shot would really land (the wall).
- [ ] Debug → Player → **Show aim laser**: the laser now starts at the muzzle.

## E. Debug menu (Debug → Weapons), on controller and keyboard
- [ ] Equip rifle / Equip pistol; Infinite ammo; Refill all ammo; Empty magazine; Leave 3 rounds.
- [ ] Rifle full auto on/off; damage, rate of fire, recoil, settle-back, reload time, hip spread sliders.
- [ ] Show obstruction check (yellow line, red when against a wall); Shot effects on/off.
- [ ] Hands on weapon (IK) off = arms play the old clip (to compare); hand offset / palm length / spine sliders.

## F. Nothing broke
- [ ] Movement, stairs, tunnel, camera, stabilising, explosions behave as before.
- [ ] On-screen prompts (bottom left) show Fire, Reload and Switch weapon with the right buttons for your device.

## Notes / tuning values
Write down any slider values you prefer (recoil, rate of fire, reload time...).
