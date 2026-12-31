# Draws the tall grass behind the fence: dry stalks and seed heads, dark at the bottom. Left and right edges fit together.
# Usage: python picture.py ../../unity-vr/Assets/Textures
import sys, os
import numpy as np
from PIL import Image, ImageDraw
W, H, S = 2048, 512, 2                                          # 16 x 4 m, drawn twice as large
rng = np.random.default_rng(8); w, h = W * S, H * S
im = Image.new('RGBA', (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
straw, green, dead = np.array([164, 146, 92.]), np.array([92, 108, 58.]), np.array([112, 84, 56.])

def shape(points, color):
    for off in (-w, 0, w):                                      # again on the other side, so that it repeats
        p = [(x + off, y) for x, y in points]
        if max(x for x, _ in p) > 0 and min(x for x, _ in p) < w: d.polygon(p, fill=color + (255,))

def blade(x, tall, wide, lean, droop, color, seeds):
    u = np.linspace(0, 1, 12); px = x + lean * u ** 1.7 * tall; py = h - tall * (u - droop * u ** 4)
    half = wide * (1 - u) ** 0.7 / 2 + 0.7; mid = tuple(int(c) for c in color); dark = tuple(int(c * 0.66) for c in color)
    shape([*zip(px - half, py), *zip(px[::-1] + half[::-1], py[::-1])], mid)
    shape([*zip(px, py), *zip(px[::-1] + half[::-1], py[::-1])], dark)
    if seeds:
        tx, ty = px[-1], py[-1]; dx, dy = px[-1] - px[-2], py[-1] - py[-2]; n = np.hypot(dx, dy); dx, dy = dx / n, dy / n
        c = tuple(int(v) for v in color * 1.12)
        for i in range(26):
            k = (i / 25 - 0.8) * 120; r = 3 + 6 * np.sin(np.pi * min(1, i / 25 + 0.12)); s = -1 if i % 2 else 1; ax, ay = tx + dx * k, ty + dy * k
            shape([(ax, ay), (ax - dy * s * r + dx * 16, ay + dx * s * r + dy * 16), (ax + dx * 20, ay + dy * 20)], c)

rows = 7
for row in range(rows):                                         # from the back to the front
    near = row / (rows - 1); count = 300
    for i in range(count):
        x = (i + rng.random()) / count * w; patch = 0.5 + 0.5 * np.sin(x / w * 2 * np.pi * 5 + row * 1.7) * np.sin(x / w * 2 * np.pi * 2 + row)
        tall = h * (0.96 - 0.30 * near) * rng.uniform(0.66, 1.0) * (0.86 + 0.12 * patch); mix = rng.random()
        color = (straw if mix < 0.45 else green if mix < 0.8 else dead) * (0.50 + 0.50 * near) * rng.uniform(0.75, 1.1)
        blade(x, tall, rng.uniform(9, 19), rng.normal(0, 0.13), rng.uniform(0, 0.16), color, near < 0.7 and rng.random() < 0.13)
a = np.asarray(im).astype(float)
a[..., :3] *= (0.30 + 0.70 * np.linspace(1, 0, h) ** 0.8)[:, None, None]                              # no light gets down between the stalks
alpha = a[..., 3:] / 255; small = lambda v: v.reshape(H, S, W, S, -1).mean((1, 3)); cover = small(alpha)
rgb = small(a[..., :3] * alpha) / np.maximum(cover, 1e-3)
empty = np.array([70, 64, 40.]); rgb = np.where(cover > 0.02, rgb, empty)                              # no dark rims round the stalks
out = os.path.join(sys.argv[1], 'tallgrass.png'); Image.fromarray(np.dstack([rgb, cover[..., 0] * 255]).clip(0, 255).astype(np.uint8), 'RGBA').save(out, optimize=True)
print(out, os.path.getsize(out) // 1024, 'KB, solid', round(float(cover.mean()), 2))
