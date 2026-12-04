# Prompt guide (meshy.ai / ChatGPT image prompts)

Standing rules learned in production. Claude follows these whenever writing prompts for
the director. Keep every meshy prompt **under 400 characters** (meshy's limit).

## General
- **Check meshy's preset library first** (animations especially): presets have beaten
  generated results every time so far.
- Models: **image-to-3D** beats text-to-3D. Generate a reference image first (ChatGPT),
  then give meshy the image plus a short one-line text prompt.
- Export **GLB**. Default 3 s animation length is fine (the pipeline trims and retimes).
- If ChatGPT refuses an image prompt, don't try to word around it; find another route
  (e.g. Claude builds simple parts in Blender, like the pistol magazine).

## Characters
- Front view, **T-pose**, arms straight out, legs slightly apart, symmetrical.
- **Fitted clothing, no gear** (no vest, armor, pouches, belt gear, helmet, backpack,
  gloves): gear is separate models attached in game.
- Empty open hands; no loose cloth, capes, long hair.
- Rig in meshy (humanoid). Face/geometry problems are cleaned in the Blender pipeline.

## Weapons and attachments (modular weapons, see GDD)
- Generate weapons **bare: "no optic, no attachments, bare rails"** (no light, laser,
  suppressor, foregrip, sling). Attachments are separate models.
- Magazine **inserted** in the weapon image (better proportions); the pipeline cuts it off
  as the separate reload magazine. Small hidden parts (pistol magazine) can be built in Blender.
- Image prompt prefix: *"Product reference image for a 3D model: perfectly side-on orthographic
  view (no perspective), the entire object in frame and centered, plain light grey background,
  soft even studio lighting, no shadows, no text, no logos, no hands."*
- Attachments (optics, lights, suppressors...): one per image, same prefix, "standalone
  attachment, no weapon".
- meshy text line: *"Realistic modern <weapon>, single solid object, clean hard edges,
  <materials>, game-ready."* Symmetry off if the option exists (defaults are fine otherwise).

## Animations
- Generate on the **same rigged soldier**. **In place, no root motion**, seamless loop
  (or "does not loop" for one-shots), empty hands.
- Start with **"Masculine soldier"**; meshy otherwise drifts feminine/stylised.
- Spell out the failure modes seen before: "no hip sway", "arms close to the body, never held
  out", "upright neck, head held high", "feet never crossing", "feet clearly travel sideways"
  (strafes), "FACE DOWN ... the whole time" (prone), "hands stay in rifle-holding position"
  (weapon poses: hands posed on an invisible weapon).
- Military terms help ("low ready", "high ready", "low crawl").
- Reactions (hit, flinch, stagger) come out **theatrical and slow** (3 s, big swings, the last
  third a held pose). Ask for "subtle, realistic, quick (under 1.5 seconds), small movement";
  the game also speeds them up and mixes them in partly.
- Steady poses come out well; complex hand work (reloads) and crawls come out poorly:
  prefer procedural solutions or mocap for those.
- Problems the pipeline can fix (no need to re-prompt): posture angles, arm/leg overlap,
  crossing feet, floating/sinking, loop seams, baked forward travel, foot drag. Re-prompt only
  when the big picture is wrong (wrong pose/stance, flailing, not the requested motion).
