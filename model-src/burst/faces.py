# The two last faces of the monkey: python faces.py OUTDIR. Same head and fur as model-src/paint_face.py, whose first part this runs.
import sys, os, numpy as np
from PIL import Image
D = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.abspath(__file__)) + '/../../'
code = open(ROOT + 'model-src/paint_face.py').read(); first = code[:code.index('mouth=[(q')]; exec(first)          # everything but the mouth and the eyes
base = im.copy()
def stroke(pts, w0, w1, soft_):                              # the same line, worked out only near itself
    o = np.zeros_like(x); far = max(w0, w1) + soft_ + .1; px, py = [p[0] for p in pts], [p[1] for p in pts]; i0, i1 = np.searchsorted(x[0], [min(px) - far, max(px) + far]); j0, j1 = np.searchsorted(-y[:, 0], [-max(py) - far, -min(py) + far])
    if i1 <= i0 or j1 <= j0: return o
    X, Y = x[j0:j1, i0:i1], y[j0:j1, i0:i1]; best = np.full_like(X, 9.); n = len(pts) - 1
    for k in range(n): (a, b), (p, q) = pts[k], pts[k + 1]; dx, dy = p - a, q - b; t = np.clip(((X - a) * dx + (Y - b) * dy) / (dx * dx + dy * dy + 1e-12), 0, 1); best = np.minimum(best, np.hypot(X - a - t * dx, Y - b - t * dy) - (w0 + (w1 - w0) * (k + t) / n))
    o[j0:j1, i0:i1] = 1 - sm(0, soft_, best); return o
def soft(cells, seed):
    g = np.random.default_rng(seed).random((64, 64)); u, v = x * cells + 20, y * cells + 20; i, j = np.floor(u).astype(int), np.floor(v).astype(int); f, h = u - i, v - j; f, h = f * f * (3 - 2 * f), h * h * (3 - 2 * h); G = lambda a, b: g[a % 64, b % 64]
    return (G(i, j) * (1 - f) + G(i + 1, j) * f) * (1 - h) + (G(i, j + 1) * (1 - f) + G(i + 1, j + 1) * f) * h - .5
n1, n2, n3 = soft(.8, 1), soft(2.1, 2), soft(5.5, 3); wob = .55 * n1 + .35 * n2 + .2 * n3
def hole(cx, cy, rx, ry, top=1., rough=.25):
    """Distance-like value of a torn opening: below 0 is inside. top < 1 makes it narrower above."""
    k = np.where(y > cy, top, 1.); return np.hypot((x - cx) / (rx * (k + (1 - k) * sm(cy + ry, cy, y))), (y - cy) / ry) - 1 + rough * wob
fill = lambda d, w: 1 - sm(-w, w, d)
def drip(x0, y0, long, w, seed):
    r = np.random.default_rng(seed); n = 9; go = np.cumsum(r.normal(0, .022, n)) * long / 3; pts = [(x0 + go[k], y0 - long * k / (n - 1)) for k in range(n)]; m = stroke(pts, w * .85, w * .32, .09); root = blob(x0, y0 - .05, w * 1.9, w * 1.6, .8); end = blob(pts[-1][0], pts[-1][1], w * .62, w * 1.15, .6); return np.maximum(np.maximum(m * (.80 + .20 * sm(-.3, .3, n2 + n3)), end), root)
def blood(im, m, dark=.0):
    c1, c2 = c('8f0f0d'), c('3d0506'); col = c1 + (c2 - c1) * np.clip(.45 + 1.1 * n2 + .5 * n1 + dark, 0, 1)[..., None]; im = mix(im, col, np.clip(m, 0, 1) * .94); edge = np.clip(m * (1 - m) * 4, 0, 1); return im * (1 - .22 * edge[..., None])
def tooth(im, cx, cy, w, long, lean, colour='cdbf98'):
    """A tooth with its root at cx, cy; long < 0 hangs down."""
    t = (y - cy) / long; half = w * (1 - np.clip(t, 0, 1)) ** .75; off = x - cx - lean * np.clip(t, 0, 1); m = (1 - sm(-.05, .05, np.abs(off) - half)) * (t > 0) * (t < 1); shade = .62 + .38 * np.clip(1 - t, 0, 1) + .18 * np.clip(-off / (w + 1e-3), -1, 1); return im * (1 - m[..., None]) + c(colour) * shade[..., None] * m[..., None]
def finish(im, a, name):
    small = lambda q: Image.fromarray((np.clip(q, 0, 1) * 255).astype('uint8')).resize((408, 432), Image.LANCZOS); o = small(im); o.putalpha(small(a)); o.save(sys.argv[1] + '/' + name)

# ---- 1: it knows. Eyes torn open, screaming, blood from the eyes, the nose and the mouth
im = base.copy(); im = im * (1 - .10 * sm(0, 1, skin))[..., None] + np.array([.06, -.02, -.02]) * skin[..., None]
im = mix(im, c('7a2a22'), .75 * pair(3.6, 1.9, 3.0, 2.6, .6))                                         # sore skin round the eyes
for s in (1, -1): im = mix(im, c('5c2a20'), .16 * np.maximum(stroke([(s * 1.4, 4.4), (s * 3.3, 5.2), (s * 5.6, 4.3)], .05, .03, .35), stroke([(s * 1.2, 5.2), (s * 3.3, 6.0), (s * 5.7, 5.1)], .04, .02, .35)))
for s in (1, -1):
    d = hole(s * 3.6, 1.95, 2.25, 2.18, 1.0, .22); im = mix(im, c('2a0a0a'), fill(d - .16, .06)); ball = fill(d, .035); veins = np.clip(1 - np.abs(n3 * 2.2 + n2) / .10, 0, 1) * sm(.35, 1.0, np.hypot(x - s * 3.6, y - 1.95) / 2.1)
    im = mix(im, c('d9cdb6') * (1 - .45 * sm(.45, 1.05, np.hypot(x - s * 3.6, y - 1.95) / 2.2))[..., None], ball); im = mix(im, c('a01712'), ball * veins * .85)
    im = mix(im, c('2f1a10'), fill(np.hypot(x - s * 3.45, y - 1.85) / .92 - 1, .08)); im = mix(im, c('050303'), fill(np.hypot(x - s * 3.45, y - 1.85) / .42 - 1, .10)); im = mix(im, c('f4efe6'), .9 * blob(s * 3.45 + .38, 2.25, .20, .16, .8))
m = np.zeros_like(x)
for k, (a, b, l, w) in enumerate([(4.4, .0, 5.2, .20), (3.0, -.1, 3.4, .16), (5.1, .4, 2.4, .12), (-3.9, .0, 6.0, .22), (-2.8, -.05, 2.2, .13), (-4.9, .3, 3.6, .15)]): m = np.maximum(m, drip(a, b, l, w, 30 + k))
im = blood(im, m); d = hole(0, -4.75, 2.75, 2.05, .80, .14)
im = mix(im, c('6b2018'), .85 * fill(d - .30, .22)); im = blood(im, .9 * fill(d - .13, .08)); inside = fill(d, .04); im = mix(im, c('120203'), inside); im = mix(im, c('4d0d0d'), inside * .8 * blob(0, -6.15, 1.7, .85, .8))
q = im.copy()
for k, a in enumerate(np.linspace(-1.85, 1.85, 8)): q = tooth(q, a, -2.92 - .16 * abs(a) ** 1.5, .235, -.62 - .30 * (k in (1, 6)), 0)
for k, a in enumerate(np.linspace(-1.6, 1.6, 7)): q = tooth(q, a, -6.72 + .12 * abs(a) ** 1.6, .225, .46, 0, 'b9a77c')
im = im * (1 - inside[..., None]) + q * inside[..., None]; m = np.zeros_like(x)
for k, (a, b, l, w) in enumerate([(1.5, -.95, 2.2, .20), (-1.6, -.95, 1.9, .22), (.9, -6.6, 2.0, .24), (-1.1, -6.5, 2.2, .28), (2.0, -5.9, 2.6, .20), (-2.2, -5.7, 3.0, .22), (0, -6.8, 2, .3)]): m = np.maximum(m, drip(a, b, l, w, 50 + k))
im = blood(im, m); im *= (1 + .05 * n3)[..., None]; finish(im, np.zeros_like(x), 'face_pain.png')

# ---- 2: it is not a monkey any more. Eyes gone, white rings in the holes, black veins, the mouth torn to the ears and full of needles
im = base.copy(); grey = im.mean(-1, keepdims=True); im = im * .42 + grey * np.array([.50, .50, .53]) * .62; im *= (1 - .28 * skin)[..., None]
m = np.zeros_like(x); r = np.random.default_rng(12)
def vein(px, py, way, long, w, depth):
    global m
    pts = [(px, py)]; n = 9
    for _ in range(n): way += r.normal(0, .38); px += np.cos(way) * long / n; py += np.sin(way) * long / n; pts.append((px, py))
    m = np.maximum(m, stroke(pts, w, w * .25, .14))
    if depth:
        for k in (3, 6): vein(*pts[k], way + r.choice([-1, 1]) * r.uniform(.5, 1.1), long * .62, w * .55, depth - 1)
for s in (1, -1):
    for a in np.linspace(0, 2 * np.pi, 9)[:-1]: vein(s * 3.6 + 1.9 * np.cos(a), 1.9 + 1.9 * np.sin(a), a, r.uniform(2.6, 4.4), .075, 2)
im = mix(im, c('14070c'), m * .88); eyes = np.zeros_like(x)
for s in (1, -1):
    d = hole(s * 3.6, 1.95, 2.55, 2.45, 1, .20); im = mix(im, c('1a0506'), .85 * fill(d - .30, .28)); im = blood(im, .9 * fill(d - .10, .07), .3); im = mix(im, c('020101'), fill(d, .05)); rr = np.hypot(x - s * 3.5, y - 1.9); ring = np.clip(1 - np.abs(rr - .62) / .24, 0, 1) ** .7; eyes = np.maximum(eyes, ring)
im = mix(im, c('ffffff'), eyes); k = np.abs(x) / 6.6; smile = -4.55 + 2.55 * k ** 2.1; open_ = 1.62 * np.sqrt(np.clip(1 - k ** 2.2, 0, 1)); d = np.maximum((np.abs(y - smile + .35) - open_ * (1 + .35 * n2)) / 1.4, (np.abs(x) - 6.5) / 1.4) + .10 * wob
im = mix(im, c('2a0608'), .85 * fill(d - .28, .24)); im = blood(im, .95 * fill(d - .12, .08), .15); inside = fill(d, .04); im = mix(im, c('050102'), inside); q = im.copy()
for a in np.linspace(-5.9, 5.9, 21): kk = abs(a) / 6.6; o = 1.62 * np.sqrt(max(0, 1 - kk ** 2.2)); s0 = -4.55 + 2.55 * kk ** 2.1 - .35; q = tooth(q, a + r.normal(0, .06), s0 + o + .12, .17 + .05 * r.random(), -(o * 2) * r.uniform(.55, .95), r.normal(0, .12), 'c9b98c')
for a in np.linspace(-5.6, 5.6, 19): kk = abs(a) / 6.6; o = 1.62 * np.sqrt(max(0, 1 - kk ** 2.2)); s0 = -4.55 + 2.55 * kk ** 2.1 - .35; q = tooth(q, a + r.normal(0, .06), s0 - o - .12, .15 + .05 * r.random(), (o * 2) * r.uniform(.45, .8), r.normal(0, .12), 'a8935f')
im = im * (1 - inside[..., None]) + q * inside[..., None]; m = np.zeros_like(x)
for k, (a, b, l, w) in enumerate([(4.6, -.2, 6.5, .24), (2.9, -.3, 1.8, .17), (-4.1, -.2, 7, .26), (-2.6, -.3, 1.6, .15), (-5.3, .2, 4.6, .17), (.6, -6.3, 2.6, .26), (-1.4, -6.1, 2.8, .30), (2.4, -5.8, 3.0, .24), (-3.2, -5.2, 3.4, .24)]): m = np.maximum(m, drip(a, b, l, w, 80 + k))
im = blood(im, m * (1 - eyes), .15); im *= (1 + .06 * n3)[..., None]; finish(im, np.clip(eyes, 0, 1), 'face_gone.png')
