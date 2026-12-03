"""
Put a lying/falling clip on the floor: pose the real character mesh on every frame, measure
its lowest point, and shift the Hips vertically so it rests on y = 0.
    blender -b -P tools/blender/ground_fix.py -- --model soldier.glb --input clip.glb --output clip.glb [--mode constant|per-frame]
constant: one offset for the whole clip (loops, e.g. lying downed); per-frame: every frame
(one-shots like a collapse). Prints GROUND_FIX before/after.
"""
import argparse, sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
p = argparse.ArgumentParser()
p.add_argument("--model", required=True); p.add_argument("--input", required=True); p.add_argument("--output", required=True)
p.add_argument("--mode", choices=["constant", "per-frame"], default="constant")
a = p.parse_args(argv)

def lowest_points(clip_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=a.model)
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH" and o.vertex_groups)
    before = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=clip_path)
    act = next(x for x in bpy.data.actions if x not in before)
    arm.animation_data_create(); arm.animation_data.action = act
    frames = sorted({k.co[0] for fc in act.fcurves for k in fc.keyframe_points})
    lows = {}
    for f in frames:
        bpy.context.scene.frame_set(int(f), subframe=f - int(f))
        dg = bpy.context.evaluated_depsgraph_get(); ev = mesh.evaluated_get(dg); me = ev.to_mesh()
        lows[f] = min((ev.matrix_world @ v.co).z for v in me.vertices); ev.to_mesh_clear()
    return lows, arm.scale.x

lows, model_scale = lowest_points(a.input)
if a.mode == "constant":
    shift = {f: -sorted(lows.values())[len(lows) // 2] for f in lows}  # median: rests on the floor
else:
    shift = {f: -z for f, z in lows.items()}

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.input)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
act = arm.animation_data.action
hips = arm.data.bones["Hips"]
up = next(i for i in range(3) if abs(hips.matrix_local.col[i].z) > 0.5)
sign = 1.0 if hips.matrix_local.col[up].z > 0 else -1.0
fc = next(c for c in act.fcurves if c.data_path == 'pose.bones["Hips"].location' and c.array_index == up)
for k in fc.keyframe_points:
    f = min(shift, key=lambda x: abs(x - k.co[0]))
    d = sign * shift[f] / model_scale
    k.co[1] += d; k.handle_left[1] += d; k.handle_right[1] += d
fc.update()
for o in [o for o in bpy.context.scene.objects if o.name.startswith("Icosphere")]:
    bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.export_scene.gltf(filepath=a.output, export_format="GLB", export_skins=True, export_animations=True, export_materials="NONE", export_yup=True)
print("GROUND_FIX mode=%s lowest before: %.3f..%.3f" % (a.mode, min(lows.values()), max(lows.values())))
