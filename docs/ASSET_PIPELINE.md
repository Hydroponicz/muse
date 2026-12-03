# Asset pipeline (meshy.ai → Blender cleanup → Godot)

```
meshy.ai ──GLB──▶ assets/raw/ ──tools/blender/process.sh──▶ assets/<type>/ ──▶ Godot
                  (untouched original)                       (clean, game-ready)
```

## 1. Generate (director)
Prompts: follow **`docs/PROMPTS.md`** (standing rules for characters, weapons, attachments, animations).

- Characters: front-view T-pose, fitted clothing, **no gear** (gear is separate
  models attached in-game), empty open hands. See prompt notes in chat / below.
- Gear and props: one object per generation, "standalone object, no person".
- Rig humanoids in meshy (Animate → humanoid, T-pose, markers centred in joints).
- Export **GLB** (skeleton + skin + embedded textures). Rigged + textured is fine.

## 2. Hand off
Attach the GLB in chat, or upload to `assets/raw/` on `preview`
(GitHub → Add file → Upload files; web upload limit 25 MB).
Originals in `assets/raw/` are never edited (Godot ignores that folder).

## 3. Clean (Claude, or anyone with Blender 4.x)
```bash
tools/blender/process.sh assets/raw/soldier.glb assets/characters/soldier.glb --height 1.8
```
- Merges duplicate vertices, removes degenerate faces, **needle-thin sliver
  triangles** (e.g. spikes), **tiny floating fragments**, loose geometry;
  fixes normals; smooth shading; optional height; feet on the ground, centred.
- **Never remeshes or decimates**, so skin weights, bones, UVs and textures are
  preserved: a model rigged in meshy does **not** need re-rigging after cleanup.
- Writes `<name>.report.json` (what changed) and before/after preview renders
  (clay + textured, front / side / 3/4 / head) to `previews/` next to the output.
- Thresholds are options (`--sliver-thinness`, `--island-max-faces`, …); see the
  header of `tools/blender/clean_model.py`.

Each cleaned asset keeps a **recipe script** next to it (e.g.
`assets/characters/soldier.clean.sh`) with the exact options used, so it can be
re-run any time.

**Lumpy faces / creased shading** (common in generated characters):
`--merge-distance 0.00002 --rebuild-normals --smooth-region 0.83:1.0 --smooth-iterations 15`
welds the texture-seam splits, rebuilds smooth normals and gently smooths the
head without moving the texture. Check the clay previews; reduce iterations if
detail is lost.

What it does **not** fix: badly *designed* shapes and texture
artefacts painted into the colour map. Those need re-generation/re-texturing in
meshy or manual sculpt/paint work in Blender; for placeholders we accept them.

## 3b. Animations
meshy exports each animation with the whole model attached (~10 MB). Convert
each one to a small animation-only GLB with baked-in travel removed:
```bash
blender -b -P tools/blender/extract_animation.py -- \
  --input Soldier_Crouch_Walk.glb --output assets/animations/soldier/crouch_walk.glb \
  --name crouch_walk --mode loop      # loop | oneshot | keep
```
It prints the travel speed it removed (`root_speed_mps`); put that in
`scripts/Characters/AnimationClips.cs` as the clip's `NativeSpeed` so playback
speed matches movement speed (no foot sliding). Register new clips there too.

Other options: `--auto-trim` (loop clips that run past a whole stride: cut at the
frame that best matches the first), `--bone-offset BONE:AXIS:DEG` (posture fixes,
e.g. a craning neck or an arm clipping the body). Mixamo-style bone names
(`mixamorig:*`) are renamed to the soldier's automatically. Preview any clip on the
model with `tools/blender/render_animation.py`. Settings per clip are recorded in
`assets/animations/<character>/RECIPE.md`.

Lying/falling clips: `tools/blender/ground_report.py` measures how far the posed mesh is
below/above the floor; `tools/blender/ground_fix.py` shifts the hips so it rests on it.

Rules for generating animations: same rigged character, **in place** (no root
motion) if offered, seamless loops, empty hands, GLB.

## 3c. Weapons
1. Render a measuring grid: `blender -b -P tools/blender/render_weapon_grid.py -- weapon.glb LENGTH_M grid.png`
   (image centre = bounding-box centre; read cut boxes and attachment points off the grid).
2. `blender -b -P tools/blender/prepare_weapon.py -- --input raw.glb --output assets/weapons/NAME.glb --length L
   --cut Magazine:... --marker Muzzle:... --origin GripR` (see `assets/weapons/RECIPE.md`).
3. Headless Blender needs EGL for renders: `apt-get install -y libegl1 libgl1` if renders abort.

## 4. Import in Godot
Cleaned GLBs in `assets/` import automatically. Character setup (skeleton
retarget to Godot's humanoid profile, collision, ragdoll bones) is done per
asset type when it is first used (M1 task 1.4 for characters).

## Tooling
- Blender 4.x (free, blender.org). Headless use needs no UI; preview renders need
  a display (the script uses `xvfb-run` automatically on headless Linux).
- Self-test: `tools/blender/tests/run_tests.sh` builds a broken rigged model,
  cleans it, and checks the spike/fragment are gone and the rig survived.
