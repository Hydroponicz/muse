# Playtest checklist: soldier model & animations (M1 task 1.4, part 1)

Pull `preview`, open Godot, **Build**, Play. Walk and run animations aren't in yet:
until they arrive, slow movement blends idle → sprint (temporary, expected to look odd).

## A. Model
- [ ] The soldier replaces the capsule, the right size, feet on the ground, facing where he moves.
- [ ] He faces where you aim while aiming.
- [ ] Debug → Player → **Show capsule** shows the grey-box collision capsule around him; **Show soldier model** off hides him.
- [ ] Backing the camera into him near a wall hides him (shadow stays).

## B. Animations
- [ ] Standing still: combat idle plays and loops without a visible jump.
- [ ] Sprinting: sprint animation, feet roughly keep pace with the ground (not skating, not moonwalking).
- [ ] Crouch (○ / C): crouch idle; crouch-walking plays crouch walk with feet matching the ground.
- [ ] Slide: drops into the slide, slides on the hip and recovers into the crouch within the slide.
- [ ] Changes between standing, crouching and sliding cross-fade smoothly (no snapping).
- [ ] Debug → Player → **Show skeleton** draws green bones that follow the animation.
- [ ] Debug → Animation → **Cross-fade time**: note the value you like (reload scene to apply).

## C. Nothing broke
- [ ] Movement, stairs, tunnel, camera and debug menu behave as before.

## Notes / tuning values
