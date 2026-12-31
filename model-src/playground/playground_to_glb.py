# Builds the playground game model from the Claude 3D Builds parts: places every piece, maps the
# painted textures along the grain, and bakes moonlight, lamp light and shadows into the corners.
# blender --background --python play.py -- STL_DIR layout.json playground.glb
import bpy, bmesh, sys, os, json, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
stl, lay, out = sys.argv[sys.argv.index('--')+1:]; T0=time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
J=json.load(open(lay)); rng=np.random.default_rng(3); D=np.pi/180
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4); enc=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.clip(c,1e-9,None)**(1/2.4)-.055)
rgb=lambda h:lin(np.array([int(h[i:i+2],16)/255 for i in (1,3,5)]))
METRES=dict(wood=1.5,paint=1.8,stone=2.4,fur=1.1,glow=1,ground=2.4,sand=2,hill=2.4)      # size of one texture tile
MAXEDGE=dict(fence_bars=9,fence_boards=9,net_ropes=9,house_walls=2,tree_a=3.5,tree_b=3.5,tree_c=9,tree_d=9,swing_chains=9,broken_swing=9,balloon_strings=9,dome_red=2,dome_blue=2)
#                                                            # corners closer than this carry the light
def part(name):
    look=J['parts'][name]['look']; bpy.ops.wm.stl_import(filepath=os.path.join(stl,name+'.stl')); o=bpy.context.selected_objects[0]
    bm=bmesh.new(); bm.from_mesh(o.data); bpy.data.objects.remove(o)
    for v in bm.verts: v.co=Vector((v.co.x,v.co.z,-v.co.y))*.01           # game axes and metres
    bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0005); bmesh.ops.dissolve_limit(bm,angle_limit=.03,verts=bm.verts,edges=bm.edges)
    uv=bm.loops.layers.uv.new('UV'); co=np.array([v.co for v in bm.verts]); lo,hi=co.min(0),co.max(0); k=1/METRES.get(look,1); off=rng.random(2)
    for f in bm.faces:
        if look=='face':
            for l in f.loops: p=l.vert.co; l[uv].uv=((p.x-lo[0])/(hi[0]-lo[0]),(p.y-lo[1])/(hi[1]-lo[1]))
            continue
        e=max(f.edges,key=lambda e:e.calc_length()); g=(e.verts[1].co-e.verts[0].co).normalized(); s=g.cross(f.normal); o=(int(f.index*7)%13)/13
        for l in f.loops: p=l.vert.co; l[uv].uv=(p.dot(s)*k+off[0]+o,p.dot(g)*k+off[1]+o*3)
    bmesh.ops.triangulate(bm,faces=bm.faces); solid=np.array([[v.co for v in f.verts] for f in bm.faces])
    for _ in range(6):
        long=[e for e in bm.edges if e.calc_length()>MAXEDGE.get(name,1.4)]
        if not long: break
        bmesh.ops.subdivide_edges(bm,edges=long,cuts=1); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    P=np.array([[v.co for v in f.verts] for f in bm.faces]); U=np.array([[l[uv].uv for l in f.loops] for f in bm.faces]); bm.free(); return solid,P,U
CACHE={n:part(n) for n in J['parts'] if not J['parts'][n]['modelOnly']}; USE={}
for o in J['layout']:
    for p in J['pieces'][o['piece']]:
        if p in CACHE: USE[p]=USE.get(p,0)+len(CACHE[p][1])
print('LINES',sorted(USE.items(),key=lambda q:-q[1])[:14])
def turn(P,o):
    a=o['turn']*D; c,s=np.cos(a),np.sin(a); return np.stack([P[...,0]*c+P[...,2]*s+o['x'],P[...,1]+o['y'],-P[...,0]*s+P[...,2]*c+o['z']],-1)
MOVE={'swing':'Swing','swing_broken':'Swing','spinner':'Spinner','balloons':'Balloons'}
items=[]; collide=[]; shade=[]; n=0       # items: node, look, tris, uvs, tint, pivot, far
for o in J['layout']:
    pc=o['piece']; node=None; far=max(abs(o['x']),abs(o['z']))>62
    if pc in MOVE: node=MOVE[pc]+(str(n) if MOVE[pc]=='Swing' else ''); n+=MOVE[pc]=='Swing'
    for p in J['pieces'][pc]:
        if p not in CACHE: continue
        info=J['parts'][p]; solid,P,U=CACHE[p]; W=turn(P,o); S=turn(solid,o)
        if info['solid'] and not far: collide.append(S)
        if node is None and pc!='fence' and p!='lamp_bulb' and not far: shade.append(S)
        tint=rgb(info['tint'])
        if info['look']=='face': tint=np.ones(3)
        elif node is None: tint=tint*(.86+.28*rng.random())
        items.append((node,p if info['look']=='face' else info['look'],W,U,tint,(o['x'],o['y'],o['z']),far))
# ---- ground with a worn path from the gate to the middle, and dead grass
R=88; c=np.concatenate([np.arange(-R,-61,4.),np.linspace(-60,60,81),np.arange(64,R+1,4.)]); gx,gz=np.meshgrid(c,c); K=len(c); q=np.arange(K*K).reshape(K,K)
G=np.stack([gx,0*gx,gz],-1).reshape(-1,3); a,b,d,e=q[:-1,:-1].ravel(),q[:-1,1:].ravel(),q[1:,1:].ravel(),q[1:,:-1].ravel(); GT=np.concatenate([np.stack([a,d,b],1),np.stack([a,e,d],1)]); GP=G[GT]
items.append((None,'ground',GP,GP[...,[0,2]]/METRES['ground'],None,None,False))
def path_amount(p):
    x,z=p[...,0],p[...,2]; w=np.sin(z*.31)*.7; d=np.where((z>-14)&(z<58),np.abs(x-w),9); q=np.hypot(x,z); ring=np.minimum(np.abs(np.hypot(x,z-6)-13),np.abs(q-41+np.sin(np.arctan2(z,x)*5)*.8)); side=np.where((np.abs(x)>12)&(np.abs(x)<41),np.abs(z-np.sin(x*.27)*.8),9); return np.clip(1.6-np.minimum(np.minimum(d,ring),side)*.75,0,1)
tuft=[]; SIZE=dict(mat_long=(7,3.8),mat_square=(5.6,5.6),mat_small=(4.2,3),hill=(8.8,8),carousel=(4.9,4.9),sandbox=(5,5),elephant=(2,2),house=(2,1.6))
cover=[(o['x'],o['z'],np.cos(o['turn']*D),np.sin(o['turn']*D),*SIZE[o['piece']]) for o in J['layout'] if o['piece'] in SIZE]
def covered(x,z): return any(abs((x-a)*c-(z-b)*s)<w and abs((x-a)*s+(z-b)*c)<d for a,b,c,s,w,d in cover)
while len(tuft)<2700:
    x,z=rng.uniform(-60,60,2)
    if path_amount(np.array([x,0,z]))>.15 or (abs(x)<2 and -15<z<6) or covered(x,z): continue
    for _ in range(3):
        t=rng.uniform(0,6.28); w=.05+.04*rng.random(); h=.16+.34*rng.random(); l=rng.normal(0,.12,2); s=np.array([np.cos(t)*w,0,np.sin(t)*w]); m=np.array([x+rng.normal(0,.1),-.01,z+rng.normal(0,.1)]); tuft.append([m-s,m+s,m+[l[0],h,l[1]]])
tuft=np.array(tuft); items.append((None,'grass',tuft,np.tile([[0,0],[.1,0],[.05,.3]],(len(tuft),1,1)),rgb('#6f6a42'),None,False))
# ---- light
allS=np.concatenate(shade); V=allS.reshape(-1,3); bvh=BVHTree.FromPolygons([tuple(v) for v in V],[(i,i+1,i+2) for i in range(0,len(V),3)])
MOON=np.array([.42,.50,-.76]); MOON/=np.linalg.norm(MOON); MOONC=np.array([.30,.46,.74])*.95; SKY=np.array([.13,.20,.30])*.90; LAMPC=np.array([1.,.60,.27])*62
FLICKER=2
lamps=[(np.array([x+1.2*np.sin(t*D),5.7,z+1.2*np.cos(t*D)])) for i,(x,z,t) in enumerate(J['lamps']) if i!=FLICKER]
lampA=np.array(lamps); hemi=[]
for i in range(14): u=(i+.5)/14; r=np.sqrt(u); f=i*2.39996; hemi.append((r*np.cos(f),r*np.sin(f),np.sqrt(1-u)))
hemi=np.array(hemi); rays=0
def light(P,N,far):                                                       # one value per point
    global rays; L=np.zeros((len(P),4)); ray=bvh.ray_cast
    for i in range(len(P)):
        p,nn=P[i],N[i]; near=lampA[((lampA-p)**2).sum(1)<225]; o=p+nn*.025; vo=Vector(o); up=.5+.5*nn[1]; ao=1.
        if not far:
            t=np.cross(nn,(0,1,0) if abs(nn[1])<.9 else (1,0,0)); t/=np.linalg.norm(t); b=np.cross(nn,t); hits=0.
            for d in hemi@np.stack([t,b,nn]):
                if d[1]<-.05: 
                    if o[1]+d[1]*2.2<0: hits+=.6
                    continue
                h=ray(vo,Vector(d),2.6)[3]
                if h is not None: hits+=1-h/2.6*.8
            ao=1-hits/len(hemi); rays+=len(hemi)
        lamp=0.; c=SKY*(.35+.65*up)*(.18+.82*ao); m=nn@MOON
        if m>0 and (far or ray(vo,Vector(MOON),60)[3] is None): c=c+MOONC*m
        for l in near:
            d=l-o; r=np.sqrt(d@d); w=(nn@d)/r
            if r>15 or w<-.15: continue
            k=np.clip((w+.15)/1.15,0,1)/(7+r*r)*np.clip(1-r/15,0,1)**1.2*np.clip(.25+1.3*d[1]/r,.12,1)
            if k>.0015 and not far and ray(vo,Vector(d/r),r-.35)[3] is not None: continue
            lamp+=95*k
        L[i]=[*c,lamp]
    return L
groups={}; tris=0
for node,look,P,U,tint,piv,far in items:
    E=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); A=np.linalg.norm(E,axis=1); ok=A>1e-7; P,U,E=P[ok],U[ok],E[ok]/A[ok][:,None]
    N=np.repeat(E[:,None],3,1)
    if look in('ground','grass'): N=np.tile([0,1.,0],(len(P),3,1))
    pt,nn=P.reshape(-1,3),N.reshape(-1,3); key=np.round(np.hstack([pt*200,nn*20])).astype(np.int64); _,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); inv=inv.ravel()
    if look=='glow': col=np.tile([1.,1.,1.,.03,.03,.03,1.3],(len(pt),1))
    else:
        L=light(pt[first],nn[first],far)[inv]
        if look=='ground': g=path_amount(pt)[:,None]; t=rgb('#6f7448')*(1-g)+rgb('#a08863')*g
        elif look=='hill': t=np.tile(rgb('#6f7448'),(len(pt),1))
        elif look=='grass': t=np.where(pt[:,1:2]>.02,tint*1.25,tint*.45)
        elif look.startswith('face') or look.endswith('_face'): t=np.ones((len(pt),3))
        else:                                                             # dirt creeps up from the ground
            w=np.exp(-np.clip(pt[:,1:2],0,None)/.55)*.55; t=np.tile(tint,(len(pt),1))*(1-w)+rgb('#3d3226')*w
        col=np.hstack([np.clip(t,0,1),L])
    if node: name=f'{node}_{look}'
    else: m=P.mean(1).mean(0); name=f'Map_{look}_{int(np.clip((m[0]+60)//24,0,4))}{int(np.clip((m[2]+60)//24,0,4))}' if not far else f'Map_{look}_far'
    groups.setdefault(name,(piv if node else (0,0,0),look,[],[],[],[])); g=groups[name]
    for l,v in zip(g[2:],(P,U,col.reshape(-1,3,7),N)): l.append(v)
z=lambda p:np.stack([p[...,0],-p[...,2],p[...,1]],-1)                      # game axes to Blender axes
def mesh(name,P,piv,U=None,C=None,look=None):
    v=z(P-np.array(piv)).reshape(-1,3); m=bpy.data.meshes.new(name)
    key=np.round(v*2000).astype(np.int64) if C is None else np.round(np.hstack([v*2000,U.reshape(-1,2)*2000,C.reshape(-1,7)*4000])).astype(np.int64)
    _,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); F=inv.reshape(-1,3); F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]; m.from_pydata(v[first].tolist(),[],F.tolist())
    if C is not None:
        ix=np.array([l.vertex_index for l in m.loops]); m.uv_layers.new(name='UV').data.foreach_set('uv',U.reshape(-1,2)[first][ix].ravel())
        c=C.reshape(-1,7)[first][ix]; l=np.sqrt(np.clip(c[:,3:]/4,0,1))            # colour is the paint; UV 1 and 2 hold the light, as sqrt(light/4)
        m.color_attributes.new('Col','FLOAT_COLOR','CORNER').data.foreach_set('color',np.hstack([np.clip(enc(c[:,:3]),0,1),np.ones((len(ix),1))]).ravel())
        for n,k in (('LightA',0),('LightB',2)): m.uv_layers.new(name=n).data.foreach_set('uv',l[:,k:k+2].ravel())
        m.color_attributes.active_color=m.color_attributes['Col']; m.color_attributes.render_color_index=0
    m.shade_smooth(); o=bpy.data.objects.new(name,m); bpy.context.scene.collection.objects.link(o); p=z(np.array(piv,float)); o.location=p; return len(F)
nv=0
for name,(piv,look,P,U,C,N) in sorted(groups.items()): tris+=mesh(name,np.concatenate(P),piv,np.concatenate(U),np.concatenate(C),look)
nc=mesh('Collide',np.concatenate(collide),(0,0,0))
bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_yup=True,export_normals=False,export_materials='NONE',export_vertex_color='ACTIVE',export_all_vertex_colors=False)
print('TRIS',tris,'MESHES',len(groups),'COLLIDE',nc,'RAYS',rays,'SECONDS',round(time.time()-T0)); print('NODES',' '.join(sorted(groups)))
