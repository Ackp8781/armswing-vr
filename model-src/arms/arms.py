# Arms that come off: cuts the game's own monkey at its shoulders and makes what is raw inside. python arms.py OUTDIR [LOOK.npz]
# It uses the tools and the modelled bone and flesh of ../burst. Lengths are centimetres in the axes of the 3D design: front is -Y, Z is up, +X is its left side.
# Writes arms.bytes for SceneMaker.Arms: skin and skinown (the whole monkey, as others see it and as you see yourself, with hands that can close), and for each side (L, R) body and own (the same without this arm),
# arm (the skin of the arm), stump (what is raw on the body) and end (what is raw on the arm); and bare and ownbare, the same monkey without either arm. Afterwards let Unity build the scenes again (SceneMaker.Make) and look at it with ArmCheck.MakeAndRun.
import os, sys, warnings, numpy as np
D = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, D + '/../burst'); warnings.simplefilter('ignore')
import victim as vi, gore as go
from victim import Rag, Lump, smooth, to_game, turn_game
from share import pack, four, weld, layout
APE = D + '/../../unity-vr/Assets/Models/ape.glb.bytes'
SIDES = {'L': 1, 'R': -1}; TEETH = {'L': Rag(-190, 190, 23, .55, 7), 'R': Rag(-190, 190, 25, .55, 12)}
unit = lambda v: v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)
def line(s): return np.array([22.6 * s, 4.6, 56.4]), unit(np.array([.90 * s, .10, -.42]))      # the middle of the cut, and the way the arm goes from it: outside the arm pit, where the arm is round

# ---------------------------------------------------------------- hands that can close
# In hand space, cm: the palm looks down (-Y), the fingers point to -Z, the thumb is on +X. The right hand is mirrored into this.
to_hand = lambda p, s: np.stack([(36 * s - p[..., 0]) * s, p[..., 2] - 2.5, 5 + p[..., 1]], -1)
turn_back = lambda v, s: np.stack([-v[..., 0] * s, v[..., 2], v[..., 1]], -1)                  # a direction from there to design axes
JOINTS = (-2.3, -6.85, -11.4, -13.8); CLOSED = np.radians([30, 84, 130])                          # where a finger bends, and how far each part of it points down when it is closed round an arm
def knuckles(skin, names):
    """One more joint in each finger, so that it can bend. A straight hand looks as before."""
    for side, s in SIDES.items():
        i = 8 + names.index('Hand' + side); q = lambda d: to_hand(d[..., :3], s)
        for z in JOINTS[:2]: skin.cut(lambda d: q(d)[..., 2] - z, lambda d: (d[..., i] > .95).all(1) & (q(d)[..., 2] < 2).all(1) & (np.abs(q(d)[..., 0]) < 5.5).all(1))
def closed(p, n, s):
    """Where the corners of a hand are, and which way they face, when it is closed round an arm that lies across its palm."""
    q = to_hand(p, s); m = np.stack([-n[:, 0] * s, n[:, 2], n[:, 1]], 1); o, k = q.copy(), m.copy()
    def turn(at, pivot, to, a, w=1.):
        c, d = np.cos(a), np.sin(a); v = q[at] - pivot; o[at] = q[at] + (np.stack([v[:, 0], c * v[:, 1] + d * v[:, 2], c * v[:, 2] - d * v[:, 1]], 1) + to - q[at]) * np.reshape(w, (-1, 1)); u = m[at]; k[at] = np.stack([u[:, 0], c * u[:, 1] + d * u[:, 2], c * u[:, 2] - d * u[:, 1]], 1)
    H = np.array([0, -2., JOINTS[0]]); finger = np.abs(q[:, 0]) < 5.5; parts = np.concatenate([[0], CLOSED, [CLOSED[-1]]])
    for j, z in enumerate(JOINTS):
        turn(finger & (np.abs(q[:, 2] - z) < .12), np.array([0, -2., z]), H, (parts[j] + parts[j + 1]) / 2)
        if j < 3: H = H + (JOINTS[j] - JOINTS[j + 1]) * np.array([0, -np.sin(CLOSED[j]), -np.cos(CLOSED[j])])
    # the thumb goes down on the other side
    for z, wide, mid, to, a in ((2.6, 4.7, (6.3, -.7, 2.6), (5.9, -1.9, 4.3), 40), (-1.8, 6, (7.9, -.8, -1.8), (5.7, -6.3, 4.7), 88), (-4., 7, (8.4, -.95, -4.), (5.4, -8.3, 3.7), 112)):
        at = (q[:, 0] > wide) & (np.abs(q[:, 2] - z) < .12) & (q[:, 1] < .9); turn(at, np.array(mid), np.array(to), np.radians(a), smooth(4.2, 7.3, q[at, 0]) if z > 0 else 1.)
    back = lambda v: turn_back(v, s); return p + back(o - q), unit(back(k))

# ---------------------------------------------------------------- the skin in two
def cut(which, side, of=None):
    """The skin as triangles, cut round one shoulder, and which of them belong to the arm. of: what there is of the skin, when the other arm is off already."""
    s = SIDES[side]; skin, _, names = vi.load(APE, which); I = [8 + names.index(n + side) for n in ('Upper', 'Fore', 'Twist', 'Hand')]; arm = lambda d: d[..., I].sum(-1); o, ax = line(s); knuckles(skin, names)
    if of is not None: skin.d = of
    skin.refine(lambda p: np.where(np.linalg.norm(p - o, axis=1) < 13, 3.6, 99)); before = skin.d.copy()
    e1 = unit(np.cross(ax, [0, 1, 0])); e2 = np.cross(ax, e1); f = lambda d: (d[..., :3] - o) @ ax - TEETH[side](np.degrees(np.arctan2((d[..., :3] - o) @ e1, (d[..., :3] - o) @ e2)))
    skin.cut(f, lambda d: (np.linalg.norm(d[..., :3] - o, axis=-1) < 12).any(1) & (arm(d).mean(1) > .2)); d = skin.d; on = (f(d).mean(1) > 0) & (arm(d).mean(1) > .5); d, keep = vi.collapse(d, before); return d, on[keep], names, arm

def rim(d, on, arm):
    """The torn edge: its corners in order, and how much each of them belongs to the arm."""
    flat = d.reshape(-1, d.shape[-1]); ids = vi.weld(flat[:, :3], 3).reshape(-1, 3); where = {}; [where.setdefault(i, k) for k, i in enumerate(ids.reshape(-1))]
    e = np.concatenate([ids[:, [0, 1]], ids[:, [1, 2]], ids[:, [2, 0]]]); mine = np.tile(on, 3); body = {tuple(sorted(x)) for x in e[~mine]}; after = {}
    for a, b in e[mine]:
        if tuple(sorted((a, b))) in body: after.setdefault(a, []).append(b)
    best = []
    while after:
        at = next(iter(after)); loop = []
        while at in after: loop.append(at); n = after[at].pop(); after[at] or after.pop(at); at = n
        if len(loop) > len(best): best = loop
    k = [where[i] for i in best]; return flat[k, :3], arm(flat[k])

# ---------------------------------------------------------------- raw ends
BONES = ['Body', 'Upper', 'Shred0', 'Shred1', 'Shred2', 'Shred3']
mix = lambda a, b, k: a + (b - a) * np.clip(np.asarray(k), 0, 1)[..., None]
C = {n: go.rgb(h) for n, h in dict(crust='2b0606', edge='5d100d', fat='c49a5e', blood='5a0707', dark='2c0405', flesh='8a1713', pale='b5564a', sinew='d9bf98', hide='3a2115', vein='33101c').items()}

class Face:
    """One raw end. P: the torn edge, u: its share of the arm, a: the way it looks."""
    def __init__(self, P, u, a, seed, arm):
        self.r = np.random.default_rng(seed); self.arm = arm; self.a = a; self.c = c = P.mean(0); self.items = []
        self.e1 = unit(np.cross(a, [0, 1, .2])); self.e2 = np.cross(a, self.e1); rel = P - c; x, y = rel @ self.e1, rel @ self.e2
        if (x * np.roll(y, -1) - y * np.roll(x, -1)).sum() < 0: P, u, rel, x, y = (q[::-1] for q in (P, u, rel, x, y))
        self.P, self.u, self.up = P, u, rel @ a; self.out = unit(rel - self.up[:, None] * a); self.R = np.hypot(x, y); self.ang = np.arctan2(y, x); self.mean = u.mean(); self.size = self.R.mean()
        # the flesh is made of bundles: each place belongs to the nearest one
        n = 6; f = np.arange(n) / n * 6.283 + self.r.uniform(-.35, .35, n); q = self.r.uniform(.52, .68, n); self.heads = np.stack([q * np.cos(f), q * np.sin(f)], 1); self.swell = self.r.uniform(-.25, .9, n); self.tone = self.r.uniform(0, 1, n)
        self.lump, self.fine = Lump(seed + 20, 2.6), Lump(seed + 21, 1.1)
    def at(self, x, y, high=0.):
        """A place on the raw end: x and y from -1 to 1 across it."""
        x, y = np.asarray(x, float), np.asarray(y, float); f = np.arctan2(y, x); o = np.argsort(self.ang); R = np.interp(f, self.ang[o], self.R[o], period=6.2832); return self.c + (x * R)[..., None] * self.e1 + (y * R)[..., None] * self.e2 + (np.asarray(high) + 0 * x)[..., None] * self.a
    def bundles(self, x, y):
        d = np.sqrt((x[..., None] - self.heads[:, 0]) ** 2 + (y[..., None] - self.heads[:, 1]) ** 2); o = np.argsort(d, -1); near, second = (np.take_along_axis(d, o[..., [k]], -1)[..., 0] for k in (0, 1)); return o[..., 0], near, second - near
    def weights(self, q, t=None):
        """t: 0 where it holds on to the flesh, 1 at a loose tip."""
        x, y = (q - self.c) @ self.e1, (q - self.c) @ self.e2; w = np.zeros((len(q), 6)); w[:, 1] = self.mean; w[:, 0] = 1 - self.mean
        if t is not None: k = int(((np.arctan2(y.mean(), x.mean()) + 6.2832) / 1.5708) % 4); w *= 1 - t[:, None]; w[:, 2 + k] = t
        return w
    def add(self, kind, p, t, col, tip=None, w=None): self.items.append((kind, p, np.asarray(t), self.weights(p, tip) if w is None else w, np.clip(col, 0, 1)))

    def cap(self):
        """Rings from the rolled edge of the skin to the middle."""
        K = len(self.P); r = self.r; raw = lambda a: np.convolve(np.tile(r.normal(size=K), 3), [.25, .5, .25], 'same')[K:2 * K] * a; x0, y0 = np.cos(self.ang), np.sin(self.ang)
        rings, cols, ws = [], [], []; edge = np.stack([1 - self.u, self.u] + [0 * self.u] * 4, 1); mid = self.weights(self.P)
        for out, high, c, k in ((.06, -1.15 + raw(.55), 'crust', 0), (.30, -.45 + raw(.25), 'edge', 0), (.20, .16 + raw(.20), 'edge', .1), (-.30, .12 + raw(.18), 'fat', .2), (-.85, -.35 + raw(.25), 'fat', .5)):
            rings.append(self.P + self.out * (out + (0 if high is None else 0)) + self.a * high[:, None]); q = rings[-1]; stain = np.clip(.45 + 1.2 * self.lump(q) + .5 * self.fine(q), 0, 1) if c == 'fat' else np.clip(.3 + self.fine(q), 0, 1); cols.append(mix(np.tile(C[c], (K, 1)), C['blood'], stain)); ws.append(edge + (mid - edge) * k)
        for f in (.80, .66, .52, .39, .26, .14):
            x, y = x0 * f, y0 * f; i, near, gap = self.bundles(x, y); q = self.at(x, y); flat = (self.up * f * .8); wall = smooth(.0, .22, gap)
            h = -.7 + 1.0 * smooth(.85, .66, f) * 0 + (self.swell[i] + .75 * smooth(.36, .05, near)) * wall + .55 * self.lump(q) + .35 * self.fine(q) - .35 * (1 - wall) + .35 * smooth(.45, .1, f); q = q + self.a * (h + flat)[:, None]; rings.append(q)
            c = mix(np.tile(C['dark'], (K, 1)), C['flesh'], .35 + .9 * self.tone[i] * wall + .5 * self.fine(q)); c = mix(c, C['pale'], (self.fine(q * 1.7) - .1) * 1.5 * wall); c = mix(c, C['sinew'], (1 - wall) * .55 * (self.lump(q) > -.25)); cols.append(mix(c, C['dark'], -h * .35)); ws.append(mid)
        m = rings[-1].mean(0) + self.a * .2; p = np.concatenate(rings + [m[None]]); n = len(rings); k = np.arange(K); k2 = (k + 1) % K
        t = np.concatenate([np.concatenate([np.stack([j * K + k, j * K + k2, (j + 1) * K + k2], 1), np.stack([j * K + k, (j + 1) * K + k2, (j + 1) * K + k], 1)]) for j in range(n - 1)] + [np.stack([(n - 1) * K + k, (n - 1) * K + k2, np.full(K, n * K)], 1)])
        self.add('meat', p, t, np.concatenate(cols + [C['dark'][None]]), w=np.concatenate(ws + [mid[:1]]))

    def strand(self, x, y, long, thick, kind, colour, tip, lean=.25, curl=.5, rings=5, sides=4, blunt=False, high=-.5):
        """A torn fibre that grows out of the flesh."""
        r = self.r; way = unit(self.a + lean * (x * self.e1 + y * self.e2) + r.normal(size=3) * .12); side = unit(np.cross(way, r.normal(size=3))); q = self.at(x, y, high); path = [q]; z = np.linspace(0, 1, rings); turn = r.uniform(-1, 1, 2) * curl
        for k in range(1, rings): way = unit(way + side * turn[0] / rings * 2 + np.cross(way, side) * turn[1] / rings * 2); path.append(path[-1] + way * long / (rings - 1))
        path = np.array(path); wide = thick * (1 - .25 * z if blunt else np.where(z < .99, (1 - z) ** .6 * (1 + .25 * np.sin(z * 9 + r.uniform(0, 6))), .02)); u = unit(np.cross(path[1] - path[0], [.3, .2, 1.])); p = []; a = np.arange(sides) / sides * 6.2832
        for k in range(rings): d = unit(path[min(k + 1, rings - 1)] - path[max(k - 1, 0)]); u = unit(u - d * (u @ d)); v = np.cross(d, u); p.append(path[k] + wide[k] * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v * .7))
        p = np.concatenate(p); i = (np.arange(rings - 1)[:, None] * sides + np.arange(sides)).ravel(); j = (np.arange(rings - 1)[:, None] * sides + (np.arange(sides) + 1) % sides).ravel(); t = np.concatenate([np.stack([i, j, j + sides], 1), np.stack([i, j + sides, i + sides], 1)]); zz = np.repeat(z, sides)
        col = mix(mix(np.tile(C[colour], (len(p), 1)), C['blood'], .30 + .9 * self.fine(p) + .35 * (1 - zz)), C[tip], (zz - .55) * 1.6); self.add(kind, p, t, col, tip=.75 * zz ** 1.5)

    def shred(self, k, long, wide):
        """A strip of skin that stayed on the edge, fat on its inside."""
        K = len(self.P); r = self.r; n = 4; base = self.P[k] - self.out[k] * .25; out = self.out[k]; side = np.cross(self.a, out); lean = r.uniform(-.1, .75) if not self.arm else r.uniform(-.1, .45); p, col, tip = [], [], []; way = self.a.copy(); q = base - self.a * .5
        for j in range(n + 1):
            z = j / n; w = wide * (1 - z) ** .7 * (1 + .3 * r.uniform(-1, 1)) + .05; shift = side * r.uniform(-.25, .25)
            for thick, c in ((.11, 'hide'), (-.13, 'fat')):
                for sgn in (-1, 1): p.append(q + shift + side * sgn * w / 2 + out * thick); col.append(mix(C[c], C['blood'], .35 + .5 * z + .3 * r.uniform(-1, 1))); tip.append(.7 * z ** 1.3)
            way = unit(way + out * lean * 2 / n + side * r.uniform(-.2, .2)); q = q + way * (long + .5) / n
        t = []
        for j in range(n):
            a, b = j * 4, j * 4 + 4; t += [(a, a + 1, b + 1), (a, b + 1, b), (a + 2, b + 3, a + 3), (a + 2, b + 2, b + 3), (a + 1, a + 3, b + 3), (a + 1, b + 3, b + 1), (a, b + 2, a + 2), (a, b, b + 2)]
        p = np.array(p); self.add('flap', p, np.array(t), np.array(col), tip=np.array(tip))

    def fill(self):
        r = self.r; parts = go.parts(); self.cap()
        def spread(n, lo, hi): f = np.arange(n) * 2.39996 + r.uniform(0, 6); q = np.sqrt(np.linspace(lo ** 2, hi ** 2, n)) * r.uniform(.93, 1.07, n); return zip(q * np.cos(f), q * np.sin(f))
        # the broken bone in the middle of it, with the flesh that is still on it
        for k, kind, size, deep in (('bone', 'bone', 1.32 if self.arm else 1.12, .9 if self.arm else 2.6), ('meat', 'meat', .78, 1.5)):
            p, t = parts['arm_stump_' + k]; q = go.turned(p, self.a, self.c - self.a * deep, size); c = go.paint(kind, q * 1.3)
            if k == 'bone': top = smooth(1.5, 5.5, (q - self.c) @ self.a); c = mix(c, C['blood'], .75 - .95 * top + .5 * self.fine(q))
            self.add(kind, q, t, c)
        for x, y in spread(26, .22, .84): self.strand(x, y, r.uniform(1.2, 3.6), r.uniform(.28, .62), 'meat', 'flesh' if r.random() < .6 else 'pale', 'dark', lean=.15)
        for x, y in spread(7, .30, .74): self.strand(x, y, r.uniform(3.6, 7.0 if self.arm else 5.5), r.uniform(.14, .24), 'goo', 'sinew', 'blood', lean=.1, curl=1.3, rings=7, sides=3)
        for x, y in spread(3, .36, .5): self.strand(x, y, r.uniform(2.4, 3.8), r.uniform(.28, .36), 'goo', 'vein', 'dark', lean=.1, curl=.8, sides=5, blunt=True)
        for k in np.linspace(0, len(self.P), 9 if self.arm else 7, endpoint=False).astype(int): self.shred(int(k + r.integers(0, 3)) % len(self.P), r.uniform(1.2, 3.8), r.uniform(1.0, 2.3))
        return go.dress(self.items, 9.)

# ---------------------------------------------------------------- everything into one file
things, look = {}, {}
def skin(name, d, names, edges):
    """One skin of loose triangles -> corners of the game. lay: where the picture of the veins lies, and how far it is from the left and from the right tear in cm (blood runs down easier).
    red: how much of the left and of the right hand it is. grip: how far each corner moves and turns when that hand closes."""
    flat = d.reshape(-1, d.shape[-1]); p, n, uv, w = flat[:, :3], flat[:, 3:6], flat[:, 6:8], flat[:, 8:8 + len(names)]; far = np.full((len(p), 2), 99.)
    for i, edge in enumerate(edges):
        for q in edge: v = p - q; v[:, 2] *= np.where(v[:, 2] < 0, .5, 1.3); far[:, i] = np.minimum(far[:, i], np.linalg.norm(v, axis=1))
    red = np.stack([w[:, [names.index('Hand' + k), names.index('Twist' + k)]] @ [1, .55] for k in SIDES], 1)
    lay = np.concatenate([layout(p, 'skin'), far], 1); first, tri = weld(p, n, uv, lay, w); tri = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 2] != tri[:, 0])]; j, q, _ = four(w[first]); p, n = p[first], n[first]
    things.update({name + '_at': to_game(p), name + '_normal': turn_game(n), name + '_uv': uv[first], name + '_lay': lay[first], name + '_red': red[first], name + '_bone': j, name + '_weight': q, name + '_tri': tri}); look[name] = (p, tri, None); shut = p.copy()
    for k, s in SIDES.items():
        hand = w[first][:, names.index('Hand' + k)] > .9
        if not hand.any(): continue
        a, b = p.copy(), n.copy(); a[hand], b[hand] = closed(p[hand], n[hand], s); things[name + '_grip_' + k] = np.concatenate([to_game(a) - to_game(p), turn_game(b - n)], 1); shut[hand] = a[hand]
    look[name + 'shut'] = (shut, tri, None); print(name, len(first), 'corners', len(tri), 'triangles')
def raw(name, o):
    j, q, lost = four(o['w']); t = o['tan']; things.update({name + '_at': o['g'], name + '_normal': turn_game(o['n']), name + '_tangent': np.concatenate([turn_game(t[:, :3]), t[:, 3:]], 1), name + '_uv': o['uv'], name + '_color': o['col'], name + '_bone': j, name + '_weight': q, name + '_tri': o['tri']}); look[name] = (o['p'], o['tri'], o['col'])

if __name__ == '__main__':
    cuts = {side: cut('Skin', side) for side in SIDES}; rims = {side: rim(d, on, arm) for side, (d, on, _, arm) in cuts.items()}; edges = [rims[side][0] for side in SIDES]
    for which, name in (('Skin', 'skin'), ('SkinOwn', 'skinown')): whole, _, names = vi.load(APE, which); knuckles(whole, names); skin(name, whole.d, names, edges)
    for side, s in SIDES.items():
        d, on, names, arm = cuts[side]; P, u = rims[side]; o, ax = line(s); print(side, 'edge of', len(P), 'corners, middle', P.mean(0).round(1), 'about', np.linalg.norm(P - P.mean(0), axis=1).mean().round(1), 'cm wide')
        skin('body_' + side, d[~on], names, edges); skin('arm_' + side, d[on], names, edges); mine, on2, names, _ = cut('SkinOwn', side); skin('own_' + side, mine[~on2], names, edges)
        things['bones'] = '\n'.join(names); pivots = []
        for name, a, seed in (('stump_', ax, 3), ('end_', -ax, 5)):
            f = Face(P, u, a, seed + (s < 0) * 10, name == 'end_'); raw(name + side, f.fill()); turn = (np.arange(4) + .5) * 1.5708; pivots.append(np.stack([to_game(f.at(.55 * np.cos(turn), .55 * np.sin(turn))), np.repeat(turn_game(a)[None], 4, 0)], 1)); things[name + side + '_middle'] = np.stack([to_game(f.c), turn_game(a)])
        things['shreds_' + side] = np.stack(pivots).reshape(-1, 3)                          # stump, end: four each: the place it hangs from, and the way it points
    for which, name in (('Skin', 'bare'), ('SkinOwn', 'ownbare')): d, on, names, _ = cut(which, 'L'); d, on, names, _ = cut(which, 'R', d[~on]); skin(name, d[~on], names, edges)
    # loose bits that fly when it tears
    parts = go.parts(); bits = [['chunk_1'], ['chunk_2'], ['chunk_3'], ['chunk_4'], ['chunk_5_bone', 'chunk_5_meat'], ['chunk_6_bone', 'chunk_6_meat']]
    for i, b in enumerate(bits): raw(f'bit_{i}', go.dress([('bone' if n.endswith('bone') else 'meat', parts[n][0] * .8, parts[n][1], np.tile([1., 0, 0, 0], (len(parts[n][0]), 1))) for n in b])); things[f'bit_{i}_at'] = to_game(look[f'bit_{i}'][0] + [0, 3, 73])
    pack(sys.argv[1] + '/arms.bytes', things)
    if len(sys.argv) > 2: np.savez(sys.argv[2], **{f'{n}_{k}': x for n, v in look.items() for k, x in zip('ptc', v) if x is not None})
