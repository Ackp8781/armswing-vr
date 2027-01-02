using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Builds the pieces that the endless tunnels are laid out of (Tunnels.cs): one for each way a cell can be open, the halls with the basin, and the low ones. All of them end in the same arch, so they fit together.
// Made in map coordinates round the middle of the cell. The alpha of a corner says what it is made of: 0 stone, 1 brick.
public static class TunnelMaker
{
    const float H = Tunnels.Half, Edge = Tunnels.Cell / 2, L = Tunnels.Ledge, C = 0.8f, Rib = 3.75f, Tall = 3.9f; // C: half the width of the water. Rib: where the arch at the end begins. Tall: how high the walls of a hall are
    // One side of a tunnel, from the ledge to the middle of the ceiling: how far from the middle, how high
    static readonly Vector2[] Side = { new(H, L), new(H, 1.1f), new(H, 1.65f), new(1.75f, 2.33f), new(1.4f, 2.68f), new(0.8f, 2.98f), new(0, Tunnels.Top) };

    static List<Vector3> at; static List<Vector2> uv; static List<Color> paint; static List<int> tris;
    static void Clear() { at = new(); uv = new(); paint = new(); tris = new(); }
    static Mesh Made(string name)
    {
        var m = new Mesh { name = name }; m.SetVertices(at); m.SetUVs(0, uv); m.SetColors(paint); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
    static float Arch(float l) { l = Mathf.Abs(l); for (int i = 3; i < Side.Length; i++) if (l >= Side[i].x) return Mathf.Lerp(Side[i].y, Side[i - 1].y, Mathf.InverseLerp(Side[i].x, Side[i - 1].x, l)); return Side[^1].y; }

    // Old walls are not quite straight. The same place always moves by the same, so nothing tears; what has to fit to the next cell stays.
    static Vector3 Worn(Vector3 p)
    {
        if (p.y < L + 0.1f || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > Edge - 0.3f) return p; float a = Mathf.Sin(Mathf.Round(p.x * 50) * 1.7f + Mathf.Round(p.y * 50) * 2.9f + Mathf.Round(p.z * 50) * 4.3f) * 437.58f; a -= Mathf.Floor(a);
        return p + new Vector3(a - 0.5f, (a * 7.3f) % 1 - 0.5f, (a * 3.7f) % 1 - 0.5f) * 0.07f;
    }
    // Light does not get into the corners: along the foot of the walls and up in the arch it is darker.
    static float Shade(Vector3 p) => p.y < 0.05f ? 0.5f : Mathf.Lerp(0.62f, 1, Mathf.Clamp01((p.y - L) * 1.6f + (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 1.2f ? 0.5f : 0))) * Mathf.Lerp(1, 0.72f, Mathf.InverseLerp(1.8f, 4.9f, p.y));

    // Four corners round a flat piece; to: a place on the side it can be seen from. u, v: which directions of it the picture follows.
    static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 to, bool brick, Func<Vector3, Vector2> map, Color? tint = null)
    {
        a = Worn(a); b = Worn(b); c = Worn(c); d = Worn(d); Vector3 n = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a); if (n.magnitude < 1e-5f) return; if (Vector3.Dot(n, to - (a + b + c + d) / 4) < 0) (b, d) = (d, b);
        int k = at.Count; foreach (var p in new[] { a, b, c, d }) { at.Add(G.U(p)); uv.Add(map(p)); var t = (tint ?? Color.white) * Shade(p); t.a = brick ? 1 : 0; paint.Add(t); }
        // mirrored into Unity, so the corners go round the other way. Unity shows what goes round clockwise
        void Tri(int x, int y, int z) { if (Vector3.Cross(at[k + y] - at[k + x], at[k + z] - at[k + x]).sqrMagnitude > 1e-9f) tris.AddRange(new[] { k + x, k + z, k + y }); }
        Tri(0, 1, 2); Tri(0, 2, 3);
    }
    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z) / 1.5f;

    // ---- a tunnel in one of the four directions. way: its direction; s: how far from the middle of the cell, l: to the side
    static Vector3 P(Vector3 way, float s, float l, float y) => way * s + new Vector3(way.z, 0, -way.x) * l + Vector3.up * y;
    static Vector2 Shrunk(int i, float wide, float high) => new Vector2(Side[i].x * wide, L + (Side[i].y - L) * high);

    static void Walls(Vector3 way, float from, float to, float wide = 1, float high = 1)
    {
        foreach (int side in new[] { 1, -1 })
        {
            float v = 0;
            for (int i = 0; i + 1 < Side.Length; i++)
            {
                Vector2 a = Shrunk(i, wide, high), b = Shrunk(i + 1, wide, high); float v0 = v, y0 = a.y; v += Vector2.Distance(a, b); Vector3 inside = P(way, (from + to) / 2, 0, 1.3f);
                Vector2 Map(Vector3 p) { float s = Vector3.Dot(p, way), y = p.y - y0; return new Vector2(s, L + v0 + (b.y > a.y + 0.3f ? y : Mathf.Abs(Vector3.Dot(p, new Vector3(way.z, 0, -way.x)) * side - a.x))) / 1.5f; }
                Quad(P(way, from, a.x * side, a.y), P(way, to, a.x * side, a.y), P(way, to, b.x * side, b.y), P(way, from, b.x * side, b.y), inside, i > 0, Map);
            }
        }
    }
    // The step where a tunnel gets narrower. open: a place on the wide side.
    static void Ring(Vector3 way, float s, float wide, float high, float from)
    {
        foreach (int side in new[] { 1, -1 }) for (int i = 0; i + 1 < Side.Length; i++)
        {
            Vector2 a = Shrunk(i, 1, 1), b = Shrunk(i + 1, 1, 1), c = Shrunk(i + 1, wide, high), d = Shrunk(i, wide, high);
            Quad(P(way, s, a.x * side, a.y), P(way, s, b.x * side, b.y), P(way, s, c.x * side, c.y), P(way, s, d.x * side, d.y), P(way, from, 0, 1), i > 0, p => new Vector2(Vector3.Dot(p, new Vector3(way.z, 0, -way.x)), p.y) / 1.5f);
        }
    }
    static void Arm(Vector3 way, float from) { Walls(way, from, Rib); Ring(way, Rib, 0.94f, 0.95f, 0); Walls(way, Rib, Edge, 0.94f, 0.95f); }

    // ---- the ground: ledges with the water between them. lines: where it changes; wet: is this spot under water?
    static void Ground(float[] lines, Func<float, float, bool> there, Func<float, float, bool> wet)
    {
        float High(int i, int j) => wet((lines[i] + lines[i + 1]) / 2, (lines[j] + lines[j + 1]) / 2) ? 0 : L; bool Is(int i, int j) => i >= 0 && j >= 0 && i + 1 < lines.Length && j + 1 < lines.Length && there((lines[i] + lines[i + 1]) / 2, (lines[j] + lines[j + 1]) / 2);
        for (int j = 0; j + 1 < lines.Length; j++) for (int i = 0; i + 1 < lines.Length; i++)
        {
            if (!Is(i, j)) continue; float x0 = lines[i], x1 = lines[i + 1], z0 = lines[j], z1 = lines[j + 1], y = High(i, j); Vector3 mid = new Vector3((x0 + x1) / 2, 3, (z0 + z1) / 2);
            Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), mid, false, Flat);
            if (Is(i + 1, j) && High(i + 1, j) != y) Quad(new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x1, L, z1), new Vector3(x1, L, z0), new Vector3(y == 0 ? x0 : lines[i + 2], 0.15f, mid.z), false, p => new Vector2(p.z, p.y) / 1.5f);
            if (Is(i, j + 1) && High(i, j + 1) != y) Quad(new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, L, z1), new Vector3(x0, L, z1), new Vector3(mid.x, 0.15f, y == 0 ? z0 : lines[j + 2]), false, p => new Vector2(p.x, p.y) / 1.5f);
        }
    }
    static readonly Vector3[] Ways = { new(0, 0, 1), new(1, 0, 0), new(0, 0, -1), new(-1, 0, 0) };
    static bool Has(int open, int d) => (open >> d & 1) != 0;
    static bool Way(int open, bool z, float sign) => Has(open, z ? sign > 0 ? 0 : 2 : sign > 0 ? 1 : 3);
    static bool Wet(int open, float x, float z) => Mathf.Abs(x) < C && Mathf.Abs(z) < C || Mathf.Abs(x) < C && Way(open, true, z) && Mathf.Abs(z) >= C || Mathf.Abs(z) < C && Way(open, false, x) && Mathf.Abs(x) >= C;

    // ---- where tunnels meet
    static void Cross(int open)
    {
        var l = new[] { -H, -1.75f, -1.4f, -0.8f, 0, 0.8f, 1.4f, 1.75f, H };
        float High(float x, float z, float sx, float sz) { bool a = Way(open, true, sz), b = Way(open, false, sx); return a && b ? Mathf.Max(Arch(x), Arch(z)) : a ? Arch(x) : b ? Arch(z) : Arch(Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))); }
        for (int j = 0; j + 1 < l.Length; j++) for (int i = 0; i + 1 < l.Length; i++)
        {
            float mx = (l[i] + l[i + 1]) / 2, mz = (l[j] + l[j + 1]) / 2; Vector3 V(int a, int b) => new Vector3(l[a], High(l[a], l[b], mx, mz), l[b]);
            bool along = Way(open, true, mz) && (!Way(open, false, mx) || Arch(mx) > Arch(mz)) || !Way(open, false, mx) && Mathf.Abs(mx) > Mathf.Abs(mz); // which tunnel this part of the ceiling belongs to
            Quad(V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1), new Vector3(0, 1, 0), true, p => (along ? new Vector2(p.z, 4 - Mathf.Abs(p.x)) : new Vector2(p.x, 4 - Mathf.Abs(p.z))) / 1.5f);
        }
        for (int d = 0; d < 4; d++) { if (Has(open, d)) { Arm(Ways[d], H); continue; } for (int i = 0; i + 1 < l.Length; i++) for (int k = 0; k < 2; k++) { var w = Ways[d]; float y0 = Side[k].y, y1 = Side[k + 1].y; Quad(P(w, H, l[i], y0), P(w, H, l[i + 1], y0), P(w, H, l[i + 1], y1), P(w, H, l[i], y1), new Vector3(0, 1, 0), k > 0, p => new Vector2(Vector3.Dot(p, new Vector3(w.z, 0, -w.x)), p.y) / 1.5f); } }
        Ground(new[] { -Edge, -H, -C, C, H, Edge }, (x, z) => Mathf.Abs(x) < H && Mathf.Abs(z) < H || Mathf.Abs(x) < H && Way(open, true, z) && Mathf.Abs(z) > H || Mathf.Abs(z) < H && Way(open, false, x) && Mathf.Abs(x) > H, (x, z) => Wet(open, x, z));
        // pipes along a straight tunnel. They can be held
        if (open is Tunnels.North + Tunnels.South or Tunnels.East + Tunnels.West) { var w = Ways[open == Tunnels.North + Tunnels.South ? 0 : 1]; Pipe(w, 1.80f, 2.02f, 0.10f); Pipe(w, 1.68f, 2.26f, 0.06f); }
    }
    static void Pipe(Vector3 way, float l, float y, float r)
    {
        const int N = 6; Vector3 mid = P(way, 0, l, y); for (int i = 0; i < N; i++) { Vector3 O(float s, int k) { float a = k * 2 * Mathf.PI / N; return P(way, s, l + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); } float b = (i + 0.5f) * 2 * Mathf.PI / N; Plain(O(-Edge, i), O(Edge, i), O(Edge, i + 1), O(-Edge, i + 1), P(way, 0, l + Mathf.Cos(b) * 9, y + Mathf.Sin(b) * 9), new Color(0.80f, 0.50f, 0.34f), p => new Vector2(Vector3.Dot(p, way), (p.y + Vector3.Dot(p, new Vector3(way.z, 0, -way.x))) * 1.5f) / 1.5f); }
    }
    static void Plain(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 to, Color tint, Func<Vector3, Vector2> map) { int k = at.Count; Quad(a, b, c, d, to, false, map, tint); for (int i = k; i < at.Count; i++) { var back = G.U(at[i]); foreach (var p in new[] { a, b, c, d }) if (Vector3.Distance(p, back) < 0.08f) { at[i] = G.U(p); break; } } } // straight, not worn

    // ---- a hall: higher, and in the middle of it the basin
    static void Room(int open)
    {
        const float R = Tunnels.Hall; var l = new[] { -R, -H, -1.75f, -1.4f, -0.8f, 0, 0.8f, 1.4f, 1.75f, H, R };
        for (int d = 0; d < 4; d++)
        {
            var w = Ways[d]; bool gate = Has(open, d); Vector3 inside = new Vector3(0, 1, 0); Vector2 Map(Vector3 p) => new Vector2(Vector3.Dot(p, new Vector3(w.z, 0, -w.x)), p.y) / 1.5f;
            for (int i = 0; i + 1 < l.Length; i++)
            {
                bool hole = gate && Mathf.Abs(l[i] + l[i + 1]) / 2 < H; float a = hole ? Arch(l[i]) : L, b = hole ? Arch(l[i + 1]) : L;
                if (!hole) { Quad(P(w, R, l[i], L), P(w, R, l[i + 1], L), P(w, R, l[i + 1], 1.1f), P(w, R, l[i], 1.1f), inside, false, Map); a = b = 1.1f; }
                Quad(P(w, R, l[i], a), P(w, R, l[i + 1], b), P(w, R, l[i + 1], Tall), P(w, R, l[i], Tall), inside, true, Map);
                Quad(P(w, R, l[i], Tall), P(w, R, l[i + 1], Tall), P(w, 0, 0, Tunnels.HallTop), P(w, 0, 0, Tunnels.HallTop), inside, true, p => new Vector2(Vector3.Dot(p, new Vector3(w.z, 0, -w.x)), Vector3.Dot(p, w)) / 1.5f);
            }
            if (gate) Arm(w, R);
        }
        Ground(new[] { -Edge, -R, -H, -C, C, H, R, Edge }, (x, z) => Mathf.Abs(x) < R && Mathf.Abs(z) < R || Mathf.Abs(x) < H && Way(open, true, z) && Mathf.Abs(z) > R || Mathf.Abs(z) < H && Way(open, false, x) && Mathf.Abs(x) > R, (x, z) => Wet(open, x, z));
        const float I = Tunnels.Basin, O = I + 0.3f, T = Tunnels.Rim; for (int i = 0; i < 8; i++)
        {
            Vector3 D(int k, float r, float y) { float a = (k + 0.5f) * Mathf.PI / 4; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); } Vector3 mid = D(i, 1, 0) + D(i + 1, 1, 0); var pale = new Color(0.85f, 0.95f, 0.88f); Vector2 Map(Vector3 p) => new Vector2(i + Vector3.Dot(p, (D(i + 1, 1, 0) - D(i, 1, 0)).normalized), p.y + new Vector2(p.x, p.z).magnitude) / 1.5f;
            Plain(D(i, O, 0), D(i + 1, O, 0), D(i + 1, O, T), D(i, O, T), mid * 9, pale, Map); Plain(D(i, I, T), D(i + 1, I, T), D(i + 1, O, T), D(i, O, T), mid + Vector3.up * 9, pale, Map); Plain(D(i, I, 0), D(i + 1, I, 0), D(i + 1, I, T), D(i, I, T), Vector3.zero, pale * 0.5f, Map);
        }
    }

    static void LowOne(int open)
    {
        Vector3 w = Ways[open == Tunnels.North + Tunnels.South ? 0 : 1]; const float S = 3, Wide = Tunnels.Low / H, High = 0.56f; Walls(w, -S, S, Wide, High);
        foreach (int e in new[] { 1, -1 }) { Ring(w * e, S, Wide, High, 9); Walls(w * e, S, Rib); Ring(w * e, Rib, 0.94f, 0.95f, 0); Walls(w * e, Rib, Edge, 0.94f, 0.95f); }
        Ground(new[] { -Edge, -H, -C, C, H, Edge }, (x, z) => w.z > 0 ? Mathf.Abs(x) < H : Mathf.Abs(z) < H, (x, z) => w.z > 0 ? Mathf.Abs(x) < C : Mathf.Abs(z) < C);
    }

    static Mesh Water(int open, bool hall)
    {
        Clear(); const float Y = 0.11f; void Sheet(float x0, float x1, float z0, float z1) => Quad(new(x0, Y, z0), new(x1, Y, z0), new(x1, Y, z1), new(x0, Y, z1), new((x0 + x1) / 2, 3, (z0 + z1) / 2), false, Flat);
        Sheet(-C, C, -C, C); if (Has(open, 0)) Sheet(-C, C, C, Edge); if (Has(open, 2)) Sheet(-C, C, -Edge, -C); if (Has(open, 1)) Sheet(C, Edge, -C, C); if (Has(open, 3)) Sheet(-Edge, -C, -C, C);
        if (hall) for (int i = 0; i < 8; i += 2) { Vector3 D(int k) { float a = (k + 0.5f) * Mathf.PI / 4; return new Vector3(Mathf.Cos(a) * Tunnels.Basin, 0.72f, Mathf.Sin(a) * Tunnels.Basin); } int k = at.Count; Quad(new(0, 0.72f, 0), D(i), D(i + 1), D(i + 2), new(0, 9, 0), false, Flat); for (; k < at.Count; k++) at[k] = new Vector3(at[k].x, 0.72f, at[k].z); }
        return Made("tunnel_water_" + (hall ? 16 + open : open));
    }

    public static void Build(out Mesh[] shapes, out Mesh[] waters)
    {
        shapes = new Mesh[Tunnels.Shapes]; waters = new Mesh[Tunnels.Shapes];
        for (int s = 1; s < Tunnels.Shapes; s++)
        {
            int open = s < 16 ? s : s < 32 ? s - 16 : s == 32 ? 5 : 10; bool hall = s is >= 16 and < 32; if (hall && open is not (7 or 11 or 13 or 14 or 15)) continue;
            Clear(); if (hall) Room(open); else if (s >= 32) LowOne(open); else Cross(open); shapes[s] = Made("tunnel_" + s); waters[s] = Water(open, hall);
        }
    }

    // A small cage with a bulb in it, hanging from its top.
    public static Mesh Lamp()
    {
        Clear(); void Box(float w, float y0, float y1, bool lit) { Vector3[] c = { new(-w, 0, -w), new(w, 0, -w), new(w, 0, w), new(-w, 0, w) }; for (int i = 0; i < 4; i++) { Vector3 a = c[i], b = c[(i + 1) % 4], u = Vector3.up; Flatly(a + u * y0, b + u * y0, b + u * y1, a + u * y1, (a + b) * 9, lit); } Flatly(c[0] + Vector3.up * y0, c[1] + Vector3.up * y0, c[2] + Vector3.up * y0, c[3] + Vector3.up * y0, Vector3.down * 9, lit); }
        void Flatly(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 to, bool lit) { int k = at.Count; Plain(a, b, c, d, to, Color.white, Flat); var v = new[] { a, b, c, d }; for (; k < at.Count; k++) paint[k] = lit ? new Color(1, 1, 1, 1) : new Color(0.12f, 0.10f, 0.09f, 0); }
        Box(0.02f, -0.22f, 0.1f, false); Box(0.16f, -0.28f, -0.2f, false); Box(0.085f, -0.44f, -0.28f, true); return Made("tunnel_lamp");
    }
}
