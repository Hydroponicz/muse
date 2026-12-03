# Side-view render of a weapon scaled to real length with a 5 cm (rifle) or 1 cm (pistol) grid, for picking cut boxes/markers for prepare_weapon.py.
#   blender -b -P tools/blender/render_weapon_grid.py -- weapon.glb LENGTH_M out.png  (thick line every 5 steps; image centre = bbox centre)
import bpy, sys, mathutils
a=sys.argv[sys.argv.index('--')+1:]; f,L,out=a[0],float(a[1]),a[2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f)
ms=[o for o in bpy.data.objects if o.type=='MESH']
bpy.context.view_layer.objects.active=ms[0]
for o in ms: o.select_set(True)
if len(ms)>1: bpy.ops.object.join()
o=bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
vs=[v.co for v in o.data.vertices]; mn=[min(v[i] for v in vs) for i in range(3)]; mx=[max(v[i] for v in vs) for i in range(3)]
s=L/(mx[0]-mn[0]); c=[(mn[i]+mx[i])/2 for i in range(3)]
for v in o.data.vertices: v.co=(v.co-mathutils.Vector(c))*s
print("SIZE",[round((mx[i]-mn[i])*s,3) for i in range(3)])
sc=bpy.context.scene; sc.render.engine="BLENDER_WORKBENCH"; sc.render.resolution_x=1600; sc.render.resolution_y=int(1600*0.6)
sc.display.shading.light="STUDIO"; sc.display.shading.color_type="SINGLE"
cd=bpy.data.cameras.new("c"); cd.type="ORTHO"; cd.ortho_scale=L*1.1
cam=bpy.data.objects.new("c",cd); sc.collection.objects.link(cam); sc.camera=cam
cam.location=(0,-3,0); cam.rotation_euler=(1.5708,0,0)
# grid: thin cubes every 5 cm
import bmesh
step=0.05 if L>0.4 else 0.01
n=int(L*0.6/step)+1
for i in range(-n,n+1):
    for vert in (True,False):
        bpy.ops.mesh.primitive_cube_add(size=1,location=(i*step if vert else 0,0.3,0 if vert else i*step))
        g=bpy.context.object; w=0.0012 if i%5 else 0.003
        g.scale=(w,0.001,L*2) if vert else (L*2,0.001,w)
sc.render.filepath=out; bpy.ops.render.render(write_still=True)
print("SCALE px/m",1600/(L*1.1),"step",step)
