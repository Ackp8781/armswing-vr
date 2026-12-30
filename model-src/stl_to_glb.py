# Turns the STL parts from Claude 3D Builds into the low-poly game model.
# blender --background --python stl_to_glb.py -- STL_DIR ape.glb
# Every facet is flat shaded and gets its own slight colour shift.
import bpy, bmesh, sys, os, random
import numpy as np
from mathutils import Matrix, Vector
stl, out = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(3)
lin=lambda h:[(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in (int(h[i:i+2],16)/255 for i in (1,3,5))]
FUR,SKIN=map(lin,('#7a4a2c','#e6bd92'))
def facets(b,colour,shift):
    before=set(bpy.data.objects); bpy.ops.wm.stl_import(filepath=os.path.join(stl,b+'.stl')); o=(set(bpy.data.objects)-before).pop()
    bm=bmesh.new(); bm.from_mesh(o.data); bpy.data.objects.remove(o)
    bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.002)
    # slightly twisted walls come out as many slivers: merge them back into facets
    bmesh.ops.dissolve_limit(bm,angle_limit=.09,verts=bm.verts,edges=bm.edges)
    bmesh.ops.triangulate(bm,faces=bm.faces)
    fs=[]
    for f in bm.faces: fs.append(([v.co.copy() for v in f.verts],f.normal.copy(),colour,shift))
    bm.free(); return fs
def build(name,parts,to_local,uv=None):
    V,F,C=[],[],[]; tint={}
    for fs in parts:
        for vs,n,c,shift in fs:
            key=tuple(round(x,1) for x in n)+(round(vs[0].dot(n)),)      # one tint per facet, not per triangle
            k=tint.setdefault(key,1+random.uniform(-shift,shift)); i=len(V)
            V+=[to_local(v) for v in vs]; F.append((i,i+1,i+2)); C+=[[min(1,x*k) for x in c]+[1]]*3
    me=bpy.data.meshes.new(name); me.from_pydata([(v.x,-v.z,v.y) for v in V],[],F)   # Godot axes to Blender axes
    a=me.color_attributes.new('Col','FLOAT_COLOR','POINT'); a.data.foreach_set('color',np.array(C).ravel()); me.color_attributes.active_color=a
    if uv:
        q=[uv(v) for fs in parts for f in fs for v in f[0]]; me.uv_layers.new(name='UV').data.foreach_set('uv',np.array(q).ravel())
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(name,me)); print('PART',name,len(F)); return len(F)
def about(p): p=Vector(p); return lambda v:Vector((v.x-p.x,v.z-p.z,-(v.y-p.y)))*.01      # front +Z, up Y
def turned(p): p=Vector(p); return lambda v:Vector((-(v.x-p.x),v.z-p.z,v.y-p.y))*.01     # fingers toward -Z
def along(A,B):                                                                         # limb on +Y, elbow side +Z
    A,B=Vector(A),Vector(B); y=(B-A).normalized(); z=Vector((0,1,0)); z=(z-y*z.dot(y)).normalized(); x=y.cross(z)
    return lambda v:Vector(((v-A).dot(x),(v-A).dot(y),(v-A).dot(z)))*.01
NECK=(0,3,73); n=build('Body',[facets('torso',FUR,.10)],about(NECK))
n+=build('Head',[facets('skull',FUR,.10),facets('ears',FUR,.06),facets('inner_ears',SKIN,.03)],about(NECK))
# The face is its own node, painted with face.png: 17 mm wide and 18 mm high around z = 87
n+=build('Face',[facets('face',(1,1,1),0)],about(NECK),lambda v:((v.x+8.5)/17,(v.z-78)/18))
for s,sx,k in (('pos',1,'L'),('neg',-1,'R')):
    A,E,W=(sx*19.5,2.5,66),(sx*26,6.5,39),(sx*25,4,7.2)
    n+=build('Upper'+k,[facets(s+'_upper_arm',FUR,.10)],along(A,E)); n+=build('Fore'+k,[facets(s+'_forearm',FUR,.10)],along(E,W))
    n+=build('Hand'+k,[facets(s+'_hand',SKIN,.06)],turned((sx*25,-5,2.5)))
print('TOTAL',n)
bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_yup=True,export_vertex_color='ACTIVE',export_active_vertex_color_when_no_material=True)
