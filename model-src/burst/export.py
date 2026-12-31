# Packs the scene for the game: burst.bytes (shapes, drops) and burst_move.bytes (how everything moves). python export.py OUTDIR
# Both are lists of arrays: "PACK", how many, then for each its name, kind (0 float, 1 int, 2 short, 3 text), sizes and numbers. Pack.cs reads them. Axes of the scene: y up, +z to the viewer, +x its left.
import numpy as np, os, sys, struct
D = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, D); import victim as vi, anim as a; from rig import *
z = dict(np.load(D + '/scene.npz')); b = dict(np.load(D + '/blood.npz')); out = sys.argv[1] + '/'; F, FPS = len(z['at']), 30; T = np.arange(F) / FPS; B = {n: i for i, n in enumerate(z['names'])}
def pack(path, items):
    with open(path, 'wb') as f:
        f.write(b'PACK' + struct.pack('<i', len(items)))
        for n, x in items.items():
            if isinstance(x, str): x = x.encode(); f.write(struct.pack('<B', len(n)) + n.encode() + struct.pack('<BBi', 3, 1, len(x)) + x); continue
            x = np.ascontiguousarray(x); k = {'f': 0, 'i': 1, 'h': 2}[{'float64': 'f', 'float32': 'f', 'int64': 'i', 'int32': 'i', 'int16': 'h'}[x.dtype.name]]; x = x.astype(['<f4', '<i4', '<i2'][k]); f.write(struct.pack('<B', len(n)) + n.encode() + struct.pack('<BB', k, x.ndim) + struct.pack(f'<{x.ndim}i', *x.shape) + x.tobytes())
    print(os.path.basename(path), round(os.path.getsize(path) / 1e6, 2), 'MB')
def four(w):
    """The four strongest bones of each corner."""
    j = np.argsort(-w, 1)[:, :4]; q = np.take_along_axis(w, j, 1); lost = 1 - q.sum(1); q = q / q.sum(1, keepdims=True); j = np.where(q > 0, j, 0); return j, q, lost.max()
def weld(*cols):
    q = np.concatenate([np.round(c.reshape(len(c), -1), 4) for c in cols], 1); _, first, inv = np.unique(q, axis=0, return_index=True, return_inverse=True); return first, inv.reshape(-1, 3)
# ---- when the blood gets to each spot of the skin: it soaks sideways slowly and runs down faster
raw_p, lines = None, None
import warnings; warnings.simplefilter('ignore'); o, raw, face, stubs, info = vi.build(D + '/../../unity-vr/Assets/Models/ape.glb.bytes'); lines = info['lines']
side = np.where(lines[:, 0] > 0, 'L', 'R'); armring = np.min([np.linalg.norm(lines - np.concatenate(stubs[s][:2]).reshape(2, -1, 3).mean(0)[:, None], axis=-1).min(0) for s in (1, -1)], 0) < .4
row = np.where(lines[:, 2] > 57.5, 1, np.where(lines[:, 2] > 41, 2, 3)); tear = np.array([a.TORN[s + str(k)] for s, k in zip(side, row)]); tear = np.where(lines[:, 2] > 73.5, 4.36 + .012 * np.clip(100 - lines[:, 2], 0, 30), tear); tear = np.where(armring, np.where(side == 'L', a.RIP['L'], a.RIP['R']) - .25, tear)
def when(p):
    o = np.full(len(p), 99.)
    for i in range(0, len(lines), 200):
        d = p[:, None] - lines[None, i:i + 200]; d[..., 2] *= np.where(d[..., 2] < 0, .42, 1.15); r = np.linalg.norm(d, axis=-1); o = np.minimum(o, (tear[None, i:i + 200] + (r / 8.5) ** 2 * 3.2).min(1))
    o = np.minimum(o, np.where((np.abs(p[:, 0]) < 15) & (p[:, 2] < 36), 3.7 + np.clip(p[:, 2] - 24, 0, 12) * .16, 99))     # it gathers at the bottom
    return np.minimum(o, 30)
def layout(p, kind):
    """Where the picture of the veins lies: wound round the body. In tiles of 26 cm."""
    turn = vi.turn_of(p).reshape(-1, 3); far = turn.max(1) - turn.min(1) > 180; turn = np.where(far[:, None] & (turn < 0), turn + 360, turn).reshape(-1); arm = np.abs(p[:, 0]) > 17 if kind == 'skin' else np.zeros(len(p), bool); return np.where(arm[:, None], np.stack([(p[:, 1] + .6 * np.abs(p[:, 0])) / 26, p[:, 2] / 26], 1), np.stack([turn / 90, p[:, 2] / 26], 1))
things = {}
for n in ('skin', 'face'):
    p, nn, uv, w = (z[f'{n}_{k}'] for k in ('p', 'n', 'uv', 'w')); shut = z['skin_shut'] if n == 'skin' else w; lay = np.concatenate([layout(p, n), when(p)[:, None], np.linalg.norm((p - [0, -4, 50]) * [1, 1, .85], axis=1)[:, None]], 1); first, tri = weld(p, nn, uv, lay, w, shut); tri = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 2] != tri[:, 0])]
    j, q, lost = four(w[first]); rest = vi.to_game(p[first]); things.update({n + '_at': rest, n + '_normal': vi.turn_game(nn[first]), n + '_uv': uv[first], n + '_lay': lay[first], n + '_bone': j, n + '_weight': q, n + '_tri': tri}); 
    if n == 'skin': js, qs, _ = four(shut[first]); things.update(shut_bone=js, shut_weight=qs)
    print(n, len(first), 'corners', len(tri), 'triangles, weight lost', round(float(lost), 3))
j, q, lost = four(z['gore_w']); tan = z['gore_tan']; things.update(gore_at=z['gore_g'], gore_normal=vi.turn_game(z['gore_n']), gore_tangent=np.concatenate([vi.turn_game(tan[:, :3]), tan[:, 3:]], 1), gore_uv=z['gore_uv'], gore_color=z['gore_col'], gore_bone=j, gore_weight=q, gore_tri=z['gore_tri']); print('gore', len(q), 'corners', len(z['gore_tri']), 'triangles, weight lost', round(float(lost), 3))
things['follows'] = '\n'.join(vi.GROUP + [('Upper' + n[-1]) if n.startswith('End') else 'Body' for n in list(z['names'])[len(vi.GROUP):]]); things.update(drops=b['drops'], mist=b['mist'], pivot=z['pivot'], monster_pivot=z['mpivot']); pack(out + 'burst.bytes', things)
# ---- what else changes with time
K = Keys; skinat = lambda turn, zz: vi.to_game(vi.on_skin(turn, zz, 1.))
stage = K((0, 0), (.27, 0), (.37, 1), (2.42, 1), (2.70, 1.35), (2.98, 2), (a.END, 2)); vein = K((0, -16), (.3, -16), (1.2, 14), (2.2, 42), (3.0, 72), (3.6, 90), (a.END, 90)); wet = K((0, 1), (6, 1), (9.4, .84), (a.END, .66)); eyes = K((0, 0), (3.36, 0), (3.44, 1), (a.END, 1)); shake = K((0, 0), (1.3, .1), (1.44, .5), (1.60, .15), (1.66, .5), (1.8, .1), (2.05, 1), (2.3, .1), (3.0, .2), (3.05, .9), (3.3, .5), (3.95, .8), (4.3, .3), (4.4, 1), (5.2, .3), (5.9, 1), (6.05, .3), (6.32, 1), (6.62, .9), (7.0, .2), (7.52, .8), (7.8, .2), (8.05, .8), (8.4, .3), (9.36, .5), (9.6, .05), (10.5, .6), (10.9, .05), (11.2, 1), (12.3, .8), (12.7, 0), (a.END, 0))
bump = [[(.5, (10, 40), 0), (.9, (14, 42), .020), (1.3, (-12, 48), .030), (1.8, (16, 52), .026), (2.2, (8, 44), .040), (2.45, (-8, 50), .034), (2.7, (10, 47), .048), (2.9, (4, 48), .040), (3.02, (2, 48), .062), (3.1, (2, 48), 0)],
        [(.8, (-40, 56), 0), (1.2, (-34, 54), .026), (1.7, (-20, 60), .030), (2.1, (-44, 50), .024), (2.4, (-26, 57), .042), (2.65, (-36, 50), .032), (2.95, (-12, 45), .050), (3.10, (-8, 44), .055), (3.18, (-8, 44), 0)],
        [(1.0, (48, 34), 0), (1.5, (40, 36), .024), (1.95, (30, 60), .034), (2.3, (44, 58), .030), (2.6, (22, 63), .044), (2.8, (30, 60), .034), (3.3, (10, 64), .046), (3.42, (10, 64), 0)]]
cols = [np.array([stage(t) for t in T]), np.array([vein(t) for t in T])]
for m in bump: tk, hk = K(*[(t, (q[0], q[1])) for t, q, _ in m]), K(*[(t, h) for t, _, h in m]); cols += list(np.array([[*skinat(*tk(t)), hk(t) * (1 + .25 * np.sin(t * 19))] for t in T]).T)
cols += [np.array([k(t) for t in T]) for k in (wet, eyes, shake)]
def turns(q):
    q = q.copy()
    for f in range(1, len(q)): m = (q[f] * q[f - 1]).sum(-1) < 0; q[f][m] *= -1
    return np.round(q * 32767).astype('int16')
short = lambda x, k: np.round(np.clip(x * k, -32767, 32767)).astype('int16'); tidy = lambda s: np.where(s < .002, 0, s)
pack(out + 'burst_move.bytes', dict(at=short(z['at'], 4096), turn=turns(z['turn']), size=short(tidy(z['size']), 8192), monster_at=short(z['mat_'], 4096), monster_turn=turns(z['mturn']), monster_size=short(z['msize'], 8192), track=np.stack(cols, 1).astype('float32'),
    pivot=z['pivot'].astype('float32'), rate=np.array([FPS], 'int32')))
print('furthest', np.abs(z['at']).max().round(2), 'biggest', z['size'].max().round(2), 'bones', len(z['names']), 'monster', list(z['mnames']))
