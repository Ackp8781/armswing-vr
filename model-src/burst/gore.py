# The insides, made in Claude 3D Builds: made lighter, hung on bones, coloured. Lengths are centimetres in the axes of the design until the end.
import numpy as np, os, victim as vi
from victim import Lump, on_skin, turn_of, line_top, line_low, to_game
D = os.path.dirname(os.path.abspath(__file__)); STL = D + '/stl/'
LIGHT = dict(ribs_left_bone=1500, ribs_left_meat=900, ribs_right_bone=1500, ribs_right_meat=900, spine_bone=900, spine_meat=350, heart=520, lung_left=460, lung_right=460, liver=360, stomach=300, guts=1700, gut_rope=1000,
    skull_left_bone=900, skull_right_bone=900, skull_left_brain=620, skull_right_brain=620, skull_left_eye=130, skull_right_eye=130, arm_stump_bone=170, arm_stump_meat=330, chunk_1=230, chunk_2=200, chunk_3=200, chunk_4=160, chunk_5_bone=130, chunk_5_meat=190, chunk_6_bone=110, chunk_6_meat=170, eyeball=190)
def parts():
    """name -> (places, triangles), made light once and kept."""
    keep = D + '/parts.npz'; names = list(LIGHT)
    if not os.path.isdir(STL): z = np.load(keep); return {n: (z[n + '_p'], z[n + '_t']) for n in names}      # without the big files: what was kept of them
    stamp = [os.path.getmtime(STL + n + '.stl') for n in names] + list(LIGHT.values())
    if os.path.exists(keep):
        z = np.load(keep)
        if len(z['stamp']) == len(stamp) and np.allclose(z['stamp'], stamp): return {n: (z[n + '_p'], z[n + '_t']) for n in names}
    import bpy; out = {}; save = {'stamp': np.array(stamp)}
    for n in names:
        bpy.ops.object.select_all(action='DESELECT'); bpy.ops.wm.stl_import(filepath=STL + n + '.stl'); o = bpy.context.object; bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.003); bpy.ops.object.mode_set(mode='OBJECT')
        k = LIGHT[n] / len(o.data.polygons)
        if k < 1: m = o.modifiers.new('d', 'DECIMATE'); m.ratio = k; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
        me = o.data; me.calc_loop_triangles(); p = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', p); t = np.zeros(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('vertices', t); out[n] = (p.reshape(-1, 3), t.reshape(-1, 3)); save[n + '_p'], save[n + '_t'] = out[n]; bpy.data.objects.remove(o)
    np.savez_compressed(keep, **save); return out

# ---------------------------------------------------------------- bones of the loose things
ROPES = {'A': 16, 'B': 22, 'C': 12}; ROPE_LONG = {'A': 95., 'B': 165., 'C': 62.}; STRINGS = 9; KNOTS = 6; CHUNKS = 18
ORGANS = {'Heart': (1.5, 0, 57), 'LungL': (6.5, 3, 57), 'LungR': (-6.5, 3, 57), 'Liver': (-2, 1, 44), 'Stomach': (4, 1, 45), 'GutsA': (0, 0, 36), 'GutsB': (0, 0, 28), 'Eyeball': (0, 0, 0)}
BONES, PIVOT = [], []
def bone(n, at): BONES.append(n); PIVOT.append(np.asarray(at, float))
for n, at in ORGANS.items(): bone(n, at)
for r, k in ROPES.items():
    for i in range(k): bone(f'{r}{i}', (0, 0, -ROPE_LONG[r] * i / (k - 1)))
for s in range(STRINGS):
    for i in range(KNOTS): bone(f'S{s}_{i}', (0, 0, -10. * i))
for c in range(CHUNKS): bone(f'K{c}', (0, 0, 0))
for n in ('L', 'R'):
    for k in ('EndA', 'EndB'): bone(k + n, vi.PIVOT[vi.B['Upper' + n]])                  # the bare ends of a torn arm, on the arm and on the body: hidden until it comes off
G = {n: i + len(vi.BONES) for i, n in enumerate(BONES)}; ALL = len(vi.BONES) + len(BONES)

# ---------------------------------------------------------------- colours, as painted (sRGB 0..1)
rgb = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
mix = lambda a, b, k: a + (b - a) * np.clip(k, 0, 1)[:, None]
big, mid, small = Lump(11, 6.), Lump(12, 2.4), Lump(13, 1.1)
def paint(kind, p, deep=None):
    a, b, c = big(p), mid(p), small(p); n = len(p); one = np.ones((n, 1))
    if kind == 'meat': o = mix(one * rgb('8e1512'), one * rgb('4a0709'), .5 + 1.2 * a); o = mix(o, one * rgb('b8332a'), .9 * b - .1); o = mix(o, one * rgb('c98f6a'), (c - .42) * 3)
    elif kind == 'flap':     # from the skin inwards: dark edge, yellow fat, then red flesh
        o = mix(one * rgb('7d0f0e'), one * rgb('3f0507'), .4 + 1.2 * a); o = mix(o, one * rgb('a82a22'), .8 * b); o = mix(o, one * rgb('c2a07a'), (small(p * [1.7, 1.7, .35]) - .38) * 2.6)
        if deep is not None: o = mix(one * rgb('6b1a12'), o, deep * 1.5)
    elif kind == 'bone': o = mix(one * rgb('e2d3ad'), one * rgb('b99b6d'), .5 + a); o = mix(o, one * rgb('8a1a14'), (b * .9 + c * .5 - .12) * 2.2)
    elif kind == 'gut': o = mix(one * rgb('ad5a50'), one * rgb('7a2f38'), .5 + 1.1 * a); o = mix(o, one * rgb('cf8f74'), .7 * b); o = mix(o, one * rgb('5a0b10'), (c + .5 * b - .15) * 2.2)
    elif kind == 'heart': o = mix(one * rgb('7a0c10'), one * rgb('3b0408'), .5 + a); o = mix(o, one * rgb('d2a35c'), (b + .3 * c - .28) * 2.5)
    elif kind == 'lung': o = mix(one * rgb('8e3230'), one * rgb('4f1016'), .5 + 1.2 * a); o = mix(o, one * rgb('b8675c'), .8 * c); o = mix(o, one * rgb('2c0a10'), (b - .25) * 2)
    elif kind == 'liver': o = mix(one * rgb('4b0b0c'), one * rgb('2a0507'), .5 + a); o = mix(o, one * rgb('7b1f18'), .8 * b)
    elif kind == 'brain': o = mix(one * rgb('d59a8e'), one * rgb('a45a55'), .5 + a); o = mix(o, one * rgb('7a1416'), (c * .8 + b * .6 - .15) * 2)
    elif kind == 'eye': o = one * rgb('efe6d8') + 0
    elif kind == 'goo': o = mix(one * rgb('7a0b0c'), one * rgb('b0362c'), .5 + b)
    return np.clip(o, 0, 1)
WET = dict(meat=.85, flap=.8, bone=.45, gut=1., heart=.95, lung=.8, liver=1., brain=.8, eye=1., goo=1.)

def trunk_weights(p):
    side = np.where(p[:, 0] > 0, 1, -1); row = np.where(p[:, 2] > line_top(p, side), 1, np.where(p[:, 2] > line_low(p, side), 2, 3)); w = np.zeros((len(p), ALL)); w[:, :len(vi.BONES)] = vi.torso_weights(p, side, row); return w
def only(n, name): w = np.zeros((n, ALL)); w[:, name if isinstance(name, int) else G.get(name, vi.B.get(name))] = 1; return w
def along(z, first, count, long):
    """Weights of a rope that hangs along -Z from its first bone."""
    q = np.clip(-z / long * (count - 1), 0, count - 1 - 1e-6); i = q.astype(int); f = q - i; f = f * f * (3 - 2 * f); w = np.zeros((len(z), ALL)); r = np.arange(len(z)); w[r, G[first + '0'] + i] = 1 - f; w[r, G[first + '0'] + i + 1] += f; return w
def turned(p, axis, at, size=1.):
    """Puts a thing that points along +Z so that it points along axis."""
    a = np.asarray(axis, float); a = a / np.linalg.norm(a); x = np.cross([0, 1, .1], a); x /= np.linalg.norm(x); y = np.cross(a, x); return (p * size) @ np.stack([x, y, a]) + at

def bundle(seed, z0, z1, wide=7.6, thick=1.38, sides=7):
    """One long gut, tangled up, with narrow places like a real one."""
    r = np.random.default_rng(seed); n = 118; a = np.linspace(0, 2 * np.pi * .97, n); f = r.uniform(0, 6.28, 6); high = (z1 - z0) / 2 - 1.2
    c = np.stack([wide * (.80 * np.sin(4 * a + f[0]) + .24 * np.sin(7 * a + f[1])), 3.0 * np.sin(5 * a + f[2]) + 1.0 * np.sin(9 * a + f[3]), (z0 + z1) / 2 + high * (.75 * np.sin(3 * a + f[4]) + .35 * np.sin(8 * a + f[5]))], 1)
    tan = np.gradient(c, axis=0); tan /= np.linalg.norm(tan, axis=1, keepdims=True); u = np.cross(tan[0], [0, .3, 1.]); u /= np.linalg.norm(u); p, a = [], np.arange(sides) / sides * 2 * np.pi; ends = r.uniform(0, 6)
    for i in range(n):
        u = u - tan[i] * (u @ tan[i]); u /= np.linalg.norm(u); v = np.cross(tan[i], u); R = thick * (1 + .17 * np.sin(i * .95 + ends) + .08 * np.sin(i * 2.3)) * min(1, .35 + .22 * min(i, n - 1 - i)); p.append(c[i] + R * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v))
    p = np.concatenate(p + [c[:1], c[-1:]]); i, j = np.meshgrid(np.arange(n - 1), np.arange(sides), indexing='ij'); i, j = i.ravel(), j.ravel(); f = lambda i, j: i * sides + j % sides
    t = np.concatenate([np.stack([f(i, j), f(i, j + 1), f(i + 1, j + 1)], 1), np.stack([f(i, j), f(i + 1, j + 1), f(i + 1, j)], 1), [[n * sides, (k + 1) % sides, k] for k in range(sides)], [[n * sides + 1, (n - 1) * sides + k, (n - 1) * sides + (k + 1) % sides] for k in range(sides)]]); return p, t

def insides(stubs):
    """Every piece as (kind, places, triangles, weights)."""
    P = parts(); o = []; add = lambda kind, p, t, w: o.append((kind, p, t, w))
    for s in ('left', 'right'):
        for k, kind in (('bone', 'bone'), ('meat', 'meat')):
            p, t = P[f'ribs_{s}_{k}']; c = p[t].mean(1); side = 1 if s == 'left' else -1; sd = np.full(len(c), side); row = np.where(c[:, 2] > line_top(c, sd), 1, np.where(c[:, 2] > line_low(c, sd), 2, 3))
            for r in (1, 2, 3):
                m = row == r
                if m.any(): u, i = np.unique(t[m], return_inverse=True); q = p[u]; w = np.zeros((len(q), ALL)); w[:, :len(vi.BONES)] = vi.torso_weights(q, np.full(len(q), side), np.full(len(q), r)); add(kind, q, i.reshape(-1, 3), w)
        h = 'HeadL' if s == 'left' else 'HeadR'
        for k, kind in (('bone', 'bone'), ('brain', 'brain'), ('eye', 'eye')): p, t = P[f'skull_{s}_{k}']; add(kind, p, t, only(len(p), h))
    for k, kind in (('bone', 'bone'), ('meat', 'meat')):
        p, t = P['spine_' + k]; w = trunk_weights(p * [.3, 1, 1] + [0, 0, 0]); add(kind, p, t, w)
    for n, kind, b in (('heart', 'heart', 'Heart'), ('lung_left', 'lung', 'LungL'), ('lung_right', 'lung', 'LungR'), ('liver', 'liver', 'Liver'), ('stomach', 'gut', 'Stomach')): p, t = P[n]; add(kind, p, t, only(len(p), b))
    # the heap in the belly, in the room the modelled one takes: two loose bundles, so that each can fall by itself
    for b, seed, z0, z1 in (('GutsA', 1, 33, 41.2), ('GutsB', 2, 24.5, 33)): p, t = bundle(seed, z0, z1); add('gut', p, t, only(len(p), b))
    p, t = P['gut_rope']; L = -p[:, 2].min()
    for r, n in ROPES.items(): q = p * [1, 1, ROPE_LONG[r] / L]; add('gut', q, t, along(np.minimum(q[:, 2], 0), r, n, ROPE_LONG[r]))
    # strings of slime and sinew between the monster and the torn skin: thick at the ends, thin in the middle
    rng = np.random.default_rng(8)
    for s in range(STRINGS):
        n, sides = 13, 5; z = np.linspace(0, 1, n); r = (.22 + .75 * np.abs(2 * z - 1) ** 2.2) * rng.uniform(.8, 1.25); a = np.arange(sides) / sides * 2 * np.pi
        p = np.stack([(r[:, None] * np.cos(a + z[:, None] * 3)).ravel(), (r[:, None] * np.sin(a + z[:, None] * 3)).ravel(), np.repeat(-z * 10. * (KNOTS - 1), sides)], 1); i = np.arange(n - 1)[:, None] * sides + np.arange(sides); j = np.arange(n - 1)[:, None] * sides + (np.arange(sides) + 1) % sides
        gone = np.arange(n - 1) == (n - 1) // 2; tri = np.concatenate([np.stack([i, i + sides, j], -1), np.stack([j, i + sides, j + sides], -1)], 1).reshape(-1, 3); add('goo', p, tri, along(p[:, 2], f'S{s}_', KNOTS, 10. * (KNOTS - 1)))
    # what is left where the arms were
    for s, n in ((1, 'L'), (-1, 'R')):
        a, b, wa, wb = stubs[s]; c = (a + b).mean(0) / 2; ax = np.array([14 * s, 3.4, -24.1]); ax /= np.linalg.norm(ax)
        for k, kind in (('bone', 'bone'), ('meat', 'meat')):
            p, t = P['arm_stump_' + k]; q = turned(p, -ax, c + ax * 2.2, 1.12); add(kind, q, t, only(len(q), 'EndA' + n)); q = turned(p, ax, c - ax * 2.0, 1.05); add(kind, q, t, only(len(q), 'EndB' + n))
        for side_, w1, deep in ((1, 'Upper', 1.6), (-1, 'Stump', -1.6)):
            m = len(a); q = np.concatenate([a, b, np.repeat((c + ax * deep)[None], m, 0)]); w = np.zeros((3 * m, ALL)); src = np.concatenate([wa, wb]); w[:2 * m, :len(vi.BONES)] = src if side_ == 1 else swap(src, n); w[2 * m:, vi.B[w1 + n]] = 1
            add('meat', q, np.stack([np.arange(m), np.arange(m) + m, np.arange(m) + 2 * m], 1), w)
    kinds = [('chunk_1', 'meat'), ('chunk_2', 'meat'), ('chunk_3', 'meat'), ('chunk_4', 'meat'), ('chunk_5', None), ('chunk_6', None)]
    for c in range(CHUNKS):
        n, kind = kinds[c % 6]; k = [1, .85, 1.15, .7][c % 4]
        for part, kd in ([(n, kind)] if kind else [(n + '_bone', 'bone'), (n + '_meat', 'meat')]): p, t = P[part]; add(kd, p * k, t, only(len(p), f'K{c}'))
    p, t = P['eyeball']; add('eye', p, t, only(len(p), 'Eyeball')); return o
def swap(w, n):
    """The same places seen from the body: the share of the arm goes to the bone that stays."""
    o = w.copy(); arm = sum(o[:, vi.B[k + n]] for k in ('Upper', 'Fore', 'Twist', 'Hand')); body = o[:, vi.B['Sleeve' + n]].copy()
    for k in ('Upper', 'Fore', 'Twist', 'Hand', 'Sleeve'): o[:, vi.B[k + n]] = 0
    o[:, vi.B['Stump' + n]] = arm; o[:, vi.B['Up']] += body; return o

def together(raw, stubs, tile=11.):
    """One mesh out of everything raw."""
    items = insides(stubs); n = len(raw['p']); w = np.zeros((n, ALL)); w[:, :len(vi.BONES)] = raw['w']; q = np.round(raw['p'], 3); key = np.concatenate([q, np.round(raw['w'], 2)], 1); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    items.insert(0, ('flap', raw['p'][first], inv.reshape(-1, 3), w[first], raw['deep'][first])); return dress(items, tile)
def dress(items, tile=11.):
    """Pieces as (kind, places, triangles, weights, how deep or its own colours) become one mesh: places in metres, soft normals, picture places, slant of the picture, colours (alpha: how wet), weights."""
    out = dict(p=[], n=[], uv=[], tan=[], col=[], w=[], tri=[]); at = 0; count = {}
    for it in items:
        kind, p, t, w = it[:4]; t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]; f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); nn = np.zeros_like(p); ids = vi.weld(p, 3); s = np.zeros((ids.max() + 1, 3))
        if kind == 'flap': ids = np.arange(len(p)); s = np.zeros((len(p), 3))
        for k in range(3): np.add.at(s, ids[t[:, k]], f)
        nn = s[ids]; nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-12; col = it[4] if len(it) > 4 and np.ndim(it[4]) == 2 else paint(kind, p, it[4] if len(it) > 4 else None)
        if kind == 'eye': front = -p[:, 1]; near = np.hypot(np.abs(p[:, 0]) - (3.6 if p[:, 2].max() > 50 else 0), p[:, 2] - (88.9 if p[:, 2].max() > 50 else 0)); m = (front > (6.5 if p[:, 2].max() > 50 else 1.0)); col = np.where((m & (near < 1.0))[:, None], rgb('1b0d08'), col); col = mix(col, np.ones((len(p), 1)) * rgb('8c1512'), (small(p) - .1) * 2 + (~m) * .6)
        ax = np.argmax(np.abs(f), 1)                                                            # flat picture on the side the triangle looks to
        for k in range(3):
            m = ax == k
            if not m.any(): continue
            u, i = np.unique(t[m], return_inverse=True); q = p[u]; a, b = [(1, 2), (0, 2), (0, 1)][k]; uv = q[:, [a, b]] / (tile * (.55 if kind in ('gut', 'goo', 'brain') else 1)); d = np.zeros(3); d[a] = 1; tg = d - nn[u] * nn[u][:, [a]]; e = np.zeros(3); e[b] = 1; lost = np.linalg.norm(tg, axis=1) < .2; tg[lost] = (e - nn[u] * nn[u][:, [b]])[lost]; tg /= np.linalg.norm(tg, axis=1, keepdims=True) + 1e-9
            hand = np.sign(np.einsum('ij,ij->i', np.cross(nn[u], tg), np.broadcast_to(e, tg.shape))); hand[hand == 0] = 1
            for key_, x in (('p', q), ('n', nn[u]), ('uv', uv), ('tan', np.concatenate([tg, hand[:, None]], 1)), ('col', np.concatenate([col[u], np.full((len(u), 1), WET[kind])], 1)), ('w', w[u]), ('tri', i.reshape(-1, 3) + at)): out[key_].append(x)
            at += len(u)
        count[kind] = count.get(kind, 0) + len(t)
    o = {k: np.concatenate(v) for k, v in out.items()}; o['w'] /= o['w'].sum(1, keepdims=True); o['g'] = to_game(o['p']); print('raw mesh', len(o['p']), 'corners', len(o['tri']), 'triangles', count); return o
