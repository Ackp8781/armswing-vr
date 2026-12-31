# Small tools for moving bones: turns, curves through keys, two-part limbs. Axes: y up, +z towards the viewer, +x the left side of the monkey and the monster.
import numpy as np
V = lambda *a: np.array(a, float)
unit = lambda v: v / (np.linalg.norm(v) + 1e-12)
def rx(a): c, s = np.cos(a), np.sin(a); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
def ry(a): c, s = np.cos(a), np.sin(a); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
def rz(a): c, s = np.cos(a), np.sin(a); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
def about(axis, a):
    x, y, z = unit(np.asarray(axis, float)); c, s = np.cos(a), np.sin(a); k = 1 - c
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])
def quat(R):
    """x, y, z, w"""
    t = np.trace(R)
    if t > 0: s = np.sqrt(t + 1) * 2; q = [(R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s, s / 4]
    else:
        i = int(np.argmax(np.diag(R))); j, k = (i + 1) % 3, (i + 2) % 3; s = np.sqrt(max(1e-12, 1 + R[i, i] - R[j, j] - R[k, k])) * 2; q = [0] * 4
        q[i] = s / 4; q[j] = (R[j, i] + R[i, j]) / s; q[k] = (R[k, i] + R[i, k]) / s; q[3] = (R[k, j] - R[j, k]) / s
    q = np.array(q); return q / np.linalg.norm(q)
def mat(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def slerp(A, B, k):
    a, b = quat(A), quat(B); d = a @ b
    if d < 0: b, d = -b, -d
    if d > .9995: q = a + (b - a) * k
    else: t = np.arccos(d); q = (np.sin((1 - k) * t) * a + np.sin(k * t) * b) / np.sin(t)
    return mat(q / np.linalg.norm(q))
def frame(y, z):
    """Axes with y along the first direction and z as near as possible to the second."""
    y = unit(y); z = z - y * (z @ y); z = unit(z) if np.linalg.norm(z) > 1e-6 else unit(np.cross(y, V(.3, .2, 1))); return np.stack([np.cross(y, z), y, z], 1)
ss = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1))

class Keys:
    """A curve through keys (time, value). It never swings past a key. A key with a third entry 'x' is sharp: the curve arrives and leaves at full speed."""
    def __init__(self, *keys):
        self.t = np.array([k[0] for k in keys], float); self.v = np.array([np.atleast_1d(np.asarray(k[1], float)) for k in keys]); n = len(keys); h = np.diff(self.t)[:, None]; d = np.diff(self.v, axis=0) / h; m = np.zeros_like(self.v)
        for i in range(1, n - 1):
            a, b = d[i - 1], d[i]; w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; good = a * b > 0
            with np.errstate(divide='ignore', invalid='ignore'): m[i] = np.where(good, (w1 + w2) / (w1 / a + w2 / b), 0)
        self.m, self.one = m, np.ndim(keys[0][1]) == 0
    def __call__(self, t):
        t = float(np.clip(t, self.t[0], self.t[-1])); i = int(np.clip(np.searchsorted(self.t, t) - 1, 0, len(self.t) - 2)); h = self.t[i + 1] - self.t[i]; u = (t - self.t[i]) / h
        o = (1 + 2 * u) * (1 - u) ** 2 * self.v[i] + u * (1 - u) ** 2 * h * self.m[i] + u * u * (3 - 2 * u) * self.v[i + 1] + u * u * (u - 1) * h * self.m[i + 1]
        return float(o[0]) if self.one else o
class Turns:
    """Turns between keys (time, matrix)."""
    def __init__(self, *keys): self.k = keys
    def __call__(self, t):
        k = self.k
        if t <= k[0][0]: return k[0][1]
        for a, b in zip(k, k[1:]):
            if t <= b[0]: return slerp(a[1], b[1], ss(a[0], b[0], t))
        return k[-1][1]
class Shake:
    """Smooth random trembling, always the same."""
    def __init__(self, seed, rate, n=3): self.g = np.random.default_rng(seed).uniform(-1, 1, (4096, n)); self.r = rate
    def __call__(self, t): q = t * self.r + 50; i = int(q); f = q - i; f = f * f * (3 - 2 * f); return self.g[i] * (1 - f) + self.g[i + 1] * f

class Bone:
    """Moves a resting place v (metres) to at + R (size * (v - pivot))."""
    __slots__ = ('at', 'R', 'size', 'pivot')
    def __init__(self, at, R, pivot, size=1.): self.at, self.R, self.pivot, self.size = np.asarray(at, float), R, np.asarray(pivot, float), np.broadcast_to(np.asarray(size, float), 3)
    def __call__(self, v): return self.at + (self.size * (np.asarray(v) - self.pivot)) @ self.R.T
    def rigid(self, v): return self.at + (np.asarray(v) - self.pivot) @ self.R.T
def child(parent, pivot, R, size=1.): return Bone(parent(pivot), parent.R @ R, pivot, size)
def bend(a, target, l1, l2, pole):
    """Where the elbow is for a two-part limb from a to target. pole: which way it points. Returns elbow, reached target."""
    d = target - a; L = np.linalg.norm(d); L2 = min(L, (l1 + l2) * .998); L2 = max(L2, abs(l1 - l2) * 1.02 + 1e-4); u = unit(d); x = (l1 * l1 - l2 * l2 + L2 * L2) / (2 * L2); h = np.sqrt(max(0, l1 * l1 - x * x)); p = pole - u * (pole @ u); return a + u * x + unit(p) * h, a + u * L2
def skin(p, w, bones):
    """p (n,3) resting places, w (n, bones)."""
    o = np.zeros_like(p)
    for i, b in enumerate(bones):
        k = w[:, i]; m = k > 1e-4
        if m.any(): o[m] += k[m, None] * b(p[m])
    return o
