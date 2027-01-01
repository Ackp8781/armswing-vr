# What export.py and ../arms/arms.py both need to hand something over to the game.
import numpy as np, os, struct, victim as vi
def pack(path, items):
    """A list of arrays: "PACK", how many, then for each its name, kind (0 float, 1 int, 2 short, 3 text), sizes and numbers. Pack.cs reads it."""
    with open(path, 'wb') as f:
        f.write(b'PACK' + struct.pack('<i', len(items)))
        for n, x in items.items():
            if isinstance(x, str): x = x.encode(); f.write(struct.pack('<B', len(n)) + n.encode() + struct.pack('<BBi', 3, 1, len(x)) + x); continue
            x = np.ascontiguousarray(x); k = {'f': 0, 'i': 1, 'h': 2}[{'float64': 'f', 'float32': 'f', 'int64': 'i', 'int32': 'i', 'int16': 'h'}[x.dtype.name]]; x = x.astype(['<f4', '<i4', '<i2'][k]); f.write(struct.pack('<B', len(n)) + n.encode() + struct.pack('<BB', k, x.ndim) + struct.pack(f'<{x.ndim}i', *x.shape) + x.tobytes())
    print(os.path.basename(path), round(os.path.getsize(path) / 1e6, 2), 'MB')
def four(w):
    """The four strongest bones of each corner."""
    j = np.argsort(-w, 1)[:, :4]; q = np.take_along_axis(w, j, 1); lost = 1 - q.sum(1); q = q / q.sum(1, keepdims=True); j = np.where(q > 0, j, 0); return j, q, lost.max()
def weld(*cols):
    q = np.concatenate([np.round(c.reshape(len(c), -1), 4) for c in cols], 1); _, first, inv = np.unique(q, axis=0, return_index=True, return_inverse=True); return first, inv.reshape(-1, 3)
def layout(p, kind):
    """Where the picture of the veins lies: wound round the body. In tiles of 26 cm."""
    turn = vi.turn_of(p).reshape(-1, 3); far = turn.max(1) - turn.min(1) > 180; turn = np.where(far[:, None] & (turn < 0), turn + 360, turn).reshape(-1); arm = np.abs(p[:, 0]) > 17 if kind == 'skin' else np.zeros(len(p), bool); return np.where(arm[:, None], np.stack([(p[:, 1] + .6 * np.abs(p[:, 0])) / 26, p[:, 2] / 26], 1), np.stack([turn / 90, p[:, 2] / 26], 1))
