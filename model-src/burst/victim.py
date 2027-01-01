# Cuts the game's own monkey into pieces that can tear open: petals on the chest and belly, two halves of the head, two arms.
# Closed, it looks exactly like the monkey. Lengths are centimetres in the axes of the 3D design: front is -Y, Z is up, +X is its left side.
import numpy as np, glb

rng = np.random.default_rng(5)
smooth = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1))
NECK = np.array([0, 3.0, 73.0])
to_design = lambda p: np.stack([p[..., 0] * 100, 3 - 100 * p[..., 2], 73 + 100 * p[..., 1]], -1)
to_game = lambda p: np.stack([p[..., 0] / 100, (p[..., 2] - 73) / 100, (3 - p[..., 1]) / 100], -1)
turn_game = lambda n: np.stack([n[..., 0], n[..., 2], -n[..., 1]], -1)     # a direction from design to game axes
turn_design = lambda n: np.stack([n[..., 0], -n[..., 2], n[..., 1]], -1)

# ---------------------------------------------------------------- ragged lines
class Rag:
    """A ragged line: a value for every place along it, with sharp uneven teeth, some of them long."""
    def __init__(self, lo, hi, step, amount, seed):
        r = np.random.default_rng(seed); at = [lo]
        while at[-1] < hi: at.append(at[-1] + step * r.choice([.45, .7, 1, 1.5, 2.1], p=[.2, .25, .25, .2, .1]) * r.uniform(.8, 1.2))
        at = np.array(at); n = len(at); v = amount * r.choice([.25, .6, 1, 1.9], n, p=[.25, .35, .25, .15]) * r.choice([1, 1, -1], n) * np.where(np.arange(n) % 2, 1, -1)
        v += amount * .9 * np.interp(at, np.linspace(lo, hi, 9), r.uniform(-1, 1, 9)); self.at, self.v = at, v
    def __call__(self, x): return np.interp(x, self.at, self.v)
front, top_l, top_r, low_l, low_r = Rag(20, 104, 2.1, 1.15, 1), Rag(-10, 130, 13, 1.3, 2), Rag(-10, 130, 12, 1.3, 3), Rag(-10, 130, 13, 1.4, 4), Rag(-10, 130, 11, 1.4, 5)
back_of_head, ring_l, ring_r, neck_ring = Rag(60, 104, 2.4, 1.0, 6), Rag(-190, 190, 24, .10, 7), Rag(-190, 190, 27, .10, 8), Rag(-190, 190, 26, .13, 9)
axis_y = lambda z: np.interp(z, [22, 36, 50, 62, 72, 78, 100], [2, 2.6, 3, 3.6, 3.4, 1.5, .5])   # middle of the body at each height
turn_of = lambda p: np.degrees(np.arctan2(p[..., 0], -(p[..., 1] - axis_y(p[..., 2]))))              # 0 in front, +90 on its left side, 180 behind
hinge = lambda z: np.interp(z, [22, 46, 58, 66, 74], [104, 104, 88, 64, 54])                         # how far round the petals open
seam = lambda z: front(z) * smooth(22, 27, z)
line_top = lambda p, side: 57.5 + 1.5 * (side < 0) + .040 * np.abs(turn_of(p)) + np.where(side > 0, top_l(np.abs(turn_of(p))), top_r(np.abs(turn_of(p))))
line_low = lambda p, side: 42.5 - 3.5 * (side < 0) + .030 * np.abs(turn_of(p)) + np.where(side > 0, low_l(np.abs(turn_of(p))), low_r(np.abs(turn_of(p))))

# ---------------------------------------------------------------- triangles that carry everything with them: columns of T are listed in COL
class Soup:
    """Loose triangles, shape (n, 3 corners, columns). Cutting and splitting keeps every column right."""
    def __init__(self, data): self.d = data
    def cut(self, f, where=None):
        """Cuts along f = 0. f gives a number per corner; where says which triangles may be cut. Returns nothing, triangles never cross the line afterwards."""
        d = self.d; v = f(d); hit = (v.min(1) < -1e-6) & (v.max(1) > 1e-6)
        if where is not None: hit &= where(d)
        keep, t, s = d[~hit], d[hit], v[hit]; s = np.where(np.abs(s) < 1e-6, 1e-6, s); out = [keep]
        neg = (s < 0).sum(1)
        for lone in (1, 2):                                   # one corner on the other side of two
            m = neg == lone; a, q = t[m], s[m]; k = np.argmin(q if lone == 1 else -q, 1); r = np.arange(len(a))
            A, B, C = a[r, k], a[r, (k + 1) % 3], a[r, (k + 2) % 3]; qa, qb, qc = q[r, k], q[r, (k + 1) % 3], q[r, (k + 2) % 3]
            ab, ac = A + (B - A) * (qa / (qa - qb))[:, None], A + (C - A) * (qa / (qa - qc))[:, None]
            out += [np.stack([A, ab, ac], 1), np.stack([ab, B, C], 1), np.stack([ab, C, ac], 1)]
        self.d = np.concatenate(out); n = np.linalg.norm(np.cross(self.d[:, 1, :3] - self.d[:, 0, :3], self.d[:, 2, :3] - self.d[:, 0, :3]), axis=1); self.d = self.d[n > 1e-7]
    def refine(self, limit):
        """Halves every edge that is longer than limit(middle of the edge). Neighbours agree, so no gaps appear."""
        for _ in range(5):
            d = self.d; e = [(0, 1), (1, 2), (2, 0)]; mid = [(d[:, a] + d[:, b]) / 2 for a, b in e]
            long = np.stack([np.linalg.norm(d[:, a, :3] - d[:, b, :3], axis=1) > limit(m[:, :3]) for (a, b), m in zip(e, mid)], 1)
            if not long.any(): break
            out = [d[~long.any(1)]]
            for code in range(1, 8):
                want = [bool(code >> i & 1) for i in range(3)]; m = (long == want).all(1)
                if not m.any(): continue
                q = d[m]; M = [x[m] for x in mid]; n = sum(want)
                if n == 3: tri = [(q[:, 0], M[0], M[2]), (M[0], q[:, 1], M[1]), (M[2], M[1], q[:, 2]), (M[0], M[1], M[2])]
                elif n == 1:
                    i = want.index(True); a, b, c = i, (i + 1) % 3, (i + 2) % 3; tri = [(q[:, a], M[i], q[:, c]), (M[i], q[:, b], q[:, c])]
                else:
                    i = want.index(False); a, b, c = i, (i + 1) % 3, (i + 2) % 3; tri = [(M[b], q[:, c], M[c]), (q[:, a], q[:, b], M[b]), (q[:, a], M[b], M[c])]
                out += [np.stack(t, 1) for t in tri]
            self.d = np.concatenate(out)

def load(path, which='Skin'):
    m, bones, _ = glb.read(path); s = m[which]; names = [n for n, _ in bones]
    w = np.zeros((len(s['POSITION']), len(names))); j = s['JOINTS_0'].astype(int)
    for i in range(4): np.add.at(w, (np.arange(len(w)), j[:, i]), s['WEIGHTS_0'][:, i])
    w /= w.sum(1, keepdims=True)
    col = np.concatenate([to_design(s['POSITION']), turn_design(s['NORMAL']), s['TEXCOORD_0'], w], 1)
    skin = Soup(col[s['tri']]); extra = {}
    for n in ('Head', 'Face'):
        q = m[n]; v = np.zeros((len(q['POSITION']), len(names))); v[:, names.index('Head')] = 1
        extra[n] = Soup(np.concatenate([to_design(q['POSITION']), turn_design(q['NORMAL']), q['TEXCOORD_0'], v], 1)[q['tri']])
    return skin, extra, names
P, N, UV = slice(0, 3), slice(3, 6), slice(6, 8)

# ---------------------------------------------------------------- the bones of the torn monkey, each with the spot it turns about
PETALS = ['L1', 'L2', 'L3', 'R1', 'R2', 'R3']
MID = {'L1': 65.5, 'L2': 51, 'L3': 33, 'R1': 66, 'R2': 49, 'R3': 31}
def on_skin(turn, z, deep=0.):
    """A place on the skin of the chest: how far round, how high, how deep under it."""
    a = np.radians(turn); w = np.interp(z, [22, 24, 28, 36, 45, 55, 65, 70, 77], [4.5, 5.9, 8.4, 11.2, 13.4, 14.7, 15.1, 12.4, 7.7]) - deep
    c = axis_y(z); f = np.interp(z, [22, 24, 28, 36, 45, 55, 65, 70, 77], [2, 3.1, 4.9, 6.6, 7.7, 7.7, 6.5, 5.6, 4.6]) + c - deep; b = np.interp(z, [22, 24, 28, 36, 45, 55, 65, 70, 77], [6, 7.1, 8.9, 11.1, 12.8, 14.2, 14, 12.9, 10]) - c - deep
    return np.array([w * np.sin(a), c - (f if np.cos(a) > 0 else b) * np.cos(a), z])
BONES, PIVOT, GROUP = [], [], []       # GROUP: the bone of the whole monkey it moves with until it tears
def bone(name, at, group): BONES.append(name); PIVOT.append(np.asarray(at, float)); GROUP.append(group)
bone('Low', (0, 3, 30), 'Body'); bone('Mid', (0, 4, 50), 'Body'); bone('Up', (0, 4, 68), 'Body')
for n in PETALS:
    s = 1 if n[0] == 'L' else -1; h = float(hinge(MID[n])); bone(n + 'a', on_skin(s * h, MID[n], .5), 'Body'); bone(n + 'b', on_skin(s * h * .46, MID[n], .5), 'Body')
bone('HeadL', (3, 4, 76), 'Head'); bone('HeadR', (-3, 4, 76), 'Head'); bone('NeckL', (4, 5, 73), 'Body'); bone('NeckR', (-4, 5, 73), 'Body'); bone('CuffR', (-4, 5, 73), 'Body'); bone('CollarR', (-3, 4, 76), 'Head')
for s, n in ((1, 'L'), (-1, 'R')):
    S, E = np.array([15 * s, 3, 66.]), np.array([29 * s, 6.4, 41.9])
    bone('Upper' + n, S, 'Upper' + n); bone('Fore' + n, E, 'Fore' + n); bone('Twist' + n, E, 'Twist' + n); bone('Hand' + n, (36 * s, 4, 7.2), 'Hand' + n)
    bone('Stump' + n, S, 'Upper' + n); bone('Sleeve' + n, S, 'Body')
B = {n: i for i, n in enumerate(BONES)}

def torso_weights(p, side, row):
    """Weights of a place on (or under) the skin of the trunk. row: 1 chest, 2 middle, 3 belly."""
    w = np.zeros((len(p), len(BONES))); z = p[:, 2]; a = np.clip(1 - np.abs(turn_of(p)) / hinge(z), 0, 1)
    up, low = smooth(48, 64, z), 1 - smooth(34, 50, z); back = 1 - smooth(0, .34, a); far = smooth(.42, .78, a); near = np.clip(1 - back - far, 0, 1)
    w[:, B['Low']], w[:, B['Mid']], w[:, B['Up']] = back * low, back * (1 - up - low), back * up
    for s, c in ((1, 'L'), (-1, 'R')):
        for r in (1, 2, 3):
            m = (side == s) & (row == r); w[m, B[c + str(r) + 'a']] = near[m]; w[m, B[c + str(r) + 'b']] = far[m]
    return w

def weld(p, digits=3): _, i = np.unique(np.round(p, digits), axis=0, return_inverse=True); return i.reshape(-1)
def smooth_normals(p):
    q = p.reshape(-1, 3); i = weld(q, 2); f = np.repeat(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), 3, 0); s = np.zeros((i.max() + 1, 3)); np.add.at(s, i, f)
    s /= np.linalg.norm(s, axis=1, keepdims=True) + 1e-9; return s[i].reshape(p.shape)
class Lump:
    """Soft random lumps, the same for the same place."""
    def __init__(self, seed, size): self.g = np.random.default_rng(seed).uniform(-1, 1, (32, 32, 32)); self.k = size
    def __call__(self, p):
        q = p / self.k + 100; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); o = 0
        for c in range(8):
            b = np.array([c & 1, c >> 1 & 1, c >> 2 & 1]); j = (i + b) % 32; o = o + self.g[j[..., 0], j[..., 1], j[..., 2]] * np.prod(np.where(b, f, 1 - f), -1)
        return o

def collapse(d, before, near=.75):
    """Takes out the splinters that cutting leaves: ends of very short edges are put together. Both sides of a tear move alike, so it stays shut."""
    old = set(map(tuple, np.round(before[..., :3].reshape(-1, 3), 2)))
    for _ in range(4):
        q = d[..., :3].reshape(-1, 3); uniq, rep, ids = np.unique(np.round(q, 3), axis=0, return_index=True, return_inverse=True); ids = ids.reshape(-1, 3); e = np.concatenate([ids[:, [0, 1]], ids[:, [1, 2]], ids[:, [2, 0]]]); e = np.unique(np.sort(e, 1), axis=0); L = np.linalg.norm(uniq[e[:, 0]] - uniq[e[:, 1]], axis=1); e = e[(L < near) & (L > 0)][np.argsort(L[(L < near) & (L > 0)])]
        if not len(e): break
        first = np.array([tuple(x) in old for x in np.round(uniq, 2)]); to = np.arange(len(uniq)); used = np.zeros(len(uniq), bool)
        for a, b in e:
            if used[a] or used[b] or (first[a] and first[b]): continue
            if first[b]: a, b = b, a
            to[b] = a; used[a] = used[b] = True
        W = d.reshape(-1, d.shape[-1])[rep[to], 8:]; d = d.copy(); d[..., :3] = uniq[to][ids]; d[..., 8:] = W[ids]; t = to[ids]; # what moved also takes over how the other end moves with the bones
        good = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0]); d = d[good]; keepers = np.where(good)[0] if _ == 0 else keepers[good]
    return d, keepers

def build(path):
    """Returns the closed skin, the raw layer under it with torn rims, and the face. Each is a dict of loose triangle corners: p, n, uv, w, soak, kind."""
    skin, extra, names = load(path); I = {n: 8 + i for i, n in enumerate(names)}
    armcol = {1: [I[n + 'L'] for n in ('Upper', 'Fore', 'Twist', 'Hand')], -1: [I[n + 'R'] for n in ('Upper', 'Fore', 'Twist', 'Hand')]}
    arm = lambda d, s: d[..., armcol[s]].sum(-1); arms = lambda d: arm(d, 1) + arm(d, -1); head = lambda d: d[..., I['Head']]
    tears = lambda p: np.minimum(np.abs(p[:, 0] - seam(p[:, 2])) + 40 * ((p[:, 1] > axis_y(p[:, 2])) & (p[:, 2] < 72)), np.minimum(np.abs(p[:, 2] - line_top(p, np.sign(p[:, 0]))), np.abs(p[:, 2] - line_low(p, np.sign(p[:, 0])))) + 40 * (np.abs(turn_of(p)) > hinge(p[:, 2])))
    def limit(p):
        far = np.abs(p[:, 0]) > 22; return np.where(far, 99, np.where(tears(p) < 2.2, 2.1, 4.6))
    skin.refine(limit)
    skin.d = np.concatenate([skin.d, smooth_normals(skin.d[..., :3])], -1); S = slice(-3, None)
    before = skin.d.copy()
    # the arms come off where the arm grows out of the shoulder
    for s, ring in ((1, ring_l), (-1, ring_r)):
        o, ax = np.array([15 * s, 3, 66.]), np.array([14 * s, 3.4, -24.1]); ax /= np.linalg.norm(ax); e1 = np.cross(ax, [0, 1, 0]); e1 /= np.linalg.norm(e1); e2 = np.cross(ax, e1)
        around = lambda d: np.degrees(np.arctan2((d[..., :3] - o) @ e1, (d[..., :3] - o) @ e2))
        skin.cut(lambda d: arm(d, s) - (.60 + ring(around(d))), lambda d: arm(d, s).max(1) > .05)
    body = lambda d: arms(d).mean(1) < .6
    mid = lambda d: d[..., :3].mean(1)
    # down the front, and all the way round the head
    skin.cut(lambda d: d[..., 0] - seam(d[..., 2]), lambda d: body(d) & (np.abs(turn_of(d[..., :3])) < 88).all(1) & (np.abs(d[..., 0]) < 9).all(1))
    skin.cut(lambda d: d[..., 0] - back_of_head(d[..., 2]) * smooth(71.5, 75, d[..., 2]), lambda d: body(d) & (np.abs(turn_of(d[..., :3])) > 60).all(1) & (d[..., 2] > 71.5).all(1) & (np.abs(d[..., 0]) < 9).all(1))
    for s in (1, -1):
        for line in (line_top, line_low):
            skin.cut(lambda d: d[..., 2] - line(d[..., :3], s), lambda d: body(d) & (mid(d)[:, 0] * s > 0) & ((np.abs(turn_of(d[..., :3])) < hinge(d[..., 2]) + 4).all(1)) & (d[..., 2] < 73).all(1))
    # the right half of the head comes off the neck
    skin.cut(lambda d: head(d) - .55 - neck_ring(turn_of(d[..., :3])), lambda d: body(d) & (mid(d)[:, 0] < 0) & (head(d).max(1) > .02))
    d = skin.d; c = mid(d); is_arm = arms(d).mean(1) > np.where(arms(d).max(1) > .99, 0, 0) + .6
    backside = np.abs(turn_of(c)) > 88; line = np.where(backside, np.where(c[:, 2] > 71.5, back_of_head(c[:, 2]) * smooth(71.5, 75, c[:, 2]), 0), seam(c[:, 2])); side = np.where(c[:, 0] > line, 1, -1)
    row = np.where(c[:, 2] > line_top(c, side), 1, np.where(c[:, 2] > line_low(c, side), 2, 3)); loose = (side < 0) & (head(d).mean(1) > .55 + neck_ring(turn_of(c))) & ~is_arm
    piece = np.where(is_arm, 100 * side, np.where(loose, 50, np.where(np.abs(turn_of(c)) < hinge(c[:, 2]), side * row, side * 10)))
    d, keep = collapse(d, before); side, row, is_arm, loose, piece, c = (x[keep] for x in (side, row, is_arm, loose, piece, c))
    flat = d.reshape(-1, d.shape[-1]); fp = flat[:, :3]; fs, fr, fa, fl = (np.repeat(x, 3) for x in (side, row, is_arm, loose))
    w = torso_weights(fp, fs, fr); h, a = flat[:, I['Head']], np.clip(arms(flat), 0, 1)
    for s, n in ((1, 'L'), (-1, 'R')):
        m = fs == s; hold = smooth(0, 1, np.clip(h * 2.2, 0, 1)) * (1 - smooth(.45, .95, h)); w[m] *= np.where(h > .45, 0, 1 - np.maximum(hold, h))[m, None]; w[m, B['Neck' + n]] += np.where(h > .45, 1 - h, hold * (1 - h))[m]; w[m, B['Head' + n]] += h[m]
    w[fl, B['CuffR']] = w[fl, B['NeckR']]; w[fl, B['NeckR']] = 0; rest = ~fl & (w[:, B['HeadR']] > 0); w[rest, B['CollarR']] = w[rest, B['HeadR']]; w[rest, B['HeadR']] = 0
    for s, n in ((1, 'L'), (-1, 'R')):
        aw = arm(flat, s); m = (aw > 0) & ~fa; w[m] *= (1 - aw[m])[:, None]; w[m, B['Stump' + n]] = aw[m]
        m = fa & (fs == s); w[m] = 0
        for k in ('Upper', 'Fore', 'Twist', 'Hand'): w[m, B[k + n]] = flat[m, I[k + n]]
        w[m, B['Sleeve' + n]] = 1 - aw[m]
    w /= w.sum(1, keepdims=True)
    # the same while the skin is still whole: nothing here depends on the side of a tear, so no crack can show
    z = fp[:, 2]; up, low = smooth(48, 64, z), 1 - smooth(34, 50, z); shut = np.zeros_like(w); shut[:, B['Low']], shut[:, B['Mid']], shut[:, B['Up']] = low, 1 - up - low, up
    hold = smooth(0, 1, np.clip(h * 2.2, 0, 1)) * (1 - smooth(.45, .95, h)); shut *= np.where(h > .45, 0, 1 - np.maximum(hold, h))[:, None]; neck = np.where(h > .45, 1 - h, hold * (1 - h))
    for n in 'LR': shut[:, B['Neck' + n]] += neck / 2; shut[:, B['Head' + n]] += h / 2
    shut *= (1 - a)[:, None]
    for s, n in ((1, 'L'), (-1, 'R')):
        for k in ('Upper', 'Fore', 'Twist', 'Hand'): shut[:, B[k + n]] = flat[:, I[k + n]]
    shut /= shut.sum(1, keepdims=True)
    out = dict(p=fp.copy(), n=flat[:, N].copy(), uv=flat[:, UV].copy(), w=w, shut=shut)
    # ---- torn edges: an edge that only one triangle of its piece uses
    ids = weld(fp, 3).reshape(-1, 3); edges = np.concatenate([ids[:, [0, 1]], ids[:, [1, 2]], ids[:, [2, 0]]]); who = np.tile(np.arange(len(ids)), 3); corner = np.repeat(np.arange(3), len(ids))
    group = np.where(is_arm, 100 * side, np.where(loose, 50, np.where(np.abs(turn_of(c)) < hinge(c[:, 2]) + 0, side * row, 10)))[who]
    key = np.sort(edges, 1); uniq, inv, cnt = np.unique(np.concatenate([key, 0 * key[:, :1]], 1), axis=0, return_inverse=True, return_counts=True); inv = inv.reshape(-1)
    # an edge is torn if the two triangles that share it have different weights there, or if nobody shares it
    first = {}; torn = np.zeros(len(edges), bool); W3 = w.reshape(-1, 3, len(BONES))
    order = np.argsort(inv, kind='stable'); start = np.concatenate([[0], np.cumsum(cnt)[:-1]])
    for u in range(len(uniq)):
        e = order[start[u]:start[u] + cnt[u]]
        if len(e) == 1: torn[e] = True; continue
        a, b = e[0], e[1]; ta, tb = who[a], who[b]; wa = W3[ta, [corner[a], (corner[a] + 1) % 3]]; wb = W3[tb, [(corner[b] + 1) % 3, corner[b]]]
        if np.abs(wa - wb).max() > .02: torn[e] = True
    te = np.where(torn)[0]; tri, cor = who[te], corner[te]
    ends = np.stack([tri * 3 + cor, tri * 3 + (cor + 1) % 3], 1)
    lines = fp[ends].mean(1); soak = np.concatenate([np.sqrt(((fp[i:i + 2000, None] - lines[None]) ** 2).sum(-1).min(1)) for i in range(0, len(fp), 2000)])
    out['soak'] = soak
    # ---- the raw layer: a lumpy copy of the skin, deeper in and facing the other way, and the rims between them
    lump, fine = Lump(3, 5.), Lump(4, 1.9); sn = flat[:, S] / (np.linalg.norm(flat[:, S], axis=1, keepdims=True) + 1e-9)
    thick = np.where(h > .6, .75, 1.15) + .45 * lump(fp) + .30 * fine(fp); thick = np.clip(thick, .35, 2); thick *= np.where(fp[:, 2] < 25, .6, 1)
    inner = fp - sn * thick[:, None]; keep = np.repeat(~is_arm, 3)
    ip, iw = inner[keep].reshape(-1, 3, 3)[:, ::-1], w[keep].reshape(-1, 3, len(BONES))[:, ::-1]
    a, b = ends[:, 0], ends[:, 1]; ok = ~is_arm[tri]; a, b = a[ok], b[ok]
    rims = np.concatenate([np.stack([fp[b], fp[a], inner[a]], 1), np.stack([fp[b], inner[a], inner[b]], 1)])
    rw = np.concatenate([np.stack([w[b], w[a], w[a]], 1), np.stack([w[b], w[a], w[b]], 1)])
    rt = np.concatenate([np.tile([0, 0, 1], (len(a), 1)), np.tile([0, 1, 1], (len(a), 1))])
    raw = dict(p=np.concatenate([ip, rims]).reshape(-1, 3), w=np.concatenate([iw, rw]).reshape(-1, len(BONES)), deep=np.concatenate([np.ones((len(ip), 3)), rt]).reshape(-1), rim=np.concatenate([np.zeros(len(ip) * 3), np.ones(len(rims) * 3)]))
    # ---- the ends of the torn-off arms
    stubs = {}
    for s in (1, -1):
        m = is_arm[tri] & (side[tri] == s); q = ends[m]; q = q[arm(flat, s)[q].max(1) < .97]; stubs[s] = (fp[q[:, 0]], fp[q[:, 1]], w[q[:, 0]], w[q[:, 1]])
    # ---- the painted face and the ears, split with the head
    face = extra['Face']; face.refine(lambda p: np.where(np.abs(p[:, 0] - seam(p[:, 2])) < 2, 1.5, 6.)); face.cut(lambda d: d[..., 0] - seam(d[..., 2]))
    f = face.d; left = f[..., 0].mean(1) > seam(f[..., 2].mean(1)); q = f.reshape(-1, f.shape[-1]); fw = np.zeros((len(q), len(BONES))); L = np.repeat(left, 3); fw[L, B['HeadL']] = 1; fw[~L, B['HeadR']] = 1
    fout = dict(p=q[:, :3].copy(), n=q[:, N].copy(), uv=q[:, UV].copy(), w=fw, soak=np.abs(q[:, 0] - seam(q[:, 2])))
    q = extra['Head'].d.reshape(-1, extra['Head'].d.shape[-1]); ew = np.zeros((len(q), len(BONES))); L = q[:, 0] > 0; ew[L, B['HeadL']] = 1; ew[~L, B['HeadR']] = 1
    for k, v in (('p', q[:, :3]), ('n', q[:, N]), ('uv', q[:, UV]), ('w', ew), ('shut', ew), ('soak', np.abs(q[:, 0]))): out[k] = np.concatenate([out[k], v])
    return out, raw, fout, stubs, dict(lines=lines, piece=piece)
