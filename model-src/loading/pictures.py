# Draws the pictures of the loading screen: LOADING scratched into the glass by three claws, the bar of three finger smears,
# the dirt on the glass, and the picture the headset shows while the app starts.
# Usage: python pictures.py ../../unity-vr/Assets/Textures face.png [word bar glass splash]
# (face.png comes out of Unity: LoadCheck.MakeFace. Without names at the end all four are drawn.)
# In the bar the alpha says when a spot appears: 0 at once, 255 when everything is there.
import sys, os
import numpy as np
from PIL import Image

rng = np.random.default_rng(7)
BONE, RED, DEEP = np.array([0.95, 0.88, 0.76]), np.array([0.78, 0.07, 0.05]), np.array([0.36, 0.015, 0.015])

# Every letter is a few straight strokes in a box: x to the right, y down, 0 to 1.
LETTERS = {
    'A': (0.80, [[(0.04, 1.02), (0.50, -0.02)], [(0.46, 0.0), (0.98, 1.0)], [(0.14, 0.66), (0.86, 0.60)]]),
    'P': (0.70, [[(0.14, -0.02), (0.10, 1.02)], [(0.07, 0.03), (0.92, 0.25)], [(0.95, 0.20), (0.09, 0.60)]]),
    'K': (0.76, [[(0.14, -0.02), (0.10, 1.02)], [(0.95, -0.02), (0.10, 0.58)], [(0.26, 0.40), (0.99, 1.02)]]),
    'R': (0.72, [[(0.14, -0.02), (0.10, 1.02)], [(0.08, 0.04), (0.90, 0.22)], [(0.92, 0.18), (0.10, 0.54)], [(0.30, 0.46), (0.96, 1.02)]]),
    'M': (1.00, [[(0.08, 1.02), (0.14, 0.0)], [(0.12, 0.0), (0.52, 0.70)], [(0.48, 0.70), (0.88, -0.02)], [(0.86, 0.0), (0.95, 1.0)]]),
    'S': (0.66, [[(0.96, 0.02), (0.08, 0.27)], [(0.08, 0.22), (0.92, 0.72)], [(0.94, 0.68), (0.02, 1.00)]]),
    'W': (1.12, [[(0.03, -0.02), (0.26, 1.0)], [(0.24, 1.0), (0.50, 0.26)], [(0.49, 0.28), (0.77, 1.02)], [(0.75, 1.0), (0.98, 0.0)]]),
    'I': (0.20, [[(0.55, -0.02), (0.45, 1.02)]]),
    'N': (0.80, [[(0.12, 1.02), (0.10, 0.0)], [(0.08, 0.0), (0.90, 1.0)], [(0.88, 1.02), (0.92, -0.02)]]),
    'G': (0.78, [[(0.92, 0.06), (0.08, 0.34)], [(0.10, 0.28), (0.20, 0.96)], [(0.14, 0.96), (0.90, 0.84)], [(0.88, 0.92), (0.84, 0.50)], [(0.94, 0.54), (0.50, 0.58)]]),
    'V': (0.84, [[(0.02, 0.0), (0.52, 1.02)], [(0.48, 1.02), (0.98, -0.04)]]),
    'L': (0.62, [[(0.14, -0.02), (0.10, 1.0)], [(0.06, 0.98), (0.96, 0.90)]]),
    'O': (0.80, [[(0.56, 0.0), (0.06, 0.44)], [(0.08, 0.38), (0.44, 1.02)], [(0.40, 1.0), (0.94, 0.56)], [(0.92, 0.62), (0.50, 0.0)]]),
    'D': (0.76, [[(0.14, -0.02), (0.10, 1.02)], [(0.06, 0.02), (0.92, 0.42)], [(0.92, 0.36), (0.06, 1.00)]]),
}


def wander(n, step, size):
    """A line of n smooth random values, about -size to size; step is how many values one wiggle takes."""
    k = max(2, int(n / step) + 2)
    return np.interp(np.linspace(0, k - 1, n), np.arange(k), rng.uniform(-size, size, k))


class Sheet:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.cover, self.rgb, self.when = np.zeros((h, w)), np.zeros((h, w, 3)), np.ones((h, w))
        fine, rough = blur(rng.random((h, w)), 0.9), blur(rng.random((h, w)), 3.2)
        self.grain = np.clip(0.5 + (fine - fine.mean()) / fine.std() * 0.17 + (rough - rough.mean()) / rough.std() * 0.16, 0, 1)

    # One scratch: points and a half width for each, colours for the middle and the rim, and when each point is made.
    def scratch(self, pts, half, core, rim, when, light):
        way = np.gradient(pts, axis=0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-6)
        for (x, y), r, (dx, dy), t, l in zip(pts, half, way, when, light):
            if r < 0.25: continue
            x0, x1, y0, y1 = max(0, int(x - r - 2)), min(self.w, int(x + r + 3)), max(0, int(y - r - 2)), min(self.h, int(y + r + 3))
            if x0 >= x1 or y0 >= y1: continue
            gy, gx = np.mgrid[y0:y1, x0:x1]
            c = np.clip(r + 0.5 - np.hypot(gx - x, gy - y), 0, 1)
            old = self.cover[y0:y1, x0:x1]
            new = (c > old + 0.02) & (old < 0.5)
            if not new.any(): continue
            side = np.clip(((gx - x) * -dy + (gy - y) * dx) / r, -1, 1)   # across the scratch: the lamp catches one edge
            # torn, not smooth: grains along the scratch, and red where the claw did not reach the bone
            torn = self.grain[y0:y1, x0:x1]
            k = np.clip((1 - np.abs(side)) * 2.4 - 0.35 + (torn - 0.5) * 1.5 + (l - 0.9) * 1.6, 0, 1)[..., None]
            color = (rim * (1 - k) + core * k) * ((0.62 + 0.38 * torn) * (0.88 + 0.12 * side) * np.clip(l, 0, 1.1))[..., None]
            self.rgb[y0:y1, x0:x1][new] = color[new]
            self.when[y0:y1, x0:x1] = np.where(new, t, self.when[y0:y1, x0:x1])
            self.cover[y0:y1, x0:x1] = np.maximum(old, c)

    # The finished picture with a red glow round everything that is lit.
    def done(self, glow, reach):
        lit = self.rgb * self.cover[..., None]
        out, when = lit.copy(), self.when * self.cover
        total = np.zeros_like(self.cover)
        for r, k in ((reach, 1.0), (reach * 3, 0.7)):
            soft = blur(self.cover, r)
            out += (soft * (1 - self.cover))[..., None] * RED * glow * k
            when += blur(self.when * self.cover, r) * (1 - self.cover); total += soft
        when = np.where(self.cover > 0.5, self.when, when / np.maximum(total * (1 - self.cover) + self.cover, 1e-4))
        return np.clip(out, 0, 1), np.clip(when, 0, 1)


def blur(a, r):
    n = max(1, int(r * 3)); k = np.exp(-0.5 * (np.arange(-n, n + 1) / r) ** 2); k /= k.sum()
    for axis in (0, 1):
        pad = np.pad(a, [(n, n) if i == axis else (0, 0) for i in (0, 1)])
        a = sum(w * np.take(pad, np.arange(a.shape[axis]) + i, axis) for i, w in enumerate(k))
    return a


# Words scratched by three claws. height: of a letter in pixels. Returns the sheet.
def words(text, w, h, height, top, bleed=True):
    s = Sheet(w, h)
    one = sum((LETTERS[c][0] if c != ' ' else 0.30) + 0.16 for c in text) - 0.16
    height = min(height, (w * 0.955) / one)
    gap, space = height * 0.16, height * 0.46
    wide = sum((LETTERS[c][0] * height if c != ' ' else space - gap) + gap for c in text) - gap
    x = (w - wide) / 2
    strokes = []
    for c in text:
        if c == ' ': x += space; continue
        lw, lines = LETTERS[c]
        up, lean, big = rng.uniform(-0.05, 0.05) * height, rng.uniform(-0.05, 0.05), rng.uniform(0.95, 1.06)
        for line in lines:
            strokes.append([np.array([x + (px * lw + (0.5 - py) * lean) * height, top + up + ((py - 0.5) * big + 0.5) * height]) for px, py in line])
        x += lw * height + gap
    for i, (a, b) in enumerate(strokes):
        size = np.linalg.norm(b - a); n = int(size / 1.3); u = np.linspace(0, 1, n)
        way = (b - a) / size; over = np.array([-way[1], way[0]])
        bow = np.sin(u * np.pi) * rng.uniform(-0.035, 0.035) * size + wander(n, 60, 1.6)
        for j in (-1, 0, 1):
            t0, t1 = rng.uniform(-0.05, 0.03), 1 + rng.uniform(-0.05, 0.07)   # no claw starts or stops at the same place
            v = t0 + (t1 - t0) * u
            spread = height * (0.044 + 0.010 * np.sin(u * np.pi)) * j + wander(n, 90, height * 0.006)
            pts = a + np.outer(v * size, way) + np.outer(bow + spread + wander(n, 7, height * 0.0035), over)
            # the claw digs in at once and comes out slowly
            taper = np.clip(u / 0.018, 0.55, 1) * np.clip((1 - u) / 0.42, 0, 1) ** 0.62
            half = height * (0.0245 if j == 0 else 0.0175) * taper * (1 + wander(n, 4, 0.20) + wander(n, 13, 0.20) + wander(n, 50, 0.16))
            when = (i + 0.10 * (j + 1) + 0.78 * u) / len(strokes)
            s.scratch(pts, half, BONE, RED, when * 0.96, 0.95 + wander(n, 11, 0.16) - 0.25 * np.clip(u - 0.7, 0, 1))
            # chips of paint fly off
            for _ in range(rng.integers(2, 6)):
                k = rng.integers(0, n); p = pts[k] + rng.normal(0, height * 0.05, 2); q = p + rng.normal(0, height * 0.016, 2)
                m = 8; s.scratch(np.linspace(p, q, m), np.linspace(height * 0.007, 0.4, m), BONE, RED, np.full(m, min(1, when[k] + 0.03)), np.full(m, 0.7))
        low = a if a[1] > b[1] else b
        if bleed and rng.random() < 0.55 and low[1] > top + height * 0.6:
            long, n = rng.uniform(0.10, 0.34) * height, 60; u = np.linspace(0, 1, n); at = low + over * rng.uniform(-0.03, 0.03) * height
            pts = np.stack([at[0] + wander(n, 20, 0.8), at[1] - 4 + u * long], 1)
            s.scratch(pts, height * (0.0085 + 0.007 * np.clip((u - 0.86) / 0.1, 0, 1)), RED, DEEP, np.clip((i + 0.9) / len(strokes) + u * 0.10, 0, 1) * 0.98, np.full(n, 0.95))
    return s


def save(rgb, a, path):
    im = np.dstack([rgb, a]) if a is not None else rgb
    Image.fromarray((np.clip(im, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path, optimize=True)
    print(os.path.basename(path), im.shape[1], 'x', im.shape[0], os.path.getsize(path) // 1024, 'KB')


# Three fingers dragged from left to right between two thin scratches.
def bar(w=2048, h=160):
    s = Sheet(w, h)
    x0, x1 = 40, w - 40
    for y in (15, h - 15):
        n = 1400; s.scratch(np.stack([np.linspace(x0 - 22, x1 + 22, n), y + wander(n, 160, 2.4)], 1), 2.3 + wander(n, 12, 0.9), BONE, BONE * 0.6, np.zeros(n), 0.62 + wander(n, 30, 0.16))
    for x in (x0 - 18, x1 + 18):
        n = 120; s.scratch(np.stack([x + wander(n, 40, 1.6), np.linspace(8, h - 8, n)], 1), 2.3 + wander(n, 12, 0.7), BONE, BONE * 0.6, np.zeros(n), np.full(n, 0.62))
    frame, _ = s.done(0.0, 6)
    gy, gx = np.mgrid[0:h, 0:w].astype(float)
    rgb, when = frame.copy(), np.zeros((h, w))
    along = (gx - x0) / (x1 - x0)
    for k, (y, r) in enumerate(((44, 14.5), (80, 16.5), (116, 14.5))):
        mid, half = y + np.interp(np.arange(w), np.linspace(0, w, 24), rng.uniform(-2.6, 2.6, 24)), r + np.interp(np.arange(w), np.linspace(0, w, 200), rng.uniform(-1.8, 1.8, 200))
        side = (gy - mid) / half
        c = np.clip((1 - np.abs(side)) * half + 0.5, 0, 1)
        ends = np.clip((gx - x0 - 6 * k) / 14, 0, 1) * np.clip((x1 - 5 * (2 - k) - gx) / 16, 0, 1)
        lanes = 13; streak = np.stack([np.interp(np.arange(w), np.linspace(0, w, 90), rng.uniform(0.45, 1.12, 90)) for _ in range(lanes)])
        lane = np.clip(((side + 1) / 2 * (lanes - 1)), 0, lanes - 1); lo = np.floor(lane).astype(int); hi = np.minimum(lo + 1, lanes - 1); f = lane - lo
        cols = np.broadcast_to(np.arange(w), (h, w)); wet = streak[lo, cols] * (1 - f) + streak[hi, cols] * f
        body = (np.array([0.70, 0.075, 0.055]) * (wet * (1 - 0.45 * side ** 2))[..., None] + np.array([0.30, 0.16, 0.14]) * (np.clip(wet - 0.98, 0, 1) * 4)[..., None])
        m = (c * ends)[..., None]
        rgb = rgb * (1 - m) + body * m
        lag = 0.004 * (k == 1) - 0.004 * (k == 2)
        tip = along + 0.009 * side ** 2 + lag + 0.004 * (wet - 0.8)   # round finger tips with ragged edges
        when = np.where((np.abs(side) < 1.25) & (ends > 0), 0.03 + 0.97 * np.clip(tip, 0, 1), when)
    return rgb, np.clip(when, 0, 1)


# What makes the pane visible: wiped arcs, greasy finger marks, runs of old water, dust and hair-thin scratches. How bright, 0 to 1.
def dirt(size=1024):
    gy, gx = np.mgrid[0:size, 0:size] / size
    def cloud(r): a = blur(rng.random((size // 4, size // 4)), r / 4); a = np.kron(a, np.ones((4, 4))); a = blur(a, 3); return (a - a.min()) / (a.max() - a.min())
    out = 0.16 * cloud(60) * cloud(18)
    for _ in range(9):                                     # somebody wiped it once, with a dirty cloth
        x, y, r, w = rng.uniform(-0.3, 1.3), rng.uniform(0.2, 1.6), rng.uniform(0.35, 0.9), rng.uniform(0.03, 0.08)
        d = np.hypot(gx - x, gy - y) - r; grooves = 0.55 + 0.45 * np.sin(d * rng.uniform(500, 900) + 3 * np.sin(gx * 9))
        out += np.exp(-(d / w) ** 2) * grooves * np.clip(np.sin(np.arctan2(gy - y, gx - x) * 2 + rng.uniform(0, 6)), 0, 1) * rng.uniform(0.05, 0.12)
    for _ in range(26):                                    # finger tips
        x, y, r, a = rng.uniform(0.05, 0.95), rng.uniform(0.05, 0.95), rng.uniform(0.007, 0.011), rng.uniform(0, 3.1)
        u, v = (gx - x) * np.cos(a) + (gy - y) * np.sin(a), (gy - y) * np.cos(a) - (gx - x) * np.sin(a); d = np.hypot(u, v / 1.4) / r
        out += np.clip(1.15 - d, 0, 0.3) * (0.5 + 0.5 * np.sin(d * 26 + u * 900)) * rng.uniform(0.3, 0.9)
    s = Sheet(size, size)
    for _ in range(40):                                    # scratches and runs of water
        run = rng.random() < 0.25; n = int(rng.uniform(150, 420) if run else rng.uniform(20, 170)); x, y = rng.uniform(0, size, 2)
        a = np.pi / 2 + (wander(n, 50, 0.06) if run else rng.uniform(-1.5, 1.5) + np.linspace(0, rng.uniform(-0.7, 0.7), n))
        pts = np.stack([x + np.cumsum(np.cos(a)) * 1.2, y + np.cumsum(np.sin(a)) * 1.2], 1)
        k = np.ones(3) * (0.35 if run else rng.uniform(0.3, 0.9)); s.scratch(pts, np.full(n, 1.5 if run else 0.75), k, k * 0.5, np.zeros(n), np.linspace(1, 0.2, n))
    out += s.rgb[..., 0] * s.cover * 0.8
    dust = np.zeros((size, size)); dust[rng.integers(2, size - 2, 700), rng.integers(2, size - 2, 700)] = rng.uniform(0.2, 1, 700) ** 2
    out += blur(dust, 0.8) * 1.5
    edge = np.clip(np.minimum(np.minimum(gx, 1 - gx), np.minimum(gy, 1 - gy)) / 0.12, 0, 1)  # nothing at the edge of the picture
    return np.clip(out, 0, 1) * edge


if __name__ == '__main__':
    out, wanted = sys.argv[1], sys.argv[3:] or ['word', 'bar', 'glass', 'splash']
    W, H, TALL, TOP = 1536, 384, 230, 77                   # the word: how tall its letters are and where they start
    rng = np.random.default_rng(7)
    word, _ = words('LOADING', W, H, TALL, TOP, bleed=False).done(0.32, 7)
    if 'word' in wanted: save(word, None, out + '/word.png')
    rng = np.random.default_rng(7)
    if 'bar' in wanted: rgb, when = bar(); save(rgb, when, out + '/bar.png')
    if 'glass' in wanted: save(np.repeat(dirt()[..., None], 3, 2), None, out + '/glass.png')
    if 'splash' in wanted:
        face = np.asarray(Image.open(sys.argv[2]).convert('RGB').resize((1600, 900), Image.LANCZOS)) / 255.0
        # everything but its eyes sinks into the dark, and nothing reaches the edge of the picture
        gy, gx = np.mgrid[0:900, 0:1600]
        fade = np.clip(1 - np.abs(gx - 800) / 640, 0, 1) ** 0.5 * np.clip((790 - gy) / 330, 0, 1) * np.clip(gy / 40, 0, 1)
        face = face ** 1.3 * fade[..., None]
        k = 84 / TALL; small = Image.fromarray((word * 255 + 0.5).astype(np.uint8)).resize((round(W * k), round(H * k)), Image.LANCZOS)
        x, y = 800 - small.width // 2, round(752 - TOP * k)
        face[y:y + small.height, x:x + small.width] += np.asarray(small)[:900 - y] / 255.0 * 0.85
        save(np.clip(face, 0, 1), None, out + '/splash.png')
