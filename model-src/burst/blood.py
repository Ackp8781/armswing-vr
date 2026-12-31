# All blood of the scene: flying drops, mist, and when it reaches which spot of the ground. Reads scene.npz, writes blood.npz and tex/stain.png
import numpy as np, os, sys, cv2, warnings; warnings.simplefilter('ignore')
D = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, D)
from rig import *; import victim as vi, anim as a
z = dict(np.load(D + '/scene.npz')); FPS = 30; F = len(z['at']); names, mnames = list(z['names']), list(z['mnames']); r = np.random.default_rng(77); G9 = 9.8
class One:
    """One bone read back from the finished scene."""
    def __init__(self, at, turn, size, pivot): self.at, self.turn, self.size, self.pivot = at, turn, size, pivot
    def frame(self, f, q): return self.at[f] + mat(self.turn[f]) @ (self.size[f] * (q - self.pivot))
    def way(self, d): return lambda t: mat(self.turn[min(F - 1, int(t * FPS))]) @ unit(np.array(d, float))
    def spot(self, q):
        q = np.array(q, float)
        def at(t): k = np.clip(t * FPS, 0, F - 1.001); i = int(k); return self.frame(i, q) * (1 - k + i) + self.frame(i + 1, q) * (k - i)
        return at
def ape(n): i = names.index(n); return One(z['at'][:, i], z['turn'][:, i], z['size'][:, i], z['pivot'][i])
def mon(n): i = mnames.index(n); return One(z['mat_'][:, i], z['mturn'][:, i], z['msize'][:, i], z['mpivot'][i])
g = lambda *q: vi.to_game(np.array(q, float)); up = lambda t: V(0, 1, 0); drops, mist = [], []
def spray(n, t0, t1, spot, way, speed, wide=.35, size=(.004, .011), near=.02, pulse=None, carry=0.):
    for _ in range(n):
        t = r.uniform(t0, t1)
        if pulse: k = np.floor((t - t0) / pulse); t = t0 + pulse * (k + .30 * r.random() ** 1.5)
        s = r.uniform(*speed) * (1 if not pulse else 1 - .45 * (t - t0) / (t1 - t0)); v = unit(way(t) + wide * r.normal(size=3)) * s; p = spot(t) + r.normal(size=3) * near
        if carry: v = v + carry * (spot(t) - spot(t - .05)) / .05
        if p[1] < .01: continue
        drops.append([*p, *v, t, size[0] + (size[1] - size[0]) * r.random() ** 2.2])
def puff(n, t0, t1, spot, way, speed, size):
    for _ in range(n): t = r.uniform(t0, t1); mist.append([*(spot(t) + r.normal(size=3) * .02), *(way(t) * r.uniform(*speed) + r.normal(size=3) * .15), t, size * r.uniform(.7, 1.2)])
add = lambda f, d: (lambda t: unit(f(t) + V(*d)))
up_, mid, low = ape('Up'), ape('Mid'), ape('Low'); front = lambda b: b.way((0, 0, 1)); head = ape('HeadL')
spray(26, 1.14, 1.34, head.spot(g(0, -11.5, 80)), add(head.way((0, 0, 1)), (0, .25, 0)), (.8, 2.1), .30); puff(1, 1.16, 1.2, head.spot(g(0, -13, 80)), head.way((0, 0, 1)), (.4, .7), .07)
spray(22, 2.10, 2.95, head.spot(g(0, -11.5, 79)), add(head.way((0, 0, 1)), (0, .1, 0)), (.3, 1.2), .30, (.004, .009))                      # it goes on running out of the mouth
for s, n, t in ((1, 'L', 1.44), (-1, 'R', 1.66)): spray(18, t, t + .14, ape('Sleeve' + n).spot(g(16 * s, 1, 66)), lambda t, s=s: unit(V(.9 * s, .8, .5)), (.8, 2.4), .45, (.003, .008))
spray(75, 3.02, 3.28, mid.spot(g(0, -7, 48)), add(front(mid), (0, .35, 0)), (1.2, 3.6), .38, (.004, .013), .03); puff(3, 3.03, 3.15, mid.spot(g(0, -9, 48)), front(mid), (.5, 1.0), .12)
for s in (1, -1): spray(80, 3.40, 3.98, up_.spot(g(5 * s, -6, 56)), lambda t, s=s: unit(front(mid)(t) * .8 + V(.9 * s, .55, 0)), (1.0, 3.4), .40, (.004, .014), .05)
puff(4, 3.55, 3.95, mid.spot(g(0, -9, 52)), front(mid), (.4, 1.0), .16)
spray(60, 3.75, 4.6, low.spot(g(0, -6, 33)), add(front(low), (0, .1, 0)), (.3, 1.3), .5, (.005, .014), .05)
for s in (1, -1): spray(62, 4.34, 4.98, up_.spot(g(1.5 * s, 0, 94)), lambda t, s=s: unit(V(.75 * s, 1.1, .45)), (1.0, 3.3), .38, (.004, .013), .03)
puff(4, 4.36, 4.9, up_.spot(g(0, -2, 95)), up, (.4, .9), .14)
for s, n in ((1, 'L'), (-1, 'R')):
    t = a.RIP[n]; S = ape('Stump' + n).spot(g(17.5 * s, 3.6, 62)); E = ape('Upper' + n).spot(g(17 * s, 3.6, 62)); out = lambda t, s=s: unit(V(.95 * s, .55, .25))
    spray(52, t - .04, t + .14, S, out, (1.0, 4.2), .42, (.004, .015), .03); puff(3, t, t + .08, S, out, (.5, 1.1), .15); spray(120, t + .16, t + 2.6, S, out, (1.5, 2.7), .10, (.004, .010), .012, .34); spray(34, t + .02, t + .75, E, up, (.1, .7), .5, (.004, .010), .02, None, .6)
for s, n, ts in ((1, 'L', (6.32, 8.05)), (-1, 'R', (5.90, 7.52))):
    for t in ts:
        P = mon('Hand' + n).spot(z['mpivot'][mnames.index('Hand' + n)] + V(0, -.16, .05))
        for _ in range(16): an = r.uniform(0, 2 * np.pi); p = P(t); v = V(np.cos(an) * r.uniform(.6, 1.9), r.uniform(.4, 1.5), np.sin(an) * r.uniform(.6, 1.9)); drops.append([p[0] + np.cos(an) * .06, .015, p[2] + np.sin(an) * .06, *v, t + r.uniform(0, .02), r.uniform(.003, .009)])
H, J = mon('Head'), mon('Jaw'); hp, jp = z['mpivot'][mnames.index('Head')], z['mpivot'][mnames.index('Jaw')]
spray(46, 9.26, 9.42, H.spot(hp + V(0, .1, .15)), lambda t: unit(V(-.9, .2, .5)), (.8, 2.6), .5, (.004, .010), .08); spray(60, 10.44, 10.62, H.spot(hp + V(0, .05, .2)), lambda t: unit(V(0, 1, .65)), (1.0, 3.4), .5, (.004, .011), .09)
mouth = J.spot(jp + V(0, -.10, .06)); spray(110, 11.16, 12.30, mouth, lambda t: unit(V(0, .06, 1)), (1.6, 4.2), .20, (.003, .010), .05); puff(6, 11.2, 12.2, mouth, lambda t: V(0, 0, 1), (.8, 1.4), .15)
for n, q in (('HandL', (.02, -.28, .03)), ('HandR', (-.02, -.28, .03)), ('Jaw', (0, -.30, .10)), ('Chest', (.05, -.2, .16)), ('Hips', (0, -.10, .10)), ('ForeL', (0, 0, 0)), ('ForeR', (0, 0, 0))):
    i = mnames.index(n); spray(22, 7.6 if n in ('Jaw', 'Chest', 'Hips') else 9.7, 13.5, mon(n).spot(z['mpivot'][i] + V(*q)), up, (.0, .15), .8, (.004, .008), .03)
drops = np.array(drops); mist = np.array(mist); y, vy = drops[:, 1], drops[:, 4]; life = (vy + np.sqrt(vy * vy + 2 * G9 * np.maximum(y - .004, 1e-4))) / G9
# ---------------------------------------------------------------- the ground: 4.4 m wide, its middle 0.7 m in front of the monkey
N, W, CX, CZ = 1024, 4.4, 0., .7; gx, gz = np.meshgrid((np.arange(N) + .5) / N * W - W / 2 + CX, (np.arange(N) + .5) / N * W - W / 2 + CZ); T = np.full((N, N), 99.)
def soft(cells, seed): q = np.random.default_rng(seed).normal(size=(cells + 3, cells + 3)).astype('f4'); return cv2.resize(q, (N, N), interpolation=cv2.INTER_CUBIC)
n1, n2, n3 = soft(9, 1), soft(26, 2), soft(80, 3); lump = .55 * n1 + .35 * n2 + .18 * n3; crumb = .35 * soft(44, 4) + .60 * n3 + .42 * soft(170, 5)
def pool(cx, cz, R, t0, slow, rough=.16):
    """Blood that spreads: a spot is reached when the edge gets there."""
    global T
    d = np.hypot(gx - cx, gz - cz) * (1 + rough * lump + np.clip(.36 - .9 * R, .06, .26) * crumb) / R; m = d < .985; T = np.where(m, np.minimum(T, t0 - slow * np.log(np.clip(1 - d, 1e-3, 1))), T)
def splat(x, zz, t, rad, vx, vz):
    global T
    if abs(x - CX) > W / 2 - .05 or abs(zz - CZ) > W / 2 - .05: return
    sp = np.hypot(vx, vz); long = 1 + min(sp * .55, 1.6); dx, dz = (vx / sp, vz / sp) if sp > .05 else (1., 0.); R = rad * long * 2.2; i0, i1 = int((x - R - CX + W / 2) / W * N), int((x + R - CX + W / 2) / W * N) + 2; j0, j1 = int((zz - R - CZ + W / 2) / W * N), int((zz + R - CZ + W / 2) / W * N) + 2
    i0, j0 = max(i0, 0), max(j0, 0); u, v = gx[j0:j1, i0:i1] - x, gz[j0:j1, i0:i1] - zz; al, ac = u * dx + v * dz, -u * dz + v * dx; an = np.arctan2(ac, al); k = r.uniform(0, 6.28); edge = 1 + .22 * np.sin(an * 5 + k) + .16 * np.sin(an * 9 + 2 * k); m = np.hypot(al / long, ac) < rad * edge
    for _ in range(3 if rad > .012 else 1): an2, dd = r.uniform(0, 6.28), rad * r.uniform(1.5, 2.4); m |= np.hypot(u - np.cos(an2) * dd - dx * rad * long * .6, v - np.sin(an2) * dd - dz * rad * long * .6) < rad * r.uniform(.12, .30)
    T[j0:j1, i0:i1] = np.where(m, np.minimum(T[j0:j1, i0:i1], t), T[j0:j1, i0:i1])
for q, l in zip(drops, life): splat(q[0] + q[3] * l, q[2] + q[5] * l, q[6] + l, q[7] * r.uniform(1.5, 2.9), q[3], q[5])
pool(.02, .20, .74, 3.70, 3.4); pool(.12, .52, .42, 4.0, 2.2); pool(-.22, .42, .40, 4.1, 2.6); pool(0, -.12, .46, 5.0, 3.0)
for s, n in ((1, 'L'), (-1, 'R')): t = a.RIP[n]; p = ape('Stump' + n).spot(g(17 * s, 4, 62))(t + 1); pool(p[0] + .10 * s, p[2], .30, t + .3, 1.6); q = ape('Upper' + n).spot(g(17 * s, 4, 62))(12.5); pool(q[0], q[2], .20, t + .95, 1.8)
for t, x, _, zz, rad in z['land']: pool(x, zz, rad * 1.15, t, .8, .22)
for s, n, ts in ((1, 'L', (6.32, 8.05)), (-1, 'R', (5.90, 7.52))):      # palms with long fingers, where the hands came down
    for t in ts:
        i = mnames.index('Hand' + n); f = int(t * FPS) + 1; W0, R0, k = z['mat_'][f, i], mat(z['mturn'][f, i]), z['msize'][f, i][0]; palm = W0 + R0 @ (k * V(-.035 * s, -.13, .03)); T = np.where(np.hypot((gx - palm[0]) / 1.0, (gz - palm[2]) / 1.35) * (1 + .15 * n2) < .062 * k * 1.6, np.minimum(T, t), T)
        for j in range(4):
            an = (j - 1.5) * .22; tip = palm + V(np.sin(an), 0, np.cos(an)) * .40 * k; dx, dz = tip[0] - palm[0], tip[2] - palm[2]; u = np.clip(((gx - palm[0]) * dx + (gz - palm[2]) * dz) / (dx * dx + dz * dz), 0, 1); T = np.where(np.hypot(gx - palm[0] - u * dx, gz - palm[2] - u * dz) * (1 + .3 * n3) < .017 * k * (1.15 - .4 * u), np.minimum(T, t), T)
for n, t in (('FootL', 8.38), ('FootR', 8.74), ('FootL', 10.02)): i = mnames.index(n); p = z['mat_'][int(t * FPS) + 1, i]; pool(p[0], p[2] + .07, .16, t, .25, .2)
wet = (T < 98).astype('uint8'); d = cv2.distanceTransform(wet, cv2.DIST_L2, 5) * W / N; high = np.clip(d / .016, 0, 1); high = high * (2 - high) * .8 + .20 * np.clip(d / .08, 0, 1) + .035 * lump * np.clip(d / .03, 0, 1); high = cv2.GaussianBlur(high.astype('f4'), (0, 0), 1.2)
sx, sz = np.gradient(high, axis=1), np.gradient(high, axis=0); nx, nz = np.clip(-sx * 2.6, -1, 1), np.clip(-sz * 2.6, -1, 1); near = cv2.GaussianBlur(wet.astype('f4'), (0, 0), 1.0)
Tn = T.copy(); m = wet == 0                                               # just outside a splat the time is that of the splat, so its edge stays sharp
for _ in range(3): q = cv2.erode(Tn.astype('f4'), np.ones((3, 3))); Tn = np.where(Tn > 98, q, Tn)
tt = np.clip(Tn / 14.5, 0, 1); im = np.stack([tt, nx * .5 + .5, nz * .5 + .5, np.clip(near * 1.0, 0, 1)], -1); os.makedirs(D + '/tex', exist_ok=True); from PIL import Image; Image.fromarray((im * 255).round().astype('uint8')[::-1]).save(D + '/tex/stain.png')   # first row of the file is far +z
np.savez(D + '/blood.npz', drops=np.concatenate([drops, life[:, None]], 1), mist=mist); print(len(drops), 'drops', len(mist), 'mist, longest flight', life.max().round(2), 'blood covers', round(float(wet.mean()) * W * W, 2), 'm2')
if len(sys.argv) > 1:
    o = []
    for t in (3.6, 4.6, 6.0, 7.5, 9.5, 13): o.append(cv2.resize(np.where((T < t)[..., None], np.array([20, 20, 150]) * (.55 + .45 * (high / high.max()))[..., None], np.array([60, 80, 90])).astype('uint8')[::-1], (420, 420), interpolation=cv2.INTER_AREA))
    cv2.imwrite(sys.argv[1], np.hstack(o))
