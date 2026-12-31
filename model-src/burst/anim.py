# The whole scene as a function of time: how the monkey breaks, how the monster gets out of it. Metres and seconds; the monkey stands at 0,0 and looks along +z.
import numpy as np, victim as vi
from rig import *
END = 13.0; FPS = 30
PV = vi.to_game(np.array(vi.PIVOT)); B = vi.B
wild = Shake(1, 11, 6); slow = Shake(2, 2.3, 6); fast = Shake(3, 24, 6)

# ---------------------------------------------------------------- the monkey
tip = Keys((0, (0, .230, -.099)), (.9, (0, .235, -.09)), (1.3, (0, .27, -.03)), (1.7, (0, .30, .03)), (2.05, (0, .02, .08)), (2.17, (0, .05, .08)), (2.32, (0, .015, .08)), (6.4, (0, .015, .08)), (7.4, (0, .03, .06)), (8.6, (0, .055, .02)), (END, (0, .055, .02)))
lean = Keys((0, .42), (.9, .36), (1.3, .02), (1.7, -.30), (2.05, -.52), (3, -.50), (3.6, -.44), (4.3, -.47), (5.2, -.55), (5.9, -.62), (6.6, -.80), (7.5, -1.2), (8.5, -1.50), (END, -1.50))
upset = Keys((0, 0), (.25, .3), (1.2, .5), (1.9, 1), (2.4, .7), (3.0, 1.2), (4.2, .8), (5, 1), (6, .8), (7, .35), (8.6, 0), (END, 0))
def trunk(t, calm=False):
    u = 0 if calm else upset(t); a, b = wild(t), slow(t); R = rx(lean(t) + .07 * u * a[0]) @ rz(.07 * u * a[1] + .05 * u * b[1]) @ ry(.10 * u * a[2] + .06 * u * b[2]); p = tip(t) + V(a[3], abs(a[4]) * .5, a[5]) * .010 * u
    return Bone(p + R @ V(0, .51, -.01), R, V(0, 0, 0))
flat = Keys((0, 1), (6.9, 1), (8.0, .62), (8.9, .40), (END, .36))                       # an empty skin sinks together
look = Turns((0, rx(.04)), (.28, rx(.04)), (.36, rz(.50) @ ry(.25)), (.62, rz(.42) @ ry(.2)), (.72, rz(-.55) @ rx(-.1)), (1.0, rz(-.45)), (1.12, rx(-.75) @ rz(.2)), (1.6, rx(-1.0)), (2.05, rx(-1.15) @ rz(-.2)), (2.35, rx(-.6)), (2.75, rx(-.18) @ rz(.12)), (3.05, rx(-.95)), (3.5, rx(-.45) @ rz(-.15)), (4.2, rx(-.12)), (4.6, rx(-.25)), (7, rx(-.5)), (END, rx(-.5)))
split = {'L': Keys((0, 0), (4.32, 0), (4.5, .22), (4.72, .30), (4.95, .85), (5.3, 1.35), (5.9, 1.9), (6.3, 2.15), (7.4, 2.0), (END, 2.0)), 'R': Keys((0, 0), (4.32, 0), (4.5, .20), (4.72, .34), (4.95, .80), (5.25, 1.1), (END, 1.1))}
aside = Keys((0, 0), (4.32, 0), (4.6, .025), (5.0, .075), (5.6, .10), (7, .08), (END, .06))
TORN = {'L2': 3.02, 'R2': 3.10, 'L1': 3.34, 'R1': 3.48, 'L3': 3.60, 'R3': 3.74}
ajar = {n: Keys((0, 0), (a, 0), (a + .12, .20), (a + .3, .16), (3.62 if n[1] == '2' else a + .42, .28), (3.95 if n[1] == '2' else a + .75, .95), (4.35, .85), (5.0, 1.02), (5.8, 1.25), (6.6, 1.15), (7.6, 1.30), (8.6, 1.62), (END, 1.62)) for n, a in TORN.items()}
OUT = {'L1': (.95, .75, -.55), 'L2': (1.15, .85, .05), 'L3': (1.05, .70, .60), 'R1': (1.05, .65, -.45), 'R2': (1.20, .75, -.05), 'R3': (.95, .80, .70)}
swing = {n: Shake(20 + i, 5, 2) for i, n in enumerate(vi.PETALS)}

grab = {  # where the wrists of the monkey are
    'L': Keys((0, (.27, .072, .05)), (1.30, (.27, .072, .05)), (1.42, (.40, .34, .16)), (1.58, (.50, .72, -.18)), (1.85, (.47, .70, -.40)), (2.05, (.37, .072, -.46)), (END, (.37, .072, -.46))),
    'R': Keys((0, (-.27, .072, .05)), (1.52, (-.27, .072, .05)), (1.64, (-.44, .30, .10)), (1.80, (-.52, .74, -.12)), (1.98, (-.48, .60, -.38)), (2.14, (-.39, .072, -.43)), (END, (-.39, .072, -.43)))}
palm = {'L': Turns((0, ry(.2)), (1.3, ry(.2)), (1.6, rx(-1.3) @ ry(.6)), (2.05, ry(2.5))), 'R': Turns((0, ry(-.2)), (1.52, ry(-.2)), (1.8, rx(-1.4) @ ry(-.6)), (2.14, ry(-2.4)))}
snap = {'L': Keys((0, 0), (1.38, 0), (1.52, 1), (END, 1)), 'R': Keys((0, 0), (1.60, 0), (1.74, 1), (END, 1))}
RIP = {'L': 6.14, 'R': 6.62}
S0 = {'L': PV[B['UpperL']], 'R': PV[B['UpperR']]}; E0 = {'L': PV[B['ForeL']], 'R': PV[B['ForeR']]}; W0 = {'L': PV[B['HandL']], 'R': PV[B['HandR']]}

def arm_bones(s, S, E, W, hand, pole, pole0):
    u = frame(E - S, pole) @ frame(E0[s] - S0[s], pole0).T; f = frame(W - E, pole) @ frame(W0[s] - E0[s], pole0).T
    ku, kf = np.linalg.norm(E - S) / np.linalg.norm(E0[s] - S0[s]), np.linalg.norm(W - E) / np.linalg.norm(W0[s] - E0[s])
    return Bone(S, u, S0[s]), Bone(E, f, E0[s]), Bone(W, hand, W0[s])

loose = {}      # what fell off: filled by sim.py, name -> function of time giving a Bone
def monkey(t, riding=None):
    """Bones of the monkey in the order of victim.BONES. riding: the monster's head, for the half face that sticks to it."""
    b = [None] * len(vi.BONES); T = trunk(t); k = flat(t); wide = 1 + (1 - k) * .16
    for n in ('Low', 'Mid', 'Up'): b[B[n]] = Bone(T(PV[B[n]] * V(1, 1, 1 if k > .99 else .5 + .5 * k)), T.R, PV[B[n]], V(wide, 1, k))
    up = b[B['Up']]
    for n in vi.PETALS:
        s = 1 if n[0] == 'L' else -1; o = ajar[n](t); a1, a2, a3 = OUT[n]; g = swing[n](t) * min(o, .6) * (.22 if t < 8 else .22 * max(0, 1 - (t - 8) / .8)); home = b[B[{'1': 'Up', '2': 'Mid', '3': 'Low'}[n[1]]]]
        a = Bone(home(PV[B[n + 'a']]), T.R @ ry(s * (a1 * o + g[0])) @ rx(a3 * o), PV[B[n + 'a']]); b[B[n + 'a']] = a; b[B[n + 'b']] = child(a, PV[B[n + 'b']], ry(s * (a2 * o + g[1])))
    head = Bone(T(V(0, 0, 0)), look(t) @ rz(.10 * upset(t) * wild(t + 9)[1]) @ rx(.10 * upset(t) * wild(t + 9)[0]), V(0, 0, 0))
    if t > 4.4: j = ss(4.4, 5.6, t); head.R = slerp(head.R, T.R @ rx(-.1), j)
    for s, n in ((1, 'L'), (-1, 'R')):
        h = child(head, PV[B['Head' + n]], rz(-s * split[n](t)) @ ry(s * .25 * min(1, split[n](t)))); h.at = h.at + head.R @ V(s * aside(t), 0, 0); b[B['Head' + n]] = h
        b[B['Neck' + n]] = Bone(up(PV[B['Neck' + n]]) + head.R @ V(s * aside(t) * .5, 0, 0), slerp(T.R, h.R, .4), PV[B['Neck' + n]])
        if n == 'R': b[B['CuffR']] = b[B['NeckR']]; b[B['CollarR']] = h
        S = up(S0[n]); pole0 = V(.45 * s, -.35, -.8); q = snap[n](t); pole = T.R @ unit(pole0 * (1 - q) + V(.55 * s, .5, .75) * q)
        W = grab[n](t) + wild(t + 20 * s)[:3] * .012 * upset(t) * (1 if t < 1.9 else .3); l1, l2 = np.linalg.norm(E0[n] - S0[n]), np.linalg.norm(W0[n] - E0[n]); E, W = bend(S, W, l1, l2, pole)
        U, F, H = arm_bones(n, S, E, W, palm[n](t), pole, pole0)
        for k2, x in (('Upper', U), ('Fore', F), ('Twist', F), ('Hand', H), ('Stump', Bone(S, U.R, S0[n]))): b[B[k2 + n]] = x
        b[B['Sleeve' + n]] = Bone(S, T.R, S0[n])
        if t > RIP[n]:
            b[B['Stump' + n]] = Bone(S, slerp(T.R, U.R, .3), S0[n])
            if n in loose:
                for k2, x in loose[n](t).items(): b[B[k2 + n]] = x
    if riding is not None and t > 5.0:
        j = ss(5.0, 5.35, t); h = b[B['HeadR']]; goal = riding(t); b[B['HeadR']] = Bone(h.at * (1 - j) + goal.at * j, slerp(h.R, goal.R, j), h.pivot, goal.size[0] * j + 1 - j)
    if 'HeadR' in loose and t > loose['HeadR'].start: b[B['HeadR']] = loose['HeadR'](t)
    if t > 5.0: h = b[B['HeadR']]; p = PV[B['CuffR']]; j = ss(5.0, 5.1, t); c = b[B['CuffR']]; b[B['CuffR']] = Bone(c.at * (1 - j) + h(p) * j, slerp(c.R, h.R, j), p, h.size)
    return b

# ---------------------------------------------------------------- the monster
class MonsterRig:
    def __init__(self, bones, parents, mesh=None):
        self.names = [n for n, _ in bones]; self.piv = {n: M[:3, 3] for n, M in bones}; self.parents = parents
        P = self.piv; self.len = {s: (np.linalg.norm(P['Fore' + s] - P['Upper' + s]), np.linalg.norm(P['Hand' + s] - P['Fore' + s]), np.linalg.norm(P['Shin' + s] - P['Thigh' + s]), np.linalg.norm(P['Foot' + s] - P['Shin' + s])) for s in 'LR'}
        self.skin = {}                                                     # some places on the hands and feet, to keep them out of the ground
        if mesh is not None:
            p, top = np.asarray(mesh['POSITION'], float), mesh['JOINTS_0'].astype(int)[np.arange(len(mesh['POSITION'])), mesh['WEIGHTS_0'].argmax(1)]
            for i, n in enumerate(self.names):
                if n[:-1] in ('Hand', 'Fingers', 'Foot'): self.skin[n] = p[top == i][::3]
    def above(self, *bones):
        """How far these bones have to be lifted so that nothing of them is in the ground."""
        return max([0.] + [.003 - b(self.skin[n]).min(0)[1] for n, b in bones if n in self.skin])
size = Keys((0, .315), (3.0, .315), (4.2, .355), (4.72, .43), (5.3, .51), (6.0, .57), (6.6, .64), (7.3, .75), (8.0, .87), (8.8, .97), (9.5, 1), (END, 1))
hips = Keys((0, (0, .086, .0)), (3.3, (0, .086, .0)), (4.2, (0, .11, .02)), (4.72, (0, .145, .045)), (5.3, (0, .17, .05)), (6.0, (0, .20, .06)), (6.6, (0, .24, .10)), (7.3, (0, .36, .20)), (8.0, (0, .56, .27)), (8.8, (0, .83, .14)), (9.4, (0, .84, .12)), (10.0, (0, 1.12, .12)), (10.6, (0, 1.32, .08)), (11.0, (0, 1.31, .02)), (11.25, (0, 1.24, .10)), (12.3, (0, 1.25, .10)), (END, (0, 1.33, .06)))
pitch = {'hips': Keys((0, -.50), (2.6, -.50), (4.2, -.46), (4.72, -.42), (5.3, -.25), (6.0, -.02), (6.6, .34), (7.3, .78), (8.0, 1.10), (8.8, 1.28), (9.4, 1.22), (10.0, .75), (10.6, .10), (11.0, -.05), (11.25, .42), (12.3, .40), (END, .16)),
         'spine': Keys((0, -.02), (3.3, -.02), (4.2, .02), (4.72, .02), (5.3, .02), (6.0, .18), (6.6, .15), (7.3, .10), (8.0, -.06), (8.8, -.05), (9.4, .06), (10.0, .40), (10.6, .12), (11.0, -.10), (11.25, .20), (12.3, .18), (END, .12)),
         'chest': Keys((0, -.02), (3.3, -.02), (4.2, .02), (4.72, .04), (5.3, .04), (6.0, .16), (6.6, .12), (7.3, .05), (8.0, -.10), (8.8, -.10), (9.4, .02), (10.0, .45), (10.6, .16), (11.0, -.12), (11.25, .16), (12.3, .16), (END, .14))}
face = Turns((0, rx(-.42)), (3.5, rx(-.42)), (3.72, rx(-.25) @ rz(.12)), (3.95, rx(-.22) @ rz(-.18)), (4.25, rx(-.25)), (4.55, rx(-.45)), (4.8, rx(-.55)), (5.1, rx(-.10)), (5.35, rx(-.02)), (5.55, rx(.02) @ rz(.38)), (5.85, rz(.30) @ ry(-.15)), (6.05, rz(-.28)), (6.6, rx(.22)), (7.1, rx(.10) @ rz(.2)), (7.6, rx(.22) @ rz(-.15)), (8.2, rx(.02)), (8.75, rx(-.04)), (8.95, rx(-.02) @ rz(.62)), (9.25, rz(.58)), (9.36, rz(-.20)), (9.9, rx(.95)), (10.42, rx(1.05)), (10.58, rx(-.06)), (10.78, rx(-.04)), (11.0, rx(-.45)), (11.22, rx(.10)), (12.4, rx(.06)), (END, rx(.02)))
gape = Keys((0, 0), (4.6, 0), (4.95, .55), (5.3, .75), (5.7, .2), (6.6, .15), (7.2, .5), (7.7, .2), (8.7, .1), (9.4, .25), (10.5, .05), (10.9, .25), (11.18, 1.35), (12.35, 1.2), (12.75, .3), (END, .2))
squeeze = Keys((0, .66), (4.6, .66), (5.4, .74), (6.2, .92), (6.7, 1), (END, 1))
legs = Keys((0, .30), (6.6, .32), (7.4, .62), (8.3, .95), (8.8, 1), (END, 1))
reach = {
    'L': Keys((0, (.03, .17, -.16)), (2.6, (.03, .17, -.16)), (2.98, (.025, .20, -.13)), (3.06, (.02, .28, .00)), (3.22, (.025, .32, .045)), (3.5, (.07, .33, .055)), (3.62, (.09, .33, .05)), (3.95, (.25, .37, .03)), (4.25, (.27, .38, .00)), (4.7, (.27, .42, .06)), (5.1, (.36, .66, .16)), (5.5, (.42, .80, .20)), (6.02, (.44, .82, .42)), (6.32, (.34, .05, .74)), (7.62, (.34, .05, .74)), (7.82, (.42, .34, .98)), (8.05, (.40, .05, 1.10)), (9.35, (.40, .05, 1.10)), (9.8, (.46, .42, .80)), (10.5, (.52, .88, .20)), (10.8, (.56, .92, .18)), (11.2, (.86, 1.12, .52)), (12.3, (.82, 1.06, .50)), (END, (.53, .93, .16))),
    'R': Keys((0, (-.03, .15, -.16)), (2.7, (-.03, .15, -.16)), (3.1, (-.03, .18, -.13)), (3.2, (-.03, .24, .00)), (3.36, (-.035, .27, .045)), (3.55, (-.08, .28, .055)), (3.64, (-.10, .28, .05)), (3.97, (-.26, .30, .02)), (4.25, (-.28, .31, .00)), (4.7, (-.28, .38, .08)), (5.1, (-.34, .60, .24)), (5.62, (-.40, .84, .36)), (5.90, (-.32, .05, .64)), (7.05, (-.32, .05, .64)), (7.28, (-.44, .32, .90)), (7.52, (-.42, .05, 1.02)), (9.42, (-.42, .05, 1.02)), (9.85, (-.46, .40, .74)), (10.5, (-.52, .90, .24)), (10.8, (-.56, .92, .20)), (11.2, (-.88, 1.02, .56)), (12.3, (-.84, 1.00, .54)), (END, (-.53, .93, .18)))}
F0 = unit(V(-.018, -.60, .075))                                             # the way the long fingers point at rest, left side
def hand_turn(s, fingers, palmside):
    """fingers: where they point, palmside: where the palm looks."""
    m = 1 if s == 'L' else -1; return frame(np.asarray(fingers, float), np.asarray(palmside, float)) @ frame(F0 * V(m, 1, 1), V(-m, 0, 0)).T
OUTWARD = V(0, .42, .9)
def turns(s):
    m = 1 if s == 'L' else -1; H = lambda f, p: hand_turn(s, f, p); a, b, c = (6.32, 7.62, 8.05) if s == 'L' else (5.90, 7.05, 7.52)
    return Turns((0, H(OUTWARD, V(m, 0, 0))), (3.36, H(OUTWARD, V(m, .1, 0))), (3.6, H(V(m * .55, .3, .75), V(m, 0, -.5))), (3.95, H(V(m * .75, .25, .55), V(m * .6, 0, -.8))), (4.6, H(V(m * .5, .5, .7), V(m * .5, -.3, -.6))), (5.1, H(V(m * .35, .75, .55), V(-m * .2, -.4, .8))), (a - .32, H(V(m * .2, .7, .7), V(0, -.6, .8))),
                 (a, H(V(m * .12, -.02, 1), V(0, -1, 0))), (b, H(V(m * .12, -.02, 1), V(0, -1, 0))), (b + .2, H(V(m * .15, -.35, .9), V(0, -.9, -.4))), (c, H(V(m * .15, -.02, 1), V(0, -1, 0))), (9.38, H(V(m * .15, -.02, 1), V(0, -1, 0))), (9.8, H(V(m * .1, -.75, .6), V(-m * .3, -.6, -.6))), (10.5, H(V(-m * .05, -.98, .12), V(-m, 0, -.15))), (10.8, H(V(-m * .05, -.98, .12), V(-m, 0, -.15))),
                 (11.2, H(V(m * .35, .15, .92), V(-m * .55, -.35, .35))), (12.3, H(V(m * .35, .10, .92), V(-m * .55, -.35, .35))), (END, H(V(-m * .04, -.99, .10), V(-m, 0, -.1))))
handway = {s: turns(s) for s in 'LR'}
curl = {'L': Keys((0, -.1), (3.3, -.1), (3.62, 1.1), (4.3, 1.2), (4.7, .7), (5.2, .5), (6.0, .3), (6.3, -.12), (7.6, -.1), (7.8, .35), (8.05, -.12), (9.3, -.1), (9.8, .5), (10.6, .15), (11.2, .75), (12.3, .7), (END, .2)),
        'R': Keys((0, -.1), (3.4, -.1), (3.64, 1.1), (4.3, 1.2), (4.7, .7), (5.2, .5), (5.6, .3), (5.9, -.12), (7.0, -.1), (7.25, .35), (7.52, -.12), (9.4, -.1), (9.85, .5), (10.6, .15), (11.2, .75), (12.3, .7), (END, .2))}
foot = {'L': Keys((0, (.03, .07, .0)), (6.6, (.03, .07, .0)), (7.3, (.06, .08, -.05)), (7.85, (.12, .10, -.06)), (8.12, (.34, .26, .06)), (8.38, (.30, 0, .30)), (9.55, (.30, 0, .30)), (9.8, (.25, .10, .28)), (10.02, (.21, 0, .24)), (END, (.21, 0, .24))),
        'R': Keys((0, (-.03, .07, .0)), (6.6, (-.03, .07, .0)), (7.3, (-.06, .08, -.06)), (8.2, (-.10, .12, -.14)), (8.46, (-.34, .24, -.08)), (8.74, (-.30, 0, .02)), (END, (-.30, 0, .02)))}
knee = Keys((0, 0), (7.6, .4), (8.6, 1), (9.4, 1), (10.5, .12), (END, .1))    # 1: knees out like a spider

def monster(t, rig, extra=0.):
    """Bones of the monster by name."""
    P = rig.piv; s = size(t); shake = wild(t + 40) * ss(3.5, 4.1, t) * (.02 if t < 8.6 else .008 if t < 10.9 else .03 if t < 12.4 else .006); br = np.sin(t * 2.1) * .012; o = {}
    thin = .70 + .30 * ss(3.5, 4.5, t); H = Bone(hips(t) + shake[:3] * .3 * s, rx(pitch['hips'](t)) @ rz(shake[3] + (.08 * np.sin(t * 3.1) if 6 < t < 9 else 0)), P['Hips'], s * V(thin, 1, thin)); o['Hips'] = H
    S = child(H, P['Spine'], rx(pitch['spine'](t) + br), s); C = child(S, P['Chest'], rx(pitch['chest'](t) + br) @ rz(shake[4]), s * V(squeeze(t), 1, .5 + .5 * squeeze(t))); o['Spine'], o['Chest'] = S, C
    look_ = face(t) @ rx(shake[5]) @ rz(shake[1]); N = child(C, P['Neck'], np.eye(3), s); N.R = slerp(C.R, look_, .5) @ rx(.12); D = Bone(N(P['Head']), look_, P['Head'], s * (1.06 if t > 5 else 1)); q = C.R @ V(0, -.020, -.024) * (1 - ss(3.45, 3.95, t)); N.at = N.at + q; D.at = D.at + q; o['Neck'], o['Head'] = N, D
    g = gape(t) + (.12 * fast(t)[0] if 11.1 < t < 12.4 else 0); o['Jaw'] = Bone(D.at + D.R @ (s * (P['Jaw'] - P['Head'] + V(0, .07 - .12 * g, .01 * g))), D.R @ rx(.16 * g), P['Jaw'], s * V(1, 1 + .10 * max(0, g), 1))
    for n in 'LR':
        m = 1 if n == 'L' else -1; l1, l2, l3, l4 = rig.len[n]
        A = C(P['Upper' + n]); W = np.array(reach[n](t)); W[1] = max(W[1], .055 * s) if t > 5.7 else W[1]
        free = ss(3.4, 4.2, t); pole = V(m * (.02 + .73 * free), -1 + 1.25 * free, -.35 - .40 * free) if t < 5.6 else V(m * (.75 + .1 * ss(5.6, 6.3, t)), .25 + .45 * ss(5.6, 6.3, t) * (1 - ss(9.4, 10.3, t)) - .2 * ss(9.4, 10.3, t), -.75 + .35 * ss(5.6, 6.3, t) * (1 - ss(9.4, 10.3, t)))
        big = s * (1 + .25 * (1 - ss(6, 8, t))); c = curl[n](t) + .10 * fast(t + 7 * m)[1] * (1 if 3 < t < 5.6 or t > 10.9 else .25); bow = about(np.cross(F0 * V(m, 1, 1), V(-m, 0, 0)), c)
        if t > 5.7: h = Bone(W, handway[n](t), P['Hand' + n], big); W[1] += rig.above(('Hand' + n, h), ('Fingers' + n, child(h, P['Fingers' + n], bow, big))) * ss(5.7, 5.9, t)
        far = np.linalg.norm(W - A) / ((l1 + l2) * s); grow = float(np.clip(far / .985, .70 + .30 * ss(3.2, 3.6, t), 1.35)); E, W = bend(A, W, l1 * s * grow, l2 * s * grow, pole)
        pole0 = V(m * .1, .05, -1); o['Upper' + n] = Bone(A, frame(E - A, pole) @ frame(P['Fore' + n] - P['Upper' + n], pole0).T, P['Upper' + n], s * grow * V(thin, 1, thin)); o['Fore' + n] = Bone(E, frame(W - E, pole) @ frame(P['Hand' + n] - P['Fore' + n], pole0).T, P['Fore' + n], s * grow * V(thin, 1, thin))
        o['Hand' + n] = Bone(W, handway[n](t), P['Hand' + n], big); o['Fingers' + n] = child(o['Hand' + n], P['Fingers' + n], bow, big)
        k = legs(t); A = H(P['Thigh' + n]); G = np.array(foot[n](t)) + V(0, .11 * s, 0) + (hips(t) - V(0, .11, .03)) * (1 - ss(6.8, 7.6, t)); kn = knee(t); pole = unit(V(m * (.15 + .9 * kn), .55 * kn, 1 - .45 * kn)); L1, L2 = l3 * s * k, l4 * s * k
        sole = ry(m * (.15 + .35 * kn)) @ rx(.9 * (1 - ss(7.8, 8.4 if n == 'L' else 8.75, t))); G[1] += rig.above(('Foot' + n, Bone(G, sole, P['Foot' + n], s * k))) * ss(6.8, 7.2, t)
        far = np.linalg.norm(G - A) / (L1 + L2); st = float(np.clip(far / .99, 1, 1.3)); E, G = bend(A, G, L1 * st, L2 * st, pole); q0 = V(0, 0, 1); ks = V(k, k, k) * s * st
        o['Thigh' + n] = Bone(A, frame(E - A, pole) @ frame(P['Shin' + n] - P['Thigh' + n], q0).T, P['Thigh' + n], ks); o['Shin' + n] = Bone(E, frame(G - E, pole) @ frame(P['Foot' + n] - P['Shin' + n], q0).T, P['Shin' + n], ks)
        o['Foot' + n] = Bone(G, sole, P['Foot' + n], s * k)
    k = 1 - ss(3.6, 4.4, t)
    if k > 0:                                                               # as long as it is inside, it goes where the shaking body goes
        A, C0 = trunk(t), trunk(t, True); Rd = slerp(np.eye(3), A.R @ C0.R.T, k); m0 = C0(V(0, -.25, 0)); m1 = A(V(0, -.25, 0)); mid = m0 + (m1 - m0) * k
        for q in o.values(): q.at = mid + Rd @ (q.at - m0); q.R = Rd @ q.R
    return o
