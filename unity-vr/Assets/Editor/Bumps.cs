using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Small bumps all over the ground, 0 to 22 cm high. The model has a flat ground at height 0; SceneMaker bends it with this.
// Bumps only ever go up, so nothing that stands on the ground can float.
// Everything here is in Unity space. After a change here run LightBake.Run too.
public static class Bumps
{
    // Things with a thin or flat floor stay on flat ground: middle in map coordinates, turn in degrees, half width, half depth.
    static readonly (float x, float z, float turn, float wide, float deep)[] Flat =
    {
        (-18, -5, 90, 7, 3.8f), (25, -46, 0, 7, 3.8f), (-10.5f, 10, 0, 7, 3.8f), (17, -5, 0, 5.6f, 5.6f), (-46, 40, 0, 5.6f, 5.6f), (8.8f, 21.2f, 0, 4.2f, 3), // mats
        (-46, 2, 0, 4.9f, 4.9f), (10, 8, 0, 3.2f, 3.2f), (-23, 17, 0, 4.7f, 4.7f),                                     // merry-go-round, spinner, sandbox
        (-46, -47, 35, 2, 1.6f), (-37, -50, -10, 2, 1.6f), (-50, -37, 70, 2, 1.6f),                                   // houses
        (24, -20, 0, 3.3f, 2.6f), (50, 26, 60, 1.7f, 2.6f),                                                          // pipes
    };
    static readonly List<Vector3> feet = new List<Vector3>();       // whoever stands still needs level ground too

    public static void Level(Vector3 spot) { feet.Clear(); feet.Add(spot); }

    static float At(float x, float z)
    {
        float high = 0.19f * Mathf.SmoothStep(0, 1, Mathf.PerlinNoise(x / 3.4f + 211.3f, z / 3.4f + 157.7f)) + 0.05f * Mathf.PerlinNoise(x / 2.1f + 97.1f, z / 2.1f + 331.9f);
        float away = 9;
        foreach (var f in Flat)
        {
            float a = f.turn * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a), dx = x - f.x, dz = -z - f.z;
            float u = Mathf.Max(0, Mathf.Abs(dx * c - dz * s) - f.wide), v = Mathf.Max(0, Mathf.Abs(dx * s + dz * c) - f.deep);
            away = Mathf.Min(away, Mathf.Sqrt(u * u + v * v) - 0.5f);
        }
        foreach (var p in feet) away = Mathf.Min(away, new Vector2(x - p.x, z - p.z).magnitude - 1.2f);
        return Mathf.Max(0, high * Mathf.SmoothStep(0, 1, away / 1.8f));
    }

    // Height of the ground as it is drawn, with its flat triangles of one metre.
    public static float Height(float x, float z)
    {
        float i = Mathf.Floor(x), j = Mathf.Floor(z), u = x - i, v = z - j, a = At(i, j), c = At(i + 1, j + 1);
        return u > v ? a + (At(i + 1, j) - a) * u + (c - At(i + 1, j)) * v : a + (c - At(i, j + 1)) * u + (At(i, j + 1) - a) * v;
    }

    // Lifts what lies on the ground: grass and hills.
    public static void Lift(Mesh mesh) { mesh.vertices = mesh.vertices.Select(p => p + Vector3.up * Height(p.x, p.z)).ToArray(); mesh.RecalculateBounds(); }

    // A finer ground with the colours of the old one.
    public static void Ground(Mesh mesh)
    {
        var p = mesh.vertices; var color = mesh.colors; var uv = mesh.uv; var light = new List<Vector4>(); mesh.GetUVs(1, light);
        var old = p.Select(v => Mathf.Round(v.x * 100) / 100).Distinct().OrderBy(v => v).ToArray(); int m = old.Length;
        if (m * m != p.Length) throw new System.Exception("the ground is not a square grid any more");
        var where = new int[m * m];
        for (int k = 0; k < p.Length; k++) where[System.Array.IndexOf(old, Mathf.Round(p[k].z * 100) / 100) * m + System.Array.IndexOf(old, Mathf.Round(p[k].x * 100) / 100)] = k;
        float tile = (uv[where[m - 1]].x - uv[where[0]].x) / (old[m - 1] - old[0]), tall = (uv[where[(m - 1) * m]].y - uv[where[0]].y) / (old[m - 1] - old[0]); Vector2 first = uv[where[0]];
        var line = old.Where(v => Mathf.Abs(v) > 60.5f).Concat(Enumerable.Range(-60, 121).Select(v => (float)v)).OrderBy(v => v).ToArray(); int n = line.Length;
        var at = new Vector3[n * n]; var c = new Color[n * n]; var t = new Vector2[n * n]; var l = new List<Vector4>(); var tris = new List<int>(); float steep = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = line[i], z = line[j]; int a = Mathf.Clamp(System.Array.FindLastIndex(old, v => v <= x + 0.001f), 0, m - 2), b = Mathf.Clamp(System.Array.FindLastIndex(old, v => v <= z + 0.001f), 0, m - 2), k = j * n + i;
                float u = (x - old[a]) / (old[a + 1] - old[a]), w = (z - old[b]) / (old[b + 1] - old[b]);
                int q = where[b * m + a], r = where[b * m + a + 1], s = where[(b + 1) * m + a], e = where[(b + 1) * m + a + 1];
                at[k] = new Vector3(x, At(x, z), z); t[k] = first + new Vector2((x - old[0]) * tile, (z - old[0]) * tall);
                c[k] = Color.LerpUnclamped(Color.LerpUnclamped(color[q], color[r], u), Color.LerpUnclamped(color[s], color[e], u), w);
                l.Add(Vector4.LerpUnclamped(Vector4.LerpUnclamped(light[q], light[r], u), Vector4.LerpUnclamped(light[s], light[e], u), w));
                if (i < n - 1 && j < n - 1) tris.AddRange(new[] { k, k + n, k + n + 1, k, k + n + 1, k + 1 });
            }
        mesh.Clear(); mesh.vertices = at; mesh.colors = c; mesh.uv = t; mesh.SetUVs(1, l); mesh.triangles = tris.ToArray(); mesh.RecalculateBounds();
        for (int k = 0; k < tris.Count; k += 3) steep = Mathf.Max(steep, Vector3.Angle(Vector3.up, Vector3.Cross(at[tris[k + 1]] - at[tris[k]], at[tris[k + 2]] - at[tris[k]])));
        Debug.Log($"[game] ground: {tris.Count / 3} triangles, highest bump {at.Max(v => v.y) * 100:F0} cm, average {at.Average(v => v.y) * 100:F0} cm, steepest {steep:F1} degrees");
    }

    // A square of light that lies on the bumps, for the Sprite shader.
    public static Mesh Drape(Vector3 middle, float size, float above)
    {
        int x0 = Mathf.FloorToInt(middle.x - size / 2), z0 = Mathf.FloorToInt(middle.z - size / 2), n = Mathf.CeilToInt(size) + 2;
        var at = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i, z = z0 + j; int k = at.Count; at.Add(new Vector3(x, At(x, z) + above, z)); uv.Add(new Vector2((x - middle.x) / size + 0.5f, (z - middle.z) / size + 0.5f));
                if (i < n - 1 && j < n - 1) tris.AddRange(new[] { k, k + n, k + n + 1, k, k + n + 1, k + 1 });
            }
        var mesh = new Mesh(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds(); return mesh;
    }

    // Takes the hills out of the solid shapes; the bent hills are solid themselves.
    public static void Without(Mesh solid, IEnumerable<Mesh> hills)
    {
        (int, int, int) Key(Vector3 v) => (Mathf.RoundToInt(v.x * 200), Mathf.RoundToInt(v.y * 200), Mathf.RoundToInt(v.z * 200));
        var gone = new HashSet<(int, int, int)>();
        foreach (var h in hills) foreach (var v in h.vertices) { var k = Key(v); for (int d = 0; d < 27; d++) gone.Add((k.Item1 + d % 3 - 1, k.Item2 + d / 3 % 3 - 1, k.Item3 + d / 9 - 1)); }
        var p = solid.vertices; var old = solid.triangles; var tris = new List<int>();
        for (int i = 0; i < old.Length; i += 3) if (!(gone.Contains(Key(p[old[i]])) && gone.Contains(Key(p[old[i + 1]])) && gone.Contains(Key(p[old[i + 2]])))) { tris.Add(old[i]); tris.Add(old[i + 1]); tris.Add(old[i + 2]); }
        solid.triangles = tris.ToArray(); Debug.Log($"[game] solid shapes: {(old.Length - tris.Count) / 3} hill triangles replaced");
    }
}
