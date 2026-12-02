"""
Builds a deliberately broken, rigged test model to verify clean_model.py:
a skinned 'body' (cylinder + 2 bones) with a needle spike, a tiny floating
fragment and duplicate vertices.
    blender -b -P tools/blender/tests/make_test_model.py -- out.glb
"""
import sys

import bmesh
import bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

# Body: 1.8 m cylinder
bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.25, depth=1.8, location=(0, 0, 0.9))
body = bpy.context.active_object
body.name = "Body"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.subdivide(number_cuts=8)
bpy.ops.mesh.quads_convert_to_tris()
bpy.ops.object.mode_set(mode="OBJECT")

bm = bmesh.new()
bm.from_mesh(body.data)
# Needle spike hanging from a vertex near the "chin" down to the "chest".
anchor = min(bm.verts, key=lambda v: (v.co - Vector((0.25, 0, 1.6))).length)
tip = bm.verts.new(anchor.co + Vector((0.01, 0, -0.5)))
side = bm.verts.new(anchor.co + Vector((0.004, 0, 0)))
bm.faces.new((anchor, side, tip))
# Tiny floating fragment.
a = bm.verts.new((0.6, 0, 1.0)); b = bm.verts.new((0.61, 0, 1.0)); c = bm.verts.new((0.6, 0.01, 1.0))
bm.faces.new((a, b, c))
# Duplicate vertex.
bm.verts.ensure_lookup_table()
bm.verts.new(bm.verts[0].co.copy())
bm.to_mesh(body.data)
bm.free()

# Armature with two bones and automatic weights.
bpy.ops.object.armature_add(location=(0, 0, 0))
arm = bpy.context.active_object
arm.name = "Armature"
bpy.ops.object.mode_set(mode="EDIT")
bones = arm.data.edit_bones
lower = bones[0]; lower.name = "Hips"; lower.head = (0, 0, 0.0); lower.tail = (0, 0, 0.9)
upper = bones.new("Chest"); upper.head = (0, 0, 0.9); upper.tail = (0, 0, 1.8); upper.parent = lower
bpy.ops.object.mode_set(mode="OBJECT")
# Explicit weights by height (deterministic, unlike automatic weights).
hips = body.vertex_groups.new(name="Hips")
chest = body.vertex_groups.new(name="Chest")
for v in body.data.vertices:
    t = min(max(v.co.z / 1.8, 0.0), 1.0)
    hips.add([v.index], 1.0 - t, "REPLACE")
    chest.add([v.index], t, "REPLACE")
body.parent = arm
mod = body.modifiers.new("Armature", "ARMATURE")
mod.object = arm

bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_skins=True)
print("TEST_MODEL_WRITTEN", out)
