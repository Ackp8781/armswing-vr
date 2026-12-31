# Paints the tiling surface textures and the three big faces of the playground, in the same
# strand style as the monkey. Usage: python paint_tiles.py OUT_DIR
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
out=sys.argv[1]; N=512; rng=np.random.default_rng(4); Y,X=np.mgrid[0:N,0:N]/N
def noise(fx,fy,seed):                      # smooth noise that repeats at the edges
    g=np.random.default_rng(seed).random((fy,fx)); u,v=X*fx,Y*fy; i,j=u.astype(int),v.astype(int); f,h=u-i,v-j; f,h=f*f*(3-2*f),h*h*(3-2*h)
    G=lambda a,b:g[b%fy,a%fx]; return (G(i,j)*(1-f)+G(i+1,j)*f)*(1-h)+(G(i,j+1)*(1-f)+G(i+1,j+1)*f)*h-.5
sm=lambda a,b,t:(lambda q:q*q*(3-2*q))(np.clip((t-a)/(b-a),0,1))
def strands(k,run,s): return noise(k,run,s)+.6*noise(k*2,run*2,s+1)+.35*noise(k*4,run*3,s+2)
def save(name,v,tint=(1,1,1),dark=(.42,.33,.28)):
    v=np.clip(v,0,1.15)[...,None]; lo=np.array(dark); hi=np.array(tint); im=lo+(hi-lo)*v; Image.fromarray((np.clip(im,0,1)*255).astype('u1')).save(f'{out}/{name}.png')
plank=(X*4)%1; seam=1-.75*(1-sm(0,.05,np.minimum(plank,1-plank)))
save('wood',(.72+.55*strands(40,4,10)+.25*noise(4,2,3))*seam)
chip=noise(9,9,21)+.7*noise(22,22,22)+.4*noise(50,50,23); rub=strands(60,3,24)
save('paint',.86+.22*rub+.12*noise(5,5,25)-.62*sm(.34,.44,chip+.18*rub))
crack=np.abs(noise(6,6,31)+.35*noise(17,17,32)); save('stone',.8+.35*noise(12,12,33)+.25*noise(60,60,34)-.4*(1-sm(0,.018,crack)),dark=(.38,.36,.35))
save('fur',.68+.75*strands(46,7,40),dark=(.3,.22,.18))
save('ground',.62+.5*noise(9,9,50)+.45*strands(64,22,51)+.3*noise(120,60,54),tint=(1,.98,.9),dark=(.34,.32,.3))
# ---- faces, painted large, then broken up with strands
def face(name,W,H,base,draw,cracks,fur):
    k=2; im=Image.new('RGB',(W*k,H*k),base); d=ImageDraw.Draw(im); draw(im,d,lambda *a:[q*k for q in a],k); im=im.resize((W,H),Image.LANCZOS)
    a=np.asarray(im)/255.; y,x=np.mgrid[0:H,0:W]; t=np.asarray(Image.fromarray(((np.clip(strands(50,8,60)*.5+.5,0,1))*255).astype('u1')).resize((W,H)))/255.-.5
    m=np.asarray(Image.fromarray(((np.clip(noise(7,7,70)+.6*noise(19,19,71),-.5,.5)+.5)*255).astype('u1')).resize((W,H),Image.BICUBIC))/255.-.5
    a=a*(1+(.55 if fur else .22)*t+.28*m)[...,None]
    if cracks:
        c=np.asarray(Image.fromarray(((np.clip(noise(5,5,81)+.3*noise(15,15,82)+.12*noise(40,40,83),-.5,.5)+.5)*65535).astype('u2').astype('i4')).resize((W,H),Image.BICUBIC))/65535.-.5; w=np.asarray(Image.fromarray(((noise(3,3,84)+.5)*255).astype('u1')).resize((W,H),Image.BICUBIC))/255.
        a*=(1-.75*(1-sm(.002,.009,np.abs(c)))*sm(.42,.55,w))[...,None]
    Image.fromarray((np.clip(a,0,1)*255).astype('u1')).save(f'{out}/{name}.png')
def soft(im,box,col,blur,k,alpha=255):
    m=Image.new('L',im.size,0); ImageDraw.Draw(m).ellipse([q*k for q in box],fill=alpha); m=m.filter(ImageFilter.GaussianBlur(blur*k)); im.paste(Image.new('RGB',im.size,col),(0,0),m)
def poly_soft(im,pts,col,blur,k,alpha=255):
    m=Image.new('L',im.size,0); ImageDraw.Draw(m).polygon([(x*k,y*k) for x,y in pts],fill=alpha); m=m.filter(ImageFilter.GaussianBlur(blur*k)); im.paste(Image.new('RGB',im.size,col),(0,0),m)
def eye(im,cx,cy,r,k,glint=True):
    soft(im,(cx-r*1.35,cy-r*1.3,cx+r*1.35,cy+r*1.4),(70,38,34),r*.3,k,200); soft(im,(cx-r,cy-r,cx+r,cy+r),(14,10,12),2,k)
    soft(im,(cx-r*.7,cy,cx+r*.7,cy+r*.85),(52,40,40),r*.2,k,120)
    if glint: soft(im,(cx+r*.25,cy-r*.6,cx+r*.55,cy-r*.3),(235,228,215),1,k)
# clown: outline x -362..362, z 0..688, so 724 x 688 on the picture. Mouth is x -165..165, z 0..262
def clown(im,d,s,k):
    q=lambda x,z:(362+x,688-z)
    for sx in (-1,1):
        a,b=q(sx*165,470); soft(im,(a-88,b-105,a+88,b+105),(74,122,122),10,k,235); poly_soft(im,[(a-20,b-60),(a+20,b-60),(a+7,b-215),(a-7,b-215)],(126,44,36),4,k); poly_soft(im,[(a-26,b+40),(a+26,b+40),(a+5,b+215),(a-5,b+215)],(126,44,36),6,k); eye(im,a,b,52,k)
        c,e=q(sx*268,250); soft(im,(c-62,e-62,c+62,e+62),(176,74,62),16,k,220)
    lip=[q(*p) for p in [(-215,0),(-215,205),(-250,300),(-235,318),(-135,318),(0,306),(135,318),(235,318),(250,300),(215,205),(215,0)]]; poly_soft(im,lip,(134,40,34),5,k)
    poly_soft(im,[q(*p) for p in [(-180,0),(-180,195),(-116,275),(116,275),(180,195),(180,0)]],(48,14,14),5,k)
face('face_gate',724,688,(214,198,168),clown,True,False)
# doll: x -140..140, z -20..215 -> 560 x 470
def doll(im,d,s,k):
    q=lambda x,z:(280+2*x,2*(215-z))
    for sx in (-1,1):
        a,b=q(sx*62,112); eye(im,a,b,50,k); poly_soft(im,[q(sx*22,150),q(sx*60,168),q(sx*100,152),q(sx*60,161)],(92,58,46),2,k)
        c,e=q(sx*98,55); soft(im,(c-46,e-40,c+46,e+40),(205,112,104),18,k,190)
        for i in range(-3,4): x,z=sx*62+i*9,112+27-abs(i)*2.2; poly_soft(im,[q(x-1,z),q(x+1,z),q(x+i*2.4,z+13)],(30,18,18),.6,k)
    a,b=q(0,70); soft(im,(a-16,b-9,a+16,b+13),(178,120,98),6,k,200)
    poly_soft(im,[q(*p) for p in [(-26,31),(-9,39),(0,35),(9,39),(26,31),(0,20)]],(140,52,50),3,k); poly_soft(im,[q(*p) for p in [(-24,31),(0,29.5),(24,31),(0,27.5)]],(58,20,22),1,k)
    poly_soft(im,[q(62,82),q(55,40),q(60,5),q(66,42)],(40,24,24),3,k,170)
face('face_doll',560,470,(224,178,152),doll,True,False)
# teddy: x -96..96, z 238..372 -> 576 x 402
def bear(im,d,s,k):
    q=lambda x,z:(288+3*x,3*(372-z))
    a,b=q(0,282); soft(im,(a-150,b-88,a+150,b+110),(222,204,170),26,k,230)
    a,b=q(-44,326); eye(im,a,b,40,k)
    a,b=q(44,326); soft(im,(a-46,b-46,a+46,b+46),(92,62,46),10,k,220)
    for t in (45,135): v=np.array([np.cos(t*np.pi/180),np.sin(t*np.pi/180)]); d.line([((a-v[0]*36)*k,(b-v[1]*36)*k),((a+v[0]*36)*k,(b+v[1]*36)*k)],fill=(22,14,14),width=9*k)
    d.line([(a*k,(b+36)*k),((a+10)*k,(b+90)*k),((a+2)*k,(b+124)*k)],fill=(62,30,26),width=4*k)
    a,b=q(0,300); poly_soft(im,[(a-34,b-16),(a+34,b-16),(a+22,b+14),(a,b+24),(a-22,b+14)],(36,22,20),3,k); d.line([(a*k,(b+20)*k),(a*k,(b+62)*k)],fill=(44,26,22),width=6*k)
    pts=[q(x,262-6*np.cos(x/54*np.pi/2)+2*abs(x)/54) for x in range(-54,55,6)]; d.line([(x*k,y*k) for x,y in pts],fill=(44,24,22),width=8*k)
    for x,y in pts[1::2]: d.line([((x-3)*k,(y-17)*k),((x+3)*k,(y+17)*k)],fill=(44,24,22),width=5*k)
face('face_teddy',576,402,(170,136,100),bear,False,True)
# spring animals, elephant and caterpillar: x0, x1, z0, z1 of the flat face, then what is on it
def animal(name,x0,x1,z0,z1,f,base,pale,eyes,mouth,cheeks):
    W,H=round((x1-x0)*f),round((z1-z0)*f); q=lambda x,z:((x-x0)*f,(z1-z)*f)
    def draw(im,d,s,k):
        mx,mz,mr,mh=pale[:4]; a,b=q(mx,mz); soft(im,(a-mr*f,b-mh*f,a+mr*f,b+mh*f),pale[4],mr*f*.22,k,235)
        for ex,ez,er in eyes:
            for sx in (-1,1): a,b=q(sx*ex,ez); eye(im,a,b,er*f,k,False); poly_soft(im,[(a-er*f*.25,b+er*f),(a+er*f*.25,b+er*f),(a+er*f*.1,b+er*f*2.5),(a-er*f*.1,b+er*f*2.5)],(74,36,32),er*f*.08,k,190)
        for cx,cz,cr in cheeks:
            for sx in (-1,1): a,b=q(sx*cx,cz); soft(im,(a-cr*f,b-cr*f,a+cr*f,b+cr*f),(186,96,84),cr*f*.35,k,190)
        if mouth: poly_soft(im,[q(*p) for p in mouth],(66,22,22),f*.6,k)
    face(name,W,H,base,draw,True,False)
animal('face_rabbit',-37,37,146,216,6,(196,180,152),(0,166,24,20,(236,216,196)),[(18,190,10)],[(-14,161),(0,166),(14,161),(9,149),(-9,149)],[(27,168,7)])
animal('face_duck',-33,33,142,210,6,(206,170,86),(0,162,26,18,(238,214,150)),[(17,188,9)],[(-18,160),(18,160),(13,146),(-13,146)],[(25,168,6)])
animal('face_frog',-44,44,86,136,6,(150,166,104),(0,104,36,15,(214,210,160)),[],[(-37,116),(-25,106),(0,103),(25,106),(37,116),(24,97),(0,93),(-24,97)],[(36,110,6)])
animal('face_elephant',-215,215,250,540,1.6,(132,138,146),(0,470,110,60,(168,170,172)),[(132,390,32)],None,[(170,300,30)])
animal('face_worm',-244,244,0,422,1.5,(150,166,96),(0,250,200,130,(214,208,150)),[(98,310,46)],[(-150,0),(-150,165),(-85,238),(85,238),(150,165),(150,0)],[(185,200,34)])
# soft round glow and the moon, both with a clear edge
yy,xx=np.mgrid[0:128,0:128]/64.-.992; R=np.hypot(xx,yy); g=np.clip(1-R,0,1)**2.2
Image.fromarray(np.dstack([np.full((128,128,3),255),g*255]).astype('u1')).save(f'{out}/glow.png')
yy,xx=np.mgrid[0:256,0:256]/128.-.996; R=np.hypot(xx,yy); crater=np.asarray(Image.fromarray(((noise(5,5,90)+.6*noise(12,12,91)+.5).clip(0,1)*255).astype('u1')).resize((256,256)))/255.
m=(.8+.35*(crater-.5)*2)[...,None]*np.array([.93,.93,.82]); Image.fromarray((np.dstack([np.clip(m,0,1),1-sm(.93,.99,R)])*255).astype('u1')).save(f'{out}/moon.png')
