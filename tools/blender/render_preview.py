"""
Renders preview images of a model (front, side, 3/4, head close-up) so
cleanup results can be checked without opening an editor.
    blender -b -P tools/blender/render_preview.py -- --input model.glb --out-dir previews/ [--prefix name] [--clay]
--clay renders untextured grey (shows geometry problems); default shows textures.
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
p = argparse.ArgumentParser()
p.add_argument("--input", required=True)
p.add_argument("--out-dir", required=True)
p.add_argument("--prefix", default="preview")
p.add_argument("--clay", action="store_true")
p.add_argument("--size", type=int, default=900)
args = p.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=args.input)
for arm in (o for o in bpy.context.scene.objects if o.type == "ARMATURE"):
    for pb in arm.pose.bones:
        if pb.custom_shape:
            obj = pb.custom_shape
            pb.custom_shape = None
            bpy.data.objects.remove(obj, do_unlink=True)

meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
lo = Vector((math.inf,) * 3); hi = Vector((-math.inf,) * 3)
for o in meshes:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
center = (lo + hi) / 2
height = hi.z - lo.z

scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.resolution_x = scene.render.resolution_y = args.size
shading = scene.display.shading
shading.light = "STUDIO"
shading.color_type = "SINGLE" if args.clay else "TEXTURE"
shading.single_color = (0.75, 0.75, 0.75)
shading.show_cavity = args.clay
shading.show_specular_highlight = True
scene.world = bpy.data.worlds.new("bg")
scene.world.color = (0.08, 0.09, 0.11)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam


def shoot(name, direction, target, ortho_scale):
    d = Vector(direction).normalized()
    cam.location = target + d * (height * 3)
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    cam_data.ortho_scale = ortho_scale
    scene.render.filepath = os.path.join(args.out_dir, f"{args.prefix}_{name}.png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", scene.render.filepath)


os.makedirs(args.out_dir, exist_ok=True)
# Blender: -Y is the model's front after glTF import.
shoot("front", (0, -1, 0), center, height * 1.1)
shoot("side", (1, 0, 0), center, height * 1.1)
shoot("three_quarter", (0.7, -1, 0.15), center, height * 1.1)
head = Vector((center.x, center.y, hi.z - height * 0.1))
shoot("head", (0.5, -1, 0.05), head, height * 0.3)
