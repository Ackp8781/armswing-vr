using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// Where the black goo in the tunnels is, and how it looks there. It is a ball, but measured along the tunnels: everything that is no further from its heart than it reaches is covered, round every corner and on every side.
// The same numbers are in Goo.hlsl, where the shape is made; here they are needed for its eyes and hands and for who touches it. What it does is in Goo.cs. Places are in map coordinates.
public class GooLook : MonoBehaviour
{
    public Material skin, eye, hand, line; public Tunnels tunnels;
    public const int Eyes = 36, Hands = 24, Blots = 8, Grabs = 8, Crawls = 5, Strands = 56; public const float Most = 16; // how far it can reach. Grabs and Crawls: so many of the hands hold somebody, and pull it along
    const float Cell = Tunnels.Cell;

    // The heart is always somewhere on the way from the middle of one cell to the next.
    public struct Heart
    {
        public Vector2Int at; public int way; public float off;
        public Vector2Int Next => at + Tunnels.Steps[way];
        public Heart Turned => new Heart { at = Next, way = (way + 2) % 4, off = Cell - off };
        public Vector3 Spot => Vector3.Lerp(Tunnels.Centre(at), Tunnels.Centre(Next), off / Cell) + new Vector3(0, 1.2f, 0);

        // Moves it along the tunnels towards another place, by so many metres. map is for this goal. Returns false when it is there, or can get no nearer.
        public bool Follow(in Heart goal, Map map, float by)
        {
            map.Learn(goal);
            for (int n = 0; n < 4; n++)
            {
                if (at == goal.Next && Next == goal.at) this = Turned;
                if (at == goal.at && way == goal.way && !Tunnels.IsHall(goal.Next)) { bool there = Mathf.Abs(off - goal.off) < 0.001f; off = Mathf.MoveTowards(off, goal.off, by); return !there; }
                float back = off + map.To(at), on = Cell - off + map.To(Next); if (Mathf.Min(back, on) > 5000) return false;
                if (off <= 0)
                {
                    // in the middle of a cell: which way?
                    float best = map.To(at); int go = -1; if (at == goal.at) go = goal.way; else if (at == goal.Next) go = (goal.way + 2) % 4;
                    else { int open = Tunnels.Open(at); for (int d = 0; d < 4; d++) { var c = at + Tunnels.Steps[d]; if ((open >> d & 1) != 0 && !Tunnels.IsHall(c) && map.To(c) < best) { best = map.To(c); go = d; } } }
                    if (go < 0 || Tunnels.IsHall(at + Tunnels.Steps[go])) return false; way = go; if (at == goal.at && way == goal.way || at == goal.Next && Next == goal.at) continue;
                }
                else if (back < on) this = Turned;
                float left = Cell - off; if (by < left) { off += by; return true; }
                by -= left; this = new Heart { at = Next, way = (way + 2) % 4, off = 0 };
            }
            return true;
        }
    }

    // How far the cells round a place are from it in metres, along the tunnels and not through a hall. cells: how far it looks.
    public class Map
    {
        readonly int cells; public readonly Dictionary<Vector2Int, int> one = new Dictionary<Vector2Int, int>(), two = new Dictionary<Vector2Int, int>(); readonly Queue<Vector2Int> line = new Queue<Vector2Int>(); Heart known = new Heart { at = new Vector2Int(99999, 0) }; float off;
        public Map(int cells) => this.cells = cells;
        void Flood(Dictionary<Vector2Int, int> into, Vector2Int from)
        {
            into.Clear(); line.Clear(); into[from] = 0; line.Enqueue(from);
            while (line.Count > 0) { var c = line.Dequeue(); int k = into[c], open = Tunnels.Open(c); if (k < cells) for (int d = 0; d < 4; d++) { var n = c + Tunnels.Steps[d]; if ((open >> d & 1) != 0 && !into.ContainsKey(n) && !Tunnels.IsHall(n)) { into[n] = k + 1; line.Enqueue(n); } } }
        }
        public void Learn(in Heart h) { off = h.off; if (known.at == h.at && known.way == h.way) return; known = h; Flood(one, h.at); Flood(two, h.Next); }
        public float To(Vector2Int c) => Mathf.Min(one.TryGetValue(c, out int a) ? a * Cell + off : 9999, two.TryGetValue(c, out int b) ? b * Cell + Cell - off : 9999);
    }
    [NonSerialized] public Heart heart; [NonSerialized] public float reach = -9, eaten, pace, rage; // pace: how fast it moves, rage: 0 to 1, its eyes are wide open
    [NonSerialized] public Vector3 prey; [NonSerialized] public float close; // what it closes round, and how much
    [NonSerialized] public int furry;              // so many of its hands have been somebody's
    public float clear; public Vector3 clearFrom, clearTo; // so far from this line its hands stay, all but those that hold somebody: there one has to see what they do, see GooKill.cs
    public readonly List<Vector3> heads = new List<Vector3>(); // what its eyes look at and its hands reach for
    public bool On => reach > 0;

    // ---------------------------------------------------------------- where it is

    public struct Cover { public Vector4 arms, here, core; } // as in Goo.hlsl
    readonly Map map = new Map(5);

    // From its heart to the middle of a cell, along the tunnels.
    public float To(Vector2Int c) { map.Learn(heart); return map.To(c); }
    Cover Of(Vector2Int c, float far)
    {
        var all = new Cover { core = new Vector4(far, reach, 0, Tunnels.IsLow(c) ? 0.6f : 1), here = Vector4.one * -999 }; int open = Tunnels.Open(c);
        for (int d = 0; d < 4; d++) { var n = c + Tunnels.Steps[d]; all.arms[d] = (open >> d & 1) == 0 ? 9999 : Tunnels.IsHall(n) ? 6000 : To(n); }
        if (c == heart.at) all.here[heart.way] = heart.off; else if (c == heart.Next) all.here[(heart.way + 2) % 4] = Cell - heart.off; return all;
    }
    static float Wave(int n) => n * 0.0030679616f;
    static float Sin(float x) => Mathf.Sin(x);
    static float Ragged(Vector3 p) => 0.45f * Sin(p.x * Wave(520) + 1.7f * Sin(p.z * Wave(390) + p.y * 1.1f)) + 0.45f * Sin(p.z * Wave(600) + 1.4f * Sin(p.x * Wave(450) - p.y * 1.7f))
        + 0.22f * Sin(p.y * 3.1f + p.x * Wave(900) + p.z * Wave(760)) + 0.14f * Sin(p.x * Wave(2100) + p.y * 5.3f) * Sin(p.z * Wave(1900) - p.y * 4.1f);
    static float Deep(in Cover c, Vector3 q, Vector3 p)
    {
        float x = Mathf.Abs(q.x), z = Mathf.Abs(q.z), m = Mathf.Max(x, z), far = c.core.x + Mathf.Lerp(new Vector2(x, z).magnitude, m, G.Smooth(1, 3.5f, m)), stop = 99;
        for (int d = 0; d < 4; d++)
        {
            float s = d == 0 ? q.z : d == 1 ? q.x : d == 2 ? -q.z : -q.x, off = Mathf.Max(0, (d % 2 == 0 ? x : z) - 1) * 3 * (1 - G.Smooth(1.5f, 3, s)), arm = c.arms[d];
            far = Mathf.Min(far, Mathf.Min(arm + 8 - s, Mathf.Abs(s - c.here[d])) + off); if (arm is >= 5000 and <= 8000) stop = Mathf.Min(stop, (3.6f - s) * 2);
        }
        return Mathf.Min(c.core.y - far + Ragged(p), stop);
    }
    float Swell(in Cover c, float e, Vector3 q, Vector3 p, Vector3 n, float t)
    {
        float grow = G.Smooth(0.2f, 3, e), m = Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.z)), h = 0.40f * (1 - Mathf.Exp(-Mathf.Max(0, e - 0.1f) * 0.35f));
        h += grow * (0.105f * Sin(p.x * Wave(750) + t * 0.5f + 1.3f * Sin(p.y * 1.9f - t * 0.31f)) * Sin(p.z * Wave(820) - t * 0.43f + 1.1f * Sin(p.x * Wave(400) + t * 0.2f) + p.y * 1.3f)
            + 0.045f * Sin(p.x * Wave(1800) - t * 0.9f + p.y * 3.7f) * Sin(p.z * Wave(1650) + t * 0.7f + p.y * 2.3f) + 0.030f * Sin(e * 1.5f + t * 2.4f));
        float drop = 0.5f + 0.5f * Sin(p.x * Wave(1500) + 1.2f * Sin(p.z * Wave(700) + t * 0.13f)) * Sin(p.z * Wave(1700) + 1.1f * Sin(p.x * Wave(600) - t * 0.11f)); drop *= drop; drop *= drop;
        h += grow * Mathf.Max(0, -n.y) * 0.34f * drop * drop * (0.8f + 0.2f * Sin(t * 0.8f + p.x * Wave(900)));
        h *= Mathf.Lerp(1, 0.55f, Mathf.Clamp01(n.y)) * Mathf.Lerp(c.core.w, 1, G.Smooth(2.6f, 3.6f, m));
        return -0.25f + 0.31f * G.Smooth(-0.35f, 0.25f, e) - 0.45f * (1 - G.Smooth(-0.9f, -0.3f, e)) + h;
    }
    Vector3 Closing(float e, Vector3 p) { Vector3 to = Local(prey) - p; float away = Mathf.Max(0.01f, to.magnitude); return to * (close * G.Smooth(0.2f, 3, e) * Mathf.Max(0, away - 0.6f) * (1 - G.Smooth(1.2f, 3.6f, away)) * 0.8f / away); }
    static Vector3 Local(Vector3 p) => new Vector3(p.x - Tunnels.Middle, p.y, p.z);

    // How deep in the goo a place is, in metres along the tunnels: less than 0 is how far it still is from there. -99: far away.
    public float At(Vector3 p) { if (!On) return -99; p = Tunnels.Close(p, Tunnels.Centre(heart.at)); var c = Tunnels.At(p); if (Tunnels.IsHall(c)) return -99; float far = To(c); return far > 999 ? -99 : Deep(Of(c, far), p - Tunnels.Centre(c), Local(p)); }
    // How much light a lamp still gives that hangs in it.
    public float Dims(Vector3 lamp) { float e = At(lamp); return e < 0 ? 1 : Mathf.Lerp(1, 0.10f, G.Smooth(0, 2.5f, e)); }

    // ---------------------------------------------------------------- its skin

    class Patch { public Vector2Int at; public GameObject it; public MeshFilter look; public Renderer draw; public GooShape.Skin skin; public Cover cover; public bool on; }
    readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>(); readonly Stack<Patch> spare = new Stack<Patch>(); readonly List<Vector2Int> gone = new List<Vector2Int>(); Material inner; Vector2Int inside; // the same skin for the cell you are in, where you may have your head in it
    static readonly GooShape.Skin[] made = new GooShape.Skin[Tunnels.Shapes]; static readonly Mesh[] meshes = new Mesh[Tunnels.Shapes]; static Task making;
    MaterialPropertyBlock block; static readonly int ArmsId = Shader.PropertyToID("_Arms"), HereId = Shader.PropertyToID("_Here"), CoreId = Shader.PropertyToID("_Core"), PreyId = Shader.PropertyToID("_Prey"), BlotId = Shader.PropertyToID("_Blot"), BlotsId = Shader.PropertyToID("_Blots"), EatenId = Shader.PropertyToID("_Eaten"), EyesId = Shader.PropertyToID("_Eyes"), HeadId = Shader.PropertyToID("_Head"), HandsId = Shader.PropertyToID("_Hands");
    public int Shown => patches.Count;

    // Makes all of its shapes beside the game, long before they are needed.
    public static void Prepare() => making ??= Task.Run(() => { for (int s = 1; s < Tunnels.Shapes; s++) if (s is < 16 or > 31 && Volatile.Read(ref made[s]) == null) Volatile.Write(ref made[s], GooShape.Make(s)); });
    static GooShape.Skin SkinOf(int shape) { var s = Volatile.Read(ref made[shape]); if (s == null) Volatile.Write(ref made[shape], s = GooShape.Make(shape)); return s; }
    static Mesh MeshOf(int shape) { if (meshes[shape] == null) meshes[shape] = GooShape.Mesh(SkinOf(shape)); return meshes[shape]; }
    // One of them in every frame goes to where it can be drawn.
    static void Upload() { for (int s = 1; s < Tunnels.Shapes; s++) if (meshes[s] == null && Volatile.Read(ref made[s]) != null) { MeshOf(s); return; } }

    Renderer Draw(string name, Mesh mesh, Material look, out MeshFilter f)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false); f = g.AddComponent<MeshFilter>(); f.sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = look;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; return r;
    }

    void Lay()
    {
        foreach (var p in patches.Values) p.on = false;
        if (inner == null) { inner = new Material(skin) { hideFlags = HideFlags.DontSave }; inner.SetFloat("_Cull", 0); }
        if (On) { map.Learn(heart); Put(map.one); Put(map.two); }
        gone.Clear(); foreach (var (c, p) in patches) if (!p.on) gone.Add(c); foreach (var c in gone) { var p = patches[c]; patches.Remove(c); p.it.SetActive(false); spare.Push(p); tunnels.Stain(c, null); }
        void Put(Dictionary<Vector2Int, int> cells)
        {
            foreach (var c in cells.Keys)
            {
                float far = To(c), front = reach - (far - 4) + 1.3f; if (front < -2 || patches.TryGetValue(c, out var p) && p.on || Tunnels.IsHall(c) || !tunnels.Seen(c)) continue;
                int shape = Tunnels.Shape(c);
                if (p == null)
                {
                    if (spare.Count > 0) p = spare.Pop(); else { p = new Patch(); p.draw = Draw("Goo", null, skin, out p.look); p.it = p.draw.gameObject; }
                    patches[c] = p; p.at = c; p.it.SetActive(true); p.it.transform.position = G.U(Tunnels.Centre(c)); p.look.sharedMesh = MeshOf(shape); p.skin = SkinOf(shape);
                }
                p.on = true; p.cover = Of(c, far); p.draw.enabled = front > 0; var look = c == inside ? inner : skin; if (p.draw.sharedMaterial != look) p.draw.sharedMaterial = look; block.Clear(); block.SetVector(ArmsId, p.cover.arms); block.SetVector(HereId, p.cover.here); block.SetVector(CoreId, p.cover.core); p.draw.SetPropertyBlock(block); tunnels.Stain(c, block);
            }
        }
    }

    // A place on its skin as it is now. Returns how deep it is there.
    float On_(Patch p, in GooShape.Place x, float t, out Vector3 at) { Vector3 map = Tunnels.Centre(p.at) + x.at, l = Local(map); float e = Deep(p.cover, x.at, l); at = map + x.n * Swell(p.cover, e, x.at, l, x.n, t) + Closing(e, l); return e; }

    // ---------------------------------------------------------------- every frame

    readonly System.Random dice = new System.Random(7); float Any(float a, float b) => a + (b - a) * (float)dice.NextDouble(); static float Part(float x) => x - Mathf.Floor(x);
    Renderer allEyes, allHands, allLines; bool fresh = true; float chooseIn;
    public event Action<Vector3> Slapped;          // one of its hands has come down here
    public event Action<Vector3> Blinked, Snatched; // one of its eyes shuts here, one of its hands grabs at somebody here and gets nothing

    public void Step(float dt, float t, Vector3 viewer)
    {
        block ??= new MaterialPropertyBlock(); Upload();
        if (allEyes == null) { allEyes = Draw("Goo eyes", GooShape.Eyes(Eyes), eye, out _); allHands = Draw("Goo hands", GooShape.Hands(Hands), hand, out _); allLines = Draw("Goo strands", GooShape.Strings(Strands), line, out _); return; } // that time they are all drawn once, while the picture is still black
        if (fresh) { fresh = false; allEyes.enabled = allHands.enabled = allLines.enabled = false; }
        if (!On && patches.Count == 0 && blink.Count == 0 && !allHands.enabled && !allLines.enabled) { Shader.SetGlobalFloat(EatenId, 0); return; }
        Shader.SetGlobalVector(PreyId, With(Local(prey), close)); Shader.SetGlobalVector(HeadId, With(G.U(viewer), 0.15f)); Shader.SetGlobalFloat(EatenId, eaten); inside = Tunnels.At(viewer); Lay(); Soak(dt);
        if ((chooseIn -= dt) <= 0) { chooseIn = 0.2f; Choose(viewer); }
        Look(dt, t); Reach(dt, t); Spin();
    }
    static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

    // ---- blood that runs into it
    readonly Vector4[] blots = new Vector4[Blots]; int lastBlot;
    public void Blot(Vector3 at, float much) { Vector3 u = G.U(at); for (int i = 0; i < Blots; i++) if (blots[i].w > 0.01f && ((Vector3)blots[i] - u).sqrMagnitude < 0.16f) { blots[i].w = Mathf.Min(1, blots[i].w + much); return; } blots[lastBlot = (lastBlot + 1) % Blots] = With(u, Mathf.Min(1, much)); }
    void Soak(float dt) { float all = 0; for (int i = 0; i < Blots; i++) { blots[i].w = Mathf.Max(0, blots[i].w - dt * 0.07f); all = Mathf.Max(all, blots[i].w); } Shader.SetGlobalFloat(BlotsId, all > 0.01f ? 1 : 0); if (all > 0) Shader.SetGlobalVectorArray(BlotId, blots); }

    // ---- which eyes and hands there are: the nearest ones that are deep enough in it
    class Eye { public Vector2Int cell; public int k; public bool want; public float any, grow, shut, blinkIn, dartIn; public Vector3 look, dart; }
    class Arm { public Vector2Int cell; public int k; public bool want; public float any, grow, curl, snatchIn, snatch; public Vector3 wrist, speed, way; public bool begun; }
    readonly List<Eye> blink = new List<Eye>(); readonly List<Arm> wave = new List<Arm>(); readonly List<(float far, Vector2Int cell, int k, float any)> can = new List<(float, Vector2Int, int, float)>();
    const int Waves = Hands - Grabs - Crawls;
    public int EyesOpen { get { int n = 0; foreach (var e in blink) if (e.grow > 0.5f) n++; return n; } } public int HandsOut => wave.Count;

    void Choose(Vector3 viewer)
    {
        foreach (var e in blink) e.want = false; foreach (var h in wave) h.want = false;
        for (int kind = 0; kind < 2; kind++)
        {
            can.Clear();
            foreach (var p in patches.Values)
            {
                if (!p.on) continue; var all = kind == 0 ? p.skin.eyes : p.skin.hands;
                for (int k = 0; k < all.Length; k++)
                {
                    Vector3 map = Tunnels.Centre(p.at) + all[k].at; float e = Deep(p.cover, all[k].at, Local(map)), any = all[k].any; if (e < (kind == 0 ? 0.9f + 3.4f * any * (1 - 0.5f * eaten) : 1.2f + 3.0f * any)) continue;
                    can.Add(((map - viewer).sqrMagnitude, p.at, k, any));
                }
            }
            can.Sort((a, b) => a.far.CompareTo(b.far)); int most = kind == 0 ? Eyes : Waves;
            for (int i = 0; i < Mathf.Min(can.Count, most - 2); i++)
            {
                var c = can[i];
                if (kind == 0) { var e = blink.Find(x => x.cell == c.cell && x.k == c.k); if (e == null && blink.Count < most) blink.Add(e = new Eye { cell = c.cell, k = c.k, any = c.any, blinkIn = Any(1, 5), grow = -Any(0, 0.8f) }); if (e != null) e.want = true; }
                else { var h = wave.Find(x => x.cell == c.cell && x.k == c.k); if (h == null && wave.Count < most) wave.Add(h = new Arm { cell = c.cell, k = c.k, any = c.any, grow = -Any(0, 0.6f), snatchIn = Any(0.5f, 3) }); if (h != null) h.want = true; }
            }
        }
    }

    Vector3? Nearest(Vector3 from, float most) { Vector3? best = null; most *= most; foreach (var h in heads) { float d = (h - from).sqrMagnitude; if (d < most) { most = d; best = h; } } return best; }

    readonly Vector4[] eyes = new Vector4[Eyes * 3], hands = new Vector4[Hands * 5];
    void Look(float dt, float t)
    {
        int n = 0;
        for (int i = 0; i < blink.Count; i++)
        {
            var e = blink[i]; e.grow = Mathf.MoveTowards(e.grow, e.want ? 1 : 0, dt * (e.want ? 1.1f : 3)); if (!patches.TryGetValue(e.cell, out var p) || !p.on || !e.want && e.grow <= 0) { blink.RemoveAt(i--); continue; }
            if (e.grow <= 0) continue;
            var x = p.skin.eyes[e.k]; On_(p, x, t, out var at); float own = Part(e.any * 13.7f), big = 0.030f + 0.075f * own * own * own + 0.02f * own, up = G.Smooth(0, 0.55f, e.grow);
            // they look at whoever is nearest, and never quite hold still
            if ((e.dartIn -= dt) <= 0) { e.dartIn = Any(0.25f, 1.8f); e.dart = new Vector3(Any(-1, 1), Any(-1, 1), Any(-1, 1)) * (dice.NextDouble() < 0.2 ? 0.7f : 0.10f); }
            Vector3 to = Nearest(at, 14) is Vector3 h ? (h - at).normalized : x.n; to = Vector3.RotateTowards(x.n, (to + e.dart).normalized, 1.0f, 0); e.look = e.look == Vector3.zero ? to : Vector3.Slerp(e.look, to, 1 - Mathf.Exp(-dt * 16)).normalized;
            if ((e.blinkIn -= dt) <= 0) { e.blinkIn = Any(1.2f, 6.5f) * (1 + rage); e.shut = 1; Blinked?.Invoke(at); }
            float lid = e.shut > 0 ? Mathf.Abs(e.shut * 2 - 1) : 1; e.shut = Mathf.Max(0, e.shut - dt / 0.2f); float open = lid * G.Smooth(0.55f, 1, e.grow) * Mathf.Lerp(0.62f + 0.25f * Sin(t * 0.6f + e.any * 40), 1, rage);
            eyes[n * 3] = With(G.U(at + x.n * (big * (0.25f - 1.5f * (1 - up)))), big); eyes[n * 3 + 1] = With(G.U(e.look), open); eyes[n * 3 + 2] = With(G.U(x.n), e.any); n++;
        }
        allEyes.enabled = n > 0; if (n == 0) return; for (; n < Eyes; n++) eyes[n * 3] = eyes[n * 3 + 1] = eyes[n * 3 + 2] = With(new Vector3(0, -500, 0), 0); block.Clear(); block.SetVectorArray(EyesId, eyes); allEyes.SetPropertyBlock(block);
    }

    // ---------------------------------------------------------------- its hands

    // One hand as it is now. root, n: where it comes out of the goo, thick: how wide it is there. side: 1 is a right hand, -1 a left one.
    public struct Hold { public bool on; public Vector3 root, n, wrist, way, right; public float thick, size, curl, tone, side; }
    public readonly Hold[] grabs = new Hold[Grabs]; // those that hold somebody, see Goo.cs
    class Crawl { public float age = 9; public Vector3 root, n, to, up, way; public bool slapped; public float any; } readonly Crawl[] crawls = { new Crawl(), new Crawl(), new Crawl(), new Crawl(), new Crawl() }; float crawlIn;

    public static Vector3 Across(Vector3 way, Vector3 up) { var r = Vector3.Cross(way, up); return r.sqrMagnitude > 1e-4f ? r.normalized : Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? G.Up : G.Right).normalized; }

    float Beside(Vector3 p) { Vector3 d = clearTo - clearFrom; return Vector3.Distance(p, clearFrom + d * Mathf.Clamp01(Vector3.Dot(p - clearFrom, d) / Mathf.Max(1e-5f, d.sqrMagnitude))); }
    void Reach(float dt, float t)
    {
        int n = 0; void Put(in Hold h)
        {
            if (n >= Hands) return; int i = n++ * 5; hands[i] = With(G.U(h.root), h.thick); hands[i + 1] = With(G.U(h.n), h.size); hands[i + 2] = With(G.U(h.wrist), h.curl); hands[i + 3] = With(G.U(h.way), h.tone); hands[i + 4] = With(G.U(h.right), h.side);
        }
        foreach (var g in grabs) if (g.on) Put(g);
        // some come out and feel for whoever is near
        for (int i = 0; i < wave.Count; i++)
        {
            var h = wave[i]; h.grow = Mathf.MoveTowards(h.grow, h.want ? 1 : 0, dt * (h.want ? 0.8f : 2.5f)); if (!patches.TryGetValue(h.cell, out var p) || !p.on || !h.want && h.grow <= 0) { wave.RemoveAt(i--); continue; }
            if (h.grow <= 0) continue;
            var x = p.skin.hands[h.k]; On_(p, x, t, out var root); root -= x.n * 0.14f; float own = Part(h.any * 9.1f), long_ = (0.42f + 0.80f * own) * G.Smooth(0, 1, h.grow) * Mathf.Lerp(Tunnels.IsLow(h.cell) ? 0.6f : 1, 1, G.Smooth(2.6f, 3.6f, Mathf.Max(Mathf.Abs(x.at.x), Mathf.Abs(x.at.z)))), a = h.any * 40;
            Vector3 side = Across(x.n, G.Right), over = Vector3.Cross(x.n, side), want, way; float curl;
            if (Nearest(root, 3.4f) is Vector3 head)
            {
                Vector3 to = head - new Vector3(0, 0.15f, 0) - root; float far = to.magnitude; to /= Mathf.Max(far, 0.01f); way = (to + x.n * 0.25f).normalized; want = root + (to + x.n * 0.55f).normalized * Mathf.Min(long_ * 1.25f, Mathf.Max(0.2f, far - 0.48f)) + (side * Sin(t * 2.1f + a) + over * Sin(t * 1.7f + a * 2)) * 0.07f;
                if ((h.snatchIn -= dt) <= 0) { h.snatchIn = Any(0.6f, 2.2f); h.snatch = 1; Snatched?.Invoke(h.wrist); } curl = h.snatch > 0.5f ? 0.9f : 0.10f + 0.10f * Sin(t * 3 + a);
            }
            else { way = (x.n + side * (0.7f * Sin(t * 0.55f + a)) + over * (0.7f * Sin(t * 0.43f + a * 1.7f))).normalized; want = root + (x.n + side * (0.45f * Sin(t * 0.62f + a * 1.3f)) + over * (0.45f * Sin(t * 0.48f + a * 2.1f))).normalized * (long_ * (0.88f + 0.12f * Sin(t * 0.9f + a))); curl = 0.34f + 0.26f * Sin(t * 0.8f + a * 3); }
            if (clear > 0) for (int k = 0; k < 9 && Beside(want) < clear; k++) want = Vector3.Lerp(want, root + x.n * 0.1f, 0.2f);
            h.snatch = Mathf.Max(0, h.snatch - dt * 1.4f); if (!h.begun) { h.begun = true; h.wrist = root; h.way = x.n; }
            for (float left = Mathf.Min(dt, 0.05f); left > 1e-4f; left -= 0.012f) { float s = Mathf.Min(left, 0.012f); h.speed += ((want - h.wrist) * 34 - h.speed * 8) * s; h.wrist += h.speed * s; }
            h.way = Vector3.Slerp(h.way, way, 1 - Mathf.Exp(-dt * 5)).normalized; h.curl = Mathf.Lerp(h.curl, curl, 1 - Mathf.Exp(-dt * 11));
            Put(new Hold { root = root, n = x.n, wrist = h.wrist, way = h.way, right = Across(h.way, (over * Mathf.Cos(a) + side * Mathf.Sin(a)).normalized), thick = 0.06f + 0.05f * own, size = (0.85f + 0.75f * Part(h.any * 5.3f)) * G.Smooth(0, 0.4f, h.grow), curl = h.curl, tone = i < furry ? 1 : 0, side = own > 0.5f ? 1 : -1 });
        }
        // and some pull it along: they reach out in front of it, come down, and it follows
        if (pace > 0.3f && On && (crawlIn -= dt) <= 0) { crawlIn = Any(0.16f, 0.45f) * Mathf.Lerp(3, 1, pace / 3); foreach (var c in crawls) if (c.age > 1.3f) { Begin(c); break; } }
        foreach (var c in crawls)
        {
            if (c.age > 1.3f) continue; c.age += dt; float k = G.Smooth(0, 0.26f, c.age), down = G.Smooth(0.16f, 0.27f, c.age), sink = G.Smooth(0.75f, 1.3f, c.age);
            if (!c.slapped && c.age > 0.26f) { c.slapped = true; Slapped?.Invoke(c.to); }
            Vector3 high = c.up * (0.03f + 0.42f * (1 - down) * Mathf.Sin(Mathf.Min(1, c.age / 0.24f) * Mathf.PI * 0.6f) - 0.25f * sink), wrist = Vector3.Lerp(c.root + c.n * 0.15f, c.to - c.way * 0.09f, k) + high;
            Put(new Hold { root = c.root, n = (c.n + c.way * 0.8f).normalized, wrist = wrist, way = (c.way + c.up * (0.5f * (1 - down) - 0.12f * down)).normalized, right = Across(c.way, c.up), thick = 0.07f, size = (1.1f + 0.5f * c.any) * G.Smooth(0, 0.12f, c.age), curl = Mathf.Lerp(0.05f, 0.30f, G.Smooth(0.27f, 0.6f, c.age)), side = c.any > 0.5f ? 1 : -1 });
        }
        allHands.enabled = n > 0; if (n == 0) return; for (; n < Hands; n++) for (int j = 0; j < 5; j++) hands[n * 5 + j] = With(new Vector3(0, -500, 0), 0); block.Clear(); block.SetVectorArray(HandsId, hands); allHands.SetPropertyBlock(block);
    }

    // A place just in front of it, on the side it goes to, and one in it from where a hand can get there.
    void Begin(Crawl c)
    {
        gone.Clear(); foreach (var (at, p) in patches) if (p.on && map.two.TryGetValue(at, out int b) && (!map.one.TryGetValue(at, out int a) || b < a)) gone.Add(at); if (gone.Count == 0) return;
        for (int tries = 0; tries < 24; tries++)
        {
            var p = patches[gone[dice.Next(gone.Count)]]; var x = p.skin.points[dice.Next(p.skin.points.Length)]; Vector3 to = Tunnels.Centre(p.at) + x.at; float e = Deep(p.cover, x.at, Local(to)); if (e is < -1.0f or > -0.3f || x.n.y < -0.3f && tries < 16) continue;
            float best = 1.9f; GooShape.Place? from = null; foreach (var y in p.skin.points) { float far = Vector3.Distance(y.at, x.at); if (far < best && far > 0.5f && Vector3.Dot(y.n, x.n) > 0.3f && Deep(p.cover, y.at, Local(Tunnels.Centre(p.at) + y.at)) is > 0.15f and < 1.3f) { best = far; from = y; } }
            if (from is not GooShape.Place f) continue;
            c.root = Tunnels.Centre(p.at) + f.at; c.n = f.n; c.to = to; c.up = x.n; c.way = to - c.root; c.way -= c.up * Vector3.Dot(c.way, c.up); c.way.Normalize(); c.age = 0; c.slapped = false; c.any = (float)dice.NextDouble(); return;
        }
    }

    // ---------------------------------------------------------------- the strands on which somebody hangs

    // One of them as it is now. from: where it comes out of the goo. sag: how far it hangs through, shiver: how far it trembles to each side, red: how much blood is on it. wall: it ends in the goo again.
    public struct Strand { public bool on, wall; public Vector3 from, to; public float thick, sag, shiver, red, any; }
    public readonly Strand[] strands = new Strand[Strands]; readonly Vector4[] lines = new Vector4[Strands * 3]; static readonly int StringsId = Shader.PropertyToID("_Strings"); // see GooKill.cs
    void Spin()
    {
        int n = 0; foreach (var s in strands) if (s.on) { int i = n++ * 3; lines[i] = With(G.U(s.from), s.thick); lines[i + 1] = With(G.U(s.to), s.sag); lines[i + 2] = new Vector4(s.shiver, s.red, s.wall ? 1 : 0, s.any); }
        if (allLines.enabled != n > 0) allLines.enabled = n > 0; if (n == 0) return; for (; n < Strands; n++) { lines[n * 3] = lines[n * 3 + 1] = With(new Vector3(0, -500, 0), 0); lines[n * 3 + 2] = Vector4.zero; } block.Clear(); block.SetVectorArray(StringsId, lines); allLines.SetPropertyBlock(block);
    }

    // At once, for when somebody is put somewhere else.
    public void Hide() { reach = -9; close = 0; for (int i = 0; i < Grabs; i++) grabs[i].on = false; for (int i = 0; i < Strands; i++) strands[i].on = false; foreach (var c in crawls) c.age = 9; blink.Clear(); wave.Clear(); if (block != null) Lay(); if (allEyes != null) allEyes.enabled = allHands.enabled = allLines.enabled = false; }
}
