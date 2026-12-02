# Playtest checklist: input, debug menu, movement & camera (M1 tasks 1.0–1.3)

Branch: `preview` · Open `project.godot` in Godot 4.7.2 .NET, press **Build**, then **Play (F5)**.
Mark each item ✅ / ❌ and add notes. Anything ❌ or "feels off" goes back to Claude with the notes.

## A. Startup
- [ ] Project opens and builds with no errors in the Output panel.
- [ ] F5 loads the Movement Test range; the mouse is captured; button prompts show bottom-left.

## B. Controller detection & prompts (DualSense over USB)
- [ ] With the DualSense plugged in, moving a stick or pressing a button switches the bottom-left prompts to PlayStation symbols (✕ ○ □ △, L2/R2, L3/R3).
- [ ] Touching keyboard/mouse switches them back to keys (Shift, C, RMB…).
- [ ] Leaving the controller untouched on the desk does **not** flip prompts back and forth (stick drift).
- [ ] Bumping the mouse slightly while playing on controller does **not** switch prompts.
- [ ] Unplug and replug the controller mid-game: no errors; it works again after replugging.
- [ ] (If available) Xbox / Switch Pro / Steam Deck controller shows its own symbols.
- [ ] Debug menu → Scenes → **Input test**: every action's bar moves when you press its button; the Gamepad column shows PlayStation; Next weapon (△) cycles the prompt preview.

## C. Rumble
- [ ] Input test scene: holding R2 rumbles, harder the further you press.
- [ ] Debug menu → Input → **Test rumble** rumbles once.
- [ ] Rumble toggle off → no rumble. Rumble strength slider changes intensity.

## D. Debug menu
- [ ] Create button (and F1) opens and closes it; ○ / Esc also closes.
- [ ] Fully usable on controller only: D-pad/stick moves, ✕ presses, left/right moves sliders, the list scrolls to follow.
- [ ] Opening it pauses the game; closing it resumes and recaptures the mouse when you click.
- [ ] Opening it with the keyboard puts the cursor in the console; `help` lists commands; `game.time_scale 0.3` works; Up/Down recalls history.
- [ ] Game → **Stats overlay** shows FPS and active device. **Time scale** slows/speeds the game.
- [ ] Scenes list switches between Main / Input test / Movement test.

## E. Movement feel (the important part — take your time)
- [ ] Light stick tilt walks, full tilt runs; transitions feel smooth, not floaty or twitchy.
- [ ] Starting and stopping feel weighty but responsive (not ice-skating, not robotic).
- [ ] Sprint: hold Shift on keyboard; click L3 on controller and it stays on until you stop or aim.
- [ ] Turning while running looks natural (the yellow "nose" shows facing).
- [ ] Crouch (○ / C) toggles; crouched movement is slower.
- [ ] **Slide**: sprint then crouch → a fast slide that slows down and ends crouched; steering during the slide bends it a little but doesn't snap.
- [ ] Low orange tunnel: you can crouch/slide in, can't stand up inside, and stand up only once out.
- [ ] Ramp and stairs: walk up and down without getting stuck or bouncing.
- [ ] Running into walls and cover blocks: no jitter, no getting stuck on corners.
- [ ] Debug → Player → **Show movement state** shows stance and speed above the player.

## F. Camera
- [ ] Mouse look and right-stick look both feel good; small stick movements are precise, full tilt turns fast.
- [ ] Aim (L2 / RMB): camera zooms in smoothly, character turns to face where you look, movement slows, sprint stops.
- [ ] Swap shoulder (R3 / X) slides the camera smoothly to the other side.
- [ ] Back the character into walls and corners: the camera never goes through a wall or shows inside geometry.
- [ ] Look straight up / down: limits feel right, no flipping.
- [ ] Crouching lowers the camera smoothly.

## G. Tuning (please write down values you like)
Debug menu → **Movement** and **Camera** sliders change everything live. Note the values that feel best:

| Setting | Default | Your value |
|---|---|---|
| Run speed | 3.8 | |
| Sprint speed | 6.2 | |
| Acceleration / Deceleration | 14 / 18 | |
| Turn speed | 12 | |
| Slide start speed / friction / max duration | 7.6 / 7 / 0.9 | |
| Stick sensitivity | 200 | |
| Mouse sensitivity | 0.12 | |
| Camera distance / aim distance | 3.2 / 1.5 | |
| Field of view / aim FOV | 70 / 52 | |
| Invert Y | off | |

## Notes
_Anything that felt off, bugs, ideas:_
