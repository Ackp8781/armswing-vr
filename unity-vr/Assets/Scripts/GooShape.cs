using System;
using System.Collections.Generic;
using UnityEngine;

// The shapes that the black goo of the tunnels is made of (GooLook.cs): a skin that lies in every piece of the tunnels and is fine enough to swell and run, its eyes and its hands.
// They are made when the game starts and not saved, because the app is nearly as big as it may be. Places are in map coordinates round the middle of a cell, until they become a mesh.
public static class GooShape
{
    // A place on the skin. any: a number that is different for each.
    public struct Place { public Vector3 at, n; public float any; }
    public class Skin { public int shape; public Vector3[] at, normal; public int[] tris; public Place[] eyes, hands, points; }

    // ---------------------------------------------------------------- the room in a tunnel. The same numbers as in TunnelMaker.cs

    const float Grid = 0.2f, From = -4.1f, Under = -0.1f; const int Wide = 42, High = 18; // the cubes at the end of a cell reach into the next one, so both make the same edge
    static readonly Vector2[] Arch = { new(2, 1.65f), new(1.75f, 2.33f), new(1.4f, 2.68f), new(0.8f, 2.98f), new(0, Tunnels.Top) };
    static readonly Vector3[] Planes = Flat();
    static Vector3[] Flat() { var all = new Vector3[Arch.Length - 1]; for (int i = 0; i < all.Length; i++) { Vector2 u = (Arch[i + 1] - Arch[i]).normalized, n = new Vector2(-u.y, u.x); all[i] = new Vector3(n.x, n.y, -Vector2.Dot(n, Arch[i])); } return all; }

    static float Less(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k; return Mathf.Min(a, b) - h * h * k / 4; }
    static float More(float a, float b, float k) => -Less(-a, -b, k);

    // How far a place is from the walls and the ceiling of a tunnel, more than 0 inside. l: to the side
    static float Vault(float l, float y, float wide, float high)
    {
        l = Mathf.Abs(l) / wide; y = Tunnels.Ledge + (y - Tunnels.Ledge) / high; float d = Tunnels.Half - l; foreach (var p in Planes) d = Less(d, p.x * l + p.y * y + p.z, 0.35f); return d * Mathf.Min(wide, high);
    }
    // The same, a little narrower where two cells meet. It gets so slowly, or what swells there would get across itself.
    static float Section(float l, float y, float s) { float k = G.Smooth(2.5f, 3.75f, s); return Vault(l, y, 1 - 0.06f * k, 1 - 0.05f * k); }

    public static float Air(int shape, Vector3 p)
    {
        int open = shape == 32 ? 5 : shape == 33 ? 10 : shape; float x = p.x, y = p.y, z = p.z, all, wet = 9;
        if (shape >= 32) { float s = Mathf.Abs(shape == 32 ? z : x), l = shape == 32 ? x : z; all = Mathf.Max(Vault(l, y, Tunnels.Low / Tunnels.Half, 0.56f), Less(Section(l, y, s), s - 3, 0.9f)); wet = Mathf.Abs(l); }
        else
        {
            all = Less(Vault(x, y, 1, 1), Vault(z, y, 1, 1), 0.8f);
            for (int d = 0; d < 4; d++) { if ((open >> d & 1) == 0) continue; float s = d == 0 ? z : d == 1 ? x : d == 2 ? -z : -x, l = d % 2 == 0 ? x : z; all = More(all, Less(Section(l, y, s), s + 1.5f, 1.2f), 0.2f); wet = Mathf.Min(wet, Mathf.Max(Mathf.Abs(l), -s)); }
            // it lies thicker over the pipes
            if (open is 5 or 10) { float s = Mathf.Abs(open == 5 ? z : x), l = open == 5 ? x : -z, off = (y - 2.1f) / 0.32f; all -= 0.24f * Mathf.Exp(-off * off / 2) * G.Smooth(0.6f, 1.5f, l) * (1 - G.Smooth(2.4f, 3.7f, s)); }
        }
        return Less(all, y - Mathf.Lerp(0.15f, Tunnels.Ledge, G.Smooth(0, 1.1f, wet)), 0.7f); // it swims on the water, and has no step at its edge: what swells there would get across itself. In the corners it lies thick
    }
    static Vector3 Into(int shape, Vector3 p) { const float E = 0.04f; return new Vector3(Air(shape, p + G.Right * E) - Air(shape, p - G.Right * E), Air(shape, p + G.Up * E) - Air(shape, p - G.Up * E), Air(shape, p + G.Back * E) - Air(shape, p - G.Back * E)).normalized; }

    // ---------------------------------------------------------------- the skin in one cell

    // It does not touch anything of Unity but numbers, so it can work beside the game.
    public static Skin Make(int shape)
    {
        var air = new float[Wide * High * Wide]; int Id(int i, int j, int k) => (j * Wide + k) * Wide + i; Vector3 P(int i, int j, int k) => new Vector3(From + i * Grid, Under + j * Grid, From + k * Grid);
        for (int j = 0; j < High; j++) for (int k = 0; k < Wide; k++) for (int i = 0; i < Wide; i++) air[Id(i, j, k)] = Air(shape, P(i, j, k));
        // one corner in every cube that the surface goes through, in the middle of where it goes through
        var id = new int[air.Length]; var at = new List<Vector3>(); var c = new Vector3[8]; var v = new float[8];
        for (int j = 0; j + 1 < High; j++) for (int k = 0; k + 1 < Wide; k++) for (int i = 0; i + 1 < Wide; i++)
        {
            int inside = 0; for (int n = 0; n < 8; n++) { int a = i + (n & 1), b = j + (n >> 1 & 1), d = k + (n >> 2); v[n] = air[Id(a, b, d)]; c[n] = P(a, b, d); if (v[n] > 0) inside++; }
            id[Id(i, j, k)] = -1; if (inside is 0 or 8) continue; Vector3 sum = Vector3.zero; int many = 0;
            for (int n = 0; n < 8; n++) for (int b = 1; b < 8; b <<= 1) { int m = n | b; if (m == n || v[n] > 0 == v[m] > 0) continue; sum += Vector3.Lerp(c[n], c[m], v[n] / (v[n] - v[m])); many++; }
            id[Id(i, j, k)] = at.Count; at.Add(sum / many);
        }
        var normal = new List<Vector3>(); foreach (var p in at) normal.Add(Into(shape, p));
        var tris = new List<int>();
        void Quad(int a, int b, int d, int e)
        {
            if (a < 0 || b < 0 || d < 0 || e < 0) return; Vector3 n = Vector3.Cross(at[b] - at[a], at[d] - at[a]) + Vector3.Cross(at[d] - at[a], at[e] - at[a]); if (Vector3.Dot(n, normal[a] + normal[b] + normal[d] + normal[e]) > 0) (b, e) = (e, b); // mirrored in Unity
            if ((at[a] - at[d]).sqrMagnitude < (at[b] - at[e]).sqrMagnitude) tris.AddRange(new[] { a, b, d, a, d, e }); else tris.AddRange(new[] { a, b, e, b, d, e });
        }
        for (int j = 0; j + 1 < High; j++) for (int k = 0; k + 1 < Wide; k++) for (int i = 0; i + 1 < Wide; i++)
        {
            bool here = air[Id(i, j, k)] > 0;
            if (j > 0 && k > 0 && here != air[Id(i + 1, j, k)] > 0) Quad(id[Id(i, j - 1, k - 1)], id[Id(i, j, k - 1)], id[Id(i, j, k)], id[Id(i, j - 1, k)]);
            if (i > 0 && k > 0 && here != air[Id(i, j + 1, k)] > 0) Quad(id[Id(i - 1, j, k - 1)], id[Id(i, j, k - 1)], id[Id(i, j, k)], id[Id(i - 1, j, k)]);
            if (i > 0 && j > 0 && here != air[Id(i, j, k + 1)] > 0) Quad(id[Id(i - 1, j - 1, k)], id[Id(i, j - 1, k)], id[Id(i, j, k)], id[Id(i - 1, j, k)]);
        }
        // only what belongs to a triangle
        var used = new int[at.Count]; foreach (int t in tris) used[t] = 1; var skin = new Skin { shape = shape }; var p_ = new List<Vector3>(); var n_ = new List<Vector3>(); for (int i = 0; i < used.Length; i++) if (used[i] > 0) { used[i] = p_.Count; p_.Add(at[i]); n_.Add(normal[i]); }
        for (int i = 0; i < tris.Count; i++) tris[i] = used[tris[i]]; skin.at = p_.ToArray(); skin.normal = n_.ToArray(); skin.tris = tris.ToArray();

        // places for the eyes, for the hands, and any others
        var dice = new System.Random(900 + shape);
        Place[] Some(int most, float apart, Func<Vector3, Vector3, bool> fits)
        {
            var got = new List<Place>();
            for (int tries = 0; tries < 4000 && got.Count < most; tries++)
            {
                int i = dice.Next(p_.Count); Vector3 p = p_[i], n = n_[i]; if (!fits(p, n) || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 3.95f) continue;
                bool free = true; foreach (var g in got) free &= (g.at - p).sqrMagnitude > apart * apart; if (free) got.Add(new Place { at = p, n = n, any = (float)dice.NextDouble() });
            }
            return got.ToArray();
        }
        skin.eyes = Some(26, 0.42f, (p, n) => n.y < 0.5f && p.y > 0.55f); skin.hands = Some(16, 0.9f, (p, n) => true); skin.points = Some(170, 0.12f, (p, n) => true); return skin;
    }

    public static Mesh Mesh(Skin s)
    {
        var m = new Mesh { name = "goo_" + s.shape, hideFlags = HideFlags.DontSave }; m.SetVertices(Array.ConvertAll(s.at, G.U)); m.SetNormals(Array.ConvertAll(s.normal, G.U)); m.SetTriangles(s.tris, 0); m.bounds = new Bounds(new Vector3(0, 1.6f, 0), new Vector3(9, 4.2f, 9)); m.UploadMeshData(true); return m;
    }

    // ---------------------------------------------------------------- eyes and hands: many of them in one mesh. The shader puts each one in its place, see GooEye.shader and GooHand.shader

    class Made { public readonly List<Vector3> at = new List<Vector3>(); public readonly List<Vector4> a = new List<Vector4>(), b = new List<Vector4>(); public readonly List<int> tris = new List<int>(); }
    // A net of corners, so many along and so many round. closed: the last one joins the first
    static void Net(Made m, int rings, int sides, bool closed, Func<int, int, (Vector3, Vector4, Vector4)> f)
    {
        int first = m.at.Count; for (int r = 0; r < rings; r++) for (int s = 0; s < sides; s++) { var (p, a, b) = f(r, s); m.at.Add(p); m.a.Add(a); m.b.Add(b); }
        for (int r = 0; r + 1 < rings; r++) for (int s = 0; s < (closed ? sides : sides - 1); s++) { int a = first + r * sides + s, b = first + r * sides + (s + 1) % sides, c = a + sides, d = b + sides; m.tris.AddRange(new[] { a, c, b, b, c, d }); }
    }
    static Mesh Many(string name, Made one, int many)
    {
        var at = new List<Vector3>(); var a = new List<Vector4>(); var b = new List<Vector4>(); var tris = new List<int>();
        for (int i = 0; i < many; i++) { int first = at.Count; at.AddRange(one.at); b.AddRange(one.b); foreach (var x in one.a) a.Add(new Vector4(x.x, i, x.z, x.w)); foreach (int t in one.tris) tris.Add(first + t); }
        var m = new Mesh { name = name, hideFlags = HideFlags.DontSave }; if (at.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.SetVertices(at); m.SetUVs(0, a); m.SetUVs(1, b); m.SetTriangles(tris, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2e5f); m.UploadMeshData(true); return m;
    }

    // First of a corner: 0 the ball, 1 the upper lid, 2 the lower lid, 3 the goo round it. Third: how far out, in radii.
    public static Mesh Eyes(int many)
    {
        var m = new Made(); const int Round = 14;
        Net(m, 8, Round, true, (r, s) => { float a = s * 2 * Mathf.PI / Round, b = r / 7f * 1.95f; return (new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(b)), new Vector4(0, 0, 1, 0), default); });
        float[] back = { 0, 0.05f, 0.16f, 0.45f, 1 }, far = { 1.005f, 1.15f, 1.17f, 1.11f, 1.02f };
        for (int lid = 1; lid <= 2; lid++) { int kind = lid; Net(m, 5, 9, false, (r, s) => (new Vector3(s / 8f * Mathf.PI, back[r], kind == 1 ? 1 : -1), new Vector4(kind, 0, far[r], 0), default)); }
        Net(m, 6, Round, true, (r, s) => (new Vector3(s * 2 * Mathf.PI / Round, r / 5f, 0), new Vector4(3, 0, 1, 0), default)); return Many("goo_eyes", m, many);
    }

    // First of a corner: 0 the arm, 1 the palm, 2 a finger.
    // Arm: how far along it, which way round. Palm: a place. Finger: where it begins, how far along it; which way it points, how long, which way round, how thick.
    public static Mesh Hands(int many)
    {
        var m = new Made(); const int Round = 10;
        Net(m, 20, Round, true, (r, s) => (new Vector3(Mathf.Pow(r / 19f, 1.5f), s * 2 * Mathf.PI / Round, 0), new Vector4(0, 0, 0, 0), default));
        // the palm is round in front, so the fingers flow out of it
        float[] z = { -0.012f, 0.012f, 0.045f, 0.078f, 0.098f, 0.112f, 0.120f, 0.123f }, wide = { 0.026f, 0.031f, 0.046f, 0.053f, 0.051f, 0.042f, 0.027f, 0.002f }, high = { 0.021f, 0.021f, 0.021f, 0.0195f, 0.017f, 0.013f, 0.008f, 0.001f };
        Net(m, 8, 12, true, (r, s) =>
        {
            float a = s * 2 * Mathf.PI / 12, x = Mathf.Cos(a), y = Mathf.Sin(a); int b = Mathf.Max(0, r - 1), c = Mathf.Min(7, r + 1); float long_ = z[c] - z[b], w = (wide[c] - wide[b]) / long_, h = (high[c] - high[b]) / long_;
            return (new Vector3(x * wide[r], y * high[r], z[r]), new Vector4(1, 0, 0, 0), new Vector4(x * high[r], y * wide[r], r == 7 ? 1 : -(x * x * w * high[r] + y * y * h * wide[r]), 0));
        });
        foreach (var (x, from, way, length, thick) in new[] { (-0.030f, 0.066f, -0.20f, 0.188f, 0.0125f), (0.001f, 0.072f, 0.02f, 0.214f, 0.0130f), (0.031f, 0.064f, 0.26f, 0.178f, 0.0120f), (-0.014f, 0.006f, -1.02f, 0.155f, 0.0140f) }) // they begin deep in the palm, so nobody sees where
           
            Net(m, 10, 6, true, (r, s) =>
            {
                float f = Mathf.Pow(r / 9f, 1.25f), t = thick * Mathf.Lerp(1.05f, 0.55f, f) * (1 + 0.10f * Mathf.Exp(-f * f * 40) + 0.22f * Mathf.Exp(-Mathf.Pow((f - 0.45f) * 9, 2)) + 0.18f * Mathf.Exp(-Mathf.Pow((f - 0.73f) * 9, 2))); if (r == 9) t = 0.0008f;
                return (new Vector3(x, f, from), new Vector4(2, 0, s * 2 * Mathf.PI / 6, t), new Vector4(way, length, 0, 0));
            });
        return Many("goo_hands", m, many);
    }

    // Strands: how far along, and which way round. There are more rings where they come out of something.
    public static Mesh Strings(int many) { var m = new Made(); Net(m, 14, 4, true, (r, s) => (new Vector3(0.5f - 0.5f * Mathf.Cos(r / 13f * Mathf.PI), s * Mathf.PI / 2, 0), default, default)); return Many("goo_strings", m, many); }
}
