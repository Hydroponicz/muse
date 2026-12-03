"""
Prepares a meshy weapon for the game: real-world size, game orientation, parts cut off
as separate objects (magazine, optic...), and named attachment points (empties).

    blender -b -P tools/blender/prepare_weapon.py -- --input rifle_raw.glb --output rifle.glb \
        --length 0.85 --cut Magazine:-0.10:0.016:-1:-0.025 --cut Optic:-0.075:0.022:0.104:1 \
        --marker Muzzle:-0.425:0.073 --marker GripR:0.117:-0.047 --origin GripR

Coordinates are a SIDE VIEW in metres after scaling: x along the weapon (muzzle at -x, as
meshy outputs it), z up, origin at the bounding-box centre. Pick them from a grid render
(`render_weapon_grid.py`). A cut takes every face whose centre lies in the box
NAME:xmin:xmax:zmin:zmax. Output: muzzle points along Godot -Z (forward), top along +Y,
origin at the --origin marker (the right-hand grip, so the weapon sits in the hand).
--mag-body NAME:x:z:dirx:dirz:length:depth:width adds a simple box (e.g. the pistol
magazine hidden inside the grip) to the cut part NAME, from point (x,z) along (dirx,dirz).
"""
import argparse, math, sys
import bpy, bmesh
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
p = argparse.ArgumentParser()
p.add_argument("--input", required=True); p.add_argument("--output", required=True)
p.add_argument("--length", type=float, required=True)
p.add_argument("--cut", action="append", default=[])
p.add_argument("--marker", action="append", default=[])
p.add_argument("--mag-body", action="append", default=[])
p.add_argument("--origin", default=None)
p.add_argument("--name", default="Weapon")
a = p.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.input)
for o in list(bpy.data.objects):
    if o.type != "MESH": bpy.data.objects.remove(o, do_unlink=True)
meshes = [o for o in bpy.data.objects]
bpy.context.view_layer.objects.active = meshes[0]
for o in meshes: o.select_set(True)
if len(meshes) > 1: bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.name = a.name
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# scale + centre (side-view frame)
vs = [v.co for v in body.data.vertices]
mn = Vector([min(v[i] for v in vs) for i in range(3)]); mx = Vector([max(v[i] for v in vs) for i in range(3)])
s = a.length / (mx.x - mn.x); c = (mn + mx) / 2
for v in body.data.vertices: v.co = (v.co - c) * s
print("SIZE_M", [round((mx[i] - mn[i]) * s, 3) for i in range(3)])

def fl(parts): return [float(x) for x in parts]

# cuts
parts = {}
for spec in a.cut:
    name, x0, x1, z0, z1 = spec.split(":"); x0, x1, z0, z1 = fl([x0, x1, z0, z1])
    bpy.ops.object.select_all(action="DESELECT"); body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bm = bmesh.new(); bm.from_mesh(body.data)
    n = 0
    for f in bm.faces:
        ce = f.calc_center_median()
        f.select = x0 <= ce.x <= x1 and z0 <= ce.z <= z1; n += f.select
    bm.to_mesh(body.data); bm.free()
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.separate(type="SELECTED"); bpy.ops.object.mode_set(mode="OBJECT")
    part = next(o for o in bpy.context.selected_objects if o != body)
    part.name = name; parts[name] = part
    print("CUT", name, n, "faces")

# simple box bodies (hidden magazine body inside a pistol grip)
for spec in a.mag_body:
    name, x, z, dx, dz, length, depth, width = spec.split(":"); x, z, dx, dz, length, depth, width = fl([x, z, dx, dz, length, depth, width])
    d = Vector((dx, 0, dz)).normalized(); side = Vector((d.z, 0, -d.x))
    bm = bmesh.new()
    base = Vector((x, 0, z))
    pts = []
    for along in (0, length):
        for sd in (-depth / 2, depth / 2):
            for w in (-width / 2, width / 2):
                pts.append(bm.verts.new(base + d * along + side * sd + Vector((0, w, 0))))
    import itertools
    bmesh.ops.convex_hull(bm, input=pts)
    me = bpy.data.meshes.new(name + "_body"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name + "_body", me); bpy.context.scene.collection.objects.link(ob)
    if body.data.materials: me.materials.append(body.data.materials[0])
    target = parts.get(name)
    if target:
        bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); target.select_set(True)
        bpy.context.view_layer.objects.active = target; bpy.ops.object.join()
    else:
        ob.name = name; parts[name] = ob

# markers
markers = {}
for spec in a.marker:
    name, x, z = spec.split(":"); markers[name] = Vector((float(x), 0, float(z)))
origin = markers.get(a.origin, Vector()) if a.origin else Vector()

# side frame -> game frame: muzzle (-x) to Blender +Y (= Godot -Z), then origin at --origin
rot = Matrix.Rotation(math.radians(-90), 4, "Z")
xf = rot @ Matrix.Translation(-origin)
for ob in [body] + list(parts.values()):
    ob.data.transform(xf); ob.data.update()
for name, pos in markers.items():
    e = bpy.data.objects.new(name, None); e.empty_display_size = 0.02
    e.location = xf @ pos; bpy.context.scene.collection.objects.link(e)
    print("MARKER", name, [round(x, 4) for x in e.location])
for name, ob in parts.items():
    # parts keep the weapon origin, so they sit in place when parented to the weapon node
    print("PART", name, len(ob.data.vertices), "verts")

bpy.ops.export_scene.gltf(filepath=a.output, export_format="GLB", use_selection=False, export_apply=True)
print("WROTE", a.output)
