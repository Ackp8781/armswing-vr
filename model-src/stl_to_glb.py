# Turns the STL parts from Claude 3D Builds into the furry game model.
# blender --background --python stl_to_glb.py -- STL_DIR chimp.glb
# Adds hair strands (solid geometry, so no transparency cost), skin colour and fine normals.
import bpy, sys, os
import numpy as np
from mathutils import kdtree, noise, Vector
stl, out = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
rng = np.random.default_rng(4)
unit = lambda a: a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-9)
MATS = {n: bpy.data.materials.new(n) for n in ('fur','skin','eye')}

def arrays(o):
    m=o.data; m.calc_loop_triangles()
    v=np.empty(len(m.vertices)*3); m.vertices.foreach_get('co',v); v=v.reshape(-1,3)
    n=np.empty(len(m.vertices)*3); m.vertices.foreach_get('normal',n)
    f=np.empty(len(m.loop_triangles)*3,int); m.loop_triangles.foreach_get('vertices',f)
    return v,n.reshape(-1,3),f.reshape(-1,3)
def tree(v):
    k=kdtree.KDTree(len(v))
    for i,p in enumerate(v): k.insert(p,i)
    k.balance(); return k
# Returns the reduced mesh with normals and crease depth taken from the full mesh.
def load(b,budget):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.stl_import(filepath=os.path.join(stl,b+'.stl')); o=bpy.context.selected_objects[0]; bpy.context.view_layer.objects.active=o
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.001); bpy.ops.object.mode_set(mode='OBJECT')
    V,N,F=arrays(o)
    e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); e=np.concatenate([e,e[:,::-1]])
    cnt=np.maximum(np.bincount(e[:,0],minlength=len(V)),1)
    cav=np.bincount(e[:,0],(unit(V[e[:,1]]-V[e[:,0]])*N[e[:,0]]).sum(1),len(V))/cnt
    for _ in range(3): cav=(cav+np.bincount(e[:,0],cav[e[:,1]],len(V))/cnt)/2
    if len(F)>budget:
        d=o.modifiers.new('d','DECIMATE'); d.ratio=budget/len(F); bpy.ops.object.modifier_apply(modifier='d')
    v,n,f=arrays(o); k=tree(V); idx=np.array([k.find(p)[1] for p in v]); bpy.data.objects.remove(o)
    return dict(v=v,n=N[idx],f=f,cav=cav[idx])
def fbm(p,s): return np.array([noise.fractal(Vector(q*s),1.0,2.0,3) for q in p])
def skin(m,tone):
    c=tone(m['v'])*(1+.35*fbm(m['v'],.55)+.18*fbm(m['v'],2.2))[:,None]
    m['c']=np.clip(c*np.clip(1-7*np.maximum(m['cav'],0)+2*np.maximum(-m['cav'],0),.25,1.5)[:,None],.004,1); m['mat']='skin'; return m
def flat(m,c,mat): m['c']=np.tile(np.array(c,float),(len(m['v']),1)); m['mat']=mat; return m
GREY=lambda p: np.clip((52-p[:,2])/30,0,1)*(p[:,1]>4)   # older chimps grey on the lower back
# comb: direction the hair grows. keep: which roots stay. size: strand length factor.
def fur(m,count,length,width,comb,keep=None,size=None,tint=None,pale=False):
    v,n,f=m['v'],m['n'],m['f']; a,b,c=v[f[:,0]],v[f[:,1]],v[f[:,2]]
    w=np.linalg.norm(np.cross(b-a,c-a),axis=1); t=rng.choice(len(f),count,p=w/w.sum())
    r=rng.random((count,2)); r[r.sum(1)>1]=1-r[r.sum(1)>1]; u=np.c_[1-r.sum(1),r]
    p=(v[f[t]]*u[:,:,None]).sum(1); nn=unit((n[f[t]]*u[:,:,None]).sum(1))
    ok=np.ones(count,bool) if keep is None else keep(p,nn); p,nn=p[ok],nn[ok]; k=len(p)
    g=unit(comb(p)); dn=(g*nn).sum(1,keepdims=True); g=unit(g-nn*np.minimum(0,dn-.12)+rng.normal(0,.13,(k,3)))
    L=length*rng.uniform(.65,1.25,k)*(1 if size is None else size(p)); W=width*rng.uniform(.7,1.3,k)
    s=unit(np.cross(nn,g)); L,W=L[:,None],W[:,None]
    root=p-nn*.15; mid=root+g*L*.5+nn*L*.10; tip=root+g*L+nn*L*.06+np.array([0,0,-.1])*L
    V=np.stack([root-s*W/2,root+s*W/2,mid-s*W*.42,mid+s*W*.42,tip],1).reshape(-1,3)
    wn=lambda q:unit(nn+s*q+g*.15); N=np.stack([wn(-.45),wn(.45),wn(-.45),wn(.45),wn(0)],1).reshape(-1,3)
    base=np.array([.42,.36,.31]) if pale else np.array([.050,.036,.027]); shade=rng.lognormal(0,.32,k)[:,None]
    col=base*shade
    if tint is not None: q=tint(p)[:,None]; col=col*(1-q)+np.array([.15,.135,.12])*shade*q
    C=np.stack([col*.18,col*.18,col*.75,col*.75,col*1.35],1).reshape(-1,3)
    i=np.arange(k)[:,None]*5; F=np.concatenate([i+[0,1,3],i+[0,3,2],i+[2,3,4]])
    U=np.tile([[0,0],[1,0],[.04,.5],[.96,.5],[.5,1]],(k,1))+np.repeat(np.c_[rng.integers(1,60,k),np.zeros(k)],5,0)
    return dict(v=V,n=N,f=F,c=C,uv=U,mat='fur')
# to_local maps design millimetres to the Godot axes of that part, in metres.
def build(name,parts,to_local,rot):
    vs,ns,fs,cs,us,ms=[],[],[],[],[],[]; o=0
    for m in parts:
        vs.append(to_local(m['v'])); ns.append(rot(m['n'])); fs.append(m['f']+o); cs.append(m['c']); us.append(m.get('uv',np.zeros((len(m['v']),2))))
        ms.append(np.full(len(m['f']),list(MATS).index(m['mat']))); o+=len(m['v'])
    g=lambda a:np.c_[a[:,0],-a[:,2],a[:,1]]                # Godot axes to Blender axes
    v,n,f,c,uv,mi=g(np.concatenate(vs)),g(np.concatenate(ns)),np.concatenate(fs),np.concatenate(cs),np.concatenate(us),np.concatenate(ms)
    me=bpy.data.meshes.new(name); me.from_pydata(v.tolist(),[],f.tolist())
    for x in MATS.values(): me.materials.append(x)
    me.polygons.foreach_set('material_index',mi); me.polygons.foreach_set('use_smooth',np.ones(len(f),bool))
    a=me.color_attributes.new('Col','FLOAT_COLOR','POINT'); a.data.foreach_set('color',np.c_[c,np.ones(len(c))].ravel()); me.color_attributes.active_color=a
    li=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',li)
    me.uv_layers.new(name='UV').data.foreach_set('uv',uv[li].ravel())
    me.normals_split_custom_set_from_vertices(unit(n).tolist())
    ob=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(ob); print('PART',name,len(f)); return len(f)
def about(pivot):                                          # design axes (front -Y, up Z) to Godot (front +Z, up Y)
    p=np.array(pivot,float); r=lambda a:np.c_[a[:,0],a[:,2],-a[:,1]]
    return (lambda v:r(v-p)*.01),r
def along(A,B):                                            # limb axis on +Y, elbow side on +Z
    A,B=np.array(A,float),np.array(B,float); y=unit(B-A); z=np.array([0,1.,0]); z=unit(z-y*z.dot(y)); x=np.cross(y,z); R=np.stack([x,y,z],1)
    return (lambda v:(v-A)@R*.01),(lambda n:n@R)
def turned(pivot):                                         # hands: fingers toward Godot -Z
    p=np.array(pivot,float); r=lambda a:np.c_[-a[:,0],a[:,2],a[:,1]]
    return (lambda v:r(v-p)*.01),r

UNDER=(.010,.0075,.006); down=lambda p:np.tile([0,0,-1.],(len(p),1)); NECK=(0,3,73); total=0
torso=flat(load('torso',2600),UNDER,'fur')
total+=build('Body',[torso,fur(torso,8500,5.2,.62,lambda p:np.c_[p[:,0]*.018,np.where(p[:,1]>3,.12,-.05),-np.ones(len(p))],tint=GREY)],*about(NECK))
face=load('face',9000); ears=load('ears',3200); skull=flat(load('skull',2600),UNDER,'fur')
def tone(p):
    dark,mid=np.array([.075,.045,.033]),np.array([.25,.150,.108])
    q=np.clip((85.5-p[:,2])/5,0,1)*np.clip((-6-p[:,1])/4,0,1); return dark+(mid-dark)*q[:,None]
skin(face,tone); skin(ears,lambda p:np.tile([.17,.098,.070],(len(p),1)))
kf,ke=tree(face['v']),tree(ears['v']); dist=lambda k,p:np.array([k.find(q)[2] for q in p])
hair_face=lambda p:np.c_[np.sign(p[:,0])*.30,.75*np.ones(len(p)),-.15-.09*np.maximum(0,92-p[:,2])]
head=[skull,face,ears,flat(load('eyes',900),(.022,.011,.007),'eye'),flat(load('irises',500),(.10,.034,.009),'eye'),flat(load('pupils',300),(.001,.001,.001),'eye'),
  fur(skull,8000,3.4,.42,hair_face,lambda p,n:(dist(kf,p)>.15)&(dist(ke,p)>.5),lambda p:np.clip(dist(kf,p)/3,.5,1)),
  fur(face,1500,1.5,.13,lambda p:np.c_[p[:,0]*.1,np.full(len(p),.25),-np.ones(len(p))],lambda p,n:(p[:,2]<76.6)&(p[:,1]>-12)&(n[:,2]<.2),pale=True)]
total+=build('Head',head,*about(NECK))
for s,sx,n in (('pos',1,'L'),('neg',-1,'R')):
    A,E,Wr=(sx*19.5,2.5,66),(sx*26,6.5,39),(sx*25,4,7.2)
    u=flat(load(s+'_upper_arm',1200),UNDER,'fur'); total+=build('Upper'+n,[u,fur(u,3600,4.6,.5,down)],*along(A,E))
    r=flat(load(s+'_forearm',1100),UNDER,'fur'); total+=build('Fore'+n,[r,fur(r,4200,4.0,.36,down,size=lambda p:np.clip((p[:,2]+6)/22,.5,1))],*along(E,Wr))
    h=skin(load(s+'_hand',7000),lambda p:np.tile([.085,.052,.039],(len(p),1)))
    na=flat(load(s+'_nails',700),(.055,.036,.028),'skin')
    total+=build('Hand'+n,[h,na,fur(h,2600,2.3,.16,lambda p:np.tile([0,-1.,-.25],(len(p),1)),lambda p,q:(p[:,1]>-4.5)&(q[:,2]>-.1)&(rng.random(len(p))<np.clip((p[:,1]+4.5)/5,0,1)),lambda p:np.clip((p[:,1]+6)/7,.4,1))],*turned((sx*25,-5,2.5)))
print('TOTAL',total)
bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_yup=True,export_vertex_color='ACTIVE',export_all_vertex_colors=False)
