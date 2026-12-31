# Paints the tiling surface textures of the playground, in the same
# strand style as the monkey. Usage: python paint_tiles.py OUT_DIR
import sys, numpy as np
from PIL import Image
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
# soft round glow and the moon, both with a clear edge
yy,xx=np.mgrid[0:128,0:128]/64.-.992; R=np.hypot(xx,yy); g=np.clip(1-R,0,1)**2.2
Image.fromarray(np.dstack([np.full((128,128,3),255),g*255]).astype('u1')).save(f'{out}/glow.png')
yy,xx=np.mgrid[0:256,0:256]/128.-.996; R=np.hypot(xx,yy); crater=np.asarray(Image.fromarray(((noise(5,5,90)+.6*noise(12,12,91)+.5).clip(0,1)*255).astype('u1')).resize((256,256)))/255.
m=(.8+.35*(crater-.5)*2)[...,None]*np.array([.93,.93,.82]); Image.fromarray((np.dstack([np.clip(m,0,1),1-sm(.93,.99,R)])*255).astype('u1')).save(f'{out}/moon.png')
