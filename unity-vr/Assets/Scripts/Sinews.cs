using UnityEngine;

// What still holds an arm when its skin has split: strands of flesh, sinews and veins between the two torn ends. They get thin, and snap one after the other.
public class Sinews
{
    public const int Count = 11; const int Rings = 7, Sides = 4; const float Curls = 0.28f; // seconds until a snapped one is gone
    readonly Mesh mesh; readonly Vector3[] at = new Vector3[Count * Rings * Sides], normal = new Vector3[Count * Rings * Sides]; readonly float[] gone = new float[Count];
    readonly Vector2[] near = new Vector2[Count], far = new Vector2[Count]; readonly float[] thick = new float[Count], holds = new float[Count], sway = new float[Count];
    public readonly MeshRenderer look;
    public int Left { get; private set; }

    // wide: how far apart they grow, compared with an arm, and far: how much longer they hold.
    public Sinews(Transform on, Material flesh, int seed, float wide = 1, float far_ = 1)
    {
        var g = new GameObject("Sinews"); g.transform.SetParent(on, false); look = g.AddComponent<MeshRenderer>(); look.sharedMaterial = flesh; look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; look.receiveShadows = false;
        look.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; look.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        var r = new System.Random(seed); float Any(float a, float b) => a + (b - a) * (float)r.NextDouble();
        var colors = new Color32[at.Length]; var uv = new Vector2[at.Length]; var along = new Vector4[at.Length]; var tris = new int[Count * (Rings - 1) * Sides * 6]; int n = 0;
        Color flesh_ = new Color(0.55f, 0.09f, 0.07f), pale = new Color(0.80f, 0.62f, 0.47f), vein = new Color(0.24f, 0.05f, 0.10f), blood = new Color(0.33f, 0.02f, 0.02f);
        for (int k = 0; k < Count; k++)
        {
            float a = k * 2.39996f, q = Mathf.Sqrt((k + 0.5f) / Count) * 0.040f * wide; near[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * q; far[k] = near[k] + new Vector2(Any(-1, 1), Any(-1, 1)) * 0.012f;
            int kind = k % 3; thick[k] = kind == 0 ? Any(0.0055f, 0.0085f) : kind == 1 ? Any(0.0022f, 0.0036f) : Any(0.003f, 0.0045f); holds[k] = Any(0.035f, 0.13f) * far_; sway[k] = Any(0, 6);
            for (int i = 0; i < Rings; i++) for (int s = 0; s < Sides; s++)
            {
                int c = (k * Rings + i) * Sides + s; float z = i / (Rings - 1f), dirty = Mathf.Clamp01(0.25f + 0.5f * Mathf.PerlinNoise(k * 3.7f + z * 3, s * 0.4f) + 0.5f * Mathf.Abs(z - 0.5f));
                var x = Color.Lerp(kind == 0 ? flesh_ : kind == 1 ? pale : vein, blood, dirty); x.a = 0.9f; colors[c] = x; uv[c] = new Vector2(s * 0.12f + k * 0.31f, z * 0.8f); along[c] = new Vector4(0, 1, 0, 1);
                if (i < Rings - 1) { int d = (k * Rings + i) * Sides + (s + 1) % Sides; foreach (int j in new[] { c, c + Sides, d + Sides, c, d + Sides, d }) tris[n++] = j; }
            }
        }
        mesh = new Mesh { name = "sinews", hideFlags = HideFlags.DontSave }; mesh.MarkDynamic(); mesh.vertices = at; mesh.normals = normal; mesh.tangents = along; mesh.uv = uv; mesh.colors32 = colors; mesh.triangles = tris; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400);
        g.AddComponent<MeshFilter>().sharedMesh = mesh; Hide();
    }

    public void Hide() { look.enabled = false; for (int k = 0; k < Count; k++) gone[k] = 0; Left = Count; }

    // a, b: the two torn ends, in map coordinates. Their Y points out of the flesh of the body and into the arm. gap: how far they are apart. all: it is off, and nothing holds any more.
    // Returns how many snapped just now.
    public int Step(float dt, float t, Pose3 a, Pose3 b, float gap, bool all)
    {
        int snapped = 0, still = 0; bool seen = false;
        for (int k = 0; k < Count; k++)
        {
            if (gone[k] == 0 && (all || gap > holds[k])) { gone[k] = 0.001f; snapped++; } else if (gone[k] > 0) gone[k] += dt; if (gone[k] == 0) still++;
            float left = 1 - Mathf.Clamp01(gone[k] / Curls); seen |= left > 0;
            Vector3 p = a.Apply(new Vector3(near[k].x, -0.012f, near[k].y)), q = b.Apply(new Vector3(far[k].x, 0.012f, far[k].y)), way = q - p; float length = Mathf.Max(way.magnitude, 0.001f); way /= length;
            Vector3 u = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? G.Up : G.Right).normalized, v = Vector3.Cross(way, u); float thin = 1 / (1 + 11 * gap), slack = Mathf.Max(0, holds[k] - gap) * 0.35f;
            Vector3 hang = new Vector3(0, -slack, 0) + (u * Mathf.Sin(t * 17 + sway[k]) + v * Mathf.Cos(t * 13 + sway[k] * 2)) * (0.0035f * Mathf.Clamp01(gap * 20));
            for (int i = 0; i < Rings; i++)
            {
                float z = i / (Rings - 1f), m = 4 * z * (1 - z), wide = thick[k] * Mathf.Lerp(1.15f, thin, m); Vector3 mid = p + way * (length * z) + hang * m;
                if (gone[k] > 0)
                {
                    // both halves jump back to where they grow
                    bool low = i <= Rings / 2; float s = low ? z * 2 : (1 - z) * 2; if (i == Rings / 2) s = 1; Vector3 root = low ? p : q, out_ = low ? way : -way;
                    mid = root + out_ * (length * 0.5f * s * left * left) + (u * Mathf.Sin(s * 5 + sway[k]) - G.Up * s) * (0.022f * s * (1 - left)); wide *= Mathf.Min(1, left * 2) * (s > 0.98f ? 0.1f : 1);
                }
                for (int s = 0; s < Sides; s++) { float r = s * Mathf.PI * 2 / Sides; Vector3 o = u * Mathf.Cos(r) + v * Mathf.Sin(r); int c = (k * Rings + i) * Sides + s; at[c] = G.U(mid + o * wide); normal[c] = G.U(o); }
            }
        }
        Left = still; if (look.enabled != seen) look.enabled = seen;
        if (seen) { mesh.SetVertices(at); mesh.SetNormals(normal); }
        return snapped;
    }
}
