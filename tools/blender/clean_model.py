"""
Muse asset pipeline: clean a generated (e.g. meshy.ai) model for Godot.

Run headless:
    blender -b -P tools/blender/clean_model.py -- --input raw.glb --output clean.glb

Safe on rigged + textured models: it only deletes broken geometry and fixes
normals/shading, so skin weights, bones, UVs and textures are preserved and
the model does NOT need re-rigging. (It never remeshes or decimates.)

Steps
  1. Merge duplicate vertices (tiny distance only).
  2. Remove degenerate faces/edges (zero area / zero length).
  3. Remove "slivers": long, needle-thin triangles (e.g. a spike hanging off the chin).
  4. Remove tiny floating islands (stray fragments), never large parts.
  5. Remove loose vertices/edges.
  6. Recalculate normals outward, smooth shading with auto-smooth.
  7. Optionally scale to a target height; put feet on the ground, centred.
  8. Export GLB for Godot + a JSON report of everything that changed.

Options (after "--")
  --input PATH            source .glb/.gltf/.fbx/.obj
  --output PATH           cleaned .glb
  --height METRES         scale so the model is this tall (e.g. 1.8); default: keep
  --sliver-thinness F     area / longest_edge^2 below this = sliver (default 0.004)
  --sliver-min-length F   ...and longest edge at least this fraction of model height (default 0.04)
  --island-max-faces N    islands with at most this many faces may be removed (default 40)
  --island-max-size F     ...and only if smaller than this fraction of model height (default 0.03)
  --merge-distance F      metres (default 0.00005)
  --smooth-angle DEG      auto-smooth angle (default 60)
  --report PATH           JSON report path (default: <output>.report.json)
"""
import argparse
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Clean a model for Godot")
    p.add_argument("--input", required=True)
    p.add_argument("--output", required=True)
    p.add_argument("--height", type=float, default=None)
    p.add_argument("--sliver-thinness", type=float, default=0.004)
    p.add_argument("--sliver-min-length", type=float, default=0.04)
    p.add_argument("--island-max-faces", type=int, default=40)
    p.add_argument("--island-max-size", type=float, default=0.03)
    p.add_argument("--merge-distance", type=float, default=0.00005)
    p.add_argument("--smooth-angle", type=float, default=60.0)
    p.add_argument("--report", default=None)
    return p.parse_args(argv)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_model(path):
    ext = os.path.splitext(path)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)
    else:
        raise SystemExit(f"Unsupported format: {ext}")


def remove_bone_display_shapes():
    """The glTF importer adds display-only meshes (e.g. 'Icosphere') for bone
    shapes; they are not part of the model and must not be exported."""
    shapes = set()
    for arm in (o for o in bpy.context.scene.objects if o.type == "ARMATURE"):
        for pb in arm.pose.bones:
            if pb.custom_shape:
                shapes.add(pb.custom_shape)
                pb.custom_shape = None
    for obj in shapes:
        bpy.data.objects.remove(obj, do_unlink=True)


def world_bounds(objects):
    lo = Vector((math.inf,) * 3)
    hi = Vector((-math.inf,) * 3)
    for obj in objects:
        for corner in obj.bound_box:
            w = obj.matrix_world @ Vector(corner)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return lo, hi


def islands(bm):
    """Connected groups of faces."""
    seen = set()
    groups = []
    for start in bm.faces:
        if start.index in seen:
            continue
        stack = [start]
        group = []
        seen.add(start.index)
        while stack:
            f = stack.pop()
            group.append(f)
            for e in f.edges:
                for other in e.link_faces:
                    if other.index not in seen:
                        seen.add(other.index)
                        stack.append(other)
        groups.append(group)
    return groups


def clean_mesh(obj, args, model_height, report):
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    stats = {
        "object": obj.name,
        "skinned": any(m.type == "ARMATURE" for m in obj.modifiers) or obj.parent_type == "ARMATURE",
        "vertex_groups": len(obj.vertex_groups),
        "before": {"verts": len(bm.verts), "faces": len(bm.faces)},
    }

    # 1. merge duplicates (UVs live per face-corner, so texture seams survive)
    count = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=args.merge_distance)
    stats["merged_vertices"] = count - len(bm.verts)

    # 2. degenerate geometry
    bmesh.ops.dissolve_degenerate(bm, dist=args.merge_distance, edges=bm.edges)

    # 3. slivers (local space; scale by object scale for length check)
    scale = max(obj.matrix_world.to_scale())
    min_len = args.sliver_min_length * model_height
    slivers = []
    for f in bm.faces:
        longest = max(e.calc_length() for e in f.edges) * scale
        if longest < min_len:
            continue
        area = f.calc_area() * scale * scale
        if area / (longest * longest) < args.sliver_thinness:
            slivers.append(f)
    if slivers:
        bmesh.ops.delete(bm, geom=slivers, context="FACES")
    stats["slivers_removed"] = len(slivers)

    # 4. tiny floating islands
    bm.faces.ensure_lookup_table()
    bm.faces.index_update()
    removed_islands = []
    groups = islands(bm)
    if len(groups) > 1:
        largest = max(len(g) for g in groups)
        for g in groups:
            if len(g) == largest or len(g) > args.island_max_faces:
                continue
            pts = [obj.matrix_world @ v.co for f in g for v in f.verts]
            size = max((max(p[i] for p in pts) - min(p[i] for p in pts)) for i in range(3))
            if size < args.island_max_size * model_height:
                removed_islands.append(g)
        for g in removed_islands:
            bmesh.ops.delete(bm, geom=g, context="FACES")
    stats["islands_total"] = len(groups)
    stats["islands_removed"] = len(removed_islands)

    # 5. loose geometry
    loose_edges = [e for e in bm.edges if not e.link_faces]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
    loose_verts = [v for v in bm.verts if not v.link_edges]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")
    stats["loose_removed"] = len(loose_edges) + len(loose_verts)

    # 6. normals
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    stats["after"] = {"verts": len(bm.verts), "faces": len(bm.faces)}
    bm.to_mesh(me)
    bm.free()

    for poly in me.polygons:
        poly.use_smooth = True
    if hasattr(me, "use_auto_smooth"):  # Blender < 4.1
        me.use_auto_smooth = True
        me.auto_smooth_angle = math.radians(args.smooth_angle)
    else:  # Blender 4.1+
        with bpy.context.temp_override(active_object=obj, selected_objects=[obj], object=obj):
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(args.smooth_angle))
    me.update()
    report["meshes"].append(stats)


def normalise_placement(args, report):
    roots = [o for o in bpy.context.scene.objects if o.parent is None]
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    lo, hi = world_bounds(meshes)
    height = hi.z - lo.z
    report["height_before"] = round(height, 4)

    factor = 1.0
    if args.height and height > 0 and abs(height - args.height) / args.height > 0.01:
        factor = args.height / height
        for r in roots:
            r.scale *= factor
            r.location *= factor
        bpy.context.view_layer.update()
        lo, hi = world_bounds(meshes)

    # Feet on the ground (Blender Z up), centred on X/Y.
    offset = Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    for r in roots:
        r.location += offset
    bpy.context.view_layer.update()
    lo, hi = world_bounds(meshes)
    report["scale_factor"] = round(factor, 5)
    report["height_after"] = round(hi.z - lo.z, 4)


def main():
    args = parse_args()
    report = {"input": args.input, "output": args.output, "meshes": []}

    reset_scene()
    import_model(args.input)
    remove_bone_display_shapes()

    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        raise SystemExit("No meshes found in input")
    armatures = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    report["armatures"] = [{"name": a.name, "bones": len(a.data.bones)} for a in armatures]
    report["animations"] = [a.name for a in bpy.data.actions]

    lo, hi = world_bounds(meshes)
    model_height = max(hi.z - lo.z, 1e-6)
    for obj in meshes:
        clean_mesh(obj, args, model_height, report)

    normalise_placement(args, report)

    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=args.output,
        export_format="GLB",
        export_skins=True,
        export_animations=True,
        export_morph=True,
        export_normals=True,
        export_texcoords=True,
        export_materials="EXPORT",
        export_yup=True,
    )

    report_path = args.report or os.path.splitext(args.output)[0] + ".report.json"
    with open(report_path, "w") as f:
        json.dump(report, f, indent=2)
    print("CLEAN_MODEL_REPORT " + json.dumps(report))


if __name__ == "__main__":
    main()
