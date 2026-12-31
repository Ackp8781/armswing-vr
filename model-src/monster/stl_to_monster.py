# Turns the STL parts of the monster from Claude 3D Builds into the painted game model.
# blender --background --python stl_to_monster.py -- STL_DIR POINTS.json OUT_DIR
# One skin is made of body and head, with fine wrinkles pressed into it. A light copy goes into the game, and the
# colours and wrinkles of the fine one are baked into its two textures. Lengths are design millimetres.
import bpy, bmesh, sys, os, json, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
STL, POINTS, OUT = sys.argv[sys.argv.index("--") + 1:][:3]
SIZE = int(os.environ.get("SIZE", 2048)); FINE = float(os.environ.get("VOXEL", .42)); T0 = time.time()
SKIN, TEETH, HAIR, EYES = 9400, 900, 2600, 160       # triangles in the game
info = json.load(open(POINTS)); DROP = info["drop"]
Z = lambda v: 236 - DROP * v                         # a height between the upper gum and the chin
say = lambda *a: print("[monster] %5.1f s" % (time.time() - T0), *a, flush=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene; col = scene.collection
sm = lambda a, b, t: (lambda q: q * q * (3 - 2 * q))(np.clip((t - a) / (b - a), 0, 1))
hexc = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
rng = np.random.default_rng(5); GRID = rng.random((64, 64, 64)).astype("f4")

def noise(p, f=1.0, seed=0):                         # smooth noise in space, 0 to 1
    q = p * f + seed * 17.13; i = np.floor(q).astype(int); t = q - i; t = t * t * (3 - 2 * t); out = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                out = out + (t[:, 0] if a else 1 - t[:, 0]) * (t[:, 1] if b else 1 - t[:, 1]) * (t[:, 2] if c else 1 - t[:, 2]) * GRID[(i[:, 0] + a) % 64, (i[:, 1] + b) % 64, (i[:, 2] + c) % 64]
    return out
def clouds(p, f, n=4, seed=0): return sum(noise(p, f * 2.03 ** k, seed + k) * .5 ** k for k in range(n)) / sum(.5 ** k for k in range(n))
crease = lambda n, w: 1 - sm(0, w, np.abs(n - .5))   # thin lines where the noise passes its middle

def load(name):
    before = set(bpy.data.objects); bpy.ops.wm.stl_import(filepath=os.path.join(STL, name + ".stl")); o = (set(bpy.data.objects) - before).pop(); o.name = name
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.002); bm.to_mesh(o.data); bm.free(); return o
def only(*obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
def verts(me): a = np.empty(len(me.vertices) * 3, "f4"); me.vertices.foreach_get("co", a); return a.reshape(-1, 3).astype(float)
def put(me, p): me.vertices.foreach_set("co", p.astype("f4").ravel()); me.update()
def normals(me): a = np.empty(len(me.vertices) * 3, "f4"); me.vertex_normals.foreach_get("vector", a); return a.reshape(-1, 3).astype(float)
def edges(me): a = np.empty(len(me.edges) * 2, "i4"); me.edges.foreach_get("vertices", a); return a.reshape(-1, 2)
def smooth(x, e, n, k=.6):                           # n rounds of averaging with the neighbours
    x = x.astype(float); two = x.ndim > 1; count = np.bincount(e.ravel(), minlength=len(x)).astype(float); count[count == 0] = 1
    for _ in range(n):
        if two: s = np.stack([np.bincount(e[:, 0], x[e[:, 1], j], len(x)) + np.bincount(e[:, 1], x[e[:, 0], j], len(x)) for j in range(x.shape[1])], 1) / count[:, None]
        else: s = (np.bincount(e[:, 0], x[e[:, 1]], len(x)) + np.bincount(e[:, 1], x[e[:, 0]], len(x))) / count
        x = x + (s - x) * k
    return x
def tree(o): return BVHTree.FromPolygons([v.co for v in o.data.vertices], [p.vertices[:] for p in o.data.polygons])
def far(t, p, most=30.): return np.array([(t.find_nearest(Vector(q), most)[3] or most) for q in p])
def copy(o, name): c = o.copy(); c.data = o.data.copy(); c.name = name; col.objects.link(c); return c

# ---- the bones: name, parent, where they start and end
def both(name, parent, a, b): return [(name + s, (parent + s if parent[-1] == "?" else parent).replace("?", ""), np.array(a, float) * [m, 1, 1], np.array(b, float) * [m, 1, 1]) for s, m in (("L", 1), ("R", -1))]
BONES = [("Hips", None, np.array([0, 7, 140.]), np.array([0, 8, 155.])), ("Spine", "Hips", np.array([0, 8, 155.]), np.array([0, 9, 176.])), ("Chest", "Spine", np.array([0, 9, 176.]), np.array([0, 4, 212.])),
    ("Neck", "Chest", np.array([0, 4, 212.]), np.array([0, -9, 238.])), ("Head", "Neck", np.array([0, -9, 238.]), np.array([0, -14, 270.])), ("Jaw", "Head", np.array([0, -13, 241.]), np.array([0, -34, 190.]))]
for q in (("Upper", "Chest", (34, 4.5, 211), (47.2, 13.6, 150)), ("Fore", "Upper?", (47.2, 13.6, 150), (50.8, -3.5, 95)), ("Hand", "Fore?", (50.8, -3.5, 95), (51.6, -11.4, 77)), ("Fingers", "Hand?", (51.6, -11.4, 77), (49, -11, 35)),
          ("Thigh", "Hips", (10.5, 6, 134), (17.5, -5.4, 75)), ("Shin", "Thigh?", (17.5, -5.4, 75), (19, 7, 11)), ("Foot", "Shin?", (19, 7, 11), (21.4, -18, 3))): BONES += both(*q)
NAMES = [b[0] for b in BONES]

# ---- one fine skin
parts = {n: load(n) for n in ("body", "head", "mouth", "eyes", "teeth", "hair", "rings")}
trees = {n: tree(parts[n]) for n in ("body", "head", "mouth", "eyes")}
only(parts["body"], parts["head"]); bpy.ops.object.join(); hi = parts["body"]; hi.name = "hi"
hi.data.remesh_voxel_size = FINE; hi.data.remesh_voxel_adaptivity = 0; bpy.ops.object.voxel_remesh()
bm = bmesh.new(); bm.from_mesh(hi.data); seen = set(); shells = []
for v in bm.verts:
    if v in seen: continue
    todo, one = [v], []; seen.add(v)
    while todo:
        w = todo.pop(); one.append(w)
        for e in w.link_edges:
            u = e.other_vert(w)
            if u not in seen: seen.add(u); todo.append(u)
    shells.append(one)
shells.sort(key=len); say("shells", [len(s) for s in shells[-5:]])
for s in shells[:-1]: bmesh.ops.delete(bm, geom=s, context="VERTS")
bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(hi.data); bm.free()
P = verts(hi.data); E = edges(hi.data); dh, db = far(trees["head"], P), far(trees["body"], P)
isHead = smooth(sm(-.8, .8, db - dh), E, 25)         # 1 on the head, 0 on the body, soft in between
seam = sm(.05, .5, isHead) * sm(.95, .5, isHead); seam = smooth(sm(.02, .3, seam), E, 8)[:, None]
P = P + (smooth(P, E, 40) - P) * seam; P = smooth(P, E, 1, .5); put(hi.data, P)
say("fine skin", len(P), "points")

# ---- the light copy, before the wrinkles
low = copy(hi, "low"); g = low.vertex_groups.new(name="keep"); fingersZ = (np.abs(P[:, 0]) > 38) & (P[:, 2] < 97)
keep = np.clip(isHead * (.6 + .4 * (P[:, 1] < -14)) + .3 * fingersZ + .15 * (P[:, 2] < 9), 0, 1); give = np.round(1 - .95 * keep, 1).clip(.05, 1)
for w in np.unique(give): g.add(np.nonzero(give == w)[0].tolist(), float(w), "REPLACE")   # 1 gives way easily, near 0 keeps its shape
def decimate(o, tris, group=None, factor=1.0):
    m = o.modifiers.new("d", "DECIMATE"); m.ratio = min(1, tris / len(o.data.polygons))
    if group: m.vertex_group = group; m.vertex_group_factor = factor
    only(o); bpy.ops.object.modifier_apply(modifier="d")
decimate(low, SKIN, "keep", float(os.environ.get("KEEP", .02))); low.vertex_groups.clear()
c = np.array([p.center for p in low.data.polygons]); say("light skin", len(c), "triangles, on the head", int(((c[:, 2] > 185) & (c[:, 1] < -12) & (np.abs(c[:, 0]) < 24)).sum()), "in the hands", int(((np.abs(c[:, 0]) > 38) & (c[:, 2] < 97)).sum()))

# ---- wrinkles, pressed into the fine skin
N = normals(hi.data)
def limbwise(p):                                     # how much each bone owns a point, and wrinkles that run round that bone
    d, w = [], []
    for name, _, a, b in BONES:
        if name in ("Jaw", "Head"): continue
        L = np.linalg.norm(b - a); y = (b - a) / L; q = p - a; t = q @ y; s = np.clip(t, 0, L); off = q - s[:, None] * y; r = np.linalg.norm(off, axis=1)
        side = off / np.maximum(r, 1e-6)[:, None]; d.append(r)
        spin = side * 1.5 + y * (t * .5)[:, None]    # long round the limb, short along it
        w.append(np.stack([crease(noise(spin + np.array(a) * .1, 1.0, 3), .10), crease(noise(spin * 1.0 + y * (t * .55)[:, None], 1.15, 9), .09)], 1))
    d = np.array(d).T; k = np.exp(-(d - d.min(1, keepdims=True)) / 1.6); k /= k.sum(1, keepdims=True)
    return (np.stack(w, 1) * k[:, :, None]).sum(1)
wr = limbwise(P); face = isHead
patch = sm(.42, .62, clouds(P, .09, 3, 21))          # wrinkles come and go
body = -(.34 * wr[:, 0] * (.35 + .65 * patch) + .2 * wr[:, 1]) + .5 * (clouds(P, .35, 3, 2) - .5)
hang = sm(240, 228, P[:, 2]) * face                  # below the gum all lines run down, along the pull
drape = crease(noise(P * [1, 1, .10], .75, 5), .13)
skull = crease(clouds(P * [.5, .8, 1.5], .34, 2, 31), .03) * sm(243, 256, P[:, 2]) * .6 + crease(clouds(P, .13, 2, 40), .014) * 1.3 * sm(.4, .55, clouds(P, .08, 2, 44))   # brow lines, and a few long cracks
disp = body * (1 - face) + (-.30 * drape * hang - .16 * skull * (1 - hang) + .22 * (clouds(P, .5, 3, 8) - .5)) * face
P = P + N * disp[:, None]; put(hi.data, P); N = normals(hi.data)
bump = lambda n: np.einsum("ij,ij->i", P - smooth(P, E, n), N)
fine, wide = bump(4), bump(60)                       # above or below its surroundings, near and far
fine, wide = np.clip(fine / .07, -1, 1), np.clip(wide / .9, -1, 1); say("wrinkles")

# ---- colours, as they are seen (sRGB)
C = {k: hexc(v) for k, v in dict(flesh="744a3d", dark="371f1a", plum="4a2e35", ash="857064", soot="1d1513", bone="d3c7ac", dirt="8a745a", stain="5d4433", raw="6e2a24", blood="3a100d", black="060404", nail="b3a184").items()}
mix = lambda im, c, m: im * (1 - m[:, None]) + c * m[:, None]
def skin(P, N, face, fine, wide, wr):
    x, y, z = np.abs(P[:, 0]), P[:, 1], P[:, 2]; n1, n2, n3 = clouds(P, .11, 4, 50), clouds(P, .33, 4, 60), clouds(P, 1.1, 3, 70)
    im = mix(np.tile(C["flesh"], (len(P), 1)), C["dark"], sm(.40, .66, n1) * .8); im = mix(im, C["plum"], sm(.5, .72, n2) * .65)
    im = mix(im, C["ash"], sm(.05, .75, wide) * .55 * sm(.35, .6, n2 + .15)); im = mix(im, C["dark"], sm(-.05, -.8, wide) * .75)
    low = np.maximum(sm(70, 20, z) * (x < 34), sm(118, 72, z) * (x > 36)); im = mix(im, C["soot"], low * (.62 + .3 * (n2 - .5)))      # hands and feet are dirty
    im = mix(im, C["soot"], .5 * wr[:, 0] * (.4 + .6 * sm(.42, .62, n1))); im = mix(im, C["raw"], .4 * sm(.60, .75, clouds(P, .2, 3, 80)))
    im = mix(im, C["plum"] * .7, .55 * crease(clouds(P * [1, 1, .3], .22, 2, 95), .035) * sm(.45, .6, n1))        # veins
    # the head
    b = mix(np.tile(C["bone"], (len(P), 1)), C["dirt"], sm(.42, .7, n1) * .7); b = mix(b, C["stain"], sm(.52, .76, n2) * .6); b = mix(b, C["dirt"], sm(.1, -.7, wide) * .7)
    b = mix(b, C["stain"], sm(.3, .0, N[:, 2] + .5) * .25)
    pit = np.sqrt(((x - 6.5) / 5.9) ** 2 + ((z - 250.9) / 6.3) ** 2); front = sm(-22, -26, y)
    b = mix(b, C["stain"], sm(1.75, 1.05, pit + .5 * (n2 - .5)) * .85 * front); b = mix(b, C["black"], sm(1.12, .93, pit) * front)                # pits
    b = mix(b, C["stain"], .6 * sm(.1, .5, sm(.58, .5, clouds(P * [1.6, 1, .16], .35, 3, 90)) * sm(1.0, 1.3, pit) * sm(246, 238, z) * front))    # tear tracks
    hang = sm(241, 231, z + 5 * (clouds(P * [1.5, 1, .2], .5, 3, 91) - .5)); b = mix(b, C["raw"], hang * (.45 + .4 * sm(.4, .6, n2))); b = mix(b, C["bone"], hang * sm(.0, .8, fine + .7 * wide) * .55)
    chin = sm(Z(.8), Z(1.0), z) * sm(-24, -31, y); b = mix(b, C["bone"], chin * .6)
    line = z + 4 * (clouds(P * [1.7, 1, .15], .55, 3, 92) - .5); torn = sm(.36, .56, clouds(P * [2.4, 1, .14], .6, 3, 97)); gum = sm(239.6, 235.8, line) * sm(229, 233, z) * sm(-22, -28, y)
    b = mix(b, C["stain"] * .75, gum * .85); b = mix(b, C["blood"], gum * torn * .85)                                                          # torn gum, streaked up into the bone
    b = mix(b, C["dark"], sm(-14, 1, y) * .65 * sm(262, 240, z)); b = mix(b, C["flesh"], sm(15.6, 18, x) * sm(238, 243, z) * .7)                 # nape and ears
    f = np.clip(face * 1.5 - .25 + .5 * (n2 - .5) * (face > .02) * (face < .98), 0, 1); im = mix(im, b, f)
    im = im * (1 + .30 * np.clip(fine, 0, 1) + .55 * np.clip(fine, -1, 0))[:, None] * (1 + (.34 - .16 * face) * (n3 - .5))[:, None]
    for tip, long in [(t, 5.5) for t in info["tips"]] + [(t, 3.2) for t in info["toes"]]:                                                     # nails
        a, e = np.array(tip[0]), np.array(tip[1]); u = (e - a) / np.linalg.norm(e - a); q = np.stack([x, y, z], 1) - e; t = q @ u; r = np.linalg.norm(q - t[:, None] * u, axis=1)
        m = (r < 2.4) * sm(-long, -long + 1, t); im = mix(im, C["soot"], m * .8); im = mix(im, C["nail"], m * sm(-long + .8, -long + 1.6, t) * (.75 - .5 * sm(-1.5, .3, t)))
    return im
rgb = skin(P, N, face, fine, wide, wr); q = verts(parts["mouth"].data); step = np.linspace(q[:, 2].min() + 1, q[:, 2].max() - 1, 24)
slab = [q[np.abs(q[:, 2] - h) < 3.5] for h in step]; middle, front = (np.interp(P[:, 2], step, [f(a[:, 1]) for a in slab]) for f in (np.mean, np.min))
to = np.stack([-P[:, 0], middle - P[:, 1]], 1); to /= np.maximum(np.linalg.norm(to, axis=1), 1e-6)[:, None]; inward = N[:, 0] * to[:, 0] + N[:, 1] * to[:, 1]      # walls that look at the middle of the mouth
away = far(trees["mouth"], P, 12.)
throat = sm(.0, .4, -N[:, 1]) * sm(10, 7, away) * sm(16, 13, np.abs(P[:, 0])) * sm(3, 7, P[:, 1] - front)                                    # the neck seen through the open mouth
inside = np.maximum(np.maximum(sm(2.4, 1.0, away), sm(-.05, .4, inward) * sm(1, 3, P[:, 1] - front)) * face, throat) * sm(238.5, 236, P[:, 2]) * sm(Z(1.03), Z(.97), P[:, 2]); depth = np.maximum(sm(3, 11, P[:, 1] - front), throat)
rgb = mix(rgb, C["blood"], inside * .92); rgb = mix(rgb, C["black"], inside * (.2 + .8 * depth))
rgb = np.clip(rgb * (.84 + .22 * np.clip(N[:, 2], -.6, 1))[:, None], 0, 1); say("painted")   # a little light from above

def colour(o, rgb, ao=1.0, grain=.16):               # a material that shows only these colours, darker in corners
    linear = np.where(rgb <= .04045, rgb / 12.92, ((rgb + .055) / 1.055) ** 2.4); a = o.data.color_attributes.new("paint", "FLOAT_COLOR", "POINT")
    a.data.foreach_set("color", np.hstack([linear, np.ones((len(rgb), 1))]).astype("f4").ravel())
    m = bpy.data.materials.new(o.name); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); new = t.nodes.new; link = t.links.new
    att = new("ShaderNodeAttribute"); att.attribute_name = "paint"; occ = new("ShaderNodeAmbientOcclusion"); occ.samples = 24; occ.inputs["Distance"].default_value = 14
    near = new("ShaderNodeAmbientOcclusion"); near.samples = 16; near.inputs["Distance"].default_value = 2.2
    def math(op, a, b):
        n = new("ShaderNodeMath"); n.operation = op
        for i, v in enumerate((a, b)): (link(v, n.inputs[i]) if hasattr(v, "node") else setattr(n.inputs[i], "default_value", v))
        return n.outputs[0]
    geo = new("ShaderNodeNewGeometry"); nz = new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.1; nz.inputs["Detail"].default_value = 5; link(geo.outputs["Position"], nz.inputs["Vector"])
    shade = math("MULTIPLY", math("POWER", occ.outputs["AO"], 1.15 * ao), math("POWER", near.outputs["AO"], .7 * ao)); g = math("ADD", 1 - grain, math("MULTIPLY", nz.outputs["Fac"], 2 * grain))
    mul = new("ShaderNodeVectorMath"); mul.operation = "SCALE"; link(att.outputs["Color"], mul.inputs[0]); link(math("MULTIPLY", shade, g), mul.inputs["Scale"])
    em = new("ShaderNodeEmission"); link(mul.outputs[0], em.inputs["Color"]); out = new("ShaderNodeOutputMaterial"); link(em.outputs[0], out.inputs["Surface"])
    o.data.materials.clear(); o.data.materials.append(m)
colour(hi, rgb)

# ---- teeth, spit, hair and eyes: they share one small painted square, so they need no unwrapping
def islands(o):                                      # points that hang together
    n = len(o.data.vertices); root = np.arange(n); e = edges(o.data)
    while True:
        low2 = np.minimum(root[e[:, 0]], root[e[:, 1]]); new = root.copy(); np.minimum.at(new, e[:, 0], low2); np.minimum.at(new, e[:, 1], low2); new = new[new]
        if (new == root).all(): return [np.nonzero(root == k)[0] for k in np.unique(root)]
        root = new
def mapped(o, st):                                   # st: place in the square for every point
    for l in list(o.data.uv_layers): o.data.uv_layers.remove(l)
    vi = np.empty(len(o.data.loops), "i4"); o.data.loops.foreach_get("vertex_index", vi); o.data.uv_layers.new(name="UVMap").data.foreach_set("uv", st[vi].astype("f4").ravel()); o.data.materials.clear()
fold = lambda a: np.abs((a / np.pi + 1) % 2 - 1)      # there and back again, so no seam shows
extra = {}
for name, n in (("teeth", TEETH), ("hair", HAIR), ("eyes", EYES)):
    k = copy(parts[name], name + "_low"); decimate(k, n); k.data.polygons.foreach_set("use_smooth", np.ones(len(k.data.polygons), bool)); q = verts(k.data); st = np.zeros((len(q), 2))
    if name == "teeth":
        long = []
        for i in islands(k):
            a = q[i]; hiZ, loZ = a[:, 2].max(), a[:, 2].min(); upper = (hiZ + loZ) / 2 > Z(.5); high = hiZ - loZ; spit = high > 27; long.append(round(float(high), 1)); t = (a[:, 2] - loZ) / high; t = 1 - t if upper else t
            c0, c1 = a[t < .3].mean(0), a[t > .7].mean(0); mid = c0 + (c1 - c0) * ((t - .15) / .7)[:, None]; u = np.abs(np.arctan2(a[:, 0] - mid[:, 0], -(a[:, 1] - mid[:, 1]))) / np.pi
            if spit: t = np.clip(np.minimum(t, 1 - t) * high / 14, 0, 1)                     # two teeth with a thread of spit between them, as pale as their tips
            st[i] = np.stack([.02 + .46 * u, .04 + .92 * t], 1)
        say("teeth and spit, lengths", sorted(long))
    elif name == "hair": st = np.stack([.55 + .36 * fold(np.arctan2(q[:, 0], q[:, 1] + 15) * 5), .04 + .92 * np.clip((272 - q[:, 2]) / 75, 0, 1)], 1)
    else: st[:] = (.97, .5)
    mapped(k, st); extra[name] = (k, st); say(name, len(k.data.polygons), "triangles")
def square(s, t):                                    # the colours in that square
    q = lambda a, b, k: clouds(np.stack([s * a, t * b, np.full(len(s), k)], 1), 1, 3, int(k)); v = np.clip((t - .04) / .92, 0, 1)
    c = mix(np.tile(hexc("d6c89f"), (len(s), 1)), hexc("a08a5c"), sm(.42, .7, q(38, 3, 7)) * .8); c = mix(c, hexc("7d5136"), sm(.40, .05, v + .3 * (q(30, 4, 11) - .5))); c = mix(c, hexc("4a1613"), sm(.16, .03, v + .1 * (q(30, 4, 13) - .5))); c = mix(c, hexc("ece2c4"), sm(.6, 1, v) * .6)
    h = np.clip(hexc("1c1512") * (.35 + 1.5 * q(150, 3, 17))[:, None], 0, 1)
    c = np.where((s > .515)[:, None], h, c); return np.where((s > .94)[:, None], hexc("040404"), c)

# ---- unwrap the skin: the face gets the most room
only(low); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=1.2, island_margin=0, scale_to_bounds=False); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode="OBJECT")
low.data.uv_layers.active.name = "UVMap"; bm = bmesh.new(); bm.from_mesh(low.data); lay = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table(); done = np.zeros(len(bm.faces), bool)
area = sum(f.calc_area() for f in bm.faces); flat = 0
for f in bm.faces: a, b, c = (l[lay].uv for l in f.loops); flat += abs((b - a).cross(c - a)) / 2
unit = np.sqrt(area / flat) * .001; count = 0
for f in bm.faces:
    if done[f.index]: continue
    todo, isle = [f], []; done[f.index] = True
    while todo:
        a = todo.pop(); isle.append(a)
        for l in a.loops:
            n = l.link_loop_radial_next
            if n is not l and not done[n.face.index] and (l[lay].uv - n.link_loop_next[lay].uv).length < 1e-5 and (l.link_loop_next[lay].uv - n[lay].uv).length < 1e-5: done[n.face.index] = True; todo.append(n.face)
    x, y, z = np.mean([a.calc_center_median() for a in isle], axis=0); head = abs(x) < 22 and y < -9 and z > 184; count += 1
    k = unit * (3.0 if head and z > 232 and y < -17 else 1.9 if head else 1.35 if abs(x) > 38 and z < 97 else 1.2 if z > 200 else .9 if z < 100 else 1)
    for a in isle:
        for l in a.loops: l[lay].uv = l[lay].uv * k
side = float(np.sqrt(sum(abs((f.loops[1][lay].uv - f.loops[0][lay].uv).cross(f.loops[2][lay].uv - f.loops[0][lay].uv)) / 2 for f in bm.faces) * .03))
quad = bm.faces.new([bm.verts.new(v) for v in ((0, 0, -90), (1, 0, -90), (1, 1, -90), (0, 1, -90))])      # holds the place of the painted square while packing
for l, uv in zip(quad.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): l[lay].uv = Vector(uv) * side
bm.to_mesh(low.data); bm.free(); only(low); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=.0028, shape_method=os.environ.get("PACK", "CONCAVE")); bpy.ops.object.mode_set(mode="OBJECT")
bm = bmesh.new(); bm.from_mesh(low.data); lay = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table(); quad = bm.faces[-1]; O, X, _, Y = [np.array(l[lay].uv) for l in quad.loops]; X, Y = X - O, Y - O
bmesh.ops.delete(bm, geom=list(quad.verts), context="VERTS"); bm.to_mesh(low.data); bm.free(); say(count, "pieces unwrapped; painted square", round(float(np.linalg.norm(X)) * SIZE), "pixels")
for k, st in extra.values(): mapped(k, O + st[:, :1] * X + st[:, 1:] * Y)

# ---- bake the skin, then fill the gaps between the pieces
scene.render.engine = "CYCLES"; scene.cycles.device = "CPU"; scene.cycles.samples = int(os.environ.get("SAMPLES", 3)); scene.cycles.use_denoising = False
sheet = bpy.data.materials.new("sheet"); sheet.use_nodes = True; node = sheet.node_tree.nodes.new("ShaderNodeTexImage"); sheet.node_tree.nodes.active = node; low.data.materials.clear(); low.data.materials.append(sheet)
low.data.polygons.foreach_set("use_smooth", np.ones(len(low.data.polygons), bool)); low.data.update()
for o in bpy.data.objects: o.hide_render = o not in (hi, low)
b = scene.render.bake; b.use_selected_to_active = True; b.margin = 0; b.use_clear = False; b.cage_extrusion = 1.3; b.max_ray_distance = 3.2
EMPTY = (1, 0, 1, 1)                                 # a colour that is nowhere on the monster
def baked(kind, data, **more):
    im = bpy.data.images.new(kind, SIZE, SIZE, alpha=True, float_buffer=False); im.colorspace_settings.name = "Non-Color" if data else "sRGB"; node.image = im; im.pixels.foreach_set(np.tile(np.array(EMPTY, "f4"), SIZE * SIZE)); im.update()
    bpy.ops.object.select_all(action="DESELECT"); hi.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low; bpy.ops.object.bake(type=kind, **more)
    a = np.empty(SIZE * SIZE * 4, "f4"); im.pixels.foreach_get(a); a = a.reshape(SIZE, SIZE, 4); a[..., 3] = np.abs(a[..., :3] - EMPTY[:3]).max(2) > .02; return a
def fill(a, rest, rounds=14):
    c, m = a[..., :3] * (a[..., 3:] > .5), (a[..., 3] > .5).astype("f4"); used = m.mean()
    for _ in range(rounds):
        cs, ms = np.zeros_like(c), np.zeros_like(m)
        for ax, d in ((0, 1), (0, -1), (1, 1), (1, -1)): cs += np.roll(c, d, ax); ms += np.roll(m, d, ax)
        g = (m == 0) & (ms > 0); c[g] = cs[g] / ms[g][:, None]; m[g] = 1
    c[m == 0] = rest; return c, used
def save(c, name, shine=None): im = bpy.data.images.new(name, SIZE, SIZE, alpha=shine is not None); im.alpha_mode = "CHANNEL_PACKED"; im.pixels.foreach_set(np.dstack([c, np.ones(c.shape[:2]) if shine is None else shine]).astype("f4").ravel()); im.filepath_raw = os.path.join(OUT, name); im.file_format = "PNG"; im.save()
paint, used = fill(baked("EMIT", False), hexc("241613")); relief, _ = fill(baked("NORMAL", True, normal_space="TANGENT"), (.5, .5, 1)); say("baked, texture used", round(float(used), 2))
gy, gx = np.mgrid[0:SIZE, 0:SIZE]; q = np.stack([(gx.ravel() + .5) / SIZE, (gy.ravel() + .5) / SIZE], 1) - O; s_, t_ = q @ X / (X @ X), q @ Y / (Y @ Y); m = (np.abs(s_ - .5) < .515) & (np.abs(t_ - .5) < .515)
c = paint.reshape(-1, 3); top = c.max(1); shine = .07 + .5 * sm(.48, .68, (top - np.maximum(c[:, 1], c[:, 2])) / np.maximum(top, .02)) * sm(.05, .14, top)      # raw flesh is wet
c[m] = square(np.clip(s_[m], 0, 1), np.clip(t_[m], 0, 1)); relief.reshape(-1, 3)[m] = (.5, .5, 1); shine[m] = np.select([s_[m] > .94, s_[m] > .515], [1, .3], .55); save(paint, "monster.png", shine.reshape(SIZE, SIZE)); save(relief, "monster_relief.png")
game = [low] + [k for k, _ in extra.values()]; lows = dict(low=low, **{n: k for n, (k, _) in extra.items()})

# ---- bones and weights
def share(p, kind):                                  # how much every bone moves each point
    w = np.zeros((len(p), len(BONES))); i = NAMES.index
    if kind in ("hair", "eyes"): w[:, i("Head")] = 1; return w
    jaw = sm(Z(.02), Z(.9), p[:, 2])
    if kind == "teeth": w[:, i("Jaw")] = jaw; w[:, i("Head")] = 1 - jaw; return w
    d = []
    for name, _, a, b in BONES:
        L2 = (b - a) @ (b - a); t = np.clip((p - a) @ (b - a) / L2, 0, 1); r = np.linalg.norm(p - a - t[:, None] * (b - a), axis=1); wide = dict(Hips=9, Spine=9, Chest=17, Neck=5, Thigh=5.5, Shin=3.6, Upper=4, Fore=3.4, Hand=4, Fingers=5, Foot=5).get(name.rstrip("LR"), 5)
        q = r / wide
        if name[-1] in "LR" and name not in ("Hips",): q = np.where(p[:, 0] * (1 if name[-1] == "L" else -1) < (0 if name[:4] in ("Thig", "Shin", "Foot") else 14), 99, q)
        if name[:5] in ("Thigh", "Shin" + name[-1], "FootL", "FootR"): q = np.where(np.abs(p[:, 0]) > 34, 99, q)
        if name[:4] in ("Hand", "Fing", "Fore"): q = np.where(np.abs(p[:, 0]) < 36, 99, q)
        d.append(np.full(len(p), 99.) if name in ("Head", "Jaw") else q)
    d = np.array(d).T; k = 1 / np.maximum(d, .02) ** 5; w = k / k.sum(1, keepdims=True)
    h = np.clip((far(trees["body"], p) - far(trees["head"], p) + 1.2) / 2.4, 0, 1); h = np.where(p[:, 2] < 180, 0, h); up = sm(228, 242, p[:, 2]) * (np.abs(p[:, 0]) < 20) * (p[:, 1] < 6)
    h = np.maximum(h, up)[:, None]; hj = np.zeros_like(w); mouth = jaw * sm(-9, -13, p[:, 1]) + jaw * .55 * sm(-13, -9, p[:, 1]); hj[:, i("Jaw")] = mouth; hj[:, i("Head")] = 1 - mouth
    return w * (1 - h) + hj * h
S = .01; at = lambda v: Vector((v[0] * S, v[1] * S, v[2] * S))      # floor between the feet is the origin; front is -Y here and +Z in the file
arm = bpy.data.armatures.new("Rig"); rig = bpy.data.objects.new("Rig", arm); col.objects.link(rig); only(rig); bpy.ops.object.mode_set(mode="EDIT")
for name, parent, a, bb in BONES: e = arm.edit_bones.new(name); e.head = at(a); e.tail = at(bb); e.parent = arm.edit_bones[parent] if parent else None
bpy.ops.object.mode_set(mode="OBJECT")
for name, o in lows.items():
    p = verts(o.data); w = share(p, name)
    if name == "low": e = edges(o.data); w = smooth(w, e, 3, .5)
    top4 = np.argsort(-w, 1)[:, :4]; m = np.zeros_like(w); np.put_along_axis(m, top4, np.take_along_axis(w, top4, 1), 1); m[m < .01] = 0; m /= m.sum(1, keepdims=True); o.vertex_groups.clear()
    for j, n in enumerate(NAMES):
        g = o.vertex_groups.new(name=n)
        for k in np.nonzero(m[:, j])[0]: g.add([int(k)], float(m[k, j]), "REPLACE")
bpy.ops.object.select_all(action="DESELECT")
for o in game: o.select_set(True)
bpy.context.view_layer.objects.active = game[0]; bpy.ops.object.join(); body = game[0]; body.name = body.data.name = "Monster"
put(body.data, verts(body.data) * S); body.parent = rig; body.modifiers.new("Rig", "ARMATURE").object = rig
rings = parts["rings"]; rings.name = rings.data.name = "Rings"; put(rings.data, verts(rings.data) * S)
for o in list(bpy.data.objects):
    if o not in (body, rig, rings): bpy.data.objects.remove(o)
say("game model", len(body.data.polygons), "triangles and", len(rings.data.polygons), "in the eye rings")
body.data.materials.clear(); rings.data.materials.clear()
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "monster.glb"), export_format="GLB", export_yup=True, export_attributes=False, export_tangents=True)
json.dump({"bones": [[n, p, [round(float(v), 3) for v in a]] for n, p, a, _ in BONES]}, open(os.path.join(OUT, "bones.json"), "w")); say("done")
