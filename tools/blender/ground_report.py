"""
How far a character goes below (or floats above) the ground while posed with a clip.
    blender -b -P tools/blender/ground_report.py -- model.glb clip.glb [samples]
Prints GROUND min/max of the mesh's lowest point (m) over the clip, and per-sample values.
"""
import sys
import bpy
args = sys.argv[sys.argv.index("--") + 1:]
model, clip = args[0], args[1]
n = int(args[2]) if len(args) > 2 else 12
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=model)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH" and o.vertex_groups)
before = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=clip)
act = next(a for a in bpy.data.actions if a not in before)
arm.animation_data_create(); arm.animation_data.action = act
s, e = act.frame_range
lows = []
for i in range(n + 1):
    f = s + (e - s) * i / n
    bpy.context.scene.frame_set(int(f), subframe=f - int(f))
    dg = bpy.context.evaluated_depsgraph_get(); ev = mesh.evaluated_get(dg); me = ev.to_mesh()
    lows.append(min((ev.matrix_world @ v.co).z for v in me.vertices)); ev.to_mesh_clear()
print("GROUND lowest point min %.3f max %.3f | per sample: %s" % (min(lows), max(lows), " ".join("%.2f" % z for z in lows)))
