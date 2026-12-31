# Makes the one long sound of the shapeshifter out of nothing but numbers. Every noise sits at the moment where it is seen (anim.py).
# Usage: python sounds.py OUT.wav [picture.png]
import sys, wave
import numpy as np
RATE = 44100; LONG = 23.2; rng = np.random.default_rng(5); out = np.zeros(int(RATE * LONG)); far = np.zeros_like(out)   # far: what also comes back from the trees

def add(at, x, loud=1., to=None):
    to = out if to is None else to; i = int(at * RATE); n = min(len(x), len(to) - i)
    if n > 0: to[i:i + n] += loud * x[:n]
def T(long): return np.arange(int(RATE * long)) / RATE
def norm(x): return x / (np.abs(x).max() + 1e-9)
def band(x, low, high, k=4):
    n = len(x); f = np.fft.rfftfreq(n, 1 / RATE); s = np.fft.rfft(x); return np.fft.irfft(s / (1 + (low / np.maximum(f, 1)) ** k) / (1 + (f / high) ** k), n)
def noise(long, low, high): return norm(band(rng.standard_normal(int(RATE * long)), low, high))
def wander(long, hz, seed=None):
    """A soft random line between about -1 and 1 that turns this often a second."""
    n = int(long * hz) + 4; q = rng.uniform(-1, 1, n); return np.interp(T(long) * hz, np.arange(n), q)
def curve(long, *points): t, v = zip(*points); return np.interp(T(long) / long, t, v)

def tone(hz, fall, bend=0.): t = T(fall * 7); return np.sin(2 * np.pi * (hz * t - bend * t * t / 2) + rng.uniform(0, 6.28)) * np.exp(-t / fall) * np.minimum(1, t * 3000)
def hiss(fall, low, high): t = T(fall * 7); return noise(fall * 7, low, high) * np.exp(-t / fall)
def bubble(hz, fall): t = T(fall * 6); return np.sin(2 * np.pi * hz * (t + 1.6 * t * t / fall * .12)) * np.exp(-t / fall) * np.minimum(1, t * 1500)

def bone(at, loud, big=1.):
    """Something hard breaks: a few cracks right after each other and a dull knock."""
    add(at, tone(150 / big, .030, 500), .7 * loud); add(at, tone(310 / big, .018, 600), .5 * loud)
    for d in [0] + list(np.sort(rng.exponential(.022 * big, 6))): add(at + d, hiss(.0035, 900, 6500), loud * rng.uniform(.5, 1)); add(at + d, tone(rng.uniform(900, 2600), rng.uniform(.004, .010)), loud * rng.uniform(.2, .5))
def tear(at, long, loud, low=350, high=4200):
    """Skin and flesh that rip: thousands of small snaps that get closer together, over a wet hiss."""
    n = int(long * 620); when = np.sort(rng.beta(1.6, 1.3, n)) * long; x = np.zeros(int(RATE * (long + .1)))
    for w in when: i = int(w * RATE); m = int(RATE * rng.uniform(.0006, .0032)); x[i:i + m] += rng.uniform(-1, 1) * np.hanning(m) * rng.lognormal(-.4, .6)
    x = norm(band(x + .05 * rng.standard_normal(len(x)), low, high)); e = np.interp(np.arange(len(x)) / RATE, [0, .02, long * .7, long, long + .1], [0, .7, 1, .5, 0]); add(at, x * e * (.75 + .25 * wander(len(x) / RATE + .001, 40)[:len(x)]), loud)
def wet(at, long, loud, thick=1.):
    """Slime that moves: noise through a mouth that opens and closes, and bubbles."""
    t = T(long); x = np.zeros(len(t)); parts = [(260, 520), (480, 950), (900, 1700)]; w = [np.clip(wander(long, 13), 0, 1) ** 1.5 for _ in parts]
    for (a, b), k in zip(parts, w): x += noise(long, a / thick, b / thick) * k
    add(at, norm(x) * np.sin(np.pi * np.clip(t / long, 0, 1)) ** .5, loud * .8)
    for _ in range(int(long * 26)): add(at + rng.uniform(0, long), bubble(rng.uniform(240, 1000) / thick, rng.uniform(.010, .032)), loud * rng.uniform(.05, .28))
def splat(at, loud, big=1.):
    add(at, tone(92 / big, .055, 260), .8 * loud); add(at, hiss(.020 * big, 180, 2600), .9 * loud); add(at + .012, hiss(.060 * big, 500, 3800), .28 * loud)
    for _ in range(7): add(at + rng.exponential(.045), bubble(rng.uniform(300, 1100), rng.uniform(.008, .022)), loud * rng.uniform(.06, .2))
def slam(at, loud): add(at, tone(58, .11, 120), 1.0 * loud); add(at, tone(115, .05, 300), .6 * loud); add(at, hiss(.012, 200, 3500), .55 * loud); splat(at + .004, .5 * loud)

def voice(long, pitch, formants, rough=0., breath=.2, wobble=.02, break_=0.):
    """A throat: pulses at this pitch, through a mouth. rough: how much every second pulse is weaker; breath: air in it."""
    n = int(RATE * long); f = pitch * (1 + wobble * wander(long, 28)[:n] + .5 * wobble * wander(long, 90)[:n]); p = np.cumsum(f) / RATE; src = 1 - 2 * (p % 1); src = src + .6 * np.where(p % 1 < .06, 1, 0); src *= 1 - rough * (.5 + .5 * np.sign(np.sin(np.pi * p))) * (.7 + .3 * wander(long, 20)[:n])
    if break_: src *= np.where(wander(long, 24)[:n] < break_ * 2 - 1, .15, 1)
    src = src + breath * rng.standard_normal(n); s = np.fft.rfft(src); q = np.fft.rfftfreq(n, 1 / RATE); g = sum(k / (1 + ((q - c) / w) ** 2) for c, w, k in formants) + .02; return norm(np.fft.irfft(s * g / (1 + (q / 7000) ** 4), n))
def echo(x, at, loud): add(at, x, loud); add(at, x, loud * .5, far)

# ---- it is already moving in there: the heart gets faster, and something knocks from inside
t = .35
while t < 3.0: add(t, tone(52, .075, 60), .55); add(t + .13, tone(64, .050, 60), .32); t += np.interp(t, [0, 3], [.62, .27])
for t, k in ((.90, .5), (1.30, .7), (1.80, .6), (2.20, .9), (2.45, .8), (2.70, 1.), (2.90, .9)): add(t - .03, tone(74, .07, 200), .9 * k); add(t - .03, hiss(.016, 120, 900), .5 * k); wet(t - .05, .28, .30 * k, 1.5)
for t, k in ((.28, .4), (.64, .5), (1.10, .6)): bone(t, k * .7)                                                          # the neck
bone(1.40, 1.0, 1.3); bone(1.49, .7); bone(1.62, 1.05, 1.3); bone(1.71, .7); splat(1.45, .4); splat(1.67, .4)               # both arms turn round
slam(2.05, .8); slam(2.14, .6)
# ---- the voice of the monkey: a gasp full of blood, a scream, then only gurgling
x = noise(.42, 700, 4200) * np.interp(T(.42), [0, .25, .34, .42], [0, .8, 1, 0]); add(.72, x, .34)
long = .95; m = voice(long, curve(long, (0, 420), (.15, 860), (.5, 980), (.8, 720), (1, 380)), [(950, 160, 1), (1900, 260, .8), (3300, 400, .5)], .35, .35, .035); echo(m * np.interp(T(long) / long, [0, .06, .7, 1], [0, 1, .8, 0]) * (.75 + .25 * wander(long, 26)), 1.16, .62)
long = .80; m = voice(long, curve(long, (0, 560), (.3, 700), (1, 300)), [(800, 150, 1), (1500, 260, .6), (2900, 400, .3)], .5, .5, .05, .35); add(2.16, m * np.sin(np.pi * T(long) / long) ** .6, .42)
long = .98; m = voice(long, curve(long, (0, 520), (.12, 1180), (.45, 1320), (.75, 900), (1, 240)), [(1100, 200, 1), (2100, 300, .9), (3500, 500, .6)], .45, .5, .05, .12); echo(m * np.interp(T(long) / long, [0, .05, .6, 1], [0, 1, .85, 0]), 3.00, .80)
long = 1.1; m = voice(long, curve(long, (0, 230), (1, 120)), [(520, 120, 1), (1100, 240, .5)], .7, .7, .08, .5); add(3.92, m * np.interp(T(long) / long, [0, .1, .7, 1], [0, 1, .5, 0]) * (.5 + .5 * np.clip(wander(long, 22), 0, 1)), .40); wet(3.95, 1.0, .35, 1.2)
# ---- it opens
for t, long, k in ((3.02, .30, .9), (3.10, .30, .7), (3.34, .28, .8), (3.48, .30, .8), (3.60, .34, .9), (3.74, .34, .9)): tear(t - .02, long, k)
bone(3.06, .8); bone(3.20, .8); wet(3.05, .55, .6)
for t, k in ((3.56, 1.), (3.63, .8), (3.72, 1.1), (3.81, .8), (3.90, 1.)): bone(t, k, 1.2)                               # the ribs
tear(3.52, .5, .9, 250, 3000); wet(3.6, 1.5, .85, 1.1)
for t, k in ((4.18, .7), (4.27, .8), (4.36, .6), (4.45, .9), (4.62, .6)): splat(t, k, 1.2)                               # what falls out
bone(4.33, 1.1, 1.5); bone(4.41, .7); tear(4.34, .62, 1., 300, 5000); bone(4.60, .8, 1.3); bone(4.88, .6); splat(4.93, .7); wet(4.7, 1.3, .6)     # the head
# ---- it comes out. First its growl is dull, then it is outside
long = 7.0; g = voice(long, curve(long, (0, 44), (.3, 52), (.55, 47), (.8, 60), (1, 50)), [(180, 90, 1), (420, 110, .8), (900, 200, .35)], .75, .25, .06); e = np.interp(T(long), [0, 1.2, 2.0, 2.6, 3.4, 4.4, 5.6, 6.4, 7], [0, .35, .5, .9, .55, .8, .6, .8, 0]) * (.7 + .3 * wander(long, 5)); add(2.2, band(g, 20, 260) * e, .9); add(2.2, g * e * np.interp(T(long), [0, 1.8, 2.8, 7], [0, 0, 1, 1]), .55)
slam(5.90, 1.0); slam(6.32, 1.0); slam(7.52, .95); slam(8.05, .95)
for t in (6.14, 6.62): tear(t - .16, .26, 1., 250, 4500); bone(t - .03, 1.2, 1.5); bone(t + .05, .6); wet(t, .5, .5); splat(t + .62, .8, 1.2)       # the arms come off
wet(5.2, 1.2, .5, 1.3); wet(6.9, 1.5, .45, 1.4); slam(8.38, .55); slam(8.74, .55)
for t in np.arange(5.3, 8.9, .31): bone(t + rng.uniform(-.09, .09), rng.uniform(.12, .3), 1.4)
for i, t in enumerate(np.linspace(8.95, 9.34, 9)): add(t, hiss(.0025, 700, 4000), .25 + .03 * i); add(t, tone(420, .008), .2)          # it turns its head, click by click
bone(9.36, 1.2, 1.3); bone(9.40, .7)
for t in np.sort(np.concatenate([np.linspace(9.5, 10.5, 11) + rng.uniform(-.04, .04, 11)])): bone(t, rng.uniform(.25, .6), 1.6)                     # its back straightens
wet(9.5, 1.0, .35, 1.4); bone(10.46, 1.1, 1.5); splat(10.52, .8); splat(11.05, .5)
long = .75; x = noise(long, 300, 2600) * np.interp(T(long), [0, .5, .68, .75], [0, .7, 1, 0]); add(10.44, x, .5)                                  # it breathes in
# ---- the scream
long = 1.55; e = np.interp(T(long), [0, .03, .12, 1.0, 1.25, 1.55], [0, .8, 1, .95, .55, 0]); up = curve(long, (0, 190), (.08, 330), (.45, 410), (.75, 360), (1, 170)); mouth = [(760, 170, 1), (1350, 240, .9), (2700, 380, .8), (3900, 500, .4)]
s = 1.0 * voice(long, up, mouth, .6, .5, .06) + .8 * voice(long, up * .497, [(420, 140, 1), (900, 240, .8), (1900, 400, .4)], .7, .3, .07) + .55 * voice(long, up * 2.53, [(1800, 300, 1), (3400, 500, .8)], .3, .6, .08, .15) + .35 * noise(long, 1500, 7000)
s = np.tanh(1.8 * s * (.8 + .2 * np.sin(2 * np.pi * 61 * T(long)))) * e; echo(norm(s), 11.17, 1.25); wet(11.2, 1.2, .5)
# ---- then it stands and looks at you. Its breath rattles, and blood drips
for t in np.arange(13.0, 19.0, 2.05):
    long = .95; x = noise(long, 250, 1500) * np.sin(np.pi * T(long) / long) ** 1.3 * (.6 + .4 * np.clip(wander(long, 30), -.2, 1)); add(t, x, .24); long = .9; g = voice(long, curve(long, (0, 60), (1, 42)), [(300, 120, 1), (700, 200, .5)], .8, .9, .08); add(t + 1.0, g * np.sin(np.pi * T(long) / long) ** 1.2, .30)
for t in np.sort(rng.uniform(9.8, 19.5, 26)): add(t, bubble(rng.uniform(700, 1900), rng.uniform(.012, .03)), rng.uniform(.05, .16)); add(t, hiss(.004, 1500, 6000), .04)
# ---- it goes down into it
wet(18.9, 3.5, .55, 1.9); long = 3.4; add(19.0, noise(long, 30, 130) * np.sin(np.pi * T(long) / long), .6)
for t in np.sort(19 + 3.8 * rng.beta(1.4, 1.1, 70)): add(t, bubble(rng.uniform(110, 480), rng.uniform(.025, .07)), rng.uniform(.10, .38))
long = 2.6; g = voice(long, curve(long, (0, 52), (1, 30)), [(200, 90, 1), (480, 140, .4)], .8, .3, .06); add(19.3, g * np.sin(np.pi * T(long) / long), .40); add(22.35, bubble(130, .09), .6); add(22.5, bubble(240, .05), .35)

for d, k in ((.31, .30), (.52, .20), (.83, .11)): i = int(d * RATE); out[i:] += k * band(far, 200, 2200)[:-i]
n = int(RATE * .5); room = rng.standard_normal(n) * np.exp(-np.arange(n) / RATE / .11) * (np.arange(n) > 400); room = band(room, 250, 3500); m = len(out) + n; out = out + .05 * np.fft.irfft(np.fft.rfft(out, m) * np.fft.rfft(room, m), m)[:len(out)]
# the loud moments are held back a little, so that the quiet ones can be heard
w = int(RATE * .012); level = np.sqrt(np.convolve(out ** 2, np.ones(w) / w, 'same')); level = np.maximum.reduce([np.roll(level, k) for k in range(-w, w * 4, w)]); out = out / (1 + (level / .42) ** 1.2) ** .55; out = np.tanh(out * 1.25); out *= .92 / np.abs(out).max(); out[-2200:] *= np.linspace(1, 0, 2200); out[:200] *= np.linspace(0, 1, 200)
with wave.open(sys.argv[1], 'wb') as f: f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE); f.writeframes((out * 32767).astype('<i2').tobytes())
print(f'{len(out) / RATE:.1f} s, average {np.sqrt((out ** 2).mean()):.3f}; loudness by second:', ' '.join(f'{np.sqrt((out[int(i * RATE):int((i + 1) * RATE)] ** 2).mean()):.2f}' for i in range(int(LONG))))
if len(sys.argv) > 2:
    from PIL import Image
    n, hop = 2048, 512; k = np.array([np.abs(np.fft.rfft(out[i:i + n] * np.hanning(n))) for i in range(0, len(out) - n, hop)]).T; y = np.geomspace(3, 900, 420).astype(int); im = np.clip((20 * np.log10(k[y] + 1e-4) + 50) / 90, 0, 1)[::-1]; Image.fromarray((np.stack([im, im ** 2, im ** 4], -1) * 255).astype('uint8')).resize((1990, 420)).save(sys.argv[2])
