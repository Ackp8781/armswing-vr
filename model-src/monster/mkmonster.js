// Writes the parts of the playground monster in Partdown. 1 mm here is 1 cm in the game. Front is -Y.
const fs = require("fs"), path = require("path"), out = process.argv[2];
const n = v => { const r = Math.round(v * 100) / 100; return r === 0 ? "0" : r + " mm"; };
const P = p => "[" + p.map(v => typeof v === "string" ? v : n(v)).join(", ") + "]";
const PS = ps => "[" + ps.map(P).join(", ") + "]";
const D = d => typeof d === "number" ? n(d) : "[" + d.map(x => Array.isArray(x) ? P(x) : n(x)).join(", ") + "]";
const opt = o => Object.entries(o || {}).map(([k, v]) => ", " + k + ": " + (typeof v === "number" ? n(v) : v)).join("");
const ball = (at, d, o) => `ball(${P(at)}, d: ${Array.isArray(d) ? P(d) : n(d)}${opt(o)})`;
const limb = (ps, d, o) => `limb(${PS(ps)}, d: ${D(d)}${opt(o)})`;
const raise = (s, by, o) => `raise(${s}, by: ${n(by)}${opt(o)})`;
const cut = (s, o) => `cut(${s}${opt(o)})`;
const pair = { pair: true };
const list = (items, pad = "    ") => items.map(i => i.startsWith("//") ? pad + i : pad + i + ",").join("\n").replace(/,(\s*)$/, "$1");
const file = (name, title, color, body, extra = "") => fs.writeFileSync(path.join(out, name + ".part.txt"),
`partdown 3
part "${title}" {
  material "PLA"
  color "${color}"
  made by print
  or made by print(process: "SLS"), material "PA12"
${extra}
${body}

  // Every part shares one origin: the floor between the feet.
  frame seat = place(origin: [0, 0, 0], z: [0, 0, 1])
}
`);
let seed = 7; const rnd = (a, b) => { seed = (seed * 16807) % 2147483647; return a + (b - a) * (seed / 2147483647); };

// ---------------------------------------------------------------- body
const fingers = [], tips = [];
// left hand hangs with its palm to the leg: four long fingers and a thumb, all a little curled
[[-13.2, -5.0, 0.96], [-9.4, -1.8, 1.06], [-5.4, 1.2, 1.0], [-1.6, 4.6, 0.86]].forEach(([y, s, L], i) => {
  const k = 77 - (i === 0 ? 1.5 : i === 3 ? 2 : 0), x = 51.6;
  const a = [x, y - 4, k], b = [x + 2.6, y - 4 + s * 0.45, k - 17 * L], c = [x + 1.6, y - 4 + s * 0.85, k - 31 * L], e = [x - 3.4, y - 4 + s * 1.05, k - 43 * L];
  tips.push([c, e]);
  fingers.push(limb([a, b], [3.5, 2.6], { pair: true, blend: 1.4 }), ball(b, [3.5, 3.5, 3.9], { pair: true, blend: 1 }), limb([b, c], [3.0, 2.3], { pair: true, blend: 1 }),
    ball(c, [3.1, 3.1, 3.4], { pair: true, blend: 1 }), limb([c, [(c[0] + e[0]) / 2 + 0.7, (c[1] + e[1]) / 2, (c[2] + e[2]) / 2], e], [2.6, 2.0, 0.7], { pair: true, blend: 1 }));
});
const thumb = [limb([[49.5, -11, 87], [48, -18, 79], [46.6, -22.5, 70]], [4.6, 3.4, 2.9], { pair: true, blend: 2 }), ball([46.6, -22.5, 70], 3.4, { pair: true, blend: 1 }), limb([[46.6, -22.5, 70], [44.6, -24.5, 63], [42, -24.6, 57]], [2.8, 2.1, 0.7], { pair: true, blend: 1 })];
tips.push([[46.6, -22.5, 70], [42, -24.6, 57]]);
const toes = [[-4.4, 0.9], [-1.3, 1.05], [1.6, 1.0], [4.3, 0.85]].map(([x, L]) => [[21.6 + x * 1.35, -18 - 8 * L, 3], [21.8 + x * 1.6, -18 - 17 * L, 1.4]]);
const ribs = [];
for (let i = 0; i < 8; i++) { // from the spine round the side and down to the front
  const z = 203 - i * 6.1, w = [15, 18.5, 20, 20.5, 20, 19, 17, 14][i], f = [5, 5, 5, 5.5, 7, 9, 11.5, 13][i];
  ribs.push(limb([[3, 26, z + 5], [w * 0.75, 22, z + 3.5], [w + 4, 6, z - 0.5], [w * 0.9, -14, z - 5.5], [f, -22, z - 8 + (i > 4 ? (i - 4) * 2.2 : 0)]], [1.6, 2.6, 3.2, 3.0, 2.0], { pair: true, on_surface: 0.2, blend: 2 }));
}
const spine = [];
for (let i = 0; i < 12; i++) spine.push([0, 40, 146 + i * 6.4]);
const folds = [];
[[[27, -14, 207], [16, -20, 199], [6, -22, 188]], [[27, -14, 200], [17, -20, 190], [8, -22, 178]], [[12, -20, 160], [5, -20, 154], [0, -20, 152]], [[12, -20, 153], [5, -20, 147.5], [0, -20, 146]], [[13, -20, 146], [6, -20, 141.5], [0, -20, 140]]]
  .forEach(p => folds.push(limb(p, [0.9, 1.7, 1.1], { pair: true, on_surface: 0, blend: 1.4 })));

file("body", "Body", "#54342d", `  // Bones first: hips, sunken belly, rib cage, high shoulders and a neck that pushes the head forward.
  figure = sculpt([
${list([
  "// hips and belly",
  limb([[0, 7, 134], [0, 7, 141]], [[27, 18, 15], [26, 17, 13]]),
  ball([10, 0, 143], [9, 9, 10], { pair: true, blend: 4 }),
  limb([[0, 7, 142], [0, 8, 155], [0, 9, 168]], [[22, 14, 14], [16.5, 11, 14], [24, 17, 14]], { blend: 6 }),
  "// rib cage",
  limb([[0, 9, 170], [0, 9, 184], [0, 6, 199], [0, 3, 210]], [[28, 20, 15], [39, 26, 20], [40, 26, 18], [28, 18, 12]], { blend: 5 }),
  "// high, wide shoulders",
  limb([[7, 6, 209], [21, 5, 213], [33, 5, 214]], [[13, 13, 11], [11, 11, 9.5], [11, 11.5, 11]], { pair: true, blend: 6 }),
  ball([35, 4.5, 211], [12.5, 12.5, 15], { pair: true, blend: 4 }),
  "// neck and its cords",
  limb([[0, 6, 208], [0, 0, 220], [0, -7, 232], [0, -10, 242]], [13, 10.5, 10, 12], { blend: 7 }),
  limb([[4.5, -8, 211], [5.4, -9, 222], [8.6, -9, 238]], [2.6, 2.6, 3], { pair: true, blend: 2.5 }),
  limb([[0, -7, 214], [0, -11, 224], [0, -14, 233]], [4.6, 4.2, 4.4], { blend: 2.5 }),
  "// arms down past the knees",
  limb([[35, 4.5, 209], [41, 9, 182], [47, 13, 152]], [9, 6.8, 6.2], { pair: true, blend: 4 }),
  ball([40, 6.4, 188], [7.2, 8, 27], { pair: true, blend: 4 }),
  ball([47.4, 14.6, 149.5], [7.8, 8.4, 9.6], { pair: true, blend: 3 }),
  limb([[47.2, 12.6, 150], [50, 5.6, 122], [50.6, -3, 97]], [6.6, 6, 4.4], { pair: true, blend: 3 }),
  ball([49.4, 8.8, 135], [7.2, 7.8, 23], { pair: true, blend: 4 }),
  ball([50.8, -3.4, 95], [5.4, 7.4, 6.4], { pair: true, blend: 2 }),
  "// palms, fingers and thumbs",
  limb([[50.8, -4.4, 94], [51.2, -8, 86], [51.6, -11.4, 78]], [[4.6, 6.6, 6], [5, 11.4, 9], [4.4, 14.6, 6]], { pair: true, blend: 3 }),
  ...fingers, ...thumb,
  "// thin legs, knees a little bent",
  limb([[10.5, 6, 134], [15, 0, 105], [17.5, -5, 76]], [[12.5, 14, 14], [8.4, 9.4, 12], [7, 7.6, 9]], { pair: true, blend: 5 }),
  ball([17.6, -7.8, 75], [8, 6.6, 9.6], { pair: true, blend: 2.5 }),
  limb([[17.5, -4.4, 74], [18.6, 3, 45], [19, 7, 12]], [[7.4, 8, 9], [5.4, 6.4, 9], [4.6, 5.4, 7]], { pair: true, blend: 3 }),
  ball([18.4, 4.2, 56], [6.6, 7.8, 25], { pair: true, blend: 4 }),
  ball([21.4, 6.4, 11], [3.4, 5, 5.4], { pair: true, blend: 1.6 }),
  "// long feet",
  limb([[19, 10, 3.6], [19.8, -4, 5.4], [21.4, -17, 3]], [[7.4, 9, 8.6], [6.6, 9, 7.2], [11, 9, 5]], { pair: true, blend: 3 }),
  ...[[-4.4, 0.9, 3.6], [-1.3, 1.05, 3.0], [1.6, 1.0, 2.8], [4.3, 0.85, 2.7]].map(([x, L, d]) => limb([[21.4 + x, -18, 2.6], [21.6 + x * 1.35, -18 - 8 * L, 3.0], [21.8 + x * 1.6, -18 - 17 * L, 1.4]], [d, d * 0.92, 0.9], { pair: true, blend: 1.4 })),
  "// ribs, breastbone, collar bones and shoulder blades under the skin",
  `group([\n${list(ribs, "      ")}\n    ])`,
  limb([[0, -24, 205], [0, -24, 192], [0, -24, 180]], [3.4, 4.2, 2.6], { on_surface: 0, blend: 3 }),
  limb([[2.4, -20, 208], [14, -20, 210.5], [31, -14, 215]], [3.4, 2.8, 3.2], { pair: true, on_surface: 0.4, blend: 2 }),
  limb([[7, 30, 206], [11, 30, 197], [14, 30, 187]], [3.2, 5, 2.4], { pair: true, on_surface: 0.6, blend: 4 }),
  limb([[7, 30, 208], [18, 26, 211], [31, 18, 215]], [3, 3, 3], { pair: true, on_surface: 0.5, blend: 3 }),
  "// knobs of the spine",
  `ball(${PS(spine)}, d: ${P([4.6, 5, 4.6])}, toward: [0, -1, 0], blend: 2 mm)`,
  "// loose folds of skin",
  `group([\n${list(folds, "      ")}\n    ])`,
  "// uneven, wrinkled skin all over",
  raise(ball([0, 0, 140], [400, 400, 400]), 0.4, { rough: 4.5 }),
])}
  ], blend: 4 mm, detail: ${process.env.DETAIL || 1.1} mm)

  // Flat soles, so it stands on the floor.
  soles = cut(below: xy)`);

// ---------------------------------------------------------------- head

const Z = (v, d = 0) => `236 mm - drop * ${v}` + (d ? (d > 0 ? " + " : " - ") + n(Math.abs(d)) : ""); // a height between the upper gum and the chin
const both = half => [...half, ...half.slice(0, -1).reverse().map(([x, y, z]) => [-x, y, z])];
const twice = d => [...d, ...d.slice(0, -1).reverse()];
const gum = both([[10.4, -20, 237.4], [9.4, -28, 236.2], [5.4, -33.8, 235.6], [0, -35.6, 235.4]]);
const rim = both([[13, -14.5, "242 mm"], [12.6, -17.5, Z(0.22)], [11.4, -22.5, Z(0.58)], [9, -29, Z(0.88)], [5, -33.8, Z(0.98)], [0, -35.4, Z(1)]]);
file("head", "Head", "#cbbfa6", `  // A starved skull with pits for eyes, slits for a nose and a jaw that has come loose.
  skull = sculpt([
${list([
  "// skin stretched from the throat to the hanging jaw, open to the front",
  limb([[0, -32, Z(1.01)], [0, -26.5, Z(0.96)], [0, -20, Z(0.78)], [0, -15, Z(0.5)], [0, -12.6, Z(0.2)], [0, -12.6, Z(-0.08)]], [[12.5, 7, 6], [18.6, 10, 8], [22.4, 10, 14], [24.6, 9, 18], [26, 9, 18], [26, 10, 12]], { blend: 1 }),
  cut(limb([[0, -31.6, Z(0.93)], [0, -29, Z(0.84)], [0, -25, Z(0.68)], [0, -20.6, Z(0.44)], [0, -18.4, Z(0.16)]], [[9.4, 7, 7], [14.6, 11, 9], [18.6, 11.4, 15], [20.8, 10.6, 18], [21.8, 10, 15]]), { blend: 0.8 }),
  "// holes torn in that skin",
  cut(ball([12, -15.6, Z(0.42)], [8, 3.4, 11], pair), { blend: 0.8 }),
  cut(ball([11, -19.6, Z(0.7)], [8, 3, 7], pair), { blend: 0.8 }),
  "// the jaw bone round its edge, and the chin",
  limb(rim, twice([[3.4, 5, 5], [2.8, 4.4, 5], [3, 4, 4.6], [3.8, 4, 4.4], [4.8, 4.4, 4.6], [5.6, 4.6, 5]]), { blend: 1.6 }),
  ball([0, -35.4, Z(1.05)], [9.6, 5.4, 6], { blend: 3 }),
  "// skull and face",
  ball([0, -15.6, 256], [31, 35, 32], { blend: 1.5 }),
  limb([[0, -26, 251], [0, -28.4, 243.6], [0, -28, 238.6]], [[24.4, 17, 16], [21, 15.4, 12], [18.4, 14.6, 6.4]], { blend: 5 }),
  "// brow and cheek bones",
  limb([[12, -25.6, 257.8], [6.8, -30.8, 258.8], [0, -31.4, 257], [-6.8, -30.8, 258.8], [-12, -25.6, 257.8]], [2.2, 2.4, 1.8, 2.4, 2.2], { blend: 5 }),
  limb([[15, -13, 245.4], [13.6, -23.4, 244.6], [9.4, -30.6, 243]], [2.8, 4, 3], { pair: true, blend: 3 }),
  "// sunken temples and cheeks",
  raise(ball([16, -22, 254.6], [8, 13, 12], pair), -1.3, { blend: 4 }),
  raise(ball([12, -28.4, 239.6], [7, 9, 5.4], pair), -1.6, { blend: 3 }),
  "// upper gum",
  limb(gum, twice([2.8, 3, 3.2, 3.3]), { blend: 2.4 }),
  "// strands of cheek, stretched until they tore",
  limb([[10.4, -28, 238], [9.8, -28.4, Z(0.26)], [9.0, -29, Z(0.56)], [9.1, -29.4, Z(0.88)]], [[3, 3.2, 5], [1.0, 1.5, 2], [0.8, 1.2, 2], [2.6, 3, 4]], { pair: true, blend: 1.6 }),
  limb([[12, -23.4, 239.6], [11.8, -23.8, Z(0.2)], [11.2, -24, Z(0.42)], [11, -24, Z(0.62)]], [[3, 3.6, 5], [1, 1.9, 2], [1, 1.6, 2], [2.6, 3, 4]], { pair: true, blend: 1.6 }),
  "// eye pits and nose slits",
  cut(ball([6.5, -36.4, 250.9], [11.8, 21, 12.6], pair), { blend: 1.6 }),
  limb([[12.4, -24.6, 257], [13.3, -23.8, 251], [12.6, -25, 245.8]], [2.4, 2, 2.6], { pair: true, blend: 2 }),
  cut(limb([[0.9, -38, 246], [1.7, -38, 243.6], [2.1, -38, 241.4]], [[0.8, 8, 1.4], [1.5, 8.4, 2], [1.7, 8, 1.6]], pair), { blend: 0.6 }),
  "// big ears",
  `group([
      ball([0, 0, 0], d: [2.4 mm, 10.4 mm, 16 mm]),
      ball([0, 1.2 mm, 4.6 mm], d: [2.2 mm, 8.6 mm, 9 mm]),
      cut(ball([1.6 mm, -0.6 mm, 1 mm], d: [2.6 mm, 6.6 mm, 11 mm]), blend: 1 mm)
    ], at: [17.4 mm, -10.6 mm, 249.4 mm], turn: [-10 deg, 20 deg, 34 deg], pair: true, blend: 1.6 mm)`,
  "// scars and thin, uneven skin",
  raise(ball([0, -20, 230], [80, 80, 120]), 0.24, { rough: 2.4 }),
])}
  ], blend: 4 mm, detail: ${process.env.HDETAIL || 0.6} mm)`, `  param drop = 48 mm in 30..64 mm "How far the jaw hangs"\n`);

// ---------------------------------------------------------------- mouth, eyes, teeth, hair
file("mouth", "Throat", "#2b0c0c", `  // The dark inside of the mouth.
  throat = sculpt([
${list([
  limb([[0, -26.5, Z(0.91)], [0, -22.4, Z(0.72)], [0, -17.6, Z(0.46)], [0, -15.4, Z(0.16)], [0, -16, 238]], [[14.6, 7, 6], [19.4, 6, 14], [21.6, 5.4, 18], [22.4, 5.4, 16], [18, 10, 6]]),
])}
  ], blend: 3 mm, detail: 0.8 mm)`, `  use head = part("head.part")\n  let drop = head.drop\n`);

file("eyes", "Eyes", "#0a0909", `  // Black eyeballs, deep in their pits.
  eyeballs = sculpt([
${list([ball([6.5, -26.8, 250.9], [10.2, 8.4, 11.2], pair)])}
  ], detail: 0.5 mm)`);

const ring = (side, x) => `  sketch ring_${side} on xz(30.7 mm) { ring = circle(d: 2.5 mm, center: [${n(x)}, 250.6 mm]) - circle(d: 1.7 mm, center: [${n(x)}, 250.6 mm]) }
  ${side}_ring = extrude(ring_${side}, 0.8 mm)`;
file("rings", "Eye rings", "#ffffff", `  // A thin white ring that shines in each black eye.\n${ring("left", 6.5)}\n${ring("right", -6.5)}`);

const arch = (pts, k) => { // point at k in 0..1 along a row of points
  const f = k * (pts.length - 1), i = Math.min(pts.length - 2, Math.floor(f)), t = f - i; return pts[i].map((v, j) => v + (pts[i + 1][j] - v) * t); };
// a tooth starts wide like a human one and is then drawn out into a thread
const tooth = (p, z, dir, long, w) => { const lx = rnd(-0.9, 0.9), ly = rnd(-0.5, 0.9);
  return limb([[p[0], p[1] + 0.4, z(-1.2 * dir)], [p[0] * 0.985, p[1] + 0.1, z((0.8 + long * 0.22) * dir)], [p[0] * 0.97 + lx * 0.5, p[1] + 0.2, z((0.8 + long * 0.6) * dir)], [p[0] * 0.95 + lx, p[1] + 0.3 + ly, z((0.8 + long) * dir)]],
    [[w, 1.3, 1.5], [w * 0.92, 1.2, 1.5], [w * 0.5, 0.8, 1.2], [0.35, 0.35, 0.8]], { blend: 0.3 }); };
const upper = [], lower = [];
for (let i = 0; i < 13; i++) {
  const p = arch(gum, 0.07 + 0.86 * i / 12 + rnd(-0.012, 0.012)), mid = 1 - Math.abs(i - 6) / 6;
  upper.push(tooth(p, d => p[2] - 0.6 + d, -1, 4.5 + mid * 3 + rnd(0, 7.5), rnd(1.5, 2.5)));
}
const low = [[10.4, -24.8, 0.7], [8.8, -29.4, 0.9], [4.8, -33.8, 0.98], [0, -35.2, 1.0], [-4.8, -33.8, 0.98], [-8.8, -29.4, 0.9], [-10.4, -24.8, 0.7]];
for (let i = 0; i < 12; i++) {
  const p = arch(low, 0.05 + 0.9 * i / 11 + rnd(-0.012, 0.012)), mid = 1 - Math.abs(i - 5.5) / 5.5, h = Math.round(p[2] * 1000) / 1000;
  lower.push(tooth(p, d => Z(h, Math.round((d + 1.6) * 100) / 100), 1, 4 + mid * 3 + rnd(0, 7), rnd(1.5, 2.4)));
}
// threads of spit that still join the two rows
const threads = [[3.1, 0.6], [-2.2, -3.4], [-6.4, -6.9], [6.8, 7.2]].map(([a, b], i) => limb([[a, -34.2 + Math.abs(a) * 0.42, 233], [(a + b) / 2 + 0.7, -33.4 + Math.abs(a) * 0.4, Z(0.5, 1)], [b, -34.4 + Math.abs(b) * 0.42, Z(0.94)]], [0.75, 0.42, 0.75], { blend: 0.3 }));
file("teeth", "Teeth", "#ddd2b2", `  // Teeth stretched long and thin, no two alike.
  upper_row = sculpt([
${list(upper)}
  ], blend: 0.3 mm, detail: 0.3 mm)
  lower_row = sculpt([
${list(lower)}
  ], blend: 0.3 mm, detail: 0.3 mm)
  // Threads of spit between the two rows.
  spit = sculpt([
${list(threads)}
  ], blend: 0.3 mm, detail: 0.25 mm)`, `  use head = part("head.part")\n  let drop = head.drop\n`);

const hair = [], C = [0, -15.6, 256], R = [15.7, 17.7, 16.2];
for (let i = 0; i < 84; i++) { // combed down from the crown; the face stays free
  const a = (i / 84 - 0.5) * 2 * 2.75 + rnd(-0.12, 0.12), front = Math.abs(a) > 1.95, sx = Math.sin(a), sy = Math.cos(a);
  if (Math.abs(a) > 2.3) continue;
  const on = (t, k, w = 0) => [C[0] + R[0] * k * Math.sin(t) * Math.sin(a + w), C[1] + R[1] * k * Math.sin(t) * Math.cos(a + w), C[2] + R[2] * k * Math.cos(t)];
  const t0 = rnd(0.1, 0.75), w = rnd(-0.25, 0.25), fall = front ? rnd(1, 4) : rnd(10, 40), th = rnd(0.8, 1.25);
  const p = [on(t0, 0.99), on(Math.max(t0 + 0.25, 0.8), 1.03, w * 0.4), on(front ? 1.15 : 1.4, 1.05, w)], q = p[2];
  if (!front) { q[2] -= 2; p.push([q[0] + sx * rnd(0.2, 2.2), q[1] + sy * rnd(0.2, 2.2), q[2] - fall * 0.5]); p.push([q[0] + sx * rnd(-0.6, 3) + rnd(-1.6, 1.6), q[1] + sy * rnd(-0.6, 3) + rnd(-1.6, 1.6), q[2] - fall]); }
  else p.push([q[0] * 1.02 + rnd(-1, 1), q[1] - rnd(0, 1.2), q[2] - fall]);
  hair.push(limb(p, p.length === 5 ? [th * 0.8, th, th, th * 0.8, 0.5] : [th * 0.8, th, th * 0.8, 0.5]));
}
file("hair", "Hair", "#191210", `  // Thin dirty wisps, combed down from the crown.
  wisps = sculpt([
${list(hair)}
  ], blend: 0.3 mm, detail: 0.4 mm)`);

const parts = ["body", "head", "mouth", "eyes", "rings", "teeth", "hair"];
fs.writeFileSync(path.join(out, "main.asm.txt"), `partdown 3
assembly "Playground monster" {
  param drop = 48 mm in 30..64 mm "How far the jaw hangs"

${parts.map(p => `  use ${p} = part("${p}.part"${p === "head" ? ", drop: drop" : ""})`).join("\n")}

${parts.map(p => `  joint ${p}_on = fixed(world, ${p}.seat, same_way: true)`).join("\n")}
}
`);
fs.writeFileSync(path.join(out, "change.json"), JSON.stringify({ title: process.env.CHANGE || "First full shape", reason: "" }));
if (process.argv[3]) fs.writeFileSync(process.argv[3], JSON.stringify({ tips, toes, drop: 48 })); // for the painter
console.log("written", upper.length, "upper", lower.length, "lower", hair.length, "hair");
