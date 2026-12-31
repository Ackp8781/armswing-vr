# Makes the scratched font of the menu: every letter is a few straight, torn strokes. Usage: python font.py ../../unity-vr/Assets/Fonts/claw.ttf
# Small letters look like capitals, so do not use it for names or codes that somebody has to type.
import sys, os, struct
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'loading'))
from pictures import LETTERS

STEM = [(0.12, -0.02), (0.10, 1.02)]
MORE = {
    'B': (0.74, [STEM, [(0.06, 0.02), (0.86, 0.24)], [(0.88, 0.20), (0.10, 0.48)], [(0.10, 0.46), (0.94, 0.74)], [(0.94, 0.68), (0.06, 1.00)]]),
    'C': (0.74, [[(0.96, 0.05), (0.06, 0.40)], [(0.08, 0.34), (0.22, 0.96)], [(0.14, 0.95), (0.96, 0.88)]]),
    'E': (0.66, [STEM, [(0.05, 0.05), (0.94, 0.00)], [(0.10, 0.51), (0.78, 0.45)], [(0.05, 0.99), (0.98, 0.93)]]),
    'F': (0.64, [STEM, [(0.05, 0.05), (0.98, 0.00)], [(0.10, 0.52), (0.80, 0.46)]]),
    'H': (0.80, [STEM, [(0.90, -0.03), (0.88, 1.02)], [(0.08, 0.56), (0.92, 0.45)]]),
    'J': (0.62, [[(0.86, -0.02), (0.78, 0.90)], [(0.84, 0.84), (0.34, 1.02)], [(0.40, 1.02), (0.02, 0.70)]]),
    'Q': (0.84, LETTERS['O'][1] + [[(0.52, 0.66), (1.00, 1.08)]]),
    'T': (0.76, [[(-0.02, 0.07), (1.02, 0.00)], [(0.52, 0.00), (0.47, 1.03)]]),
    'U': (0.80, [[(0.10, -0.02), (0.14, 0.90)], [(0.09, 0.84), (0.52, 1.02)], [(0.46, 1.02), (0.92, 0.82)], [(0.88, 0.90), (0.92, -0.03)]]),
    'X': (0.80, [[(0.04, -0.02), (0.97, 1.02)], [(0.95, -0.02), (0.03, 1.02)]]),
    'Y': (0.78, [[(0.02, -0.02), (0.52, 0.52)], [(0.98, -0.03), (0.50, 0.52)], [(0.50, 0.46), (0.46, 1.03)]]),
    'Z': (0.74, [[(0.03, 0.05), (0.98, 0.00)], [(0.94, 0.00), (0.05, 0.98)], [(0.02, 0.98), (1.00, 0.92)]]),
    '0': (0.62, LETTERS['O'][1]),
    '1': (0.36, [[(0.05, 0.24), (0.66, -0.02)], [(0.62, -0.02), (0.56, 1.02)]]),
    '2': (0.66, [[(0.04, 0.20), (0.56, 0.00)], [(0.50, 0.00), (0.92, 0.32)], [(0.92, 0.28), (0.04, 0.98)], [(0.02, 0.97), (1.00, 0.92)]]),
    '3': (0.64, [[(0.04, 0.04), (0.92, 0.04)], [(0.92, 0.02), (0.38, 0.44)], [(0.36, 0.42), (0.94, 0.70)], [(0.94, 0.66), (0.02, 1.00)]]),
    '4': (0.74, [[(0.62, -0.02), (0.04, 0.68)], [(0.02, 0.68), (1.00, 0.62)], [(0.74, 0.28), (0.70, 1.03)]]),
    '5': (0.66, [[(0.92, 0.00), (0.12, 0.05)], [(0.14, 0.02), (0.10, 0.46)], [(0.08, 0.42), (0.94, 0.68)], [(0.94, 0.64), (0.04, 1.00)]]),
    '6': (0.68, [[(0.80, -0.02), (0.08, 0.62)], [(0.08, 0.58), (0.42, 1.02)], [(0.38, 1.01), (0.94, 0.68)], [(0.94, 0.72), (0.14, 0.54)]]),
    '7': (0.64, [[(0.02, 0.05), (0.98, 0.00)], [(0.94, 0.00), (0.30, 1.03)]]),
    '8': (0.66, [[(0.10, 0.22), (0.86, 0.00)], [(0.88, 0.00), (0.06, 0.80)], [(0.06, 0.78), (0.52, 1.02)], [(0.46, 1.02), (0.96, 0.74)], [(0.96, 0.78), (0.08, 0.18)]]),
    '9': (0.68, [[(0.88, 0.32), (0.44, 0.00)], [(0.50, 0.00), (0.06, 0.32)], [(0.06, 0.28), (0.86, 0.46)], [(0.90, 0.28), (0.36, 1.02)]]),
    '(': (0.32, [[(0.92, -0.06), (0.12, 0.50)], [(0.12, 0.46), (0.86, 1.08)]]), ')': (0.32, [[(0.08, -0.06), (0.88, 0.50)], [(0.88, 0.46), (0.12, 1.08)]]),
    '<': (0.56, [[(0.96, 0.14), (0.04, 0.54)], [(0.04, 0.50), (0.94, 0.90)]]), '>': (0.56, [[(0.04, 0.14), (0.96, 0.54)], [(0.96, 0.50), (0.06, 0.90)]]),
    '#': (0.80, [[(0.38, 0.05), (0.24, 0.98)], [(0.80, 0.03), (0.66, 0.96)], [(0.02, 0.38), (1.00, 0.32)], [(0.00, 0.70), (0.96, 0.64)]]),
    '-': (0.44, [[(0.02, 0.56), (0.98, 0.50)]]), '_': (0.66, [[(0.00, 1.06), (1.00, 1.04)]]), '/': (0.50, [[(0.96, -0.04), (0.04, 1.06)]]),
    '.': (0.16, [[(0.30, 0.90), (0.60, 1.03)]]), ',': (0.18, [[(0.70, 0.88), (0.15, 1.16)]]), "'": (0.18, [[(0.70, -0.04), (0.30, 0.24)]]),
    ':': (0.18, [[(0.35, 0.30), (0.62, 0.44)], [(0.35, 0.80), (0.62, 0.94)]]),
    '!': (0.20, [[(0.62, -0.04), (0.44, 0.70)], [(0.34, 0.90), (0.62, 1.03)]]),
    '?': (0.60, [[(0.04, 0.16), (0.60, -0.02)], [(0.54, -0.02), (0.92, 0.30)], [(0.94, 0.26), (0.40, 0.70)], [(0.34, 0.90), (0.50, 1.03)]]),
}
rng = np.random.default_rng(3)
CAP, GAP, BOLD = 720, 95, 62


def stroke(a, b):
    """One torn stroke: thick where the claw went in, thin where it came out."""
    a, b = np.array(a, float), np.array(b, float); size = np.linalg.norm(b - a); way = (b - a) / max(size, 1); over = np.array([-way[1], way[0]])
    n = max(3, int(size / 55)); u = np.linspace(0, 1, n + 1)
    half = BOLD * np.interp(u, [0, 0.12, 0.45, 1], [0.45, 0.95, 1.0, 0.42]) * min(1, 0.55 + size / 500)
    line = a + np.outer(u * size, way) + np.outer(np.sin(u * np.pi) * rng.uniform(-0.03, 0.03) * size, over)
    left = line + np.outer(half * rng.uniform(0.72, 1.12, n + 1), over); right = line - np.outer(half * rng.uniform(0.72, 1.12, n + 1), over)
    p = np.vstack([[a - way * BOLD * 0.35], left, [b + way * BOLD * 0.7], right[::-1]]).round().astype(int)
    x, y = p[:, 0], p[:, 1]
    return p if (x * np.roll(y, -1) - np.roll(x, -1) * y).sum() < 0 else p[::-1]     # all the same way round, so that crossings stay filled


def glyph(c):
    wide, lines = {**LETTERS, **MORE}[c]
    polys = [stroke(*[(GAP / 2 + x * wide * CAP, (1 - y) * CAP) for x, y in line]) for line in lines]
    return polys, int(GAP + wide * CAP)


def packed(polys):
    if not polys: return b'', (0, 0, 0, 0)
    pts = np.vstack(polys); box = (*pts.min(0), *pts.max(0)); ends = np.cumsum([len(p) for p in polys]) - 1
    d = np.diff(np.vstack([[0, 0], pts]), axis=0)
    out = struct.pack('>hhhhh', len(polys), *map(int, box)) + b''.join(struct.pack('>H', e) for e in ends) + struct.pack('>H', 0) + b'\1' * len(pts)
    out += b''.join(struct.pack('>h', int(v)) for v in d[:, 0]) + b''.join(struct.pack('>h', int(v)) for v in d[:, 1])
    return out + b'\0' * (-len(out) % 4), tuple(map(int, box))


def font(path):
    signs = sorted({**LETTERS, **MORE}); glyphs = [([], 500), ([], 260)] + [glyph(c) for c in signs]
    where = {' ': 1, **{c: i + 2 for i, c in enumerate(signs)}}; where.update({c.lower(): g for c, g in list(where.items()) if c.isalpha()})
    data = [packed(p) for p, _ in glyphs]; glyf = b''.join(d for d, _ in data); off = np.cumsum([0] + [len(d) for d, _ in data]); full = [b for (d, b) in data if d]
    x0, y0, x1, y1 = min(b[0] for b in full), min(b[1] for b in full), max(b[2] for b in full), max(b[3] for b in full); wide = [w for _, w in glyphs]; n = len(glyphs)
    codes = sorted((ord(c), g) for c, g in where.items()); seg = len(codes) + 1; p2 = 2 ** int(np.log2(seg))
    sub = struct.pack('>HHHHHHH', 4, 16 + 8 * seg, 0, seg * 2, p2 * 2, int(np.log2(p2)), (seg - p2) * 2)
    ends = b''.join(struct.pack('>H', c) for c, _ in codes) + b'\xff\xff'
    sub += ends + b'\0\0' + ends + b''.join(struct.pack('>H', (g - c) & 0xffff) for c, g in codes) + b'\0\1' + b'\0\0' * seg
    names = [(1, 'Claw'), (2, 'Regular'), (3, 'Claw Pokol'), (4, 'Claw'), (5, 'Version 1.0'), (6, 'Claw')]; text = [t.encode('utf-16be') for _, t in names]; at = np.cumsum([0] + [len(t) for t in text])
    name = struct.pack('>HHH', 0, len(names), 6 + 12 * len(names)) + b''.join(struct.pack('>HHHHHH', 3, 1, 0x409, i, len(t), int(o)) for (i, _), t, o in zip(names, text, at)) + b''.join(text)
    os2 = struct.pack('>HhHHH10hh10s4L4sHHHhhhHHLLhhHHH', 4, 500, 400, 5, 0, *[0] * 10, 0, b'\0' * 10, 1, 0, 0, 0, b'POKO', 64, 32, 122, 760, -180, 60, 860, 200, 1, 0, 500, CAP, 0, 32, 0)
    tables = {
        b'OS/2': os2, b'cmap': struct.pack('>HHHHL', 0, 1, 3, 1, 12) + sub, b'glyf': glyf,
        b'head': struct.pack('>LLLLHHQQhhhhHHhhh', 0x10000, 0x10000, 0, 0x5F0F3CF5, 3, 1000, 0, 0, x0, y0, x1, y1, 0, 8, 2, 1, 0),
        b'hhea': struct.pack('>LhhhHhhhhhhhhhhhH', 0x10000, 860, -200, 0, max(wide), 0, 0, x1, 1, 0, 0, 0, 0, 0, 0, 0, n),
        b'hmtx': b''.join(struct.pack('>Hh', w, d[1][0]) for w, d in zip(wide, data)), b'loca': b''.join(struct.pack('>L', int(o)) for o in off),
        b'maxp': struct.pack('>LHHHHHHHHHHHHHH', 0x10000, n, max(sum(map(len, p)) for p, _ in glyphs), max(len(p) for p, _ in glyphs), 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0),
        b'name': name, b'post': struct.pack('>LLhhLLLLL', 0x30000, 0, -100, 50, 0, 0, 0, 0, 0)}
    total = lambda b: sum(struct.unpack(f'>{len(b) // 4}L', b)) & 0xffffffff
    k = len(tables); q = 2 ** int(np.log2(k)); head, body, start = struct.pack('>LHHHH', 0x10000, k, q * 16, int(np.log2(q)), (k - q) * 16), b'', 12 + 16 * k; spot = 0
    for tag, b in sorted(tables.items()):
        full_b = b + b'\0' * (-len(b) % 4); head += struct.pack('>4sLLL', tag, total(full_b), start + len(body), len(b))
        if tag == b'head': spot = start + len(body) + 8
        body += full_b
    out = head + body; out = out[:spot] + struct.pack('>L', (0xB1B0AFBA - total(out)) & 0xffffffff) + out[spot + 4:]
    open(path, 'wb').write(out); print(os.path.basename(path), n, 'glyphs', len(out), 'bytes')


if __name__ == '__main__': font(sys.argv[1])
