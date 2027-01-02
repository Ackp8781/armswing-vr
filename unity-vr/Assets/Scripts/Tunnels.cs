using System;
using System.Collections.Generic;
using UnityEngine;

// The second level: sewers without an end, brick above and stone below, with black water in the middle. Whoever gets through the mouth of the clown ends up here.
// They lie in the same world as the playground, but far away from it, so a place alone tells which level somebody is in. Every headset works out the same tunnels from the numbers of a cell, and only the cells near somebody are really there.
// After two kilometres in any direction the tunnels repeat, and whoever gets that far is put back by as much without noticing: so nobody ever comes to an end.
// The only way out is a hall with a basin of black water. The monsters of the playground never come here: the hunter, what is inside somebody, and the mimic stay there. Down here lives the goo, see Goo.cs, and it gets everywhere but into the halls. Places are in map coordinates.
public class Tunnels : MonoBehaviour
{
    public const float Middle = 3000, Cell = 8, Half = 2, Ledge = 0.3f, Hall = 3.3f, Top = 3.1f, HallTop = 4.9f, Basin = 1.1f, Rim = 0.85f, Low = 1.2f; // in metres. Half: half the width of a tunnel. Low: the same where it is low
    public const int Round = 256, Sees = 6, Near = 5, Others = 4; // cells: until it repeats, how far it is drawn along the tunnels, and how much is there round you and round somebody else
    public const int North = 1, East = 2, South = 4, West = 8; // open sides. North is +z, east is +x

    public Mesh[] shapes, waters;                  // by what Shape says
    public Material wall, water, bulb; public Mesh lamp;
    public Renderer[] outside;                     // what is always round you in the playground: the sky, the fog
    public Mood mood; public Camera cam;
    static readonly Color Dusk = new Color(0.030f, 0.042f, 0.060f); // what is behind everything in the playground

    // ---------------------------------------------------------------- what the tunnels are like, anywhere

    public static bool In(Vector3 p) => p.x > 1000;
    static int Wrap(int i) => ((i + Round / 2) % Round + Round) % Round - Round / 2;
    public static Vector2Int At(Vector3 p) => new Vector2Int(Mathf.RoundToInt((p.x - Middle) / Cell), Mathf.RoundToInt(p.z / Cell));
    public static Vector3 Centre(Vector2Int c) => new Vector3(Middle + c.x * Cell, 0, c.y * Cell);
    // The same place again, in that copy of the tunnels which is nearest to another place.
    public static Vector3 Close(Vector3 p, Vector3 to) { const float All = Round * Cell; p.x -= Mathf.Round((p.x - to.x) / All) * All; p.z -= Mathf.Round((p.z - to.z) / All) * All; return p; }
    public static Vector2Int Close(Vector2Int c, Vector2Int to) { c.x -= Mathf.RoundToInt((c.x - to.x) / (float)Round) * Round; c.y -= Mathf.RoundToInt((c.y - to.y) / (float)Round) * Round; return c; }
    public static Vector2Int Wrap(Vector2Int c) => new Vector2Int(Wrap(c.x), Wrap(c.y));

    static uint Dice(int i, int j, uint what)
    {
        uint h = (uint)(Wrap(i) + Round) * 73856093u ^ (uint)(Wrap(j) + Round) * 19349663u ^ what * 83492791u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; return h ^ h >> 16;
    }
    // From every cell a tunnel leads north or east, so there is always a way on. Neighbours mostly agree which, and that makes long tunnels. Some more are open besides.
    static bool Leads(int i, int j, bool north)
    {
        bool up = Dice(Wrap(i) >> 2, Wrap(j) >> 2, 1) % 2 == 0; if (Dice(i, j, 2) % 100 < 34) up = !up;
        return up == north || Dice(i, j, north ? 3u : 4u) % 100 < 24;
    }
    public static int Open(Vector2Int c) => (Leads(c.x, c.y, true) ? North : 0) | (Leads(c.x, c.y, false) ? East : 0) | (Leads(c.x, c.y - 1, true) ? South : 0) | (Leads(c.x - 1, c.y, false) ? West : 0);
    static int Ways(int open) => (open & 1) + (open >> 1 & 1) + (open >> 2 & 1) + (open >> 3);
    public static bool IsHall(Vector2Int c) => Dice(c.x, c.y, 5) % 31 == 0 && Ways(Open(c)) >= 3;
    public static bool IsLow(Vector2Int c) => Dice(c.x, c.y, 6) % 5 == 0 && Open(c) is North + South or East + West;
    // Which of the shapes a cell has: 1 to 15 by its open sides, 16 and more for the halls, 32 and 33 for the low ones.
    public static int Shape(Vector2Int c) { int o = Open(c); return IsHall(c) ? 16 + o : IsLow(c) ? o == North + South ? 32 : 33 : o; }
    public const int Shapes = 34;
    // 0: no lamp, 1: it burns, 2: it is failing, 3: the cold one of a hall
    public static int LampOf(Vector2Int c) { if (IsHall(c)) return 3; if (IsLow(c)) return 0; uint d = Dice(c.x, c.y, 7) % 100; return d < 13 ? 1 : d < 25 ? 2 : 0; }
    public static readonly Vector2Int[] Steps = { new(0, 1), new(1, 0), new(0, -1), new(-1, 0) };

    // Is this place inside a tunnel, and this far from its walls? Only as seen from above.
    public static bool Inside(Vector3 p, float from = 0)
    {
        if (p.y < -0.5f || p.y > HallTop) return false;
        var c = At(p); Vector3 at = p - Centre(c); int open = Open(c); float x = Mathf.Abs(at.x), z = Mathf.Abs(at.z);
        bool up = (open & (at.z > 0 ? North : South)) != 0, along = (open & (at.x > 0 ? East : West)) != 0;
        if (IsLow(c)) { bool tall = (open & North) != 0 ? z > 3 + from : x > 3 + from; float w = (tall ? Half : Low) - from; return (open & North) != 0 ? x < w : z < w; }
        float mid = (IsHall(c) ? Hall : Half) - from;
        return x < mid && z < mid || up && x < Half - from || along && z < Half - from;
    }

    // For everything that has to stay in the level it is in.
    public static bool Fits(Vector3 p, float from) => In(p) ? Inside(p, Mathf.Min(from, 0.5f)) : Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < Locomotion.Edge - from;
    public static Vector3 Keep(Vector3 p, float from = 0) { if (In(p)) return p; float e = Locomotion.Edge - from; p.x = Mathf.Clamp(p.x, -e, e); p.z = Mathf.Clamp(p.z, -e, e); return p; }

    // Where those arrive who came through the mouth in this round, and where they start again when they die.
    static Vector2Int door = new Vector2Int(0, 0);
    public static void Arrive(byte round)
    {
        var from = new Vector2Int(round % 16 * 6 - 45, round / 16 * 6 - 45);
        for (int far = 0; far < 6; far++) for (int j = -far; j <= far; j++) for (int i = -far; i <= far; i++) { var c = from + new Vector2Int(i, j); if (Shape(c) < 16 && Ways(Open(c)) >= 2 && LampOf(c) == 1) { door = c; return; } }
        door = from;
    }
    public static Vector3 Spot(int number) => Centre(door) + G.Turn(G.Up, number * Mathf.PI * 2 / Net.MaxPlayers) * new Vector3(0, 0, 1.2f) + new Vector3(0, Ledge, 0);
    // Whoever dies starts again in the level where it happened.
    public static Vector3 Again(Vector3 from, int number) => In(from) ? Spot(number) : Game.StartSpot(number);

    // ---------------------------------------------------------------- what is there of them

    class Tile { public Vector2Int at; public GameObject it; public MeshFilter look, wet; public Renderer[] parts; public MeshCollider solid; public Renderer light; public bool seen, stained, drowned; }
    readonly Dictionary<Vector2Int, Tile> tiles = new Dictionary<Vector2Int, Tile>(); readonly Stack<Tile> spare = new Stack<Tile>();
    readonly Dictionary<Vector2Int, int> steps = new Dictionary<Vector2Int, int>(); readonly Queue<Vector2Int> line = new Queue<Vector2Int>();
    readonly List<Vector2Int> wants = new List<Vector2Int>(), old = new List<Vector2Int>(); readonly List<(Vector2Int at, int far)> round = new List<(Vector2Int, int)>();
    MaterialPropertyBlock block; static readonly int GlowId = Shader.PropertyToID("_Glow");
    static Tunnels now;
    public int Many => tiles.Count; public int Drawn { get { int n = 0; foreach (var t in tiles.Values) if (t.seen) n++; return n; } }
    public static bool There(Vector3 p) => now != null && now.tiles.ContainsKey(At(p));

    Tile Make()
    {
        var t = new Tile { it = new GameObject("Tunnel") }; t.it.transform.SetParent(transform, false);
        Renderer Part(string name, Mesh mesh, Material m, out MeshFilter f)
        {
            var g = new GameObject(name); g.transform.SetParent(t.it.transform, false); f = g.AddComponent<MeshFilter>(); f.sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; return r;
        }
        var a = Part("Wall", null, wall, out t.look); var b = Part("Water", null, water, out t.wet); t.light = Part("Tunnel lamp", lamp, bulb, out _); t.parts = new[] { a, b };
        t.solid = t.it.AddComponent<MeshCollider>(); return t;
    }

    void Lay(Vector2Int c)
    {
        var t = spare.Count > 0 ? spare.Pop() : Make(); int shape = Shape(c), kind = LampOf(c); t.at = c; t.drowned = false; t.it.SetActive(true); t.it.transform.position = G.U(Centre(c)); t.look.sharedMesh = shapes[shape]; t.wet.sharedMesh = waters[shape]; t.solid.sharedMesh = shapes[shape];
        t.light.gameObject.SetActive(kind > 0); t.light.transform.localPosition = new Vector3(0, kind == 3 ? HallTop : Top, 0); tiles[c] = t; Draw(t, steps.ContainsKey(c));
    }
    static void Draw(Tile t, bool on) { t.seen = on; foreach (var r in t.parts) r.enabled = on; t.light.enabled = on; }
    void Drop(Vector2Int c) { Stain(c, null); var t = tiles[c]; tiles.Remove(c); t.it.SetActive(false); spare.Push(t); }

    // The goo creeps over the walls of a cell, see GooLook.cs. null: there is none any more.
    public bool Seen(Vector2Int c) => tiles.TryGetValue(c, out var t) && t.seen;
    public void Stain(Vector2Int c, MaterialPropertyBlock by) { if (!tiles.TryGetValue(c, out var t) || by == null && !t.stained) return; t.stained = by != null; foreach (var r in t.parts) r.SetPropertyBlock(by); }
    [NonSerialized] public Func<Vector3, float> dims; // how much light a lamp still gives that hangs here
    public event Action<Vector3> Dark;             // it has just gone out because of that

    // What you can see of the tunnels from here: only what they lead to.
    Vector2Int mine = new Vector2Int(9999, 0);
    void Flood(Vector2Int from)
    {
        mine = from; steps.Clear(); line.Clear(); steps[from] = 0; line.Enqueue(from);
        while (line.Count > 0) { var c = line.Dequeue(); int k = steps[c], open = Open(c); if (k < Sees) for (int d = 0; d < 4; d++) if ((open >> d & 1) != 0 && !steps.ContainsKey(c + Steps[d])) { steps[c + Steps[d]] = k + 1; line.Enqueue(c + Steps[d]); } }
        foreach (var t in tiles.Values) Draw(t, steps.ContainsKey(t.at));
    }

    // Lays the cells round these places. What is close comes at once, the rest a few in every frame.
    void Fill(int most)
    {
        wants.Clear(); old.Clear(); bool changed = false;
        foreach (var c in tiles.Keys) { bool keep = false; foreach (var (at, far) in round) keep |= (c - at).sqrMagnitude <= (far + 1) * (far + 1); if (!keep) old.Add(c); }
        foreach (var c in old) Drop(c);
        foreach (var (at, far) in round) for (int ring = 0; ring <= far; ring++) for (int j = -ring; j <= ring; j++) for (int i = -ring; i <= ring; i++)
        {
            if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != ring || i * i + j * j > far * far) continue; var c = at + new Vector2Int(i, j); if (tiles.ContainsKey(c)) continue;
            if (ring > 1 && most-- <= 0) continue; Lay(c); changed = true;
        }
        if (changed || old.Count > 0) Physics.SyncTransforms();
    }
    // All of it at once, before somebody is put there.
    void Awake() => now = this;
    public static void Under(Vector3 at) { if (now == null || !In(at) || There(at)) return; now.round.Clear(); now.round.Add((At(at), 2)); foreach (var c in now.tiles.Keys) now.round.Add((c, 0)); now.Fill(9999); }
    public void Ready(Vector3 at) { now = this; round.Clear(); round.Add((At(at), Near)); Flood(At(at)); Fill(9999); }

    // ---------------------------------------------------------------- every frame

    public event Action Sank;                      // you are in the black water
    float lost; bool under;
    readonly Vector3?[] spots = new Vector3?[Net.MaxPlayers + Net.MaxPuppets + 1]; int many;

    // Somebody else has to have ground under their feet too, where that matters on this headset.
    public void Also(Vector3 at) { if (In(at) && many < spots.Length) spots[many++] = at; }

    // can: you move by yourself, and not through walls.
    public void Step(float dt, float t, Locomotion loco, bool can)
    {
        now = this; Vector3 head = loco.Head; bool here = In(head);
        if (here != under || outside.Length > 0 && outside[0].enabled == here) { under = here; foreach (var r in outside) r.enabled = !here; if (!here) { steps.Clear(); mine = new Vector2Int(9999, 0); foreach (var x in tiles.Values) Draw(x, false); } }
        if (here)
        {
            // so far out that it repeats: the same tunnels are on the other side
            const float Edge = Round * Cell / 2; Vector3 by = Vector3.zero; if (Mathf.Abs(head.x - Middle) > Edge + 2) by.x = -Mathf.Sign(head.x - Middle) * Edge * 2; if (Mathf.Abs(head.z) > Edge + 2) by.z = -Mathf.Sign(head.z) * Edge * 2;
            if (by != Vector3.zero) { loco.Shift(by); head = loco.Head; Ready(head); }
        }
        if (cam.cullingMask != 0) { var back = here ? Color.black : Dusk; if (cam.backgroundColor != back) cam.backgroundColor = back; } // not while you are dead, see Game.Darken
        round.Clear(); if (here) round.Add((At(head), Near)); for (int i = 0; i < many; i++) round.Add((At(spots[i].Value), Others)); many = 0;
        if (round.Count > 0 || tiles.Count > 0) { if (here && At(head) != mine) Flood(At(head)); Fill(3); }
        if (!here) return;
        Lights(t, head); Noises(dt, t, head);
        // nobody can be between the tunnels; if it happens they start again
        lost = can && !Inside(head, -0.3f) ? lost + dt : 0; if (lost > 1) { lost = 0; loco.Teleport(Spot(0)); }
        var c = At(head); Vector3 off = head - Centre(c); if (can && IsHall(c) && new Vector2(off.x, off.z).magnitude < Basin && head.y < 0.95f) Sank?.Invoke();
    }

    // ---------------------------------------------------------------- the lamps

    static readonly Color Warm = new Color(1, 0.60f, 0.25f), Cold = new Color(0.42f, 1, 0.66f);
    readonly Mood.Glow[] lights = new Mood.Glow[4]; readonly float[] far = new float[4];
    // How strongly a lamp burns now.
    static float Burns(Vector2Int c, int kind, float t)
    {
        float own = Dice(c.x, c.y, 8) % 1000 / 1000f, power = 1;
        if (kind == 2) { float a = Mathf.Repeat(t * 0.9f + own * 20, 7); power = a < 3.6f ? 0.06f : a < 3.9f ? 0.7f : a < 4.3f ? 0.15f : 0.8f + 0.1f * Mathf.Sin(t * 5 + own * 6); }
        else power = 0.92f + 0.08f * Mathf.Sin(t * 1.3f + own * 6.283f);
        return power;
    }
    void Lights(float t, Vector3 head)
    {
        block ??= new MaterialPropertyBlock(); for (int k = 0; k < 4; k++) { far[k] = 40; lights[k] = new Mood.Glow { at = new Vector3(0, -100, 0), reach = 1 }; }
        foreach (var x in tiles.Values)
        {
            if (!x.seen) continue; int kind = LampOf(x.at); if (kind == 0) continue; Vector3 hangs = Centre(x.at) + new Vector3(0, kind == 3 ? HallTop : Top, 0); float left = dims?.Invoke(hangs) ?? 1, power = Burns(x.at, kind, t) * left; if (left < 0.5f != x.drowned) { x.drowned = !x.drowned; if (x.drowned) Dark?.Invoke(hangs); } var paint = kind == 3 ? Cold : Warm;
            block.Clear(); block.SetColor(GlowId, paint * (0.03f + 1.3f * power)); x.light.SetPropertyBlock(block);
            // those round the corner count as further away
            Vector3 at = Centre(x.at) + new Vector3(0, (kind == 3 ? HallTop : Top) - 0.45f, 0); float d = Vector3.Distance(at, head) + Mathf.Max(0, steps[x.at] - 1) * 2; if (d >= far[3]) continue; int k = 3;
            for (; k > 0 && d < far[k - 1]; k--) { far[k] = far[k - 1]; lights[k] = lights[k - 1]; } far[k] = d; lights[k] = new Mood.Glow { at = at, reach = kind == 3 ? 8.5f : 7, color = paint * (power * (kind == 3 ? 0.18f : 0.16f)) };
        }
        // there is only room for three: the third fades before the fourth takes its place
        mood.below ??= new Mood.Glow[3]; for (int k = 0; k < 3; k++) { var g = lights[k]; g.color *= G.Smooth(far[3], far[3] - 4, far[k]); mood.below[k] = g; }
    }

    // ---------------------------------------------------------------- what is to be heard

    float dripIn = 1;
    void Noises(float dt, float t, Vector3 head)
    {
        Sounds.Hold("below", "deep", null, 0.30f + 0.08f * Mathf.Sin(t * 0.21f)); Sounds.Hold("flow", "flow", new Vector3(head.x, 0, head.z), 0.16f, 0.8f, 2);
        if ((dripIn -= dt) <= 0) { dripIn = 0.8f + 3.5f * Mathf.PerlinNoise(t * 1.7f, 5.1f); Sounds.Play("drip", head + G.Turn(G.Up, t * 7.3f) * G.Forward * (3 + 6 * Mathf.PerlinNoise(t, 8.2f)), 0.5f, 0.75f, 2); }
        if (Sounds.Every(t, dt, 23, 9)) Sounds.Play("metal", head + G.Turn(G.Up, t * 2.4f) * G.Forward * 22, 0.7f, 0.5f, 7);
        if (Sounds.Every(t, dt, 41, 17)) Sounds.Play("moan", head + G.Turn(G.Up, t * 3.1f) * G.Forward * 26, 0.6f, 0.6f, 9);
        // the lamp nearest to you hums
        if (lights[0].color.maxColorComponent > 0) Sounds.Hold("lamp", "hum", lights[0].at, 0.16f * lights[0].color.maxColorComponent, 0.8f, 1);
        // the basin calls: that is how to find the way out
        Vector3? basin = null; float close = 45; foreach (var x in tiles.Values) if (IsHall(x.at)) { float d = Vector3.Distance(Centre(x.at), head); if (d < close) { close = d; basin = Centre(x.at) + Vector3.up; } }
        if (basin != null) Sounds.Hold("basin", "ghost", basin, 0.9f, 0.7f, 4);
    }
}
