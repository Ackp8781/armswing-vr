using UnityEngine;
using UnityEngine.Rendering;

// Blood that flies and lands, and small pieces of flesh. There is one of these in the playground, and everybody who bleeds uses it.
// Places are in map coordinates, speeds in m/s. Each drop is worked out once, when it starts: the shaders do the rest from the time (Drops.shader, Splat.shader).
public class Blood : MonoBehaviour
{
    public MeshFilter air, ground;                 // the drops, and the marks they leave
    public Transform[] bits;                       // loose flesh
    public Vector3[] lamps;                        // the nearest one shines in everything that is wet

    struct Corner { public Vector3 at, way; public Vector2 uv; public Vector4 when; }
    static readonly VertexAttributeDescriptor[] Layout = { new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3), new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4) };
    const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

    // Many small shapes of the same kind in one mesh. The oldest one makes room for the newest, and only what is new goes to the graphics chip.
    class Ring
    {
        public readonly Corner[] all; readonly Mesh mesh; readonly int each, most; int next, fresh; public readonly Renderer look; public float until = -1;
        public Ring(MeshFilter on, string name, int most, int each, int[] tris)
        {
            this.most = most; this.each = each; all = new Corner[most * each]; var index = new int[most * tris.Length];
            for (int i = 0; i < most; i++) for (int k = 0; k < tris.Length; k++) index[i * tris.Length + k] = i * each + tris[k];
            mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave }; mesh.MarkDynamic(); mesh.SetVertexBufferParams(all.Length, Layout); mesh.SetVertexBufferData(all, 0, 0, all.Length, 0, Quiet);
            mesh.SetIndices(index, MeshTopology.Triangles, 0, false); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400); on.sharedMesh = mesh; look = on.GetComponent<Renderer>(); look.enabled = false;
        }
        public int Take(float stays) { int k = next; next = (next + 1) % most; fresh = Mathf.Min(fresh + 1, most); until = Mathf.Max(until, stays); return k * each; }
        public void Send()
        {
            if (fresh == 0) return;
            int from = (next - fresh + most) % most, one = Mathf.Min(fresh, most - from);
            mesh.SetVertexBufferData(all, from * each, from * each, one * each, 0, Quiet); if (fresh > one) mesh.SetVertexBufferData(all, 0, 0, (fresh - one) * each, 0, Quiet);
            fresh = 0;
        }
        public void Clear() { System.Array.Clear(all, 0, all.Length); mesh.SetVertexBufferData(all, 0, 0, all.Length, 0, Quiet); until = -1; fresh = 0; look.enabled = false; }
    }
    struct Bit { public Vector3 p, v, spin; public Quaternion q; public float left, size; public bool lies; }

    public const int MostDrops = 600, MostMarks = 110; const float Stays = 95, BitStays = 30;
    Ring drops, marks; Bit[] loose; int nextBit; float now; MaterialPropertyBlock block; readonly System.Random dice = new System.Random(77);
    static readonly int NowId = Shader.PropertyToID("_Now"), OverId = Shader.PropertyToID("_Over");
    public int Drops { get; private set; }         // for the checks: how many there have been
    public int Landed { get; private set; }

    float Any(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    Vector3 Ball() { for (; ; ) { var v = new Vector3(Any(-1, 1), Any(-1, 1), Any(-1, 1)); if (v.sqrMagnitude <= 1) return v; } }

    void Ready()
    {
        if (drops != null) return;
        drops = new Ring(air, "drops", MostDrops, 4, new[] { 0, 1, 2, 0, 2, 3 });
        marks = new Ring(ground, "marks", MostMarks, 9, new[] { 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 2, 3, 6, 7, 3, 7, 4, 4, 7, 8, 4, 8, 5 });
        loose = new Bit[bits.Length]; block = new MaterialPropertyBlock(); foreach (var b in bits) b.gameObject.SetActive(false);
    }

    // Call it every frame, after everything that bleeds.
    public void Step(float dt, float t, Vector3 eye)
    {
        Ready(); now += dt;
        drops.Send(); marks.Send();
        bool flies = drops.until > now, lies = marks.until > now;
        if (drops.look.enabled != flies) drops.look.enabled = flies; if (marks.look.enabled != lies) marks.look.enabled = lies;
        if (flies || lies) { block.SetFloat(NowId, now); drops.look.SetPropertyBlock(block); marks.look.SetPropertyBlock(block); }
        Vector3 near = lamps[0]; foreach (var l in lamps) if ((l - eye).sqrMagnitude < (near - eye).sqrMagnitude) near = l;
        near = G.U(near); Shader.SetGlobalVector(OverId, new Vector4(near.x, near.y, near.z, Mood.LampPower(t)));
        for (int i = 0; i < loose.Length; i++) if (loose[i].left > 0) Tumble(i, dt);
    }

    public void Clear() { Ready(); drops.Clear(); marks.Clear(); for (int i = 0; i < loose.Length; i++) { loose[i].left = 0; bits[i].gameObject.SetActive(false); } }

    void Drop(Vector3 at, Vector3 way, float when, float seconds, float size, float mist)
    {
        int k = drops.Take(when + seconds); Vector3 p = G.U(at), v = G.U(way); var w = new Vector4(when, seconds, size, mist); Drops++;
        for (int i = 0; i < 4; i++) drops.all[k + i] = new Corner { at = p, way = v, uv = new Vector2(i == 1 || i == 2 ? 1 : -1, i > 1 ? 1 : -1), when = w };
    }

    // Throws blood. way: how fast and where to, wide: how far single drops stray from that, size: radius of a drop in metres.
    // marks: that many of them are followed to where they land and leave something there. during: they start spread over so many seconds.
    public void Spray(Vector3 at, Vector3 way, float wide, int count, float size, int leave, float during = 0)
    {
        Ready(); float floor = World.FloorUnder(at + new Vector3(0, 0.05f, 0));
        for (int i = 0; i < count; i++)
        {
            Vector3 v = way * Any(0.55f, 1.25f) + Ball() * wide; float big = size * Any(0.5f, 1.5f), when = now + Any(0, during), seconds;
            if (i < leave && Lands(at, v, out var spot, out var n, out seconds)) Mark(spot, n, big * Any(5, 10), when - now + seconds, 0.12f, v - new Vector3(0, 9.8f * seconds, 0));
            else seconds = (v.y + Mathf.Sqrt(v.y * v.y + 19.6f * Mathf.Max(0, at.y - floor))) / 9.8f;
            Drop(at, v, when, Mathf.Clamp(seconds, 0.03f, 3), big, 0);
        }
    }
    public void Mist(Vector3 at, Vector3 way, int count, float size) { Ready(); for (int i = 0; i < count; i++) Drop(at, way * Any(0.4f, 1.2f) + Ball() * 0.7f, now, Any(0.7f, 1.2f), size * Any(0.7f, 1.3f), 1); }

    // Where a drop comes down, and after how many seconds.
    static bool Lands(Vector3 at, Vector3 v, out Vector3 spot, out Vector3 n, out float seconds)
    {
        const float Part = 0.13f; Vector3 from = at; spot = at; n = Vector3.up; seconds = 0;
        for (int k = 1; k <= 11; k++)
        {
            float t = k * Part; Vector3 to = at + v * t - new Vector3(0, 4.9f * t * t, 0);
            if (Physics.Linecast(G.U(from), G.U(to), out var h, 1, QueryTriggerInteraction.Ignore)) { spot = G.U(h.point); n = G.U(h.normal); seconds = t - Part + Part * h.distance / Mathf.Max(0.001f, Vector3.Distance(from, to)); return true; }
            from = to;
        }
        return false;
    }

    // Blood on a surface. n points out of it, size is its radius in metres, late: in how many seconds, grows: for how many seconds it spreads, along: the way it came, which makes it longer.
    public void Mark(Vector3 at, Vector3 n, float size, float late, float grows, Vector3 along = default)
    {
        Ready(); Landed++;
        Vector3 v = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? G.Up : G.Right).normalized, flat = along - n * Vector3.Dot(along, n); v = Quaternion.AngleAxis(Any(0, 360), n) * v; float stretch = 1;
        if (flat.magnitude > 0.4f) { v = flat.normalized; stretch = 1 + Mathf.Min(1.1f, flat.magnitude * 0.16f); }
        Vector3 u = Vector3.Cross(n, v); int k = marks.Take(now + late + Stays); var when = new Vector4(now + late, grows, Any(0, 1), size);
        for (int i = 0; i < 9; i++)
        {
            var c = new Vector2(i % 3 - 1, i / 3 - 1); Vector3 p = at + (u * c.x + v * (c.y * stretch)) * size;
            // a big one bends with the ground
            if (size > 0.14f && Physics.Raycast(G.U(p + n * 0.2f), G.U(-n), out var h, 0.4f, 1, QueryTriggerInteraction.Ignore)) p = G.U(h.point);
            marks.all[k + i] = new Corner { at = G.U(p + n * 0.007f), way = G.U(n), uv = c, when = when };
        }
    }

    // Pieces of flesh that fly off, fall down and lie there for a while.
    public void Throw(Vector3 at, Vector3 way, float wide, int count)
    {
        Ready();
        for (int i = 0; i < count; i++)
        {
            int k = nextBit; nextBit = (nextBit + 1) % bits.Length;
            loose[k] = new Bit { p = at, v = way * Any(0.4f, 1.1f) + Ball() * wide, spin = Ball() * 14, q = Quaternion.AngleAxis(Any(0, 360), Ball().normalized), left = BitStays + Any(0, 4), size = Any(0.7f, 1.2f) }; bits[k].gameObject.SetActive(true); Tumble(k, 0);
        }
    }

    void Tumble(int i, float dt)
    {
        ref var b = ref loose[i]; b.left -= dt;
        if (b.left <= 0) { bits[i].gameObject.SetActive(false); return; }
        if (!b.lies && dt > 0)
        {
            b.v.y -= 9.8f * dt; Vector3 to = b.p + b.v * dt;
            if (Physics.Linecast(G.U(b.p), G.U(to) - Vector3.up * 0.012f, out var h, 1, QueryTriggerInteraction.Ignore))
            {
                Vector3 n = G.U(h.normal), spot = G.U(h.point); float hard = -Vector3.Dot(b.v, n);
                if (hard > 1.2f) { Mark(spot, n, Any(0.05f, 0.10f), 0, 0.15f, b.v); Sounds.Play("wet", spot, Mathf.Min(0.35f, hard * 0.07f), 1.5f, 1); }
                b.v = (b.v + n * hard) * 0.45f + n * (hard * 0.18f); b.spin *= 0.5f; to = spot + n * 0.014f;
                if (hard < 0.9f && n.y > 0.5f) b.lies = true;
            }
            b.p = to; if (b.spin.sqrMagnitude > 0.01f) b.q = Quaternion.AngleAxis(b.spin.magnitude * dt * Mathf.Rad2Deg, b.spin.normalized) * b.q;
            if (b.p.y < -1) b.left = 0.01f;
        }
        G.Place(bits[i], b.p, b.q); bits[i].localScale = Vector3.one * (b.size * Mathf.Clamp01(b.left));
    }
}
