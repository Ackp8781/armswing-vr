import bpy, sys, os
from mathutils import Matrix, Vector
stl, out_glb, out_hand, pic = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
def srgb(h):
    c=[int(h[i:i+2],16)/255 for i in (1,3,5)]
    return [(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in c]+[1]
M={}
for n,h,r,m,e in [('shell','#f3e8d2',.38,0,0),('trim','#f0703a',.42,0,0),('dark','#3a4657',.7,0,0),('glow','#59f0cf',.4,0,2.0),('glass','#141c2b',.08,.3,0),('scarf','#1f8f8a',.9,0,0)]:
    mt=bpy.data.materials.new(n); mt.use_nodes=True; b=mt.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=srgb(h); b.inputs['Roughness'].default_value=r; b.inputs['Metallic'].default_value=m
    if e: b.inputs['Emission Color'].default_value=srgb(h); b.inputs['Emission Strength'].default_value=e
    M[n]=mt
# body name: material, triangle budget
B={'torso':('shell',1600),'head_shell':('shell',2600),'visor':('glass',900),'face':('glow',500),'head_trim':('trim',1600),'antenna_tip':('glow',120),
 'body_trim':('trim',1400),'chest_light':('glow',200),'joints':('dark',1500),'boots':('shell',1400),'soles':('trim',600),'scarf':('scarf',1500)}
for s in ('left','right'): B.update({s+'_arm_dark':('dark',2200),s+'_cuff':('shell',700),s+'_arm_trim':('trim',700)})
G={'Body':((0,0,0),['torso','body_trim','chest_light','joints','boots','soles','scarf']),
   'Head':((0,0,86),['head_shell','visor','face','head_trim','antenna_tip']),
   'ArmL':((-26,0,69),['left_arm_dark','left_cuff','left_arm_trim']),'ArmR':((26,0,69),['right_arm_dark','right_cuff','right_arm_trim'])}
S=.01
def load(b):
    bpy.ops.wm.stl_import(filepath=os.path.join(stl,b+'.stl')); o=bpy.context.selected_objects[0]
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.001); bpy.ops.object.mode_set(mode='OBJECT')
    mat,n=B[b]; t=sum(len(p.vertices)-2 for p in o.data.polygons)
    if t>n:
        d=o.modifiers.new('d','DECIMATE'); d.ratio=n/t; bpy.ops.object.modifier_apply(modifier='d')
    o.data.materials.clear(); o.data.materials.append(M[mat]); bpy.ops.object.shade_smooth_by_angle(angle=.9)
    return o
def join(name,objs,pivot):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    if len(objs)>1: bpy.ops.object.join()
    o=bpy.context.view_layer.objects.active; o.name=o.data.name=name
    o.data.transform(Matrix.Scale(S,4)@Matrix.Translation(-Vector(pivot))); o.matrix_world=Matrix.Translation(Vector(pivot)*S)
    return o
def export(objs,f):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=f,use_selection=True,export_format='GLB',export_yup=True)
bots=[join(n,[load(b) for b in bs],p) for n,(p,bs) in G.items()]
export(bots,out_glb)
print('ROBOT TRIS',sum(len(p.vertices)-2 for o in bots for p in o.data.polygons), [tuple(round(x,2) for x in o.dimensions) for o in bots])
# Player hands: the same glove and cuff without the upper arm. Fingers point forward, origin in the palm.
hands=[]
import bmesh
for s,sx in (('left',-1),('right',1)):
    parts=[load(s+'_arm_dark'),load(s+'_cuff'),load(s+'_arm_trim')]
    for o,top in ((parts[0],41),(parts[2],50)):   # drop upper arm and shoulder; the cuff hides the cut
        bm=bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.z>top],context='VERTS'); bm.to_mesh(o.data); bm.free()
    # the robot faces -Y, so its +X side is its left
    h=join('HandL' if sx>0 else 'HandR',parts,(sx*35.5,0,24))
    # hanging hand (-Z fingers, thumb -Y) to a palm-down hand that points forward (+Y in Blender, -Z in Godot)
    h.data.transform(Matrix(((0,-sx,0),(0,0,-1),(sx*1,0,0))).to_4x4()@Matrix.Scale(.6,4))
    h.matrix_world=Matrix.Identity(4); hands.append(h)
for h in hands: print('HAND',h.name,[round(x,3) for x in h.dimensions],'det',)
export(hands,out_hand)
# preview
sc=bpy.context.scene
for i,h in enumerate(hands): h.location=(1.0+.55*i,-.2,.6); h.scale=(1.6,)*3; h.rotation_euler=(1.0,0,0)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.68,.8,1)
sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sun.data.energy=3; sun.rotation_euler=(.8,.2,.5); sc.collection.objects.link(sun)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); cam.data.type='ORTHO'; cam.data.ortho_scale=2.9; cam.location=(1.6,-5,2.2); sc.collection.objects.link(cam); sc.camera=cam
cam.rotation_euler=(Vector((.55,0,.72))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=1200; sc.render.resolution_y=800; sc.render.filepath=pic; bpy.ops.render.render(write_still=True)
