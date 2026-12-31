# Everything that falls, drags or dangles: arms, half a head, organs, guts, strings of slime, chunks. Worked out once in small steps and kept per frame.
import numpy as np, victim as vi, gore, anim as a
from rig import *
STEPS = 8; DT = 1 / a.FPS / STEPS; FRAMES = int(a.END * a.FPS) + 1; N = FRAMES * STEPS; GRAV = V(0, -9.8, 0); NOW = np.arange(N) * DT
NAMES = vi.BONES + gore.BONES; PV = vi.to_game(np.array(vi.PIVOT + gore.PIVOT)); B = {n: i for i, n in enumerate(NAMES)}
inside = lambda q: vi.to_game(np.array(q, float))
rng = np.random.default_rng(21)
gross = np.random.default_rng(31)

class Path:
    """One bone at every small step."""
    def __init__(self, bones): self.at = np.array([b.at for b in bones]); self.R = np.array([b.R for b in bones]); self.size = np.array([b.size for b in bones]); self.pivot = bones[0].pivot
    def __call__(self, q, rigid=False): v = np.asarray(q, float) - self.pivot; return self.at + np.einsum('nij,nj->ni', self.R, v * (1 if rigid else self.size) * np.ones((len(self.at), 1)))
    def bone(self, i): return Bone(self.at[i], self.R[i], self.pivot, self.size[i])
def piece_of(job):
    """Bones of the monkey and the monster for some of the small steps."""
    rig, i0, i1 = job; return [(a.monkey(t), a.monster(t, rig)) for t in NOW[i0:i1]]

class Track:
    """Bones per frame, read back at any time from start on."""
    def __init__(self, start, at, R, pivot, size=None): self.start, self.at, self.R, self.pivot, self.size = start, at, R, pivot, size
    def __call__(self, t):
        q = np.clip(t * a.FPS, 0, FRAMES - 1.001); i = int(q); f = q - i; s = 1. if self.size is None else self.size[i] * (1 - f) + self.size[i + 1] * f; return Bone(self.at[i] * (1 - f) + self.at[i + 1] * f, slerp(self.R[i], self.R[i + 1], f), self.pivot, s)

def tumble(start, at, R, v, spin, low, bounce=.25, settle=None):
    """A rigid piece that flies, bounces and comes to rest. low: how high its middle lies above the ground. settle: the turn it ends in."""
    P, Q = np.zeros((FRAMES, 3)), np.zeros((FRAMES, 3, 3)); p, r, v, spin = np.array(at, float), R.copy(), np.array(v, float), np.array(spin, float); down = False
    for f in range(FRAMES):
        if f / a.FPS < start: P[f], Q[f] = at, R; continue
        for _ in range(STEPS):
            v = v + GRAV * DT; p = p + v * DT; w = np.linalg.norm(spin)
            if w > 1e-3: r = about(spin / w, w * DT) @ r
            if p[1] < low:
                hard = -v[1]; p[1] = low; v = V(v[0] * .55, hard * bounce if hard > .7 else 0, v[2] * .55); spin = spin * .45; down = True
            if down and p[1] <= low + 1e-4: v[0] *= .93; v[2] *= .93; spin *= .90
            if down and abs(v).max() < .02 and np.linalg.norm(spin) < .05: v *= 0; spin *= 0
        if down and settle is not None: r = slerp(r, settle, .16)
        P[f], Q[f] = p, r
    return P, Q

class Arm:
    """An arm that is torn off: shoulder end, elbow, wrist, finger tips."""
    def __init__(self, n):
        self.n = n; s = 1 if n == 'L' else -1; t0 = a.RIP[n]; b = a.monkey(t0 - 1e-3); U, F, H = (b[B[k + n]] for k in ('Upper', 'Fore', 'Hand')); tipv = V(0, -.02, .16); p = np.array([U.at, F.at, H.at, H.at + H.R @ tipv])
        kick = {'L': V(2.1, 2.5, .9), 'R': V(-1.9, 2.0, .1)}[n]; far = {'L': V(1.2, .8, -.6), 'R': V(-.7, 1.0, 1.2)}[n]; old = p - (kick + np.array([far, far * .4, V(0, 0, 0), -far * .5])) * DT
        L = [np.linalg.norm(a.E0[n] - a.S0[n]), np.linalg.norm(a.W0[n] - a.E0[n]), np.linalg.norm(tipv)]; rad = np.array([.058, .045, .032, .018]); pole = F.R @ unit(V(.45 * s, -.35, -.8)); up = H.R @ V(0, 1, 0); self.out = []; self.landed = None
        for f in range(FRAMES):
            t = f / a.FPS
            if t >= t0:
                for k in range(STEPS):
                    vel = (p - old) * .9985; old = p.copy(); p = p + vel + GRAV * DT * DT
                    if any(abs(t + k * DT - x) < DT / 2 for x in (8.62, 9.35, 10.1, 11.6)): p[3] += V(0, .012, 0); p[2] += V(s * .004, .006, .004)
                    for _ in range(6):
                        for i in range(3): d = p[i + 1] - p[i]; q = np.linalg.norm(d); c = d * (.5 * (q - L[i]) / q); p[i] += c; p[i + 1] -= c
                        d = p[2] - p[0]; q = np.linalg.norm(d); lo = (L[0] + L[1]) * .52
                        if q < lo: c = d * (.5 * (q - lo) / q); p[0] += c; p[2] -= c
                        m = p[:, 1] < rad
                        if m.any():
                            if self.landed is None: self.landed = (t, p.mean(0).copy())
                            p[m, 1] = rad[m]; old[m] += (p[m] - old[m]) * [.25, .75, .25]
            d1, d2, d3 = unit(p[1] - p[0]), unit(p[2] - p[1]), unit(p[3] - p[2]); pole = unit(pole - d1 * (pole @ d1) * .5 - d2 * (pole @ d2) * .5)
            if t > t0 + .5: up = unit(up * .9 + V(0, .1 if up[1] > -.2 else -.1, 0))
            up = unit(up - d3 * (up @ d3)); hand = np.stack([np.cross(up, d3), up, d3], 1) @ np.stack([np.cross(V(0, 1, 0), unit(tipv)), V(0, 1, 0), unit(tipv)], 1).T; u, r = np.linalg.svd(hand)[0::2]; self.out.append((p.copy(), pole.copy(), u @ r))
    def __call__(self, t):
        n = self.n; s = 1 if n == 'L' else -1; pole0 = V(.45 * s, -.35, -.8); q = np.clip(t * a.FPS, 0, FRAMES - 1.001); i = int(q); f = q - i; (p0, l0, h0), (p1, l1, h1) = self.out[i], self.out[i + 1]; p = p0 * (1 - f) + p1 * f; pl = unit(l0 * (1 - f) + l1 * f)
        U, F, H = a.arm_bones(n, p[0], p[1], p[2], slerp(h0, h1, f), pl, pole0); return {'Upper': U, 'Fore': F, 'Twist': F, 'Hand': H, 'Sleeve': Bone(p[0], U.R, a.S0[n])}

def ropes(job):
    """Points on lines that hang and lie on the ground, m lines of n points each. first (m, n, steps up to start, 3) is where they are until they are let go."""
    n, seg, start, first, pins, taut, cut, balls, thick = job; m = first.shape[0]; i0 = [int(x / DT) for x in start]; p = first[:, :, 0].copy(); old = p.copy(); out = np.zeros((FRAMES, m, n, 3)); free = np.zeros(m, bool); drag = .995
    for k in range(N):
        t = NOW[k]; let = np.array([k >= x for x in i0]); new = let & ~free; free |= let
        p[~free] = first[~free][:, :, min(k, first.shape[2] - 1)]; old[~free] = p[~free]
        if free.any():
            vel = (p - old) * drag; sp = np.linalg.norm(vel, axis=2, keepdims=True); vel *= np.minimum(1, .05 / (sp + 1e-9)); vel[~free] = 0; old = np.where(free[:, None, None], p, old); p = p + vel + np.where(free[:, None, None], GRAV * DT * DT, 0)
            held = [(j, i, at[k]) for j, i, t0, t1, at in pins if t0 <= t < t1 and free[j]]; whole = np.array([c is None or t <= c[1] for c in cut])
            rest = np.full(m, seg)
            if taut: rest = np.where(whole, np.maximum(.004, np.linalg.norm(p[:, -1] - p[:, 0], axis=1) / (n - 1) * .97), .042)
            stiff = np.ones((m, n - 1))
            for j, c in enumerate(cut):
                if c is not None and t > c[1]: stiff[j, c[0]] = 0
            stiff[~free] = 0
            for _ in range(8 if not taut else 6):
                for odd in (0, 1):
                    i = np.arange(odd, n - 1, 2); d = p[:, i + 1] - p[:, i]; q = np.linalg.norm(d, axis=2) + 1e-9; c = d * (.45 * stiff[:, i] * (q - rest[:, None]) / q)[..., None]; p[:, i] += c; p[:, i + 1] -= c
                for j, i, x in held: p[j, i] = x
            for at, r in balls: d = p - at[k]; q = np.linalg.norm(d, axis=2); hit = (q < r[k]) & free[:, None]; p[hit] = at[k] + d[hit] / (q[hit][:, None] + 1e-9) * r[k]
            hit = p[..., 1] < thick; p[..., 1] = np.maximum(p[..., 1], thick); old[hit] += (p[hit] - old[hit]) * .35
            for j, i, x in held: p[j, i] = x
        if k % STEPS == STEPS - 1: out[k // STEPS] = p
    return out
def rope_bones(p, f, names, size, cut=None):
    o = {}; n = len(p); prev = V(1, 0, 0)
    for i in range(n):
        lo, hi = max(0, i - 1), min(n - 1, i + 1)
        if cut and f / a.FPS > cut[1]: hi = i if i == cut[0] else hi; lo = i if i == cut[0] + 1 else lo
        d = p[hi] - p[lo]; d = unit(d) if np.linalg.norm(d) > 1e-6 else V(0, -1, 0); x = unit(prev - d * (prev @ d)); prev = x; b = B[names + str(i)]; o[b] = Bone(p[i], np.stack([x, -d, np.cross(x, -d)], 1), PV[b], size)
    return o

def run(rig, pool):
    """Returns the bones of everything for every frame, and what made blood where."""
    a.loose.clear(); a.loose['L'], a.loose['R'] = Arm('L'), Arm('R'); times = np.arange(FRAMES) / a.FPS; cuts = np.linspace(0, N, 13).astype(int); got = sum(pool.map(piece_of, [(rig, i, j) for i, j in zip(cuts, cuts[1:])]), [])
    ape = {n: Path([g[0][B[n]] for g in got]) for n in vi.BONES}; mon = {n: Path([g[1][n] for g in got]) for n in rig.names}; T = lambda t: a.trunk(t)
    cheek = V(-.118, 2.42, .12)                                            # the right half of the face hangs on the side of the monster's skull
    def riding(t): h = mon['Head'].bone(min(N - 1, int(round(t / DT)))); s = h.size[1]; return Bone(h(cheek), h.R @ ry(-.30) @ rz(.16) @ rx(-.05), PV[B['HeadR']], 1 + .25 * (1 - s))
    off = 10.50; h0, h1 = riding(off - .02), riding(off); v = (h1.at - h0.at) / .02 * .30 + V(-1.7, 1.0, 1.3); P, Q = tumble(off, h1.at, h1.R, v, V(3, -5, 7), .085, .22, rx(-1.25) @ rz(.5)); a.loose['HeadR'] = Track(off, P, Q, PV[B['HeadR']])
    frames = [dict() for _ in range(FRAMES)]; info = dict(land=[(a.loose[n].landed, .16) for n in 'LR'])
    def land(P, t0, r):
        low = P[:, 1].min(); k = np.where((np.arange(FRAMES) / a.FPS >= t0) & (P[:, 1] < low + .012))[0]
        if len(k): info['land'].append(((k[0] / a.FPS, P[k[0]]), r)); info['land'].append(((k[0] / a.FPS + .5, P[-1]), r * 1.3))
    land(P, off, .12)
    # organs: they sit in the chest, then the thing in there pushes them out
    beat = lambda t: 1 + .16 * max(0, np.sin(t * 15)) ** 3 * (t < 4.2)
    for n, t0, v, spin, low, settle in (('Heart', 3.98, (.35, 1.1, 1.75), (6, 2, 3), .036, rz(1.4)), ('LungL', 3.80, (1.15, .9, 1.25), (4, 1, -5), .040, rz(-1.45) @ ry(.5)), ('LungR', 3.72, (-1.05, .7, 1.5), (5, -2, 4), .040, rz(1.5) @ ry(.3)), ('Liver', 3.90, (-.35, .5, 1.35), (5, 0, 2), .030, np.eye(3)), ('Stomach', 4.08, (.75, .8, 1.0), (3, 3, -3), .032, rz(-1.3))):
        i = B[n]; b = T(t0); P, Q = tumble(t0, b(PV[i]), b.R, v, spin, low, .12, settle); land(P, t0, .10)
        for f, t in enumerate(times): b = T(min(t, t0)); frames[f][i] = Bone(P[f], Q[f], PV[i], beat(t) if n == 'Heart' else 1.) if t >= t0 else Bone(b(PV[i]), b.R, PV[i], beat(t) if n == 'Heart' else 1.)
    # the pile of guts slides out over the belly and spreads in front of it
    low_ = ape['Low']
    for n, dz in (('GutsA', 0), ('GutsB', 1)):
        i = B[n]
        for f, t in enumerate(times):
            b = low_.bone(f * STEPS); k = ss(3.78, 4.35, t); k2 = ss(4.2, 5.2, t); at = b.rigid(PV[i]); goal = V(.05 - .06 * dz, .035 + .02 * (1 - k2), .36 + .10 * dz); arc = V(0, .05 * np.sin(np.pi * k), 0); tight = .80 + .20 * ss(3.62, 3.95, t); frames[f][i] = Bone(at * (1 - k) + goal * k + arc, slerp(b.R, rx(1.35) @ rz(.2), k), PV[i], tight * V(1 + .35 * k2, 1 + .25 * k2, 1 - .35 * k2))
    # ropes of gut
    until = lambda t: int(t / DT) + 2; coil = lambda n, r, w, t: np.stack([low_(inside((w * .7 * np.cos(i * 1.7 + r), 1 + w * .4 * np.sin(i * 1.7 + r), 35 + 4 * np.sin(i * .63 + r))), True)[:until(t)] for i in range(n)])[None]
    ends = lambda q: low_(inside(q), True); on = lambda n, q: mon[n](np.array(q)); size = mon['Chest'].size[:, 1]; G = gore.ROPES; L = {k: x / 100 for k, x in gore.ROPE_LONG.items()}; none = [None]
    jobs = [(G['A'], L['A'] / (G['A'] - 1), [3.70], coil(G['A'], 0, 5, 3.7), [(0, 0, 0, 99, ends((3, 3, 30))), (0, 1, 0, 99, ends((2, -1, 29)))], False, none, [], .016),
            (G['B'], L['B'] / (G['B'] - 1), [3.62], coil(G['B'], 2, 6, 3.62), [(0, 0, 0, 8.15, ends((-3, 3, 31))), (0, 9, 4.6, 99, on('Chest', (.24, 2.19, -.08))), (0, 10, 4.6, 99, on('Chest', (.235, 2.20, .02))), (0, 11, 4.6, 99, on('Chest', (.20, 2.13, .12)))], False, none, [(mon['Chest']((0, 1.98, -.02)), .19 * size), (mon['Hips']((0, 1.44, -.06)), .13 * size)], .016),
            (G['C'], L['C'] / (G['C'] - 1), [4.4], coil(G['C'], 4, 5, 4.4), [(0, 0, 4.4, 99, on('Hips', (-.13, 1.42, .02))), (0, 1, 4.4, 99, on('Hips', (-.15, 1.39, .07)))], False, none, [(mon['Hips']((0, 1.44, -.06)), .13 * size)], .016)]
    # strings: from the torn skin to the thing that leaves it. They stretch, thin out, snap in the middle and dangle from both ends
    skin_ = lambda n, q: ape[n](inside(q)); K = gore.KNOTS
    S = [(3.62, 4.85, skin_('L2b', on_in(18, 52)), on('ForeL', (.44, 1.60, -.02))), (3.66, 4.95, skin_('R2b', on_in(-18, 50)), on('ForeR', (-.44, 1.60, -.02))), (4.40, 5.75, skin_('L1b', on_in(14, 66)), on('Neck', (.09, 2.22, .02))), (4.40, 5.60, skin_('R1b', on_in(-14, 66)), on('Neck', (-.09, 2.20, .02))),
         (4.42, 5.45, skin_('HeadL', (4, -5, 86)), on('Head', (.17, 2.52, .12))), (4.10, 6.75, skin_('L3b', on_in(20, 36)), on('Chest', (.15, 1.86, .06))), (4.10, 7.00, skin_('R3b', on_in(-20, 34)), on('Chest', (-.15, 1.84, .06))), (4.2, 7.9, skin_('Low', (4, 6, 31)), on('Hips', (.08, 1.38, -.02))), (4.2, 8.25, skin_('Low', (-4, 6, 30)), on('Hips', (-.08, 1.36, -.02)))]
    line = np.stack([np.stack([p0[:until(4.5)] + (p1 - p0)[:until(4.5)] * i / (K - 1) for i in range(K)]) for _, _, p0, p1 in S]); cut = [(K // 2 - 1, x[1]) for x in S]
    jobs.append((K, .042, [x[0] for x in S], line, [(j, e, 0, 99, q[2 + (e > 0)]) for j, q in enumerate(S) for e in (0, K - 1)], True, cut, [], .006))
    A_, B_, C_, S_ = pool.map(ropes, jobs, chunksize=1)
    for f, t in enumerate(times):
        for q, n in ((A_, 'A'), (B_, 'B'), (C_, 'C')): frames[f].update(rope_bones(q[f, 0], f, n, .55 + .45 * ss(3.62, 3.95, t)))
        for j, (t0, t1, _, _) in enumerate(S):
            long = np.linalg.norm(S_[f, j, 0] - S_[f, j, -1]) if t < t1 else .3; fat = float(np.clip((.26 / (long + .05)) ** .5, .60, 1.3)) if t0 <= t else .001; frames[f].update(rope_bones(S_[f, j], f, f'S{j}_', max(.001, fat * (1 - ss(t1 + 2.5, t1 + 3.5, t))), cut[j]))
    # chunks
    for t0, c in [(3.04, 0), (3.10, 1), (3.36, 2), (3.50, 3), (3.64, 4), (3.70, 5), (3.78, 6), (3.86, 7), (4.42, 8), (4.46, 9), (4.52, 10), (4.60, 11), (4.70, 12), (6.15, 13), (6.18, 14), (6.63, 15), (6.66, 16), (4.95, 17)]:
        b = T(t0); i = B[f'K{c}']
        if t0 < 4.3: at, v = b(inside((rng.uniform(-4, 4), -5, rng.uniform(38, 62)))), V(rng.uniform(-1.6, 1.6), rng.uniform(1.4, 3.2), rng.uniform(.9, 2.6))
        elif t0 < 5: at, v = b(V(rng.uniform(-.04, .04), .14, .04)), V(rng.uniform(-1.9, 1.9), rng.uniform(1.8, 3.4), rng.uniform(-.6, 1.7))
        else: s = 1 if t0 < 6.4 else -1; at, v = b(a.S0['L' if s > 0 else 'R']), V(s * rng.uniform(.4, 2), rng.uniform(1.2, 2.6), rng.uniform(-.5, 1.4))
        P, Q = tumble(t0, at, np.eye(3), v, rng.uniform(-14, 14, 3), .017, .25); land(P, t0, .05)
        for f, t in enumerate(times): frames[f][i] = Bone(P[f], Q[f], PV[i], 1. if t >= t0 else .001)
    i = B['Eyeball']; t0 = 4.50; P, Q = tumble(t0, T(t0)(V(.05, .16, .08)), np.eye(3), V(.45, 1.9, 1.75), V(9, 3, 2), .016, .45)
    for f, t in enumerate(times): frames[f][i] = Bone(P[f], Q[f], PV[i], 1.05 if t >= t0 else .001)
    first = [a.monkey(t, riding) for t in times]
    for f, t in enumerate(times):
        for n in 'LR':
            for k, b in (('EndA', 'Upper'), ('EndB', 'Stump')): q = first[f][B[b + n]]; k2 = B[k + n]; frames[f][k2] = Bone(q(PV[k2]), q.R, PV[k2], max(.001, ss(a.RIP[n] - .22, a.RIP[n] - .02, t))); beast = [mon_of(got, f) for f in range(FRAMES)]
    whole = [first[f] + [frames[f][i] for i in range(len(vi.BONES), len(NAMES))] for f in range(FRAMES)]
    return whole, beast, ape, mon, info
def mon_of(got, f): return got[f * STEPS][1]
def on_in(turn, z): return tuple(vi.on_skin(turn, z, 1.6))
