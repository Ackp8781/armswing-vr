# Turns the STL parts from Claude 3D Builds into the painted low-poly game model.
# blender --background --python stl_to_glb.py -- STL_DIR ape.glb body.png
# Fur and skin are painted by 3D position, in the same style as the face (paint_face.py),
# so there are no seams between texture pieces. Lengths are design millimetres.
import bpy, bmesh, sys, os
import numpy as np
from mathutils import Vector
stl, out, png = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=np.random.default_rng(11); SIZE=2048
c=lambda h:np.array([int(h[i:i+2],16)/255 for i in (0,2,4)])
CREAM,PALE,TAN,BROWN,DARK,SKIN,PAD=map(c,('dcc8a8','efe2ca','a5835f','6b4830','432a1d','d9ab94','b98c68'))
sm=lambda a,b,t:(lambda q:q*q*(3-2*q))(np.clip((t-a)/(b-a),0,1))
def value(u,v):
    g=GRID; i,j=np.floor(u).astype(int),np.floor(v).astype(int); f,h=u-i,v-j; f,h=f*f*(3-2*f),h*h*(3-2*h)
    G=lambda a,b:g[a%256,b%256]; return (G(i,j)*(1-f)+G(i+1,j)*f)*(1-h)+(G(i,j+1)*(1-f)+G(i+1,j+1)*f)*h-.5
GRID=rng.random((256,256))
def mix(im,col,m): return im*(1-m[:,None])+col*m[:,None]
# round: angle about the limb. run: distance along the hair. width: radius, so strands keep one size.
def hair(a,run,k): # k strands per turn, wraps cleanly
    k=int(k); A=(a/(2*np.pi)+.5)
    def ring(n,v): u=A*n; w=sm(.85,1,A); return value(u,v)*(1-w)+value(u-n,v)*w
    return ring(k,run)+.6*ring(k*2.2,run*1.9+40)
# dark fur needs more contrast than pale fur to show its strands
strands=lambda col,h:col*(1+(.26+.42*(1-col.mean(1)))*h)[:,None]
def torso(p,n):
    a=np.arctan2(p[:,0],-(p[:,1]-3)); z=p[:,2]; f=np.abs(a); h=hair(a,z*.17,96)*sm(3,9,np.hypot(p[:,0],p[:,1]-3)); q=h*5
    im=mix(np.tile(BROWN,(len(p),1)),DARK,.85*sm(1.5,2.8,f)); im=mix(im,DARK,.7*(1-sm(22,40,z+q)))
    im=mix(im,TAN,.8*(1-sm(.5,1.15,f+h*.25))*sm(26,38,z+q))                         # belly
    im=mix(im,CREAM,sm(52,64,z+q-13*sm(1.2,2.6,f)+9*(1-sm(.3,1.1,f))))               # shoulders and bib
    im=mix(im,PALE,.5*sm(58,68,z+q)*(1-sm(.6,1.5,f))); return strands(im,h)
def skull(p,n):
    x,z=p[:,0],p[:,2]-86.5; a=np.arctan2(x,z); r=np.hypot(x,z); back=p[:,1]+9.8; h=hair(a,(back+r)*.2,84)
    im=mix(np.tile(DARK,(len(p),1)),BROWN,.75*sm(6,16,back)); low=sm(1.2,2.5,np.abs(a))
    im=mix(im,TAN,(1-sm(.6,3.2+5*low,back+np.maximum(0,r-8.4)*(1.4-.8*low)+h*2))*.9)  # face fur fades into the cap
    im=mix(im,CREAM,low*(1-sm(3,13,back+h*4))*.9); return strands(im,h)*(1-.18*sm(-9,-11.5,z))[:,None]
def ears(p,n):
    d=np.hypot((np.abs(p[:,0])-12.3)/4,(p[:,2]-88.5)/4.4); h=hair(np.arctan2(np.abs(p[:,0])-12.3,p[:,2]-88.5),d*3,26)
    return strands(mix(np.tile(BROWN,(len(p),1)),CREAM,.55*sm(.8,1.05,d+h*.2)),h)
def inner(p,n):
    d=np.hypot((np.abs(p[:,0])-12.7)/2.4,(p[:,2]-88.4)/2.8); im=mix(np.tile(SKIN,(len(p),1)),c('8a5846'),.65*(1-sm(.1,.8,np.hypot((np.abs(p[:,0])-12)/2.2,(p[:,2]-87.8)/2.6))))
    return mix(im,CREAM,.5*sm(.75,1,d))*(1+.12*value(p[:,0]*3+9,p[:,2]*3))[:,None]
def limb(A,B,k,tone):
    A,B=np.array(A,float),np.array(B,float); L=np.linalg.norm(B-A); y=(B-A)/L; zz=np.array([0,1.,0]); zz=zz-y*zz.dot(y); zz/=np.linalg.norm(zz); xx=np.cross(y,zz)
    def f(p,n): q=p-A; l=q@y; a=np.arctan2(q@xx,q@zz); h=hair(a,l*.17,k)*sm(1.5,5,np.hypot(q@xx,q@zz)); return strands(tone(l/L,h,a),h)
    return f
def upper(t,h,a): im=mix(np.tile(CREAM,(len(t),1)),TAN,sm(.18,.5,t+h*.18)); im=mix(im,BROWN,sm(.38,.75,t+h*.2)); return mix(im,DARK,.5*sm(.8,1.1,t+h*.1))
def fore(t,h,a): im=mix(np.tile(BROWN,(len(t),1)),DARK,.5+.4*sm(.1,.7,t+h*.2)); return mix(im,TAN,.35*sm(.86,1.0,t+h*.12))
def hand(sx):
    def f(p,n):
        X,y,z=sx*p[:,0]-36,p[:,1],p[:,2]; top=sm(-.15,.45,n[:,2]); mo=value(p[:,0]*1.1+9,y*1.1+z)+.5*value(p[:,0]*3+5,y*3+z*2)
        im=mix(np.tile(SKIN,(len(p),1)),PAD,.85*top)*(1+.17*mo)[:,None]
        line=lambda d,w:1-sm(w*.3,w,np.abs(d))
        fin=(y<-6.8)&(X>-5.8); im=mix(im,c('e8c4a6'),.45*top*fin*(1-sm(.3,1.0,np.abs(np.abs(X)-3.35))))           # lit middle of each finger
        for yy,w in ((-7.4,.5),(-8.1,.35),(-11.1,.42),(-11.7,.45),(-12.3,.35),(-15.6,.35)): im=mix(im,c('80503e'),.27*line(y-yy+.12*np.abs(np.abs(X)-3.35)+.15*mo,w)*top*(X>-5.8))
        for yy in (-4.2,-4.8): im=mix(im,c('80503e'),.5*line(y-yy+.15*mo,.4)*top*(X<-5.2))
        for xx in (-2.9,0,2.9): im=mix(im,c('8a5846'),.35*line(X-xx+.02*y,.55)*top*sm(-6.5,-4.5,y))               # tendons
        for g in ((lambda:y+1.2+.28*X),(lambda:y+3.8-.18*X),(lambda:X+2.2-.35*(y+2))): im=mix(im,c('9a5f4e'),.28*line(g(),.4)*(1-top)*(y>-7)*(X>-5.5))   # palm lines
        im=mix(im,c('6e4634'),.5*(1-sm(.35,.95,np.abs(X)))*(y<-6.2)*(y>-9)*(n[:,2]>-.5))                                        # shadow between the fingers
        nail=np.minimum(np.hypot((np.abs(X)-3.5)/.94,(y+17.4)/1.2)+9*(X<-5.6),np.hypot((X+8.2)/.92,(y+8)/1.05)); k=1-sm(.8,1.0,nail)
        im=mix(im,c('6e4634'),.55*(1-sm(.95,1.35,nail))*top); im=mix(im,c('3c241c'),k*top); im=mix(im,c('8d6a58'),.4*top*(1-sm(.2,.6,nail)))
        a=np.arctan2(X,z-3); h=hair(a,y*.45,34); w=sm(-1.6,2.2,y+h*3.2)*np.clip(.35+top,0,1); return mix(im,strands(mix(np.tile(DARK,(len(p),1)),BROWN,.4*np.ones(len(p))),h),w)
    return f
# ---- load, unwrap together at one scale, paint, then split into game parts
NECK=(0,3,73); PARTS=[]; pieces=[]
def piece(node,body,paint): pieces.append((node,body,paint))
piece('Skin','skin',None); piece('SkinOwn','own',None); piece('Head','ears',ears); piece('Head','inner_ears',inner)
def about(p): p=Vector(p); return lambda v:Vector((v.x-p.x,v.z-p.z,-(v.y-p.y)))*.01      # front +Z, up Y
def turned(p): p=Vector(p); return lambda v:Vector((-(v.x-p.x),v.z-p.z,v.y-p.y))*.01     # fingers toward -Z
def along(A,B):                                                                         # limb on +Y, elbow side +Z
    A,B=Vector(A),Vector(B); y=(B-A).normalized(); z=Vector((0,1,0)); z=(z-y*z.dot(y)).normalized(); x=y.cross(z)
    return lambda v:Vector(((v-A).dot(x),(v-A).dot(y),(v-A).dot(z)))*.01
where={'Skin':about(NECK),'SkinOwn':about(NECK),'Head':about(NECK),'Face':about(NECK)}
# ---- everything but ears and face is one skin. These rest joints must match Ape.cs.
# SkinOwn is the player's own body: the same without a head, which would block the view.
A,E,W=np.array([15.,3,66]),np.array([29.,6.4,41.9]),np.array([36.,4,7.2]); BONES=['Body','UpperL','ForeL','TwistL','HandL','UpperR','ForeR','TwistR','HandR','Neck','Head']
def weights(p):                                            # share of each bone at a point, in BONES order
    out=np.zeros((len(p),11)); u=(E-A)/np.linalg.norm(E-A); L=np.linalg.norm(W-E); v=(W-E)/L; b=(u+v)/np.linalg.norm(u+v); w=v+[0,-1,0]; w=w/np.linalg.norm(w)
    for j,sx in ((1,1),(5,-1)):
        q=p*np.array([sx,1,1]); l=(q-A)@u; side=sm(17,21,q[:,0])
        d=np.linalg.norm(q-A-np.clip(l,0,None)[:,None]*u,axis=1); arm=sm(-3,9,l)*np.maximum(1-sm(7.2,9.2,d),side)
        f=sm(-5,5,(q-E)@b)*side; hand=sm(-3.2,2.2,(q-W)@w)*side*(1-sm(13,17,q[:,2])); tw=sm(.1,.92,(q-E)@v/L)   # the forearm turns with the hand, more towards the wrist
        out[:,j]=arm*(1-f); out[:,j+1]=arm*f*(1-hand)*(1-tw); out[:,j+2]=arm*f*(1-hand)*tw; out[:,j+3]=arm*f*hand
    free=1-out[:,1:9].sum(1); up=sm(71,80.5,p[:,2]); out[:,9 if HEADLESS else 10]=free*(sm(73,76.5,p[:,2]) if HEADLESS else up)
    out[:,0]=np.clip(1-out[:,1:].sum(1),0,1); return out/out.sum(1,keepdims=True)
HEADLESS=False
LIMBS=[f for sx in (1,-1) for m in [np.array([sx,1,1])] for f in (limb(A*m,E*m,58,upper),limb(E*m,W*m,46,fore))]
HANDS=[hand(1),hand(-1)]
def skin_paint(p,n):
    w=weights(p); head=sm(74.5,78,p[:,2])[:,None]*w[:,10:]**.5; im=(torso(p,n)*(1-head)+skull(p,n)*head)*(w[:,:1]+w[:,9:].sum(1,keepdims=True))
    for i,j in ((0,1),(1,5)):
        im=im+LIMBS[2*i](p,n)*w[:,j:j+1]; low=sm(12,9,p[:,2])[:,None]
        im=im+(LIMBS[2*i+1](p,n)*(1-low)+HANDS[i](p,n)*low)*w[:,j+1:j+4].sum(1,keepdims=True)
    return im
pieces[0]=('Skin','skin',skin_paint); pieces[1]=('SkinOwn','own',skin_paint)
def solid(b):
    bm=load(b); m=bpy.data.meshes.new(b); bm.to_mesh(m); bm.free(); o=bpy.data.objects.new(b,m); bpy.context.scene.collection.objects.link(o); return o
def fused(head):
    o=solid('torso')
    for b in ('pos_arm','neg_arm','pos_hand','neg_hand')+(('skull',) if head else ()):
        t=solid(b); m=o.modifiers.new('u','BOOLEAN'); m.operation='UNION'; m.solver='EXACT'; m.use_self=True; m.object=t
        bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='u'); bpy.data.objects.remove(t)
    bm=bmesh.new(); bm.from_mesh(o.data); bpy.data.objects.remove(o)
    bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.3); bmesh.ops.dissolve_degenerate(bm,edges=bm.edges,dist=.05); bmesh.ops.triangulate(bm,faces=bm.faces)
    # soften the crease where arm meets chest, and give the joint more edges to bend with
    near=[e for e in bm.edges if all(9<abs(v.co.x)<25 and v.co.z>46 for v in e.verts) and e.calc_length()>5]
    bmesh.ops.subdivide_edges(bm,edges=near,cuts=1,use_grid_fill=False); bmesh.ops.triangulate(bm,faces=bm.faces)
    for _ in range(3): bmesh.ops.smooth_vert(bm,verts=[v for v in bm.verts if 9<abs(v.co.x)<22 and v.co.z>47],factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    # the same at each wrist and at the neck
    joint=lambda v:(abs(v.co.x)>28 and 5<v.co.z<13 and v.co.y>-3) or (abs(v.co.x)<12 and 71<v.co.z<79.5 and head)
    bmesh.ops.subdivide_edges(bm,edges=[e for e in bm.edges if all(map(joint,e.verts)) and e.calc_length()>3.2],cuts=1,use_grid_fill=False); bmesh.ops.triangulate(bm,faces=bm.faces)
    bm.verts.ensure_lookup_table()
    for _ in range(3): bmesh.ops.smooth_vert(bm,verts=[v for v in bm.verts if (abs(v.co.x)>28 and 5.2<v.co.z<11 and v.co.y>-2) or (head and abs(v.co.x)<12 and 72<v.co.z<77.5)],factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    print('SKIN open edges',sum(not e.is_manifold for e in bm.edges)); return bm
def load(b):
    before=set(bpy.data.objects); bpy.ops.wm.stl_import(filepath=os.path.join(stl,b+'.stl')); o=(set(bpy.data.objects)-before).pop()
    bm=bmesh.new(); bm.from_mesh(o.data); bpy.data.objects.remove(o); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.002)
    bmesh.ops.dissolve_limit(bm,angle_limit=.09,verts=bm.verts,edges=bm.edges); bmesh.ops.triangulate(bm,faces=bm.faces); return bm
V,F,ID=[],[],[]
for i,(node,b,_) in enumerate(pieces):
    bm=fused(b=='skin') if b in('skin','own') else load(b); bm.verts.index_update(); o=len(V); V+=[v.co.copy() for v in bm.verts]; F+=[tuple(v.index+o for v in f.verts) for f in bm.faces]; ID+=[i]*len(bm.faces); bm.free()
me=bpy.data.meshes.new('all'); me.from_pydata(V,[],F); ob=bpy.data.objects.new('all',me); bpy.context.scene.collection.objects.link(ob)
bpy.context.view_layer.objects.active=ob; ob.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.004,scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
UV=np.empty(len(me.loops)*2); me.uv_layers.active.data.foreach_get('uv',UV); UV=UV.reshape(-1,3,2)
P=np.array(V)[np.array(F)]; ID=np.array(ID); N=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9)
pos=np.zeros((SIZE,SIZE,3)); nor=np.zeros((SIZE,SIZE,3)); own=np.full((SIZE,SIZE),-1); near=np.full((SIZE,SIZE),-9.)
for t in range(len(F)):
    a,b,d=UV[t]*SIZE; den=(b[0]-a[0])*(d[1]-a[1])-(d[0]-a[0])*(b[1]-a[1])
    if abs(den)<1e-6: continue
    lo=np.maximum(np.floor(np.minimum(np.minimum(a,b),d)-4).astype(int),0); hi=np.minimum(np.ceil(np.maximum(np.maximum(a,b),d)+4).astype(int),SIZE)
    X,Y=np.meshgrid(np.arange(lo[0],hi[0])+.5,np.arange(lo[1],hi[1])+.5); v=((X-a[0])*(d[1]-a[1])-(d[0]-a[0])*(Y-a[1]))/den; w=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/den; u=1-v-w
    e=[abs(den)/max(np.linalg.norm(q-r),1e-6) for q,r in ((b,d),(a,d),(a,b))]; m=np.minimum(np.minimum(u*e[0],v*e[1]),w*e[2])   # pixels inside the edge
    sl=(slice(lo[1],hi[1]),slice(lo[0],hi[0])); g=(m>-4)&(np.minimum(m,0)>near[sl])
    near[sl][g]=np.minimum(m,0)[g]; own[sl][g]=ID[t]; nor[sl][g]=N[t]; pos[sl][g]=(u[...,None]*P[t,0]+v[...,None]*P[t,1]+w[...,None]*P[t,2])[g]
img=np.tile(BROWN,(SIZE,SIZE,1)).astype(float)
for i,(_,_,paint) in enumerate(pieces):
    g=own==i; img[g]=paint(pos[g],nor[g])
img=np.clip(img,0,1).reshape(SIZE//2,2,SIZE//2,2,3).mean((1,3)); print('ATLAS used',round((own>=0).mean(),2))
im=bpy.data.images.new('body',SIZE//2,SIZE//2,alpha=False); im.pixels.foreach_set(np.dstack([img,np.ones(img.shape[:2])]).astype('f').ravel()); im.filepath_raw=png; im.file_format='PNG'; im.save()
bpy.data.objects.remove(ob); total=0
def rig(o,points):
    ar=bpy.data.armatures.new('Rig'); ro=bpy.data.objects.new('Rig',ar); bpy.context.scene.collection.objects.link(ro)
    bpy.context.view_layer.objects.active=ro; bpy.ops.object.mode_set(mode='EDIT')
    g=lambda p:(lambda q:Vector((q.x,-q.z,q.y)))(where['Skin'](Vector(p)))   # Unity makes its own rest poses, only the names and order count
    for n,a,b in [('Body',(0,3,73),(0,3,30)),('Neck',(0,3,73),(0,3,80)),('Head',(0,3,73),(0,3,90))]+[(k+s,p*[sx,1,1],q*[sx,1,1]) for s,sx in (('L',1),('R',-1)) for k,p,q in (('Upper',A,E),('Fore',E,W),('Twist',E,W),('Hand',W,W+np.array([0,-9,0])))]:
        e=ar.edit_bones.new(n); e.head=g(a); e.tail=g(b)
    bpy.ops.object.mode_set(mode='OBJECT'); w=weights(np.array(points))
    for j,n in enumerate(BONES):
        vg=o.vertex_groups.new(name=n)
        for i in range(len(points)):
            if w[i,j]>.004: vg.add([i],float(w[i,j]),'REPLACE')
    o.parent=ro; o.modifiers.new('Rig','ARMATURE').object=ro
def build(node,tris,uvs):
    global total,HEADLESS
    key,vs,fs={},[],[]
    for tri in tris:
        f=[]
        for v in tri:
            k=tuple(round(q,3) for q in v)
            if k not in key: key[k]=len(vs); g=where[node](Vector(v)); vs.append((g.x,-g.z,g.y))
            f.append(key[k])
        fs.append(f)
    ok=[i for i,f in enumerate(fs) if len(set(f))==3]
    m=bpy.data.meshes.new(node); m.from_pydata(vs,[],[fs[i] for i in ok]); m.uv_layers.new(name='UV').data.foreach_set('uv',np.array([uvs[i] for i in ok]).ravel())
    o=bpy.data.objects.new(node,m); bpy.context.scene.collection.objects.link(o); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
    bpy.ops.object.shade_smooth_by_angle(angle=1.6 if node[:4]=='Skin' else 1.0)
    if node[:4]=='Skin': HEADLESS=node=='SkinOwn'; rig(o,[k for k,_ in sorted(key.items(),key=lambda q:q[1])])
    print('PART',node,len(ok)); total+=len(ok)
for node in dict.fromkeys(q[0] for q in pieces):
    g=np.isin(ID,[i for i,q in enumerate(pieces) if q[0]==node]); build(node,P[g],UV[g])
# The face has its own texture, face.png: 17 mm wide and 18 mm high around z = 87
bm=load('face'); tri=[[tuple(v.co) for v in f.verts] for f in bm.faces]; build('Face',tri,[[((v[0]+8.5)/17,(v[2]-78)/18) for v in t] for t in tri])
print('TOTAL',total); bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_yup=True)
