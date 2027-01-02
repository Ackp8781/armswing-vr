# What is left when the goo in the tunnels tears somebody apart (Wreck.cs): the head with the spine that hangs from it, the neck it came off, and the trunk in two halves, with what falls out of it.
# python wreck.py OUTDIR [LOOK.npz]. Lengths are centimetres in the axes of the 3D design, as in arms.py. Writes wreck.bytes for SceneMaker.Wreck; afterwards let Unity build the scenes again (SceneMaker.Make).
import sys, numpy as np
import arms as ar
from arms import Face, C, mix, unit, vi, go, Rag, Lump, smooth, to_game, turn_game, four, weld, layout, rim, cut, pack, things, look, raw, SIDES
UP, DOWN = np.array([0, 0, 1.]), np.array([0, 0, -1.]); ones = lambda d: np.ones(d.shape[:-1])

# ---------------------------------------------------------------- where it tears
def behead():
    """The skin as others see it, cut round the neck, and which triangles belong to the head."""
    skin, _, names = vi.load(ar.APE, 'Skin'); h = 8 + names.index('Head'); skin.refine(lambda p: np.where((p[:, 2] > 69) & (p[:, 2] < 83) & (np.abs(p[:, 0]) < 14), 3.2, 99)); before = skin.d.copy(); ring = Rag(-190, 190, 17, .10, 5)
    f = lambda d: d[..., h] - .58 - ring(vi.turn_of(d[..., :3])); skin.cut(f, lambda d: d[..., h].max(1) > .02); d = skin.d; on = f(d).mean(1) > 0; d, keep = vi.collapse(d, before); return d, on[keep], names
def collar():
    """The edge of the neck that stays on the body. Your own skin is closed there, so this lies on it."""
    skin, _, names = vi.load(ar.APE, 'SkinOwn'); skin.refine(lambda p: np.where(p[:, 2] > 71, 2.6, 99)); before = skin.d.copy(); ring = Rag(-190, 190, 15, .32, 8); top = skin.d[..., 2].max()
    f = lambda d: d[..., 2] - (top - 1.0) - np.clip(ring(vi.turn_of(d[..., :3])), -1.2, .6); skin.cut(f, lambda d: d[..., 2].min(1) > 70); d = skin.d; on = f(d).mean(1) > 0; d, keep = vi.collapse(d, before); return rim(d, on[keep], ones)[0], top
WAIST = Rag(-190, 190, 15, 1.9, 21); waist = lambda p: 43.5 + 2.3 * np.sin(np.radians(vi.turn_of(p) + 50)) + np.clip(WAIST(vi.turn_of(p)), -4.2, 4.2)
SOFT = 10.                                          # the skin stretches as far as this from the tear
near = lambda p: 1 - smooth(1., SOFT, np.abs(p[..., 2] - waist(p)))
def halves():
    """Your own skin without arms, cut round the waist, and which triangles belong to the upper half."""
    d, on, names, _ = cut('SkinOwn', 'L'); d, on, names, _ = cut('SkinOwn', 'R', d[~on]); skin = vi.Soup(d[~on]); skin.refine(lambda p: np.where((p[:, 2] > 33) & (p[:, 2] < 54), 3.4, 99)); before = skin.d.copy()
    f = lambda d: d[..., 2] - waist(d[..., :3]); skin.cut(f, lambda d: (d[..., 2] > 30).all(1) & (d[..., 2] < 57).all(1) & (np.abs(d[..., 0]) < 16).all(1)); d = skin.d; on = f(d).mean(1) > 0; d, keep = vi.collapse(d, before); return d, on[keep], names

def skin(name, d, w, edges):
    """One piece of skin, as arms.skin makes them, but with its own bones."""
    flat = d.reshape(-1, d.shape[-1]); p, n, uv = flat[:, :3], flat[:, 3:6], flat[:, 6:8]; far = np.full((len(p), 2), 99.)
    for i, edge in enumerate(edges):
        for q in edge: v = p - q; v[:, 2] *= np.where(v[:, 2] < 0, .5, 1.3); far[:, i] = np.minimum(far[:, i], np.linalg.norm(v, axis=1))
    lay = np.concatenate([layout(p, 'skin'), far], 1); first, tri = weld(p, n, uv, lay, w); tri = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 2] != tri[:, 0])]; j, q, _ = four(np.concatenate([w[first], np.zeros((len(first), max(0, 4 - w.shape[1])))], 1)); p, n = p[first], n[first]
    things.update({name + '_at': to_game(p), name + '_normal': turn_game(n), name + '_uv': uv[first], name + '_lay': lay[first], name + '_red': np.zeros((len(p), 2)), name + '_bone': j, name + '_weight': q, name + '_tri': tri}); look[name] = (p, tri, None); print(name, len(first), 'corners', len(tri), 'triangles')

# ---------------------------------------------------------------- what is raw
def part(name, lo, hi):
    """The piece of something long that lies between these heights."""
    p, t = go.parts()[name]; z = p[t].mean(1)[:, 2]; u, i = np.unique(t[(z > lo) & (z < hi)], return_inverse=True); return p[u], i.reshape(-1, 3)
def pipe(path, wide, hole=.62, sides=9, seed=0):
    """A tube with an open torn end: the windpipe. Its rings stand out."""
    r = np.random.default_rng(seed); n = len(path); a = np.arange(sides) / sides * 6.2832; p, c = [], []; u = np.array([1., 0, 0])
    for k in range(n):
        d = unit(path[min(k + 1, n - 1)] - path[max(k - 1, 0)]); u = unit(u - d * (u @ d)); v = np.cross(d, u); R = wide * (1.10 if k % 2 else .93); ragged = d * r.uniform(-.25, .45, sides)[:, None] * (k == n - 1)
        p.append(path[k] + R * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v) + ragged); c.append(mix(np.tile(C['pale' if k % 2 else 'edge'], (sides, 1)), C['blood'], r.uniform(.1, .6, sides)))
    for deep in (0, 1, 2): q = p[n - 1 - deep] if deep == 0 else p[n - 1 - deep]; m = path[n - 1 - deep]; p.append(m + (q - m) * hole); c.append(np.tile(C['blood' if deep == 0 else 'dark'], (sides, 1)))
    row = lambda x, y: np.concatenate([np.stack([x * sides + np.arange(sides), x * sides + (np.arange(sides) + 1) % sides, y * sides + (np.arange(sides) + 1) % sides], 1), np.stack([x * sides + np.arange(sides), y * sides + (np.arange(sides) + 1) % sides, y * sides + np.arange(sides)], 1)])
    return np.concatenate(p), np.concatenate([row(k, k + 1) for k in range(n - 1)] + [row(n - 1, n), row(n, n + 1), row(n + 1, n + 2)]), np.concatenate(c)

class Torn(Face):
    """A raw end with other things in it than an arm. share: the weights of places that do not hang loose. rise: how far its middle stands out. flat: all of it stands out so far, whatever the edge does."""
    def __init__(self, P, a, seed, share, bones, rise=0., flat=False): self.share, self.bones, self.rise, self.flat = share, bones, rise, flat; super().__init__(P, np.ones(len(P)), a, seed, False)
    def at(self, x, y, high=0.):
        x, y = np.asarray(x, float), np.asarray(y, float); o = np.argsort(self.ang); f = np.hypot(x, y); edge = np.interp(np.arctan2(y, x), self.ang[o], self.up[o], period=6.2832); return super().at(x, y, np.asarray(high) + (self.rise if self.flat else self.rise * (1 - f * f) + edge * smooth(.35, .95, f)))
    def weights(self, q, t=None):
        w = np.zeros((len(q), self.bones)); s = self.share(q); w[:, :s.shape[1]] = s
        if t is not None and self.bones == 6: x, y = (q - self.c) @ self.e1, (q - self.c) @ self.e2; k = int(((np.arctan2(y.mean(), x.mean()) + 6.2832) / 1.5708) % 4); w *= 1 - t[:, None]; w[:, 2 + k] += t
        return w
    def rings(self, outer, inner):
        """From the rolled edge of the skin inwards. outer: how far out from the edge, how high, how ragged, the colour. inner: how far from the middle, 0 to 1, how high, the colour."""
        K = len(self.P); r = self.r; raw_ = lambda a: np.convolve(np.tile(r.normal(size=K), 3), [.25, .5, .25], 'same')[K:2 * K] * a; p, col = [], []; x0, y0 = np.cos(self.ang), np.sin(self.ang)
        for out, high, ragged, c in outer:
            q = self.P + self.out * out + self.a * (high + raw_(ragged))[:, None]; stain = np.clip(.45 + 1.2 * self.lump(q) + .5 * self.fine(q), 0, 1) if c == 'fat' else np.clip(.3 + self.fine(q), 0, 1); p.append(q); col.append(mix(np.tile(C[c], (K, 1)), C['blood'], stain))
        for f, high, c in inner:
            x, y = x0 * f, y0 * f; i, near_, gap = self.bundles(x, y); wall = smooth(.0, .22, gap); q = self.at(x, y, high + (self.swell[i] + .6 * smooth(.36, .05, near_)) * wall * .7 + .5 * self.lump(self.at(x, y)) + .3 * self.fine(self.at(x, y)) - .35 * (1 - wall)); p.append(q)
            k = mix(np.tile(C['dark'], (K, 1)), C[c], .35 + .9 * self.tone[i] * wall + .5 * self.fine(q)); k = mix(k, C['pale'], (self.fine(q * 1.7) - .1) * 1.5 * wall * (c == 'flesh')); col.append(mix(k, C['sinew'], (1 - wall) * .5 * (self.lump(q) > -.25) * (c == 'flesh')))
        m = p[-1].mean(0); n = len(p); k = np.arange(K); k2 = (k + 1) % K; q = np.concatenate(p + [m[None]])
        t = np.concatenate([np.concatenate([np.stack([j * K + k, j * K + k2, (j + 1) * K + k2], 1), np.stack([j * K + k, (j + 1) * K + k2, (j + 1) * K + k], 1)]) for j in range(n - 1)] + [np.stack([(n - 1) * K + k, (n - 1) * K + k2, np.full(K, n * K)], 1)]); self.add('meat', q, t, np.concatenate(col + [C['dark'][None]]))
    def spread(self, n, lo, hi): r = self.r; f = np.arange(n) * 2.39996 + r.uniform(0, 6); q = np.sqrt(np.linspace(lo ** 2, hi ** 2, n)) * r.uniform(.95, 1.05, n); return zip(q * np.cos(f), q * np.sin(f))
    def thing(self, kind, p, t, w=None, blood=.35):
        c = go.paint(kind, p); self.add(kind, p, t, mix(c, C['blood'], blood + .8 * self.fine(p)), w=self.weights(p) if w is None else w)
SKIN = [(.10, -1.9, 1.0, 'crust'), (.34, -.75, .45, 'edge'), (.26, .15, .30, 'edge'), (-.30, .15, .25, 'fat'), (-.95, -.25, .3, 'fat')]
first = lambda n: lambda q: np.eye(1, n).repeat(len(q), 0)

def head(P):
    """Under the head: muscles, the windpipe, and a long piece of the spine that came out with it. Bones: the head, and two places where the spine bends."""
    tail = lambda q: (lambda a, b: np.stack([1 - a, a * (1 - b), a * b], 1))(smooth(75, 69, q[:, 2]), smooth(67, 60.5, q[:, 2])); f = Torn(P, DOWN, 31, first(3), 3, .6); f.rings(SKIN, [(.78, -.1, 'flesh'), (.62, .1, 'flesh'), (.46, .0, 'flesh'), (.30, .1, 'flesh'), (.15, .1, 'flesh')])
    for n, kind in (('spine_bone', 'bone'), ('spine_meat', 'meat')): p, t = part(n, 54, 80.5); f.thing(kind, p, t, tail(p), .25 if kind == 'bone' else .1)
    z = np.linspace(0, 1, 8); path = np.stack([.5 * np.sin(z * 2.2), -2.2 + 1.6 * z ** 2, 77 - 10.5 * z], 1); p, t, c = pipe(path, 1.45, seed=3); f.add('gut', p, t, c, w=tail(p * [1, 1, 1] + [0, 0, 3]))
    for x, y in f.spread(26, .25, .88): f.strand(x, y, f.r.uniform(1.5, 4.5), f.r.uniform(.3, .6), 'meat', 'flesh' if f.r.random() < .6 else 'pale', 'dark', lean=.1)
    for x, y in f.spread(11, .3, .8): f.strand(x, y, f.r.uniform(5, 12), f.r.uniform(.13, .24), 'goo', 'sinew', 'blood', lean=.05, curl=1.2, rings=7, sides=3)
    for x, y in f.spread(4, .4, .6): f.strand(x, y, f.r.uniform(4, 8), f.r.uniform(.3, .4), 'goo', 'vein', 'dark', lean=.1, curl=.9, sides=5, blunt=True)
    for k in np.linspace(0, len(P), 9, endpoint=False).astype(int): f.shred(int(k + f.r.integers(0, 3)) % len(P), f.r.uniform(1.5, 4.5), f.r.uniform(1.2, 2.8))
    return go.dress(f.items, 9.)
def neck(P, top):
    """On the body: a wet heap of muscle with the end of the spine and the windpipe in it. It covers the neck that you have when nothing is wrong."""
    f = Torn(P, UP, 33, first(4), 4, 0, True); f.rise = top - f.c[2] + .55; lift = top - f.P[:, 2]; f.rings(SKIN[:2] + [(.55, .15, .2, 'edge'), (.62, lift * .6 + .2, .1, 'flesh'), (.40, lift + .45, .12, 'fat')], [(.84, .2, 'fat'), (.72, .35, 'flesh'), (.58, .6, 'flesh'), (.44, .55, 'flesh'), (.28, .45, 'flesh'), (.14, .4, 'flesh')])
    for n, kind in (('spine_bone', 'bone'), ('spine_meat', 'meat')): p, t = part(n, 72, 83); f.thing(kind, p * [1, 1, 1] + [0, -.6, 1.0], t, None, .25 if kind == 'bone' else .1)
    z = np.linspace(0, 1, 5); path = np.stack([.3 * z, -1.3 - .5 * z, top - 1 + 3.6 * z], 1); p, t, c = pipe(path, 1.45, seed=4); f.add('gut', p, t, c)
    for x, y in f.spread(30, .2, .9): f.strand(x, y, f.r.uniform(1.3, 4.2), f.r.uniform(.3, .65), 'meat', 'flesh' if f.r.random() < .6 else 'pale', 'dark', lean=.35)
    for x, y in f.spread(10, .3, .85): f.strand(x, y, f.r.uniform(3.5, 8), f.r.uniform(.13, .24), 'goo', 'sinew', 'blood', lean=.5, curl=1.6, rings=7, sides=3)
    for x, y in f.spread(4, .4, .6): f.strand(x, y, f.r.uniform(2.5, 4.5), f.r.uniform(.3, .4), 'goo', 'vein', 'dark', lean=.2, curl=.9, sides=5, blunt=True)
    for k in np.linspace(0, len(P), 9, endpoint=False).astype(int): f.shred(int(k + f.r.integers(0, 3)) % len(P), f.r.uniform(1.5, 4.0), f.r.uniform(1.2, 2.8))
    return go.dress(f.items, 9.)
def half(P, upper):
    """One end of the trunk. Bones: the half itself, its edge, and four loose strips. Returns the mesh and where the strips hang."""
    share = lambda q: (lambda k: np.stack([1 - k, k], 1))(near(q)); solid = lambda q: np.eye(1, 6).repeat(len(q), 0); f = Torn(P, DOWN if upper else UP, 41 if upper else 43, share, 6)
    deep = 9. if upper else 5.; f.rings(SKIN + [(-1.7, -1.3, .4, 'flesh'), (-2.1, -.45 * deep, .4, 'flesh'), (-2.9, -.85 * deep, .4, 'dark')], [(.42, -deep, 'dark'), (.2, -deep - .5, 'dark')])
    if upper:
        for s in ('left', 'right'):
            for k, kind in (('bone', 'bone'), ('meat', 'meat')): p, t = part(f'ribs_{s}_{k}', 30, 55); f.thing(kind, p * [.97, .97, 1], t, solid(p), .25 if kind == 'bone' else .1)
        for n, kind in (('spine_bone', 'bone'), ('spine_meat', 'meat')): p, t = part(n, 29.5, 57); f.thing(kind, p, t, solid(p), .25 if kind == 'bone' else .1)
    else:
        for n, kind in (('spine_bone', 'bone'), ('spine_meat', 'meat')): p, t = part(n, 30, 46.5); f.thing(kind, p, t, solid(p), .25 if kind == 'bone' else .1)
        p, t = go.bundle(6, 32, 46.5, wide=8.4, thick=1.5, sides=6); f.thing('gut', p + [0, 1.2, 0], t, solid(p), -.1)
    for x, y in f.spread(34, .74, .93): f.strand(x, y, f.r.uniform(1.5, 5.5), f.r.uniform(.3, .7), 'meat', 'flesh' if f.r.random() < .6 else 'pale', 'dark', lean=.1)
    for x, y in f.spread(13, .6, .92): f.strand(x, y, f.r.uniform(6, 13), f.r.uniform(.14, .26), 'goo', 'sinew', 'blood', lean=.05, curl=1.3, rings=7, sides=3)
    for k in np.linspace(0, len(P), 13, endpoint=False).astype(int): f.shred(int(k + f.r.integers(0, 3)) % len(P), f.r.uniform(2.5, 7.5), f.r.uniform(1.6, 3.8))
    turn = (np.arange(4) + .5) * 1.5708; return go.dress(f.items, 9.), np.stack([to_game(f.at(.9 * np.cos(turn), .9 * np.sin(turn))), np.repeat(turn_game(f.a)[None], 4, 0)], 1).reshape(-1, 3)

if __name__ == '__main__':
    d, on, names = behead(); P, _ = rim(d, on, ones); print('head: edge of', len(P), 'corners, middle', P.mean(0).round(1)); up = d[on]; skin('head', up, np.ones((len(up) * 3, 1)), [P]); raw('head_raw', head(P)); things['head_bends'] = to_game(np.array([[0, 7.5, 72.], [0, 10., 64.]]))
    P, top = collar(); print('neck: edge of', len(P), 'corners, middle', P.mean(0).round(1), 'closed at', top.round(1)); raw('neck_raw', neck(P, top)); things['neck_ring'] = to_game(P[np.linspace(0, len(P), 10, endpoint=False).astype(int)]); things['neck_top'] = to_game(np.array([[0, 2.5, top + 1.]]))
    arms_ = [rim(*(lambda d, on, _, arm: (d, on, arm))(*cut('Skin', side)))[0] for side in SIDES]; d, on, names = halves(); P, _ = rim(d, on, ones); print('waist: edge of', len(P), 'corners, middle', P.mean(0).round(1), 'from', P[:, 2].min().round(1), 'to', P[:, 2].max().round(1))
    for name, m in (('top', on), ('low', ~on)):
        q = d[m]; flat = q.reshape(-1, q.shape[-1]); k = near(flat[:, :3])[:, None]; w = np.concatenate([flat[:, 8:8 + len(names)] * (1 - k) if name == 'top' else 1 - k, k], 1); skin(name, q, w, arms_); o, strips = half(P, name == 'top'); raw(name + '_raw', o); things[name + '_strips'] = strips
    things['waist'] = to_game(P.mean(0)[None]); things['waist_ring'] = to_game(P[np.linspace(0, len(P), 14, endpoint=False).astype(int)]); middles = []
    for i, (n, kind) in enumerate((('heart', 'heart'), ('lung_left', 'lung'), ('lung_right', 'lung'), ('liver', 'liver'), ('stomach', 'gut'))):
        p, t = go.parts()[n]; c = (p.min(0) + p.max(0)) / 2; raw(f'organ_{i}', go.dress([(kind, p, t, np.tile([1., 0, 0, 0], (len(p), 1)))])); things[f'organ_{i}_at'] = to_game(look[f'organ_{i}'][0] - c + [0, 3, 73]); middles.append(to_game(c))
    things['organs'] = np.array(middles); pack(sys.argv[1] + '/wreck.bytes', things)
    if len(sys.argv) > 2: np.savez(sys.argv[2], **{f'{n}_{k}': x for n, v in look.items() for k, x in zip('ptc', v) if x is not None})
