"""Imports the cleaned test model and checks the fixes and the rig survived."""
import sys

import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
fails = []
if len(arms) != 1 or len(arms[0].data.bones) != 2:
    fails.append(f"armature lost: {[(a.name, len(a.data.bones)) for a in arms]}")
body = meshes[0]
if not any(m.type == "ARMATURE" for m in body.modifiers):
    fails.append("skinning lost")
if {g.name for g in body.vertex_groups} < {"Hips", "Chest"}:
    fails.append(f"vertex groups lost: {[g.name for g in body.vertex_groups]}")
zs = [(body.matrix_world @ v.co).z for v in body.data.vertices]
xs = [(body.matrix_world @ v.co).x for v in body.data.vertices]
if min(zs) < -0.001:
    fails.append(f"not on ground: min z {min(zs)}")
if max(xs) > 0.3:
    fails.append(f"floating fragment survived: max x {max(xs)}")
# The spike tip hung 0.5 m below its anchor just outside the body radius.
spike = [v for v in body.data.vertices if (body.matrix_world @ v.co).x > 0.255]
if spike:
    fails.append(f"spike survived ({len(spike)} verts)")
print("VERIFY " + ("PASS" if not fails else "FAIL: " + "; ".join(fails)))
sys.exit(1 if fails else 0)
