"""
Estimate the ground speed an in-place locomotion clip was authored for: while a
foot is planted it slides backward relative to the body at the walking speed.
    blender -b -P tools/blender/measure_stride_speed.py -- clip.glb
Prints STRIDE_SPEED m/s (median over contact frames of both feet), plus the sideways-only
component, which is the right number for strafes (they often also swing the feet fore/aft).
"""
import statistics, sys
import bpy
from mathutils import Vector

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
act = arm.animation_data.action if arm.animation_data and arm.animation_data.action else bpy.data.actions[0]
arm.animation_data_create(); arm.animation_data.action = act
fps = bpy.context.scene.render.fps
s, e = act.frame_range
step = 0.5
speeds = []
lateral = []
for bone in ("LeftToeBase", "RightToeBase"):
    if bone not in arm.pose.bones:
        continue
    samples = []
    f = s
    while f <= e:
        bpy.context.scene.frame_set(int(f), subframe=f - int(f))
        p = arm.matrix_world @ arm.pose.bones[bone].head
        samples.append((f, p))
        f += step
    zs = [p.z for _, p in samples]
    low = min(zs) + (max(zs) - min(zs)) * 0.15  # planted = within the lowest 15% of its height range
    for (f0, p0), (f1, p1) in zip(samples, samples[1:]):
        if p0.z <= low and p1.z <= low:
            d = Vector((p1.x - p0.x, p1.y - p0.y)).length
            speeds.append(d / ((f1 - f0) / fps))
            lateral.append(abs(p1.x - p0.x) / ((f1 - f0) / fps))
print("STRIDE_SPEED", round(statistics.median(speeds), 2) if speeds else 0, "samples", len(speeds),
      "| sideways only", round(statistics.median(lateral), 2) if lateral else 0, "(use this for strafes)")
