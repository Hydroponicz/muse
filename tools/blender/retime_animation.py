"""
Retime an animation-only loop and/or rotate where it starts, so several clips can
be blended in step (same stride duration, same starting foot).
    blender -b -P tools/blender/retime_animation.py -- --input strafe.glb --output strafe.glb \
        --strides 1 --stride-seconds 1.0 --align-foot LeftToeBase
--strides N          how many strides the clip contains (left-foot plant to left-foot plant)
--stride-seconds S   target duration of one stride; the clip becomes N*S long
--align-foot BONE    start the loop at the middle of that foot's first ground contact
Prints RETIME {json} with the speed factor (multiply the clip's native speed by it).
"""
import argparse, json, sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
p = argparse.ArgumentParser()
p.add_argument("--input", required=True); p.add_argument("--output", required=True)
p.add_argument("--strides", type=int, default=1); p.add_argument("--stride-seconds", type=float, required=True)
p.add_argument("--align-foot", default=None)
a = p.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.input)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
act = arm.animation_data.action
fps = bpy.context.scene.render.fps
s, e = act.frame_range
old_len = e - s

# Phase: middle of the foot's first ground contact (lowest 25% of its height range).
shift = 0.0
if a.align_foot:
    N = 192
    zs = []
    for i in range(N):
        f = s + old_len * i / N
        bpy.context.scene.frame_set(int(f), subframe=f - int(f))
        zs.append((arm.matrix_world @ arm.pose.bones[a.align_foot].head).z)
    lo, hi = min(zs), max(zs)
    below = [z < lo + (hi - lo) * 0.25 for z in zs]
    starts = [i for i in range(N) if below[i] and not below[i - 1]]
    if starts:
        i0 = starts[0]; j = i0
        while below[(j + 1) % N] and (j + 1 - i0) < N:
            j += 1
        shift = old_len * (((i0 + j) / 2) % N) / N

new_len_frames = a.strides * a.stride_seconds * fps
samples = int(round(new_len_frames))
for fc in act.fcurves:
    values = []
    for k in range(samples + 1):
        t_old = s + ((k / samples) * old_len + shift) % old_len
        values.append(fc.evaluate(t_old))
    values[-1] = values[0]  # exact seam
    fc.keyframe_points.clear()
    for k, v in enumerate(values):
        fc.keyframe_points.insert(k * new_len_frames / samples, v, options={"FAST"})
    fc.update()
act.frame_range = (0, new_len_frames)
bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, int(round(new_len_frames))
bpy.ops.export_scene.gltf(filepath=a.output, export_format="GLB", export_skins=True, export_animations=True,
                          export_materials="NONE", export_yup=True)
print("RETIME " + json.dumps({"old_seconds": round(old_len / fps, 3), "new_seconds": round(new_len_frames / fps, 3),
                              "speed_factor": round(old_len / new_len_frames, 3), "phase_shift_frames": round(shift, 2)}))
