"""
Mirror an animation-only clip left <-> right (e.g. make a right strafe from a left one).
Uses Blender's flipped pose paste, which swaps Left*/Right* bones and mirrors the motion.
    blender -b -P tools/blender/mirror_animation.py -- --input strafe_left.glb --output strafe_right.glb --name strafe_right
"""
import argparse, sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
p = argparse.ArgumentParser()
p.add_argument("--input", required=True); p.add_argument("--output", required=True); p.add_argument("--name", required=True)
a = p.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.input)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
src = arm.animation_data.action
frames = sorted({k.co[0] for fc in src.fcurves for k in fc.keyframe_points})
scene = bpy.context.scene
bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode="POSE")

captured = []
for f in frames:
    arm.animation_data.action = src
    scene.frame_set(int(f), subframe=f - int(f))
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.copy()
    arm.animation_data.action = None
    bpy.ops.pose.paste(flipped=True)
    captured.append({pb.name: (pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy()) for pb in arm.pose.bones})

dst = bpy.data.actions.new(a.name)
arm.animation_data.action = dst
for f, pose in zip(frames, captured):
    for name, (loc, rot, scl) in pose.items():
        pb = arm.pose.bones[name]
        pb.location, pb.rotation_quaternion, pb.scale = loc, rot, scl
        pb.keyframe_insert("location", frame=f)
        pb.keyframe_insert("rotation_quaternion", frame=f)
        pb.keyframe_insert("scale", frame=f)
bpy.data.actions.remove(src)
bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.export_scene.gltf(filepath=a.output, export_format="GLB", export_skins=True, export_animations=True, export_materials="NONE", export_yup=True)
print("MIRRORED", a.output, len(frames), "frames")
