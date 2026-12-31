# Draws the pictures of the menu: a rotten board with old blood and claw marks, the buttons, and the monster that holds the board.
# Usage: python pictures.py ../../unity-vr/Assets/Textures PARTS [board key ...]   (PARTS: head.png and hand1.png out of Unity: LoadCheck.MenuParts)
import sys, os, importlib.util
import numpy as np
from PIL import Image
# the pictures of the loading screen are made with the same claws
spec = importlib.util.spec_from_file_location('loading', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'loading', 'pictures.py'))
old = importlib.util.module_from_spec(spec); spec.loader.exec_module(old)
from numpy import clip
Sheet, blur, wander, save, BONE, RED, DEEP = old.Sheet, old.blur, old.wander, old.save, old.BONE, old.RED, old.DEEP


def rand(): return old.rng
def noise(w, h, sx, sy):
    """Smooth noise from 0 to 1; one blot is about sx wide and sy high."""
    a = rand().random((int(h / sy) + 3, int(w / sx) + 3)).astype(np.float32)
    a = np.asarray(Image.fromarray(a).resize((int(a.shape[1] * sx), int(a.shape[0] * sy)), Image.BICUBIC))[int(sy / 2):, int(sx / 2):][:h, :w]
    return clip(a, 0, 1)
def lay(rgb, color, k): return rgb * (1 - k[..., None]) + np.asarray(color) * k[..., None]
def claws(s, a, b, wide, half, core, rim, light=1.0, n=3):
    """n claws dragged from a to b."""
    a, b = np.array(a, float), np.array(b, float); size = np.linalg.norm(b - a); way = (b - a) / size; over = np.array([-way[1], way[0]]); m = int(size / 1.5); u = np.linspace(0, 1, m)
    bow = np.sin(u * np.pi) * rand().uniform(-0.05, 0.05) * size
    for j in range(n):
        v = rand().uniform(-0.08, 0.05) + u * rand().uniform(0.9, 1.1)
        pts = a + np.outer(v * size, way) + np.outer(bow + (j - (n - 1) / 2) * wide + wander(m, 80, half * 0.5), over)
        s.scratch(pts, half * np.interp(u, [0, 0.08, 0.5, 1], [0.2, 1, 0.9, 0.05]) * rand().uniform(0.7, 1.1) + wander(m, 9, half * 0.18), core, rim, np.zeros(m), np.full(m, light))


# The board: planks that were nailed together long ago. Blood ran down from the top, where the monster holds it.
def board(w=1536, h=1220):
    gy, gx = np.mgrid[0:h, 0:w].astype(np.float32); rgb = np.zeros((h, w, 3)); a = np.zeros((h, w))
    planks = 6; edge = 26; y = float(edge); high = (h - 2 * edge) / planks
    for i in range(planks):
        top = y + np.interp(np.arange(w), np.linspace(0, w, 40), rand().uniform(-3, 3, 40)) + 2; low = y + high + np.interp(np.arange(w), np.linspace(0, w, 40), rand().uniform(-3, 3, 40)) - 3
        x0 = edge + rand().uniform(0, 14) + np.interp(np.arange(h), np.linspace(0, h, 150), rand().uniform(0, 15, 150)); x1 = w - edge - rand().uniform(0, 14) - np.interp(np.arange(h), np.linspace(0, h, 150), rand().uniform(0, 15, 150))
        inside = np.minimum(np.minimum(gy - top, low - gy), np.minimum(gx - x0[:, None], x1[:, None] - gx)); k = clip(inside, 0, 1)
        warp = noise(w, h, 420, 90) * 46; lines = np.interp((gy + warp) % 256, np.arange(256), rand().random(256)); fine = noise(w, h, 90, 2.2)
        wood = 0.45 + 0.30 * (lines - 0.5) + 0.42 * (fine - 0.5) + 0.35 * (noise(w, h, 200, 60) - 0.5)
        color = np.array([0.34, 0.265, 0.215]) * rand().uniform(0.80, 1.12) * wood[..., None]
        color *= (0.35 + 0.65 * clip(inside / 9, 0, 1))[..., None]                       # worn edges
        rgb = rgb * (1 - k[..., None]) + color * k[..., None]; a = np.maximum(a, k); y += high
    a = np.maximum(a, clip(np.minimum(np.minimum(gx - 60, w - 60 - gx), np.minimum(gy - 34, h - 34 - gy)), 0, 1))  # black between the planks
    rot = clip((noise(w, h, 150, 110) * 0.65 + noise(w, h, 34, 30) * 0.35 - 0.52) * 5, 0, 1); rgb *= (1 - 0.62 * rot)[..., None]
    # the middle is dark, so that you can read what is on it
    mid = clip(1.25 - np.hypot((gx - w / 2) / (w * 0.50), (gy - h / 2) / (h * 0.52)) ** 4, 0, 1); rgb *= (1 - 0.42 * clip(mid, 0, 1))[..., None]
    # old blood
    soak = 40 + 85 * noise(w, 1, 120, 1)[0] + 26 * noise(w, 1, 22, 1)[0]; k = clip((soak - gy + edge) / 30, 0, 1) * (0.55 + 0.45 * noise(w, h, 40, 60)); rgb = lay(rgb, [0.21, 0.012, 0.010], k * 0.92)
    for _ in range(34):
        x, long, r = rand().uniform(50, w - 50), rand().uniform(60, 420) ** 1.0 * rand().uniform(0.4, 1.1), rand().uniform(2.2, 7); mid_x = x + np.interp(np.arange(h), np.linspace(0, h, 30), rand().uniform(-4, 4, 30)); end = edge + 60 + long
        d = np.abs(gx - mid_x[:, None]); half = r * (0.75 + 0.6 * np.exp(-((gy - end) / 14) ** 2)); k = clip(half - d, 0, 1) * clip((end + 8 - gy) / 6, 0, 1) * (gy > edge + 4)
        rgb = lay(rgb, [0.27, 0.014, 0.012], k * 0.85); rgb += (k * np.exp(-((d / half - 0.35) * 5) ** 2) * 0.05)[..., None]
    for x, y0, r in ((150, 1010, 74), (1400, 820, 60), (1310, 1130, 46)):                 # splashes
        for q in range(60):
            t, f = rand().uniform(0, 6.3), abs(rand().normal(0, r)) if q else 0; s = r * 0.42 if not q else rand().uniform(1.5, 8) * np.exp(-f / r / 2)
            cx, cy = x + np.cos(t) * f, y0 + np.sin(t) * f; k = clip(s - np.hypot(gx - cx, gy - cy) * (1 + 0.22 * np.sin(np.arctan2(gy - cy, gx - cx) * 7 + q)), 0, 1); rgb = lay(rgb, [0.20, 0.012, 0.010], k * 0.8)
    # claw marks, deep into the pale wood under the paint
    s = Sheet(w, h); pale, dark = np.array([0.52, 0.42, 0.32]), np.array([0.05, 0.03, 0.025])
    claws(s, (1190, 60), (1490, 420), 30, 7, pale, dark, 0.95, 4); claws(s, (40, 760), (128, 1150), 26, 6, pale, dark, 0.9, 3); claws(s, (330, 1165), (720, 1140), 13, 4, pale, dark, 0.7, 3); claws(s, (1425, 930), (1500, 1190), 22, 5, pale, dark, 0.85, 3)
    for g in range(3):                                                                    # somebody counted the nights
        x = 1010 + g * 78
        for j in range(4): claws(s, (x + j * 13, 1150), (x + j * 13 + rand().uniform(-4, 4), 1188), 1, 2.4, pale, dark, 0.7, 1)
        if g < 2: claws(s, (x - 9, 1182), (x + 50, 1156), 1, 2.4, pale, dark, 0.7, 1)
    shade = blur(s.cover, 5); rgb *= (1 - 0.6 * shade * (1 - s.cover))[..., None]; rgb = rgb * (1 - s.cover[..., None]) + s.rgb * s.cover[..., None]
    for i in range(planks):                                                               # rusty nails
        for x in (74, w - 74):
            cy, cx = edge + high * (i + 0.5) + rand().uniform(-18, 18), x + rand().uniform(-8, 8); d = np.hypot(gx - cx, gy - cy)
            rgb = lay(rgb, [0.10, 0.045, 0.02], np.exp(-(d / 15) ** 2) * 0.7); rgb = lay(rgb, [0.03, 0.025, 0.02], clip(8.5 - d, 0, 1)); rgb = lay(rgb, [0.30, 0.22, 0.17], clip(6.5 - np.hypot(gx - cx + 1, gy - cy + 1.5), 0, 1) * 0.8)
    return rgb, a


# A button: a hole scraped into the board, with a scratched frame. lit: a bloody hand was dragged over it.
def button(w, h, lit):
    gy, gx = np.mgrid[0:h, 0:w].astype(np.float32); m = 13
    inside = np.minimum(np.minimum(gx - m, w - m - gx), np.minimum(gy - m, h - m - gy)) + 7 * (noise(w, h, 26, 26) - 0.5)
    k = clip(inside / 3, 0, 1); rgb = np.zeros((h, w, 3)) + np.array([0.040, 0.026, 0.024]) * (0.6 + 0.8 * noise(w, h, 120, 5))[..., None]; a = k * 0.88
    if lit:
        lanes = max(3, round(h / 62)); red = np.zeros((h, w)); wet = np.zeros((h, w))
        for i in range(lanes):
            mid = m + (h - 2 * m) * (i + 0.5) / lanes + np.interp(np.arange(w), np.linspace(0, w, 9), rand().uniform(-5, 5, 9)); half = (h - 2 * m) / lanes * np.interp(np.arange(w), np.linspace(0, w, 60), rand().uniform(0.46, 0.62, 60))
            side = (gy - mid) / half; x0, x1 = m + rand().uniform(-4, 12), w - m - rand().uniform(-2, 0.10 * w)
            c = clip((1 - np.abs(side)) * half / 2, 0, 1) * clip((gx - x0) / 8 - side ** 2, 0, 1) * clip((x1 - gx) / (0.05 * w) - side ** 2 + noise(w, h, 60, 4) - 0.3, 0, 1)
            red = np.maximum(red, c); wet = np.where(c > 0.02, 1 - 0.35 * side ** 2, wet)
        streak = noise(w, h, 260, 3.5) * 0.5 + noise(w, h, 60, 9) * 0.5
        rgb = lay(rgb, [0, 0, 0], red) + (np.array([0.47, 0.030, 0.026]) * ((0.55 + 0.75 * streak) * wet)[..., None] + np.array([0.20, 0.09, 0.08]) * (clip(streak - 0.68, 0, 1) * 2)[..., None]) * red[..., None]
        a = np.maximum(a, red * 0.97)
    s = Sheet(w, h); core = BONE * (0.95 if lit else 0.88)
    for p, q in (((4, m), (w - 6, m + 2)), ((w - m, 4), (w - m - 2, h - 4)), ((w - 4, h - m), (6, h - m - 1)), ((m, h - 5), (m + 2, 5))):
        claws(s, p, q, 1, 3.4, core, core * 0.35, 0.9, 1)
        claws(s, np.array(p) + rand().uniform(-5, 5, 2), np.array(q) + rand().uniform(-6, 6, 2), 1, 1.5, core * 0.8, core * 0.3, 0.7, 1)
    c = s.cover[..., None]; return rgb * (1 - c) + s.rgb * c, np.maximum(a, s.cover)


# A line of a list: a darker strip with one long scratch under it.
def row(w=1536, h=112):
    gy, gx = np.mgrid[0:h, 0:w].astype(np.float32); ends = clip(np.minimum(gx, w - gx) / 26 - noise(w, h, 40, 5), 0, 1); k = ends * clip(np.minimum(gy - 2, h - 8 - gy) / 5, 0, 1)
    rgb = np.zeros((h, w, 3)) + np.array([0.035, 0.026, 0.024]) * (0.6 + 0.9 * noise(w, h, 200, 4))[..., None]; a = k * 0.72
    s = Sheet(w, h); claws(s, (4, h - 8), (w - 8, h - 7), 1, 2.6, BONE * 0.42, BONE * 0.15, 0.8, 1); c = s.cover[..., None]
    return rgb * (1 - c) + s.rgb * c, np.maximum(a, s.cover)


def title(w=900, h=330):
    s = old.words('POKOL', w, h, 200, 36); rgb, _ = s.done(0.22, 6); a = clip(rgb.max(2) * 3, 0, 1); a = np.maximum(a, s.cover)
    return rgb / np.maximum(a, 1e-3)[..., None], a


# The eye: a tiny white ring that glows.
def ring(n=128):
    gy, gx = np.mgrid[0:n, 0:n]; d = np.hypot(gx - n / 2 + 0.5, gy - n / 2 + 0.5) / (n / 2)
    a = clip(1 - np.abs(d - 0.36) / 0.10, 0, 1) ** 0.6 + 0.45 * np.exp(-(d / 0.24) ** 2) + 0.45 * np.exp(-(np.maximum(d - 0.36, 0) / 0.22) ** 2) * (d > 0.30); return np.ones((n, n, 3)), clip(a, 0, 1) * clip((1 - d) * 5, 0, 1)


def part(path): im = np.asarray(Image.open(path).convert('RGBA')).astype(float) / 255; return im[..., :3], im[..., 3]


def head(path):
    rgb, a = part(path); h, w = a.shape; gy, gx = np.mgrid[0:h, 0:w] / h
    for x in (0.4188, 0.5812): rgb = rgb * (1 - 0.88 * np.exp(-(np.hypot(gx - x, (gy - 0.5) * 0.8) / 0.055) ** 4))[..., None]   # only the rings are to be seen in its eyes
    return clip(rgb * 1.12, 0, 1), a


# Four long fingers that come round the edge of the board. The left edge of the picture is the edge of the board.
def hand(path):
    rgb, a = part(path); cut = CUT; rgb, a = rgb[:, cut:], a[:, cut:]; n = a.shape[1]
    x = np.arange(n) / n; rgb = clip(rgb * 1.5, 0, 1) * clip(0.12 + x / 0.16, 0, 1)[None, :, None]     # it bends away at the edge
    soft = blur(a, 9); soft = np.roll(np.roll(soft, 12, 0), 5, 1); full = np.maximum(a, soft * 0.75)      # and throws a shadow on the board
    return rgb * a[..., None] / np.maximum(full, 1e-3)[..., None], full


CUT = 262
if __name__ == '__main__':
    out, parts = sys.argv[1], sys.argv[2]
    def fresh(n): old.rng = np.random.default_rng(n)
    for name, make in (('board', board), ('key', lambda: button(256, 228, False)), ('key_lit', lambda: button(256, 228, True)), ('wide', lambda: button(880, 228, False)), ('wide_lit', lambda: button(880, 228, True)),
                       ('row', row), ('title', title), ('ring', ring), ('head', lambda: head(parts + '/head.png')), ('hand', lambda: hand(parts + '/hand1.png'))):
        if sys.argv[3:] and name not in sys.argv[3:]: continue
        fresh(11); save(*make(), f'{out}/menu_{name}.png')
