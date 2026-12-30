# Paints the ape's face texture from scratch: pale fur mask, bare skin, dark eyes, soft muzzle.
# python paint_face.py face.png    Units are model millimetres: x -8.5..8.5, y -9..9 (up).
import sys, numpy as np
from PIL import Image
rng=np.random.default_rng(11); W,H=680,720
x,y=np.meshgrid(np.linspace(-8.5,8.5,W),np.linspace(9,-9,H)); ax=np.abs(x)
c=lambda h:np.array([int(h[i:i+2],16)/255 for i in (0,2,4)])
sm=lambda a,b,t:(lambda q:q*q*(3-2*q))(np.clip((t-a)/(b-a),0,1))
def value(u,v):                                            # smooth value noise
    g=rng.random((256,256)); i,j=np.floor(u).astype(int),np.floor(v).astype(int); f,h=u-i,v-j; f,h=f*f*(3-2*f),h*h*(3-2*h)
    G=lambda a,b:g[a%256,b%256]; return (G(i,j)*(1-f)+G(i+1,j)*f)*(1-h)+(G(i,j+1)*(1-f)+G(i+1,j+1)*f)*h-.5
blob=lambda cx,cy,rx,ry,s=1.:1-sm(1-s*.5,1+s*.5,np.hypot((x-cx)/rx,(y-cy)/ry))
pair=lambda cx,cy,rx,ry,s=1.:np.maximum(blob(cx,cy,rx,ry,s),blob(-cx,cy,rx,ry,s))
def mix(im,col,m): return im*(1-m[...,None])+col*m[...,None]
def stroke(pts,w0,w1,soft):                                # distance to a polyline that changes width
    best=np.full_like(x,9.); n=len(pts)-1
    for k in range(n):
        (a,b),(p,q)=pts[k],pts[k+1]; dx,dy=p-a,q-b; t=np.clip(((x-a)*dx+(y-b)*dy)/(dx*dx+dy*dy),0,1)
        best=np.minimum(best,np.hypot(x-a-t*dx,y-b-t*dy)-(w0+(w1-w0)*(k+t)/n))
    return 1-sm(0,soft,best)
mirror=lambda p:[(-a,b) for a,b in p]
two=lambda p,*a:np.maximum(stroke(p,*a),stroke(mirror(p),*a))
ang,rad=np.arctan2(x,y+1.5),np.hypot(x,y+1.5)
hair=value(ang*34+40,rad*1.1)+.6*value(ang*75+90,rad*2.1)   # strands that grow outward
mott=value(x*1.1+30,y*1.1+30)+.5*value(x*3+60,y*3+60)
im=np.ones((H,W,3))*c('dcc8a8')
im=mix(im,c('a5835f'),.80*blob(0,4.6,6.2,2.3,1.2))          # tan brow
im=mix(im,c('efe2ca'),sm(5.8,8.8,rad)*.7)                  # pale rim
im*=(1+.17*hair)[...,None]
skin=np.clip(pair(3.5,1.7,3.1,2.5,.7)+blob(0,1.2,1.9,3.2,.8)+pair(2.7,-3.2,4.4,3.3,.7)+blob(0,-4.8,4.2,2.2,.6),0,1)
im=mix(im,c('d9ab94')*(1+.10*mott[...,None]),skin*.92)
im=mix(im,c('b98c68')*(1+.16*mott[...,None]),.85*np.clip(pair(3.0,-3.4,3.7,2.6,.8)+blob(0,-5.8,4.0,1.5,.9),0,1))   # muzzle
im=mix(im,c('e8c4a6'),.65*pair(2.9,-2.1,2.4,1.2,1.3))       # light on top of each cheek pad
im=mix(im,c('985f4e'),.60*blob(0,-3.0,1.0,1.9,1.4))         # pink dip under the nose
im=mix(im,c('6e4634'),.50*pair(3.6,2.9,2.5,1.0,1.2))        # shadow under the brow
im=mix(im,c('a8705e'),.55*pair(3.6,1.8,2.5,2.0,.5))         # eye sockets
im=mix(im,c('7a4a3c'),.30*two([(.55,1.4),(.45,3.0),(.7,4.4)],.05,.03,.5))
im=mix(im,c('e9c3ad'),.35*blob(0,.9,.7,2.2,1.2))            # nose bridge
im=mix(im,c('80503e'),.40*two([(1.9,-.3),(3.6,-.9),(5.3,-1.0),(6.2,-1.9)],.06,.03,.7))  # top edge of the pads
im=mix(im,c('8a5846'),.40*two([(2.1,.45),(3.7,-.05),(5.3,.6)],.05,.03,.45))             # eye bags
im=mix(im,c('4a2a20'),.75*two([(1.55,-1.35),(1.95,-1.0),(2.1,-.6)],.08,.05,.34))      # nostrils
im=mix(im,c('c99580'),.5*two([(1.15,-.75),(1.6,-.45)],.1,.05,.4))
im=mix(im,c('6a3d33'),.55*stroke([(0,-2.4),(0.03,-3.6),(0,-5.3)],.02,.09,.38))          # groove to the lip
mouth=[(q,-4.5-.06*q-.012*q*q) for q in np.linspace(0,5.2,14)]
im=mix(im,c('7d4e3d'),.60*two([(a,b-.25) for a,b in mouth],.18,.05,.75))                # shadow under the lip
im=mix(im,c('4e2a20'),.80*two(mouth,.06,.0,.26))
im=mix(im,c('c98f78'),.30*blob(0,-5.6,1.9,.55,1.1))         # lower lip
im*=(1+.07*value(x*9+20,y*9+20)+.06*hair*(1-skin))[...,None]
E=lambda rx,ry,s,oy=0:pair(3.6,1.9+oy,rx,ry,s)
im=mix(im,c('3a211b'),.9*E(2.02,1.72,.28)); im=mix(im,c('0c0807'),E(1.78,1.50,.14))      # dark lids, then the eye
im=mix(im,c('4a2c1c'),.55*E(1.25,.70,1.0,-.55))            # brown glow low in the eye
im=mix(im,c('0a0605'),.85*E(.80,.80,.5))
for sx in (3.6,-3.6):
    im=mix(im,c('a9b0b4'),.50*blob(sx+.5,2.5,.42,.28,1.4)); im=mix(im,c('6f7478'),.30*blob(sx-.6,1.25,.5,.2,1.2))
im=np.clip(im,0,1)
Image.fromarray((im*255).astype('uint8')).resize((204,216),Image.LANCZOS).save(sys.argv[1])
