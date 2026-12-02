"""
Render a character model posed with an animation clip at several moments, as a
contact sheet (for checking posture, clipping and loops without opening Godot).
    blender -b -P tools/blender/render_animation.py -- --model soldier.glb --anim walk.glb --out sheet.png [--views front,side] [--frames 4]
Needs a display for Workbench rendering (use xvfb-run on headless Linux).
"""
import argparse, math, os, sys
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
p = argparse.ArgumentParser()
p.add_argument("--model", required=True); p.add_argument("--anim", required=True); p.add_argument("--out", required=True)
p.add_argument("--views", default="front,side"); p.add_argument("--frames", type=int, default=4); p.add_argument("--size", type=int, default=420)
a = p.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.model)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
before = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=a.anim)
act = next(x for x in bpy.data.actions if x not in before)
for o in list(bpy.context.scene.objects):
    if o.name.startswith(("AnimRig", "Icosphere")) or (o.type == "ARMATURE" and o != arm) or (o.type == "MESH" and not o.vertex_groups):
        bpy.data.objects.remove(o, do_unlink=True)
arm.animation_data_create(); arm.animation_data.action = act

sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"; sc.render.resolution_x = sc.render.resolution_y = a.size
sc.display.shading.light = "STUDIO"; sc.display.shading.color_type = "TEXTURE"
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.1, 0.11, 0.13)
cd = bpy.data.cameras.new("c"); cd.type = "ORTHO"; cd.ortho_scale = 2.1
cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
dirs = {"front": (0, -1, 0.05), "side": (1, 0, 0.05), "back": (0, 1, 0.05), "three_quarter": (0.7, -1, 0.1)}
s, e = act.frame_range
tiles = []
for view in a.views.split(","):
    d = Vector(dirs[view]).normalized()
    cam.location = Vector((0, 0, 0.95)) + d * 6
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    for i in range(a.frames):
        sc.frame_set(int(round(s + (e - s) * i / a.frames)))
        path = f"{a.out}.{view}.{i}.png"; sc.render.filepath = path
        bpy.ops.render.render(write_still=True); tiles.append(path)
try:
    from PIL import Image
    rows = len(a.views.split(",")); sheet = Image.new("RGB", (a.size * a.frames, a.size * rows))
    for k, t in enumerate(tiles):
        sheet.paste(Image.open(t), ((k % a.frames) * a.size, (k // a.frames) * a.size)); os.remove(t)
    sheet.save(a.out); print("SHEET", a.out)
except ImportError:
    print("TILES", tiles)
