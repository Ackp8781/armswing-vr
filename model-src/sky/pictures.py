# Draws the night sky: clouds, the moon and the skyline all round.
# Usage: python pictures.py ../../unity-vr/Assets/Textures [clouds moon skyline]
import sys, os
import numpy as np
from PIL import Image, ImageDraw
rng = np.random.default_rng(5)

def save(a, path, mode):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), mode).save(path, optimize=True); print(os.path.basename(path), a.shape[1], 'x', a.shape[0], os.path.getsize(path) // 1024, 'KB')

def waves(n, slope, low=1):
    """Smooth noise that repeats without a seam, 0 to 1. A higher slope has larger shapes."""
    f = np.hypot(np.fft.fftfreq(n)[:, None], np.fft.fftfreq(n)[None]) * n; f[0, 0] = 1
    a = np.fft.ifft2(np.fft.fft2(rng.normal(size=(n, n))) * f ** -slope * (f >= low)).real; a = (a - a.mean()) / a.std()
    return np.clip(0.5 + a * 0.19, 0, 1)

# red: big banks of clouds; green: their torn edges; blue: long streaks
def clouds(n=1024):
    big, torn = waves(n, 1.75, 2), waves(n, 1.35, 6)
    ridge = 1 - np.abs(waves(n, 1.7, 3) * 2 - 1); return np.dstack([big * 0.75 + ridge * 0.25, torn, ridge])

def moon(n=512):
    gy, gx = np.mgrid[0:n, 0:n] / (n / 2) - 1 + 1 / n; r = np.hypot(gx, gy) / 0.94; z = np.sqrt(np.clip(1 - r * r, 0, 1))
    seas = np.clip((waves(n, 2.1, 2) - 0.47) * 3.4, 0, 1); high = np.zeros((n, n)); light = 0.88 - 0.52 * seas + 0.16 * (waves(n, 1.1, 8) - 0.5)
    for _ in range(120):
        a, d = rng.uniform(0, 6.28), np.sqrt(rng.uniform(0, 0.9)); s = 0.010 + 0.085 * rng.random() ** 6; x, y = np.cos(a) * d, np.sin(a) * d; k = np.sqrt(1 - d * d * 0.85)
        u, v = (gx - x) * np.cos(a) + (gy - y) * np.sin(a), (gy - y) * np.cos(a) - (gx - x) * np.sin(a); q = np.hypot(u / k, v) / s
        high += s * (np.exp(-((q - 1) / 0.22) ** 2) - 0.8 * np.exp(-(q / 0.75) ** 4)) * 9
        if s > 0.045: t = np.arctan2(v, u); light += 0.15 * np.exp(-q / 5) * (0.5 + 0.5 * np.sin(t * 9 + 3 * np.sin(t * 4))) * (q > 1)
    dy, dx = np.gradient(high); light *= 1 + np.clip((dx + dy) * 5, -0.28, 0.20)
    light *= 0.62 + 0.38 * z ** 0.5; rgb = light[..., None] * np.array([1.0, 0.95, 0.84])
    return np.dstack([rgb, np.clip((1 - r) * n * 0.47 + 0.5, 0, 1)])

# What stands on the horizon, all round: hills, dead pines, a big wheel that fell apart, a roller coaster and a church. White is solid.
def skyline(w=4096, h=384):
    S = 2; W, H = w * S, h * S; im = Image.new('L', (W, H), 0); d = ImageDraw.Draw(im); x = np.arange(W); t = x / W * 2 * np.pi
    deg = H / 22.5; land = deg * (1.5 + 0.55 * np.sin(t * 3 + 1) + 0.35 * np.sin(t * 7 + 2) + 0.18 * np.sin(t * 17))
    d.polygon([(0, H)] + [(int(i), H - land[i]) for i in range(0, W, 4)] + [(W, H - land[0]), (W, H)], fill=255)
    base = lambda px: H - land[int(px) % W]
    def line(a, b, wide=3): d.line([a, b], fill=255, width=max(1, int(wide)))
    def pine(px, tall):
        y = base(px) + 6; line((px, y), (px + rng.uniform(-4, 4), y - tall), 3); n = int(tall / 7)
        for i in range(n):
            u = i / n; r = (1 - u) * tall * 0.22 * rng.uniform(0.35, 1.15)
            for s in (-1, 1):
                if rng.random() < 0.88: yy = y - tall * (0.12 + 0.86 * u); d.polygon([(px, yy - 5), (px + s * r, yy + r * 0.42), (px, yy + 5)], fill=255)
    free = [(0.105, 0.045), (0.36, 0.075), (0.62, 0.03), (0.84, 0.05)]
    for _ in range(620):
        px = rng.uniform(20, W - 20); near = any(abs(px / W - c) < r for c, r in free)
        pine(px, deg * rng.uniform(0.6, 1.5 if near else 3.6) * (0.75 + 0.35 * np.sin(px / W * 31)))
    # the big wheel; a few gondolas are gone and part of the rim hangs down
    cx = 0.105 * W; R = deg * 4.6; cy = base(cx) - R - deg * 0.8
    for i in range(16):
        a = i * np.pi / 8 + 0.1
        if i != 5: line((cx, cy), (cx + np.cos(a) * R, cy + np.sin(a) * R), 3)
        if i not in (5, 6):
            b = a + np.pi / 8
            for k in (1, 0.90): line((cx + np.cos(a) * R * k, cy + np.sin(a) * R * k), (cx + np.cos(b) * R * k, cy + np.sin(b) * R * k), 4)
        if i not in (3, 5, 10, 11): gx, gy = cx + np.cos(a) * R, cy + np.sin(a) * R; line((gx, gy), (gx, gy + 12), 3); d.rectangle([gx - 9, gy + 10, gx + 9, gy + 26], fill=255)
    a = 5 * np.pi / 8 + 0.1; line((cx + np.cos(a) * R, cy + np.sin(a) * R), (cx + np.cos(a) * R * 0.98 - 24, cy + np.sin(a) * R + 60), 4)
    for s in (-1, 1): line((cx, cy), (cx + s * R * 0.55, base(cx) + 10), 8)
    # the roller coaster stops in the air
    u = np.linspace(0, 1, 150); px = W * (0.30 + 0.115 * u); py = np.array([base(p) for p in px]) - deg * (0.9 + 4.2 * np.abs(np.sin(u * 6.6 + 0.5)) * (1 - 0.45 * u))
    for i in range(149):
        if 96 < i < 104: continue
        line((px[i], py[i]), (px[i + 1], py[i + 1]), 6)
        if i % 4 == 0: line((px[i], py[i]), (px[i], base(px[i]) + 8), 2); line((px[i], py[i]), (px[i + 4 if i < 145 else i], base(px[i]) + 8), 1)
    # the church
    cx = 0.62 * W; y = base(cx) + 8; q = deg; d.rectangle([cx - q * 0.4, y - q * 3.4, cx + q * 0.4, y], fill=255); d.polygon([(cx - q * 0.55, y - q * 3.3), (cx + 6, y - q * 6.2), (cx + q * 0.55, y - q * 3.3)], fill=255)
    d.polygon([(cx + q * 0.3, y), (cx + q * 0.3, y - q * 1.7), (cx + q * 1.4, y - q * 2.6), (cx + q * 2.6, y - q * 1.7), (cx + q * 2.6, y)], fill=255); line((cx + 6, y - q * 6.1), (cx + 9, y - q * 7.0), 4); line((cx - 5, y - q * 6.65), (cx + 21, y - q * 6.6), 4)
    d.rectangle([cx - 8, y - q * 2.9, cx + 8, y - q * 2.3], fill=0)
    # poles with loose wires
    for k in range(7):
        p0 = W * (0.79 + k * 0.016); y0 = base(p0); line((p0, y0 + 5), (p0 + 5, y0 - deg * 3), 4); line((p0 - 18, y0 - deg * 2.7), (p0 + 26, y0 - deg * 2.72), 3)
        if k < 6: p1 = W * (0.79 + (k + 1) * 0.016); y1 = base(p1); v = np.linspace(0, 1, 20); d.line([(p0 + (p1 - p0) * i, y0 + (y1 - y0) * i - deg * 2.7 + 90 * i * (1 - i)) for i in v], fill=255, width=1)
    return np.asarray(im.resize((w, h), Image.LANCZOS)) / 255.

if __name__ == '__main__':
    out, want = sys.argv[1], sys.argv[2:]
    for name, make, mode in (('clouds', clouds, 'RGB'), ('moon', moon, 'RGBA'), ('skyline', skyline, 'L')):
        rng = np.random.default_rng(5)
        if not want or name in want: save(make(), f'{out}/{name}.png', mode)
