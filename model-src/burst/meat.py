# Pictures that repeat: meat.png (tint, alpha: how wet), meat_relief.png (its bumps), veins.png (linear: red winding veins, green soft blotches, blue runs of blood, alpha fine grain). python meat.py OUTDIR
import sys, numpy as np
from PIL import Image
N = 512; out = sys.argv[1] + '/'; f = np.fft.fftfreq(N) * N; FX, FY = np.meshgrid(f, f)
def noise(lo, hi, seed, sx=1., sy=1., fall=0.):
    """Random picture without seams that has only waves of lo to hi per side."""
    r = np.hypot(FX * sx, FY * sy); band = np.exp(-(np.log((r + 1e-6) / np.sqrt(lo * hi)) / np.log(hi / lo + 1e-6)) ** 2 * 3) * (r > 0) * (r + 1) ** -fall; g = np.fft.ifft2(np.fft.fft2(np.random.default_rng(seed).normal(size=(N, N))) * band).real; return g / g.std()
sm = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1))
big, mid, fine, tiny = noise(2, 5, 1), noise(5, 14, 2), noise(16, 50, 3), noise(60, 170, 4); strands = noise(6, 40, 5, 4.5, .55); web = 1 - np.clip(np.abs(noise(4, 9, 6)) / .10, 0, 1); web2 = 1 - np.clip(np.abs(noise(9, 20, 7)) / .12, 0, 1)
high = .42 * strands + .30 * mid + .20 * fine + .30 * big - .5 * web + .06 * tiny
tint = np.clip(.86 + .13 * strands + .08 * fine + .07 * mid - .20 * web - .10 * web2, .25, 1.25); red = np.clip(tint * 1.0, 0, 1); green = np.clip(tint * (1 - .16 * sm(-.5, 1.5, big)) , 0, 1); blue = np.clip(tint * (1 - .10 * sm(-.5, 1.5, big)), 0, 1)
wet = np.clip(.62 + .22 * big + .18 * mid + .10 * fine, .15, 1); Image.fromarray((np.stack([red, green, blue, wet], -1) * 255).astype('uint8')).save(out + 'meat.png')
def relief(h, deep): gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * deep, (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * deep; n = np.stack([-gx, -gy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return ((n * .5 + .5) * 255).round().astype('uint8')
Image.fromarray(relief(high, 1.5)).save(out + 'meat_relief.png')
v1, v2, v3 = (np.abs(noise(a, b, s)) for a, b, s in ((3, 6, 8), (6, 13, 9), (13, 28, 10))); veins = np.maximum.reduce([1 - np.clip(v1 / .16, 0, 1), .85 * (1 - np.clip(v2 / .13, 0, 1)) * sm(-1, .6, noise(2, 5, 11)), .6 * (1 - np.clip(v3 / .16, 0, 1)) * sm(-.4, .9, noise(3, 7, 12))])
runs = sm(-.6, 1.6, noise(5, 26, 13, 1.0, 9.) + .35 * noise(3, 9, 14)); blot = sm(-2, 2, .7 * noise(2, 7, 15) + .5 * noise(8, 24, 16) + .25 * fine); grain = sm(-2.2, 2.2, .7 * fine + .7 * tiny)
Image.fromarray((np.stack([veins, blot, runs, grain], -1) * 255).round().astype('uint8')).save(out + 'veins.png')
if len(sys.argv) > 2:
    s = Image.new('RGB', (N * 5, N)); a = np.stack([veins, blot, runs, grain], -1)
    for i, im in enumerate([np.stack([red, green, blue], -1), relief(high, 1.5) / 255., np.repeat(veins[..., None], 3, -1), np.repeat(blot[..., None], 3, -1), np.repeat(runs[..., None], 3, -1)]): s.paste(Image.fromarray((im * 255).astype('uint8')), (N * i, 0))
    s.save(sys.argv[2])
