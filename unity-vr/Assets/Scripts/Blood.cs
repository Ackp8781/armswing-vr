using UnityEngine;
using UnityEngine.Rendering;

// Blood that flies and lands, and small pieces of flesh. There is one of these in the playground, and everybody who bleeds uses it.
// Places are in map coordinates, speeds in m/s. Each drop is worked out once, when it starts: the shaders do the rest from the time (Drops.shader, Splat.shader).
public class Blood : MonoBehaviour
{
    public MeshFilter air, ground;                 // the drops, and the marks they leave
    public Transform[] bits;                       // loose flesh
    public MeshRenderer[] puddles;                 // the pools, each with a mesh of its own
    public Vector3[] lamps;                        // the nearest one shines in everything that is wet
    [System.NonSerialized] public System.Func<Vector3, float, bool> drinks; // something is at this place that takes the blood which comes there: how much, in square metres. See Goo.cs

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
            mesh.SetIndices(index, MeshTopology.Triangles, 0, false); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); on.sharedMesh = mesh; /* the tunnels are kilometres away from the playground */ look = on.GetComponent<Renderer>(); look.enabled = false;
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

    public const int MostDrops = 1200, MostMarks = 260; const float Stays = 95, BitStays = 30;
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
        pools = System.Array.ConvertAll(puddles, r => new Lake(r)); loose = new Bit[bits.Length]; block = new MaterialPropertyBlock(); foreach (var b in bits) b.gameObject.SetActive(false);
    }

    // Call it every frame, after everything that bleeds.
    public void Step(float dt, float t, Vector3 eye)
    {
        Ready(); now += dt;
        drops.Send(); marks.Send(); Spread(dt);
        bool flies = drops.until > now, lies = marks.until > now;
        if (drops.look.enabled != flies) drops.look.enabled = flies; if (marks.look.enabled != lies) marks.look.enabled = lies;
        if (flies || lies) { block.SetFloat(NowId, now); drops.look.SetPropertyBlock(block); marks.look.SetPropertyBlock(block); }
        Vector3 near = lamps[0]; foreach (var l in lamps) if ((l - eye).sqrMagnitude < (near - eye).sqrMagnitude) near = l;
        near = G.U(near); Shader.SetGlobalVector(OverId, new Vector4(near.x, near.y, near.z, Mood.LampPower(t)));
        for (int i = 0; i < loose.Length; i++) if (loose[i].left > 0) Tumble(i, dt);
    }

    public void Clear() { Ready(); drops.Clear(); marks.Clear(); foreach (var p in pools) p.Dry(); for (int i = 0; i < loose.Length; i++) { loose[i].left = 0; bits[i].gameObject.SetActive(false); } }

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
        Ready(); Landed++; if (drinks != null && drinks(at, size * size * 0.5f)) return; if (n.y > 0.5f && In(at, 0.1f)) return; // it falls into a pool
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

    // ---------------------------------------------------------------- pools

    // A pool lies on the ground as a net of Side x Side corners, and takes its bumps. How far it reaches, and its edge, is the same here and in Pool.shader: nothing else would tell who stands in it.
    public const float Widest = 1.9f, PoolStays = 240; const int Side = 21, Look = 90; const float Half = 2.15f, Cell = Half * 2 / (Side - 1);
    Lake[] pools; static int[] outwards;
    class Lake
    {
        public readonly Renderer look; readonly Mesh mesh; readonly Corner[] all = new Corner[Side * Side]; public readonly float[] high = new float[Side * Side]; // heights of the ground, or -99 where it does not go
        public Vector3 at; public float area, reach, seed, idle = 999; public int known;
        public bool Lies => idle < PoolStays;
        public Lake(Renderer r)
        {
            look = r; r.enabled = false; mesh = new Mesh { name = "pool", hideFlags = HideFlags.DontSave }; mesh.MarkDynamic(); mesh.SetVertexBufferParams(all.Length, Layout); mesh.SetVertexBufferData(all, 0, 0, all.Length, 0, Quiet);
            var tris = new int[(Side - 1) * (Side - 1) * 6]; int k = 0; for (int z = 0; z < Side - 1; z++) for (int x = 0; x < Side - 1; x++) { int i = z * Side + x; tris[k++] = i; tris[k++] = i + 1; tris[k++] = i + Side; tris[k++] = i + 1; tris[k++] = i + Side + 1; tris[k++] = i + Side; }
            mesh.SetIndices(tris, MeshTopology.Triangles, 0, false); r.GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        public void Begin(Vector3 at, float area, float seed)
        {
            this.at = at; this.area = area; this.seed = seed; reach = 0; idle = 0; known = 0; for (int i = 0; i < high.Length; i++) { high[i] = -99; all[i] = new Corner { at = G.U(at), way = Vector3.up }; }
            mesh.bounds = new Bounds(G.U(at), new Vector3(Half * 2, 1.2f, Half * 2)); look.enabled = true;
        }
        public void Dry() { idle = 999; area = reach = 0; look.enabled = false; }
        // Looks where the ground is, from the middle outwards, a few corners at a time.
        public void Learn()
        {
            if (known >= high.Length) return;
            for (int n = 0; n < Look && known < high.Length; n++)
            {
                int i = outwards[known++]; var off = new Vector2(i % Side * Cell - Half, i / Side * Cell - Half); Vector3 p = at + new Vector3(off.x, 0, off.y), up = Vector3.up; float y = at.y; bool there = false;
                if (Physics.Raycast(G.U(p + G.Up * 0.45f), Vector3.down, out var h, 0.9f, 1, QueryTriggerInteraction.Ignore)) { y = h.point.y; up = h.normal; there = up.y > 0.6f; }
                if (there) high[i] = y; all[i] = new Corner { at = G.U(new Vector3(p.x, y + 0.010f, p.z)), way = up, uv = off, when = new Vector4(there ? 1 : 0, 0, 0, 0) };
            }
            mesh.SetVertexBufferData(all, 0, 0, all.Length, 0, Quiet);
        }
        // How far it reaches in this direction.
        public float Edge(float x, float z) { float a = Mathf.Atan2(z, x); return reach * (0.84f + 0.075f * Mathf.Sin(a * 3 + seed * 40) + 0.05f * Mathf.Sin(a * 5 + seed * 90) + 0.035f * Mathf.Sin(a * 9 - seed * 70)); }
        public float High(float x, float z)
        {
            float u = Mathf.Clamp((x + Half) / Cell, 0, Side - 1.001f), v = Mathf.Clamp((z + Half) / Cell, 0, Side - 1.001f); int i = (int)u, j = (int)v, k = j * Side + i; u -= i; v -= j; float a = high[k], b = high[k + 1], c = high[k + Side], d = high[k + Side + 1];
            return Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)) < -50 ? -99 : Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
    }
    public int Pools { get { int n = 0; if (pools != null) foreach (var p in pools) if (p.Lies) n++; return n; } }
    public float Reach { get { float r = 0; if (pools != null) foreach (var p in pools) if (p.Lies) r = Mathf.Max(r, p.reach); return r; } }

    // More blood runs into the pool that is here: so many square metres of it. False when there is none.
    public bool Feed(Vector3 at, float more)
    {
        Ready(); if (drinks != null && drinks(at, more)) return true; Lake best = null; float near = 1e9f;
        foreach (var p in pools) if (p.Lies && Mathf.Abs(p.at.y - at.y) < 0.4f) { float d = new Vector2(at.x - p.at.x, at.z - p.at.z).magnitude; if (d < p.reach * 0.8f + 0.25f && d < near) { near = d; best = p; } }
        if (best == null) return false;
        best.area = Mathf.Min(best.area + more, Mathf.PI * Widest * Widest); best.idle = 0; return true;
    }
    // A new one. When there are too many, the one that was left alone for longest makes room.
    public void Pool(Vector3 at, float area)
    {
        Ready(); if (drinks != null && drinks(at, area)) return; var p = pools[0]; foreach (var q in pools) if (q.idle > p.idle) p = q;
        if (outwards == null) { outwards = new int[Side * Side]; var far = new float[Side * Side]; for (int i = 0; i < far.Length; i++) { outwards[i] = i; far[i] = new Vector2(i % Side - Side / 2, i / Side - Side / 2).sqrMagnitude; } System.Array.Sort(far, outwards); }
        p.Begin(at, area, Any(0, 1));
    }
    // One that somebody else tells of. If it is here already, it is at least as big.
    public void Pool(Vector3 at, float area, float idle)
    {
        Ready(); foreach (var p in pools) if (p.Lies && Vector3.Distance(p.at, at) < 0.6f) { p.area = Mathf.Max(p.area, area); return; }
        Pool(at, area); foreach (var p in pools) if (p.at == at && p.idle == 0) p.idle = idle;
    }
    // Number i of all of them, if it is there.
    public bool Tells(int i, out Vector3 at, out float area, out float idle) { at = default; area = idle = 0; if (pools == null || i >= pools.Length || !pools[i].Lies) return false; at = pools[i].at; area = pools[i].area; idle = pools[i].idle; return true; }
    void Spread(float dt)
    {
        foreach (var p in pools)
        {
            if (!p.Lies) { if (p.look.enabled) p.Dry(); continue; }
            if (drinks != null && drinks(p.at, Mathf.Min(p.area, dt * 0.5f))) { p.area -= dt * 0.5f; p.idle = Mathf.Min(p.idle, 30); if (p.area < 0.01f) { p.Dry(); continue; } }
            p.Learn(); p.idle += dt; p.reach = Mathf.Lerp(p.reach, Mathf.Sqrt(p.area / Mathf.PI), 1 - Mathf.Exp(-dt * 2.5f));
            p.look.GetPropertyBlock(block); block.SetVector(PoolId, new Vector4(p.reach, p.seed, G.Smooth(40, 150, p.idle), 1 - G.Smooth(PoolStays - 25, PoolStays, p.idle))); p.look.SetPropertyBlock(block); block.Clear();
        }
    }
    static readonly int PoolId = Shader.PropertyToID("_Pool");

    // Is there a pool within this distance?
    public bool Around(Vector3 at, float far) { if (pools != null) foreach (var p in pools) if (p.Lies && Mathf.Abs(p.at.y - at.y) < 2.5f && new Vector2(at.x - p.at.x, at.z - p.at.z).sqrMagnitude < (p.reach + far) * (p.reach + far)) return true; return false; }
    // Is this place in a pool, or less than so high above it?
    public bool In(Vector3 at, float above)
    {
        if (pools != null) foreach (var p in pools)
        {
            float x = at.x - p.at.x, z = at.z - p.at.z; if (!p.Lies || p.idle > PoolStays - 12 || x * x + z * z > p.reach * p.reach || Mathf.Sqrt(x * x + z * z) > p.Edge(x, z)) continue;
            float h = p.High(x, z); if (h > -50 && at.y - h < above && at.y - h > -0.25f) return true;
        }
        return false;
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
