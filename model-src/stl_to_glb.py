# Turns the STL parts from Claude 3D Builds into coloured game models.
# blender --background --python stl_to_glb.py -- STL_DIR monkey.glb player.glb preview.png
import bpy, bmesh, sys, os
from mathutils import Matrix, Vector
stl, out_npc, out_player, pic = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
def srgb(h):
    c=[int(h[i:i+2],16)/255 for i in (1,3,5)]
    return [(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in c]+[1]
M={}
for n,h,r in [('fur','#e2962f',.95),('cream','#f8e3ba',.95),('skin','#79aec4',.7),('paw','#46647c',.75),('ink','#1d2430',.15),('white','#fbfaf4',.25),('scarf','#d9483b',.9)]:
    mt=bpy.data.materials.new(n); mt.use_nodes=True; b=mt.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=srgb(h); b.inputs['Roughness'].default_value=r; M[n]=mt
# body name: material, triangle budget
B={'torso':('fur',1800),'head_fur':('fur',2600),'mane':('cream',2200),'face_skin':('skin',1200),'ears':('skin',900),'muzzle':('cream',800),'eyes':('white',500),
 'pupils':('ink',600),'glints':('white',120),'belly':('cream',500),'tail':('fur',900),'tail_tip':('cream',400),'scarf':('scarf',1300)}
for s in ('pos','neg'): B.update({s+'_arm_fur':('fur',1900),s+'_hand':('paw',1900),s+'_leg_fur':('fur',800),s+'_foot':('paw',1100)})
S=.01
def load(b):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.stl_import(filepath=os.path.join(stl,b+'.stl')); o=bpy.context.selected_objects[0]
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.001); bpy.ops.object.mode_set(mode='OBJECT')
    mat,n=B[b]; t=sum(len(p.vertices)-2 for p in o.data.polygons)
    if t>n:
        d=o.modifiers.new('d','DECIMATE'); d.ratio=n/t; bpy.ops.object.modifier_apply(modifier='d')
    o.data.materials.clear(); o.data.materials.append(M[mat]); bpy.ops.object.shade_smooth_by_angle(angle=1.1)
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
    bpy.context.view_layer.update(); bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=f,use_selection=True,export_format='GLB',export_yup=True)
tris=lambda os_:sum(len(p.vertices)-2 for o in os_ for p in o.data.polygons)
# The monkey faces -Y, so its +X side is its left.
def limbs():
    return [join('Tail',[load('tail'),load('tail_tip')],(0,13,45)),
      join('LegL',[load('pos_leg_fur'),load('pos_foot')],(11,1,40)),join('LegR',[load('neg_leg_fur'),load('neg_foot')],(-11,1,40))]
npc=[join('Body',[load(b) for b in ('torso','belly','scarf')],(0,0,0)),
     join('Head',[load(b) for b in ('head_fur','mane','face_skin','ears','muzzle','eyes','pupils','glints')],(0,0,86)),
     join('ArmL',[load('pos_arm_fur'),load('pos_hand')],(21,1,70)),join('ArmR',[load('neg_arm_fur'),load('neg_hand')],(-21,1,70))]+limbs()
export(npc,out_npc); print('MONKEY TRIS',tris(npc))
# Player: hands with a shaggy wrist, a stretchable arm, and a body with no head.
hands=[]
for s,sx,n in (('pos',1,'HandL'),('neg',-1,'HandR')):
    arm=load(s+'_arm_fur')
    bm=bmesh.new(); bm.from_mesh(arm.data)
    cut=bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,44),plane_no=(0,0,1),clear_outer=True)
    # keep only the largest piece: the cut leaves loose tips of the elbow tuft
    left=set(bm.verts); parts=[]
    while left:
        todo=[left.pop()]; seen=set(todo)
        while todo:
            for e in todo.pop().link_edges:
                for v in e.verts:
                    if v in left: left.discard(v); seen.add(v); todo.append(v)
        parts.append(seen)
    parts.sort(key=len); bmesh.ops.delete(bm,geom=[v for p in parts[:-1] for v in p],context='VERTS')
    bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary]); bm.to_mesh(arm.data); bm.free()
    h=join(n,[arm,load(s+'_hand')],(sx*35.5,0,22))
    # hanging hand (fingers -Z, thumb -Y) to palm down, fingers forward (+Y here, -Z in Godot)
    h.data.transform(Matrix(((0,-sx,0),(0,0,-1),(sx,0,0))).to_4x4()@Matrix.Scale(.6,4))
    h.matrix_world=Matrix.Identity(4); hands.append(h)
pb=join('PlayerBody',[load(b) for b in ('torso','belly','scarf','tail','tail_tip','pos_leg_fur','pos_foot','neg_leg_fur','neg_foot')],(0,0,84))
pb.matrix_world=Matrix.Identity(4)
player=hands+[pb]; export(player,out_player); print('PLAYER TRIS',tris(player))
for h in hands: bpy.context.view_layer.update(); print('HAND',h.name,[round(x,3) for x in h.dimensions])
pb.location=(3,0,.84)
sc=bpy.context.scene
for i,h in enumerate(hands): h.location=(1.0+.55*i,-.2,.6); h.scale=(1.7,)*3; h.rotation_euler=(1.0,0,0)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.68,.8,1)
sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sun.data.energy=3; sun.rotation_euler=(.8,.2,.5); sc.collection.objects.link(sun)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); cam.data.type='ORTHO'; cam.data.ortho_scale=2.9; cam.location=(1.6,-5,2.2); sc.collection.objects.link(cam); sc.camera=cam
cam.rotation_euler=(Vector((.55,0,.72))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=1200; sc.render.resolution_y=800; sc.render.filepath=pic; bpy.ops.render.render(write_still=True)
