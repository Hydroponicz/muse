"""
Muse asset pipeline: turn an animation export (e.g. meshy.ai, which includes the
whole textured model) into a small animation-only GLB for Godot.

    blender -b -P tools/blender/extract_animation.py -- --input raw.glb --output walk.glb --name walk --mode loop

- Keeps the skeleton + the animation; replaces the mesh with a tiny placeholder
  (Godot needs a skinned mesh to build a Skeleton3D), drops textures.
- Removes baked-in forward/sideways travel ("root motion") from the Hips bone,
  because the game's movement code moves the character:
    --mode loop     subtract the drift so the loop starts and ends in the same place
    --mode oneshot  hold the start position (keeps vertical motion)
    --mode keep     leave root motion untouched
- Prints ANIMATION_REPORT {json}: length, frames, and the travel speed that was
  removed (m/s), used to sync playback speed with movement speed.
"""
import argparse
import json
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
p = argparse.ArgumentParser()
p.add_argument("--input", required=True)
p.add_argument("--output", required=True)
p.add_argument("--name", required=True)
p.add_argument("--mode", choices=["loop", "oneshot", "keep"], default="loop")
p.add_argument("--root-bone", default="Hips")
p.add_argument("--action", default=None, help="name (or part of it) of the action to use when the file has several")
p.add_argument("--bone-offset", action="append", default=[],
               help="BONE:AXIS:DEGREES posture fix applied to the whole clip (rotation of the bone and "
                    "everything below it, about a model-space axis through the joint). "
                    "x = forward/back: + tips an UPWARD bone (neck, spine) back, but swings a HANGING bone "
                    "(arm at the side) FORWARD. y = sideways: + moves an upward bone's tip and a hanging "
                    "bone's tip toward the character's LEFT. z = twist. "
                    "e.g. --bone-offset neck:x:16 (lift a craning head), --bone-offset RightArm:x:-40 (bring a "
                    "raised right arm down/back). Repeatable.")
p.add_argument("--auto-trim", action="store_true",
               help="loop mode: cut the clip at the frame whose pose best matches the first frame "
                    "(for clips that run past a whole number of strides)")
p.add_argument("--loop-fix", type=float, default=0.25,
               help="loop mode: blend the last fraction of the clip into its first frame so it loops seamlessly (0 = off)")
args = p.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=args.input)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")

# Same skeleton, Mixamo-style names (meshy sometimes rigs with this template; real
# Mixamo clips use it too): rename to the soldier's bone names. Blender updates the
# animation channels when bones are renamed.
MIXAMO_TO_SOLDIER = {"Spine": "Spine02", "Spine1": "Spine01", "Spine2": "Spine", "Neck": "neck", "HeadTop_End": "head_end"}
renamed = 0
for bone in arm.data.bones:
    if bone.name.startswith("mixamorig:"):
        base = bone.name[len("mixamorig:"):]
        bone.name = MIXAMO_TO_SOLDIER.get(base, base)
        renamed += 1
# Some exports carry several actions (e.g. a still T-pose plus the real clip):
# take the one with the most motion, unless --action names one.
def _motion(act):
    total = 0.0
    for fc in act.fcurves:
        vals = [k.co[1] for k in fc.keyframe_points]
        if vals:
            total += max(vals) - min(vals)
    return total
_actions = list(bpy.data.actions)
import os as _os, re as _re
_hints = [t.lower() for t in _re.split(r"[^A-Za-z]+", _os.path.splitext(_os.path.basename(args.input))[0])
          if len(t) > 2 and t.lower() not in ("soldier", "rigged", "pose", "glb", "anim", "animation")]
if args.action:
    action = next(a for a in _actions if args.action.lower() in a.name.lower())
else:
    # Prefer an action whose name matches the file name (e.g. "Jog" in Soldier_Jog.glb).
    named = [a for a in _actions if any(h in a.name.lower() for h in _hints)]
    action = max(named or _actions, key=_motion)
if len(_actions) > 1:
    print("ACTIONS_IN_FILE", [(a.name, round(_motion(a), 2)) for a in _actions], "-> using", action.name)
arm.animation_data_create()
arm.animation_data.action = action
# Keep only the chosen clip: the glTF exporter writes every action in the file.
for other in [a for a in _actions if a != action]:
    bpy.data.actions.remove(other)
for obj in bpy.context.scene.objects:
    if obj.animation_data:
        for track in list(obj.animation_data.nla_tracks):
            obj.animation_data.nla_tracks.remove(track)
action.name = args.name
scale = arm.scale.x  # armature-space units -> metres
fps = bpy.context.scene.render.fps
start, end = action.frame_range
seconds = (end - start) / fps

# Auto-trim: find the frame (after at least 35% of the clip) whose pose best matches the
# first frame across all bone rotations, and end the clip there.
trimmed_to = None
if args.auto_trim and args.mode == "loop":
    import math as _m
    from mathutils import Quaternion as _Q
    groups = {}
    for fc in action.fcurves:
        if fc.data_path.endswith("rotation_quaternion"):
            groups.setdefault(fc.data_path, [None] * 4)[fc.array_index] = fc
    groups = [g for g in groups.values() if all(g)]
    def pose(f):
        return [_Q([c.evaluate(f) for c in g]) for g in groups]
    first = pose(start)
    best, best_f = None, end
    # Whole frames only: the exporter samples on whole frames, so a cut between frames
    # would leave a seam.
    f = float(_m.ceil(start + (end - start) * 0.35))
    while f <= end + 1e-6:
        d = sum(a.rotation_difference(b).angle for a, b in zip(first, pose(f)))
        if best is None or d < best:
            best, best_f = d, f
        f += 1.0
    if best_f < end - 0.5:
        for fc in action.fcurves:
            value = fc.evaluate(best_f)
            for k in [k for k in fc.keyframe_points if k.co[0] > best_f + 1e-3][::-1]:
                fc.keyframe_points.remove(k)
            fc.keyframe_points.insert(best_f, value, options={"FAST"})
            fc.update()
        trimmed_to = round(best_f, 2)
        end = best_f
        action.frame_range = (start, end)
        seconds = (end - start) / fps

# Hips rest orientation: find which location channels are horizontal in model space.
hips = arm.data.bones[args.root_bone]
horizontal = []
for i in range(3):
    axis_world = hips.matrix_local.col[i].xyz  # bone axis in armature space (Z up)
    if abs(axis_world.z) < 0.5:
        horizontal.append(i)

removed = 0.0
for fc in action.fcurves:
    if fc.data_path != f'pose.bones["{args.root_bone}"].location' or fc.array_index not in horizontal:
        continue
    keys = fc.keyframe_points
    first, last = keys[0].co[1], keys[-1].co[1]
    removed += (last - first) ** 2
    t0, t1 = keys[0].co[0], keys[-1].co[0]
    for k in keys:
        if args.mode == "loop":
            frac = (k.co[0] - t0) / (t1 - t0) if t1 > t0 else 0
            offset = (last - first) * frac
            k.co[1] -= offset
            k.handle_left[1] -= offset
            k.handle_right[1] -= offset
        elif args.mode == "oneshot":
            k.co[1] = first
            k.handle_left[1] = first
            k.handle_right[1] = first
    fc.update()
distance = (removed ** 0.5) * scale

# Seamless loops: ease every channel's end back to its start value over the
# last part of the clip, so the last frame flows into the first.
loop_mismatch = 0.0
if args.mode == "loop" and args.loop_fix > 0:
    for fc in action.fcurves:
        keys = fc.keyframe_points
        if len(keys) < 3:
            continue
        t0, t1 = keys[0].co[0], keys[-1].co[0]
        gap = keys[0].co[1] - keys[-1].co[1]
        loop_mismatch = max(loop_mismatch, abs(gap))
        blend_start = t1 - (t1 - t0) * args.loop_fix
        for k in keys:
            if k.co[0] <= blend_start:
                continue
            x = (k.co[0] - blend_start) / (t1 - blend_start)
            w = x * x * (3 - 2 * x)  # smoothstep
            k.co[1] += gap * w
            k.handle_left[1] += gap * w
            k.handle_right[1] += gap * w
        fc.update()

# Posture fixes: a constant rotation about a model-space axis, applied in each bone's
# rest frame on every key (e.g. lift a forward-craning neck, move an arm off the thigh).
from mathutils import Quaternion, Vector
import math
AXES = {"x": Vector((-1, 0, 0)), "y": Vector((0, -1, 0)), "z": Vector((0, 0, 1))}
for spec in args.bone_offset:
    bone_name, axis_name, degrees = spec.split(":")
    bone = arm.data.bones[bone_name]
    axis_local = (bone.matrix_local.to_3x3().inverted() @ AXES[axis_name.lower()]).normalized()
    offset = Quaternion(axis_local, math.radians(float(degrees)))
    path = f'pose.bones["{bone_name}"].rotation_quaternion'
    curves = sorted((fc for fc in action.fcurves if fc.data_path == path), key=lambda fc: fc.array_index)
    if len(curves) != 4:
        raise SystemExit(f"--bone-offset: {bone_name} has no rotation keys")
    frames = sorted({k.co[0] for fc in curves for k in fc.keyframe_points})
    values = [Quaternion([fc.evaluate(f) for fc in curves]) for f in frames]
    for fc in curves:
        fc.keyframe_points.clear()
    for f, q in zip(frames, values):
        q2 = offset @ q
        for i, fc in enumerate(curves):
            fc.keyframe_points.insert(f, q2[i], options={"FAST"})
    for fc in curves:
        fc.update()

# Replace meshes with one tiny triangle skinned to the root bone.
for o in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
    bpy.data.objects.remove(o, do_unlink=True)
for img in list(bpy.data.images):
    bpy.data.images.remove(img)
me = bpy.data.meshes.new("AnimRig")
me.from_pydata([(0, 0, 0), (0.01, 0, 0), (0, 0.01, 0)], [], [(0, 1, 2)])
tri = bpy.data.objects.new("AnimRig", me)
bpy.context.scene.collection.objects.link(tri)
tri.parent = arm
for b in arm.data.bones:
    tri.vertex_groups.new(name=b.name)
tri.vertex_groups[args.root_bone].add([0, 1, 2], 1.0, "REPLACE")
tri.modifiers.new("Armature", "ARMATURE").object = arm

bpy.ops.export_scene.gltf(filepath=args.output, export_format="GLB", export_skins=True,
                          export_animations=True, export_materials="NONE", export_yup=True)
print("ANIMATION_REPORT " + json.dumps({
    "name": args.name, "mode": args.mode, "seconds": round(seconds, 3), "frames": round(end - start, 1),
    "fps": fps, "renamed_bones": renamed, "trimmed_to_frame": trimmed_to, "root_travel_m": round(distance, 3), "loop_mismatch_fixed": round(loop_mismatch, 4),
    "root_speed_mps": round(distance / seconds, 3) if seconds > 0 else 0,
}))
