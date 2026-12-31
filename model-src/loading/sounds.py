# Makes the two sounds of the loading screen out of nothing but numbers: a head hits a pane of glass and it cracks, and then it breaks.
# Usage: python sounds.py ../../unity-vr/Assets/Sounds
import sys, wave
import numpy as np

RATE = 44100
rng = np.random.default_rng(11)


def empty(seconds): return np.zeros(int(RATE * seconds))


def add(out, at, sound):
    i = int(at * RATE); n = min(len(sound), len(out) - i)
    if n > 0: out[i:i + n] += sound[:n]


# A tone that dies away. Glass has many of them at once, and they do not fit together.
def tone(hz, fall, loud, bend=0.0):
    t = np.arange(int(RATE * fall * 7)) / RATE
    return loud * np.sin(2 * np.pi * (hz * t - bend * t * t / 2) + rng.uniform(0, 6.28)) * np.exp(-t / fall) * np.minimum(1, t * 6000)


# Noise that dies away, without anything below low or above high.
def hiss(fall, loud, low, high):
    n = int(RATE * fall * 7); f = np.fft.rfftfreq(n, 1 / RATE); s = np.fft.rfft(rng.standard_normal(n))
    s *= 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    x = np.fft.irfft(s, n); return loud * x / np.abs(x).max() * np.exp(-np.arange(n) / RATE / fall)


# Something heavy and soft hits a big pane.
def thud(out, at, loud):
    add(out, at, tone(96, 0.090, 0.95 * loud, 260)); add(out, at, tone(171, 0.050, 0.45 * loud, 300)); add(out, at, hiss(0.012, 0.5 * loud, 60, 1500))
    for hz, fall, k in ((243, 0.11, 0.20), (391, 0.09, 0.15), (566, 0.07, 0.10), (823, 0.05, 0.07), (1207, 0.04, 0.05)): add(out, at, tone(hz, fall, k * loud))


# One crack runs a little further.
def snap(out, at, loud):
    add(out, at, hiss(0.0022, loud, 2200, 11000))
    for _ in range(3): add(out, at, tone(rng.uniform(2600, 7800), rng.uniform(0.004, 0.018), loud * rng.uniform(0.1, 0.35)))


# One piece of glass touches another, or the ground.
def clink(out, at, loud):
    hz = np.exp(rng.uniform(np.log(2100), np.log(8800))); fall = rng.uniform(0.012, 0.075) * (4000 / hz) ** 0.4
    for k, w in ((1, 1), (rng.uniform(1.42, 1.72), 0.6), (rng.uniform(2.2, 2.8), 0.3)):
        if hz * k < 16000: add(out, at, tone(hz * k, fall / k ** 0.5, loud * w))


def save(sound, path, peak):
    sound = np.tanh(sound * 1.4); n = int(RATE * 0.05); sound[-n:] *= np.linspace(1, 0, n)
    sound *= peak / np.abs(sound).max()
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes((sound * 32767).astype('<i2').tobytes())
    print(path.split('/')[-1], f'{len(sound) / RATE:.2f} s, peak {np.abs(sound).max():.2f}, average {np.sqrt((sound ** 2).mean()):.3f}')


def crack():
    out = empty(1.0); thud(out, 0, 1)
    for i in range(9): snap(out, 0.004 + abs(rng.normal(0, 0.035)), rng.uniform(0.25, 0.6))
    for at in np.sort(rng.uniform(0.12, 0.85, 8)): snap(out, at, rng.uniform(0.05, 0.16)) # the cracks creep on
    return out


def smash():
    out = empty(2.4); thud(out, 0, 0.8)
    add(out, 0.002, hiss(0.050, 0.9, 1400, 9000)); add(out, 0.012, hiss(0.16, 0.22, 3000, 12000))
    for i in range(14): snap(out, abs(rng.normal(0, 0.05)), rng.uniform(0.3, 0.7))
    for i in range(170): clink(out, 0.01 + rng.exponential(0.13), rng.lognormal(-2.9, 0.6))
    for i in range(130): clink(out, 0.42 + rng.gamma(2.2, 0.17), rng.lognormal(-3.5, 0.6)) # the pieces reach the ground
    return out


if __name__ == '__main__':
    save(crack(), sys.argv[1] + '/crack.wav', 0.80)
    save(smash(), sys.argv[1] + '/smash.wav', 0.85)
