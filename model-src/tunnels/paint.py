"""Paints the picture of the tunnels: bricks that repeat.

usage: python paint.py OUT     OUT: unity-vr/Assets/Textures. Needs numpy and Pillow.
"""
import sys
import numpy as np
from PIL import Image
out = sys.argv[1]; r = np.random.default_rng(34)

def noise(n, size=512):
    """Soft spots that repeat at the sides."""
    a = r.random((n, n)); a = np.pad(a, 1, mode='wrap'); big = np.asarray(Image.fromarray((a * 255).astype('u1')).resize(((n + 2) * size // n,) * 2, Image.BICUBIC), float) / 255
    e = size // n; return big[e:e + size, e:e + size]

# sixteen rows of eight bricks on one metre and a half, flat colours like everything else in the game
S, ROWS, COLS = 512, 16, 8; h, w = S // ROWS, S // COLS; y, x = np.mgrid[0:S, 0:S]; row = y // h; moved = (x + row % 2 * w // 2) % S; col = moved // w
tone = r.random((ROWS, COLS)); warm = r.random((ROWS, COLS)); gone = r.random((ROWS, COLS)) < 0.022
v = 0.72 + 0.34 * tone[row, col]; c = np.stack([0.50 + 0.07 * warm[row, col], 0.335 + 0.03 * warm[row, col], 0.27 + 0 * v], -1) * v[..., None]
edge = np.minimum(np.minimum(moved % w, w - 1 - moved % w), np.minimum(y % h, h - 1 - y % h)) + 1.6 * (noise(64) - 0.5)
mortar = np.clip(2.6 - edge, 0, 1)[..., None]; c = c * (1 - mortar) + np.array([0.20, 0.185, 0.17]) * mortar
c *= (1 - 0.6 * gone[row, col] * (edge > 2))[..., None]; c *= (0.72 + 0.5 * noise(4))[..., None]; c *= (0.9 + 0.2 * noise(128))[..., None]
slime = np.clip((noise(8) - 0.62) * 4, 0, 1)[..., None] * 0.55; c = c * (1 - slime) + np.array([0.13, 0.17, 0.09]) * slime
Image.fromarray((np.clip(c, 0, 1) * 255).astype('u1')).save(f'{out}/brick.png', optimize=True)
