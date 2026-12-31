# Paints the flat horror faces of the playground in the style of the monkey's face: pale fur mask,
# pink bare skin and big dark eyes, but with stretched eyes, bent features and far too wide smiles.
# python paint_horror.py faces.json OUT_DIR [NAME ...]
import sys,json,numpy as np
from PIL import Image
J=json.load(open(sys.argv[1])); out=sys.argv[2]
c=lambda h:np.array([int(h[i:i+2],16)/255 for i in (0,2,4)]); sm=lambda a,b,t:(lambda q:q*q*(3-2*q))(np.clip((t-a)/(b-a),0,1))
def paint(name,F,seed):
    x0,x1,z0,z1=F['box']; w,h=x1-x0,z1-z0; f=1000/max(w,h); W,H=round(w*f),round(h*f); u=w/17; rng=np.random.default_rng(seed)
    X,Z=np.meshgrid(np.linspace(x0,x1,W),np.linspace(z1,z0,H)); G0=rng.random((256,256))
    def value(a,b):
        i,j=np.floor(a).astype(int),np.floor(b).astype(int); p,q=a-i,b-j; p,q=p*p*(3-2*p),q*q*(3-2*q); g=lambda s,t:G0[s%256,t%256]
        return (g(i,j)*(1-p)+g(i+1,j)*p)*(1-q)+(g(i,j+1)*(1-p)+g(i+1,j+1)*p)*q-.5
    x=X+value(X/u*.45+9,Z/u*.45+5)*u*.55+value(X/u*1.5+70,Z/u*1.5+3)*u*.12; z=Z+value(X/u*.45+40,Z/u*.45+60)*u*.55+value(X/u*1.5+20,Z/u*1.5+90)*u*.12   # bent drawing
    im=np.ones((H,W,3))*c(F['fur'])
    def mix(col,m):
        nonlocal im; im=im*(1-np.clip(m,0,1)[...,None])+(c(col) if isinstance(col,str) else col)*np.clip(m,0,1)[...,None]
    def line(pts,w0,w1,soft,gx=None,gz=None):
        gx=x if gx is None else gx; gz=z if gz is None else gz; best=np.full_like(x,1e9); n=len(pts)-1
        for k in range(n):
            (a,b),(p,q)=pts[k],pts[k+1]; dx,dy=p-a,q-b; t=np.clip(((gx-a)*dx+(gz-b)*dy)/(dx*dx+dy*dy+1e-9),0,1); best=np.minimum(best,np.hypot(gx-a-t*dx,gz-b-t*dy)-(w0+(w1-w0)*(k+t)/n)*u)
        return 1-sm(0,soft*u,best)
    cx,cz=0,(z0+z1)/2; ang,rad=np.arctan2(X-cx,Z-cz),np.hypot(X-cx,(Z-cz)*w/h)/u
    hair=value(ang*34+40,rad*1.1)+.6*value(ang*75+90,rad*2.1); mott=value(X/u*1.1+30,Z/u*1.1+30)+.5*value(X/u*3+60,Z/u*3+60); bare=F.get('bare')
    mix(F['rim'],sm(4.5,8.8,rad)*.7); im*=(1+(.07 if bare else .22)*hair+.12*mott)[...,None]
    E=[]
    for ex,ez,rx,rz,tilt in F['eyes']:
        a=np.radians(tilt); dx,dz=x-ex,z-ez; p,q=dx*np.cos(a)+dz*np.sin(a),-dx*np.sin(a)+dz*np.cos(a); E.append(np.hypot(p/(rx*(1-.22*q/rz)),q/rz))
    # ---- bare skin round the eyes and the mouth
    if 'smile' in F:
        s=F['smile']; T,B=np.array(s['T'],float),np.array(s['B'],float); xs=np.linspace(T[0,0],T[-1,0],400)
        def curve(P):
            y=np.interp(xs,P[:,0],P[:,1]); k=np.hanning(41); k/=k.sum(); base=np.interp(xs,[xs[0],xs[-1]],[y[0],y[-1]]); return base+np.convolve(np.pad(y-base,20),k,'valid')
        ct,cb=curve(T),curve(B); t=np.interp(x,xs,ct); b=np.interp(x,xs,cb); st=np.interp(x,xs,np.gradient(ct,xs)); sb=np.interp(x,xs,np.gradient(cb,xs))
        side=np.maximum(T[0,0]-x,x-T[-1,0]); d=np.maximum(np.maximum((z-t)/np.sqrt(1+st*st),(b-z)/np.sqrt(1+sb*sb)),side); end=np.where(x<0,np.hypot(x-T[0,0],z-T[0,1]),np.hypot(x-T[-1,0],z-T[-1,1])); d=np.where(side>0,end,d)
    else:
        P=F['hole']; best=np.full_like(x,1e9); S=np.zeros_like(x); run=0
        for (a,b_),(p,q) in zip(P[:-1],P[1:]):
            L=np.hypot(p-a,q-b_); t=np.clip(((X-a)*(p-a)+(Z-b_)*(q-b_))/L**2,0,1); e=np.hypot(X-a-t*(p-a),Z-b_-t*(q-b_)); S=np.where(e<best,run+t*L,S); best=np.minimum(best,e); run+=L
        d=best-F['teeth']*(1+.35*value(S/u*.7+11,S*0+3))
    near=np.minimum(np.min(E,0)*3.0-2.2,np.maximum(d,0)/u*1.1); skin=1-sm(.3,2.9,near)
    mix(c(F['skin'])*(1+.13*mott[...,None]),skin*.9); mix('8f5548',.55*(1-sm(.0,1.3,np.maximum(d,0)/u))*(d>0))
    # stretched skin: folds that follow the grin and rings round the eyes
    fold=np.maximum(d,0)/u; mix('5d342b',.42*sm(.35,.95,np.sin(fold*7.5+value(X/u*.8,Z/u*.8)*5))*np.exp(-fold/1.5)*(fold>.12))
    for e in E: mix('5a3129',.5*sm(.3,.95,np.sin(e*17+value(X/u*.7+5,Z/u*.7)*4))*(1-sm(1.25,2.0,e))*(e>1.08))
    if F.get('clown'):
        for (ex,ez,rx,rz,tl),sg in zip(F['eyes'],(-1,1)):
            mix('40706f',.75*(1-sm(1.35,1.75,E[0 if sg<0 else 1]))); mix('7e2b25',.9*line([(ex+sg*8,ez-rz*.7),(ex+sg*14,ez-rz*1.35),(ex+sg*4,ez-rz*1.75)],.75,.1,.35)); mix('7e2b25',.85*line([(ex,ez+rz*.8),(ex-sg*8,ez+rz*1.38)],.6,.05,.3))
            mix('a8473c',.6*(1-sm(.5,1.25,np.hypot((x-sg*290)/62,(z-310)/70))))
    # ---- eyes, stretched as if they melt down the face
    for k,(e,(ex,ez,rx,rz,tl)) in enumerate(zip(E,F['eyes'])):
        mix('6a2f2a',.75*(1-sm(1.02,1.5,e))); mix('2c1512',.95*(1-sm(1.0,1.2,e)))
        for i in range(3):
            q=ex+(i-1)*rx*.55; L=rz*(.45+.4*rng.random()); mix('24100e',.8*line([(q,ez-rz*.86),(q+rng.normal(0,rx*.1),ez-rz*1.0-L*.5),(q+rng.normal(0,rx*.15),ez-rz-L)],.13,.02,.16))
        mix('0a0606',1-sm(.92,1.0,e)); a=(z-(ez-rz*.5))/(rz*.42); mix('5a3320',.55*(1-sm(.3,1.1,np.hypot((x-ex)/(rx*.72),a))))
        mix('0a0606',.9*(1-sm(.4,1.,np.hypot((x-ex)/(rx*.45),(z-ez)/(rz*.6)))))
        mix('c9cbc2',.95*(1-sm(.7,1.15,np.hypot((x-ex-rx*.05)/(rx*.13),(z-ez+rz*.05)/(rz*.12)))))            # tiny pale pupil
        mix('a9b0b4',.55*(1-sm(.5,1.2,np.hypot((x-ex-rx*.36)/(rx*.16),(z-ez-rz*.5)/(rz*.17)))))
        r=value(np.arctan2(z-ez,x-ex)*6+k*9,e*1.5); mix('8e2a26',.55*sm(.22,.4,r)*(1-sm(1.1,1.75,e))*(e>1.04))      # sore veins
        sg=-1 if ex<0 else 1; mix('4a2a22',.75*line([(ex-sg*rx*1.0,ez+rz*1.08),(ex,ez+rz*1.24),(ex+sg*rx*1.3,ez+rz*.92)],.10,.16,.3))
    # ---- nose
    if 'nose' in F:
        nx,nz,nr=F['nose']
        if F.get('clown'): e=np.hypot((x-nx)/nr,(z-nz)/(nr*1.15)); mix('6d1f1b',1-sm(1.0,1.16,e)); mix('a63a30',1-sm(.7,1.02,e)); mix('d07a68',.6*(1-sm(.2,.9,np.hypot((x-nx+nr*.35)/(nr*.35),(z-nz-nr*.45)/(nr*.3)))))
        else:
            for sg in (-1,1): mix('2a1310',.92*line([(nx+sg*nr*.35,nz-nr*.5),(nx+sg*nr*.8,nz+nr*.1),(nx+sg*nr*.6,nz+nr*1.1)],.16,.04,.2))
    # ---- the smile
    lip=F.get('lip') or F.get('smile',{}).get('lip') or '6e2f29'
    def tooth(l,v,r):                                          # l 0..1 across one tooth, v 0 at the gum .. 1 at the tip
        body=c('cdbb8e')*(1.02-.55*np.abs(2*l-1)[...,None]**3)*(1-.28*v[...,None])*(1+.25*r[...,None]); return body*(1-sm(.22,0,v)[...,None]*.55)+c('7a3a34')*sm(.22,0,v)[...,None]*.55
    if 'smile' in F:
        n=s['n']; ed=np.array([i/n+(0 if i in(0,n) else .28/n*np.sin(i*12.9898)) for i in range(n+1)])*(xs[-1]-xs[0])+xs[0]; k=np.clip(np.searchsorted(ed,x)-1,0,n-1); l=(x-ed[k])/(ed[k+1]-ed[k]); o=np.maximum(t-b,1e-3); v=(t-z)/o
        jit=np.sin(k*7.13+2)*.10; cut=.55+jit; lng=np.isin(k,s.get('long',[])); cut=np.where(lng,.93,cut)-.16*np.abs(2*l-1)**2.5
        mix(lip,1-sm(.16*u,.42*u,d)); mix('3a1210',1-sm(.0,.14*u,d)); inside=1-sm(-.06*u,.03*u,d); mix('0d0405',inside); big=sm(.35*u,1.1*u,o)
        g=(np.abs(2*l-1)<.93)
        mix(tooth(l,np.clip(v/cut,0,1),mott),inside*big*g*(1-sm(-.03,.02,v-cut))); lo=cut+.09; mix(tooth(l,np.clip((1-v)/(1-lo+1e-6),0,1),mott),inside*big*g*sm(-.02,.03,v-lo)*~lng)
        for (a,b_),sg in ((T[0],-1),(T[-1],1)): mix('4a1a17',.9*line([(a,b_),(a+sg*u*.25,b_+u*.9),(a-sg*u*.1,b_+u*1.7)],.14,.02,.2))            # corners torn upwards
        if F.get('stitches'):
            for q in np.linspace(xs[0]*.93,xs[-1]*.93,13): tt,bb=np.interp(q,xs,ct),np.interp(q,xs,cb); mix('1c0f0d',.95*line([(q-.12*u,tt+.5*u),(q+.1*u,bb-.5*u)],.07,.07,.08))
    else:
        n=F['n']; ed=np.array([i/n+(0 if i in(0,n) else .28/n*np.sin(i*12.9898)) for i in range(n+1)])*run; k=np.clip(np.searchsorted(ed,S)-1,0,n-1); l=(S-ed[k])/(ed[k+1]-ed[k]); tw=F['teeth']
        for sg in (-1,1):
            H_=[(sg*abs(a),b_) for a,b_ in F['horn']]; mix(lip,line(H_,.62,.08,.45)); mix('1a0706',line(H_,.24,.02,.18))
        mix(lip,1-sm(.5*u,.85*u,d)); mix('3a1210',1-sm(.1*u,.3*u,d)); mix('0d0405',1-sm(0,.06*u,d)); vv=np.clip(1-best/(tw*1.0),0,1); mix(tooth(l,vv,mott),(1-sm(-.07*u,.0,d))*(np.abs(2*l-1)<.9))
    if F.get('cracks'):
        q=np.abs(value(X/u*.38+3,Z/u*.38+8)+.32*value(X/u*1.2,Z/u*1.2)+.12*value(X/u*3.2,Z/u*3.2)); keep=np.min(E,0)>1.1; mix('3a251e',.8*(1-sm(.003,.012,q))*sm(-.05,.12,value(X/u*.22+50,Z/u*.22))*keep*(d>.3*u))
    im*=(1+.10*value(X/u*9+20,Z/u*9+20))[...,None]; im*=(1-.35*sm(6.2,9.6,rad))[...,None]
    k=.62; Image.fromarray((np.clip(im,0,1)*255).astype('u1')).resize((round(W*k)//4*4,round(H*k)//4*4),Image.LANCZOS).save(f'{out}/face_{name}.png')
for i,(n,F) in enumerate(J.items()):
    if not sys.argv[3:] or n in sys.argv[3:]: paint(n,F,20+i)
