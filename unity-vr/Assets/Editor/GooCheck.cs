using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The black goo of the tunnels without a headset: where it gets to, how it looks, whom it catches, and what it eats. SHOT_DIR: where pictures go.
public static class GooCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    static Vector3 C(Vector2Int c) => Tunnels.Centre(c);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }
    public static void MakeAndPart() { SceneMaker.Make(); Part(); }
    public static void MakeAndLook() { SceneMaker.Make(); Look(); }

    // Only how it looks.
    public static void Look()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        var it = game.tunnels; var goo = UnityEngine.Object.FindAnyObjectByType<GooLook>(); var w = System.Diagnostics.Stopwatch.StartNew();
        for (int s = 1; s < 34; s++) if (s is < 16 or > 31) { var k = GooShape.Make(s); if (s is 1 or 3 or 5 or 7 or 15 or 32) Say($"shape {s}: {k.at.Length} corners, {k.tris.Length / 3} triangles, {k.eyes.Length} eyes, {k.hands.Length} hands, {k.points.Length} points"); } Say($"all shapes in {w.ElapsedMilliseconds} ms");
        Tunnels.Arrive(3); it.dims = goo.Dims; float t = 5; game.playerApe.gameObject.SetActive(false); var loco = new Locomotion { headLocal = V(0, 1.0, 0) };
        void Shot(string name, Vector3 eye, Vector3 at, float view = 85) { game.cam.fieldOfView = view; Vector3 l = (at - eye).normalized; G.Place(game.cam.transform, eye, Quaternion.LookRotation(-l, Vector3.up)); game.mood.Step(t, eye, l); Checks.Shoot(game.cam, dir + "/" + name + ".png", 960, 640); }
        var start = Tunnels.At(Tunnels.Spot(0)); Vector2Int Find(Func<Vector2Int, bool> f) => TunnelCheck.Path(start, f)[^1]; void Run_(float seconds, Vector3 eye) { loco.Teleport(eye - loco.headLocal); for (float s = 0; s < seconds; s += Dt) { t += Dt; it.Step(Dt, t, loco, false); goo.Step(Dt, t, eye); } }
        void Put(Vector2Int c, int way, float off, float reach) { goo.heart = new GooLook.Heart { at = c, way = way, off = off }; goo.reach = reach; }
        int Way(Vector2Int c) { for (int d = 0; d < 4; d++) if ((Tunnels.Open(c) >> d & 1) != 0 && !Tunnels.IsHall(c + Tunnels.Steps[d])) return d; return 0; }
        // a straight tunnel with a burning lamp, and the goo coming through it
        { var c = Find(c => Tunnels.Shape(c) == 5 && Tunnels.LampOf(c) == 1 && !Tunnels.IsHall(c + Tunnels.Steps[2])); Vector3 eye = C(c) + V(0.5, 1.6, 3.6); it.Ready(eye); goo.heads.Add(eye); foreach (float r in new[] { 2f, 5, 8, 12 }) { Put(c + Tunnels.Steps[2], 0, 0, r); goo.pace = 2; Run_(3, eye); Shot($"straight_{r:00}", eye, C(c) + V(0, 1.2, -4)); if (r == 8) for (int i = 0; i < 4; i++) { Run_(0.2f, eye); Shot($"crawl_{i}", C(c) + V(0.5, 1.4, 1.2), C(c) + V(0, 0.4, -2), 70); } } Say($"cells with skin {goo.Shown}, eyes {goo.EyesOpen}, hands {goo.HandsOut}"); goo.eaten = 1; goo.furry = 3; goo.Blot(C(c) + V(-1.5, 1.2, -1), 1); Run_(1, eye); Shot("straight_eaten", eye, C(c) + V(0, 1.2, -4)); goo.eaten = 0; goo.furry = 0; }
        foreach (var (name, f) in new (string, Func<Vector2Int, bool>)[] { ("cross", c => Tunnels.Shape(c) == 15), ("tee", c => Tunnels.Shape(c) == 7), ("corner", c => Tunnels.Shape(c) == 3), ("low", c => Tunnels.Shape(c) == 32) })
        { var c = Find(f); Vector3 eye = C(c) + (name == "low" ? V(0.1, 1.05, 2.9) : V(0.9, 1.5, 1.9)); it.Ready(eye); goo.heads.Clear(); goo.heads.Add(eye); goo.Hide(); Put(c, Way(c), 0, 9); Run_(3, eye); Shot("in_" + name, eye, C(c) + V(-0.4, 1.3, -2), 95); }
        // its eyes and hands close
        { var c = Find(c => Tunnels.Shape(c) == 5 && Tunnels.LampOf(c) == 1); Vector3 eye = C(c) + V(0.2, 1.5, 1.5); it.Ready(eye); goo.Hide(); goo.heads.Clear(); goo.heads.Add(eye); Put(c, Way(c), 0, 12); Run_(3, eye); for (int i = 0; i < 4; i++) { Run_(0.7f, eye); Shot($"close_{i}", eye, C(c) + V(-2, 1.5, 0.4 - i * 0.5), 55); } }
        Say("look done");
    }

    // ---------------------------------------------------------------- what it does

    static Game game; static string dir; static float t; static NestCheck.Player me, guest;
    static void Open() { EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir); t = 0; guest = null; Sun.Fixed = 0; me = Somebody(true, 3); }
    static NestCheck.Player Somebody(bool first, int seed) { var p = new NestCheck.Player(game, first, seed).Below(game, first, seed); p.bells.nest = null; p.bells.shortest = p.bells.longest = 1e6f; p.goo.soonest = p.goo.latest = 1e6f; return p; }
    static void Play(float s, Action each = null) { int k = 0; for (float end = t + s; t < end; t += Dt) { me.Step(t); guest?.Step(t); each?.Invoke(); if (guest != null && ++k % 3 == 0) System.Threading.Thread.Sleep(1); } }
    static void Shot(string name, Vector3 eye, Vector3 at, float view = 70) { if (guest != null) foreach (var x in new Component[] { guest.goo, guest.it, guest.arms, guest.ape }) foreach (var q in x.GetComponentsInChildren<Renderer>(true)) q.gameObject.layer = 31; game.cam.cullingMask = ~(1 << 31); game.cam.fieldOfView = view; G.Place(game.cam.transform, eye, Quaternion.LookRotation(eye - at, Vector3.up)); game.mood.Step(t, eye, (at - eye).normalized); Checks.Shoot(game.cam, dir + "/" + name + ".png", 800, 800); }
    static void Mine(string name, bool bare = false) { if (bare) { me.grasp.gameObject.SetActive(false); Mine(name); me.grasp.gameObject.SetActive(true); return; } game.cam.cullingMask = ~(1 << 31); game.cam.fieldOfView = 92; G.Place(game.cam.transform, me.loco.Head, me.view); game.mood.Step(t, me.loco.Head, me.view * G.Forward); Checks.Shoot(game.cam, dir + "/" + name + ".png", 800, 800); }
    internal static void Stand(NestCheck.Player p, Vector3 at, Vector3 to) { p.loco.headLocal = V(0, 0.95, 0); at.y = Tunnels.Ledge; p.loco.Teleport(at); p.it.Ready(p.loco.Head); p.Face(new Vector3(to.x, p.loco.Head.y, to.z)); }
    static Vector2Int Cell(Func<Vector2Int, bool> f) => TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), f)[^1];
    static int Way(Vector2Int c, bool free = true) { for (int d = 0; d < 4; d++) if ((Tunnels.Open(c) >> d & 1) != 0 && (!free || !Tunnels.IsHall(c + Tunnels.Steps[d]))) return d; return 0; }
    static bool Plain(Vector2Int c) => Tunnels.Shape(c) is 5 or 10 && Enumerable.Range(0, 4).All(d => !Tunnels.IsHall(c + Tunnels.Steps[d]));

    // Does its skin get across itself where it has swollen? Then there are black holes in it. And is it really hidden where it has not got yet?
    public static void Folds()
    {
        Open(); var look = me.goo.look; const System.Reflection.BindingFlags Inner = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var swell = typeof(GooLook).GetMethod("Swell", Inner); string worst = ""; int all = 0, turned = 0, most = 0;
        for (int s = 1; s < 34; s++) if (s is < 16 or > 31)
        {
            var k = GooShape.Make(s); int bad = 0; var where = new Dictionary<string, int>(); var cover = new GooLook.Cover { core = new Vector4(0, 12, 0, s > 31 ? 0.6f : 1) };
            foreach (float time in new[] { 3f, 47f }) foreach (float deep in new[] { 2f, 9f })
            {
                var at = new Vector3[k.at.Length]; for (int i = 0; i < at.Length; i++) at[i] = k.at[i] + k.normal[i] * (float)swell.Invoke(look, new object[] { cover, deep, k.at[i], k.at[i] + V(40 * s, 0, -24), k.normal[i], time });
                for (int i = 0; i < k.tris.Length; i += 3) { int a = k.tris[i], b = k.tris[i + 1], c = k.tris[i + 2]; Vector3 was = Vector3.Cross(k.at[b] - k.at[a], k.at[c] - k.at[a]), now = Vector3.Cross(at[b] - at[a], at[c] - at[a]); all++; if (Vector3.Dot(was, now) < 0 && now.magnitude > 0.002f) { bad++; var m = k.at[a]; string q = $"{(Mathf.Max(Mathf.Abs(m.x), Mathf.Abs(m.z)) > 2.4f ? "end" : "middle")} {(m.y < 0.9f ? "foot" : m.y > 2.4f ? "ceiling" : "wall")}"; where[q] = where.GetValueOrDefault(q) + 1; } }
            }
            turned += bad; if (bad > most) { most = bad; worst = $"shape {s}: {bad} ({string.Join(", ", where.Select(x => x.Key + " " + x.Value))})"; }
        }
        Say($"skin: {turned} of {all} triangles lie the wrong way round, worst {worst}");
    }

    // How it finds its way, also where the tunnels repeat.
    public static void Ways()
    {
        Open(); var r = new System.Random(5); int there = 0, hall = 0, wrong = 0, many = 0; double steps = 0; var map = new GooLook.Map(14);
        for (int i = 0; i < 400; i++)
        {
            var a = new Vector2Int(r.Next(-128, 128), r.Next(-128, 128)); if (Tunnels.IsHall(a) || Tunnels.IsHall(a + Tunnels.Steps[Way(a)])) continue; var h = new GooLook.Heart { at = a, way = Way(a), off = (float)r.NextDouble() * 8 };
            map.Learn(h); var far = map.one.Keys.Where(c => map.one[c] < 11).ToList(); var b = far[r.Next(far.Count)]; var goal = new GooLook.Heart { at = b, way = Way(b), off = 0 }; float straight = map.To(b), gone = 0; many++; var other = new GooLook.Map(14); int n = 0; var was = h.Spot;
            while (n++ < 4000 && h.Follow(goal, other, 0.1f)) { if (Tunnels.IsHall(h.at) || Tunnels.IsHall(h.Next)) hall++; gone += Vector3.Distance(h.Spot, was); was = h.Spot; }
            steps += n; if (Vector3.Distance(h.Spot, goal.Spot) < 0.11f) there++; else Say($"from {a} to {b}: stands at {h.at} way {h.way} off {h.off:F2}, hall {Tunnels.IsHall(b)}"); if (Mathf.Abs(gone - straight) > 0.3f) { wrong++; if (wrong < 6) Say($"from {a} to {b}: {straight:F1} m, went {gone:F1}"); }
        }
        Say($"ways: {there} of {many} there, {wrong} by another way than the shortest, {hall} times in a hall");
    }

    // You stand, walk or run down there without doing anything else: when does it come, and when has it got you?
    public static void Hunt()
    {
        Open(); var goo = me.goo; var r = new System.Random(11); int caught; var watch = new System.Diagnostics.Stopwatch(); int frames = 0; double worst = 0;
        foreach (float fast in new[] { 0f, 1.2f, 2.5f, 3.5f, 5 })
        {
            caught = 0; var when = new List<float>(); var came = new List<float>(); float nearest = 99, most = 0; int seen = 0;
            for (int k = 0; k < 8; k++)
            {
                Tunnels.Arrive((byte)r.Next(256)); goo.Clear(); goo.soonest = goo.latest = 3; var at = Tunnels.At(Tunnels.Spot(0)); int go = Way(at); float on = 0; Vector3 P() => C(at) + V(0, Tunnels.Ledge, 0) + (C(at + Tunnels.Steps[go]) - C(at)) * (on / 8); me.loco.headLocal = V(0, 0.95, 0); me.loco.Teleport(P()); me.it.Ready(me.loco.Head); me.loco.velocity = Vector3.zero; float began = t, up = -1; bool got = false;
                for (; t < began + 120 && !got; t += Dt)
                {
                    if (fast > 0) { on += fast * Dt; if (on >= 8) { on -= 8; at += Tunnels.Steps[go]; var can = Enumerable.Range(0, 4).Where(d => (Tunnels.Open(at) >> d & 1) != 0 && !Tunnels.IsHall(at + Tunnels.Steps[d])).ToList(); var ahead = can.Where(d => d != (go + 2) % 4).ToList(); go = ahead.Count > 0 ? ahead[r.Next(ahead.Count)] : can.Count > 0 ? can[0] : (go + 2) % 4; } me.loco.Teleport(P()); }
                    me.ape.PoseBody(new Pose3(me.loco.Head - V(0, 0.2, 0), Quaternion.identity)); me.it.Step(Dt, t, me.loco, false); watch.Restart(); goo.Step(Dt, t, Quaternion.identity, true); double ms = watch.Elapsed.TotalMilliseconds; if (++frames > 200) worst = Math.Max(worst, ms);
                    if (up < 0 && goo.There) { up = t; came.Add(t - began); float d = Vector3.Distance(goo.look.heart.Spot, me.loco.Head); nearest = Mathf.Min(nearest, d); if (!Physics.Linecast(G.U(goo.look.heart.Spot), G.U(me.loco.Head), 1)) seen++; }
                    most = Mathf.Max(most, goo.look.reach); got = goo.Now == Goo.Stage.Holds;
                }
                if (got) { caught++; when.Add(t - up); } goo.Clear();
            }
            Say($"at {fast} m/s: caught {caught} of 8, after {(when.Count == 0 ? "-" : string.Join(" ", when.Select(x => $"{x:F0}")))} s; came up {nearest:F0} m away or more, in sight {seen} times; reached up to {most:F1} m");
        }
        Say($"the slowest of {frames} frames {worst:F2} ms");
    }

    static readonly List<string> heard = new List<string>(); static int shakes;
    // It gets you: what happens when, and how it looks from your eyes and from outside.
    public static void Grab()
    {
        Open(); var goo = me.goo; Buzz.Felt += (h, s, l) => shakes++; Sounds.Heard += (n, a, l) => heard.Add(n); Tunnels.Arrive(3); var c = Cell(c => Plain(c) && Tunnels.LampOf(c) == 1); int d = Way(c);
        void Meet(float far) { goo.Clear(); Stand(me, C(c) + V(0.3, 0, 0.4), C(c + Tunnels.Steps[d])); goo.Call(me.loco.Head); Play(0.05f); }
        // it comes, and you jump away from it in time
        int missed = 0, got = 0; for (int k = 0; k < 6; k++) { Meet(20); float e = t + 60; while (t < e && goo.Now != Goo.Stage.Strikes) Play(Dt); if (goo.Now != Goo.Stage.Strikes) { Say("did not strike"); continue; } Play(0.05f + 0.05f * k); { Vector3 x = me.loco.origin, w = (C(c) - C(c + Tunnels.Steps[d])).normalized * 2.2f; float Deep(Vector3 p) => goo.look.At(p + V(0, 1, 0)); me.loco.Teleport(Deep(x + w) < Deep(x - w) ? x + w : x - w); } Play(0.5f); if (goo.Now == Goo.Stage.Creeps) missed++; else if (goo.Now == Goo.Stage.Holds) got++; }
        Say($"you get away while its hands come: {missed} of 6, caught {got}");
        // it gets you
        me.arms.blood.Clear(); Meet(20); { float e = t + 60; while (t < e && goo.Now != Goo.Stage.Strikes) { if (goo.look.At(me.loco.Head) > -3) me.Face(goo.look.heart.Spot); Play(Dt); } } heard.Clear(); shakes = 0; int died = me.died; var q = me.view; float next = 0; int shot = 0, quick = 0; var watch = new Torn(me, me.ape);
        float start = t; while (goo.Now is Goo.Stage.Strikes || goo.Holds) { Play(Dt); float s = t - start; watch.Look(s); if (s < 0.6f && quick * 0.06f <= s) Mine($"strike_{quick++:00}", true); if (s >= next && me.died == died) { Mine($"own_{shot:00}"); if (shot % 2 == 0) Mine($"bare_{shot:00}", true); shot++; next += 0.3f; } if (s > 12) { Say("NEVER ENDS"); break; } }
        Say($"caught: {watch}; dead {me.died - died} after {t - start:F2} s (want {Goo.Strike + Goo.Dies:F2}); view turned {Quaternion.Angle(q, me.view):F0} degrees; black {me.mimic.Blind}; shook {shakes} times; heard {string.Join(" ", heard.GroupBy(x => x).Select(x => x.Key + "x" + x.Count()))}"); Say("afterwards: " + Whole(me, me.ape));
        Say($"arms in it {goo.Limbs}, reaches {goo.look.reach:F1} m, eaten {goo.look.eaten:F2}"); Play(6); Say($"back {me.mimic.Now}, arms missing {me.ape.gone[0]} {me.ape.gone[1]}, is {Vector3.Distance(me.loco.Head, goo.look.heart.Spot):F0} m from it, goo {goo.Now}"); Play(20, () => { if (goo.Holds) me.died += 100; }); Say($"20 s later: goo {goo.Now}, died {me.died - died} times");
        // where the ceiling is low, and with one arm
        foreach (string kind in new[] { "low", "one arm" })
        {
            goo.Clear(); me.arms.Died(); me.arms.blood.Clear(); var k = kind == "low" ? Cell(c => Tunnels.IsLow(c)) : c; int w = Way(k); Stand(me, C(k) + V(0.2, 0, 0.3), C(k + Tunnels.Steps[w])); Play(0.3f); if (kind == "one arm") { Rip(); Throw(V(0, 0, 0)); Play(0.5f); }
            died = me.died; goo.Call(me.loco.Head); float e = t + 60; while (t < e && goo.Now != Goo.Stage.Holds) Play(Dt); watch = new Torn(me, me.ape); q = me.view; start = t; next = 0; shot = 0; while (goo.Holds && t < start + 12) { Play(Dt); watch.Look(t - start); if (t - start >= next && me.died == died) { Mine($"{kind.Replace(' ', '_')}_own_{shot:00}"); shot++; next += 0.5f; } }
            Say($"{kind}: {watch}; dead {me.died - died}, view turned {Quaternion.Angle(q, me.view):F0} degrees; " + Whole(me, me.ape)); Play(8);
        }
        var it = UnityEngine.Object.FindAnyObjectByType<Goo>(); Say($"frame {me.took.Elapsed.TotalMilliseconds / Math.Max(1, t / Dt):F3} ms on average");
    }

    // What happens to somebody whom it has: when each piece comes off, how they hang, and where their eyes get to.
    class Torn
    {
        readonly NestCheck.Player of; readonly Ape ape; readonly bool mine; float held = -1, head = -1, one = -1, two = -1, stretched = -1, halved = -1, fastest, wall = 9, tilt, low = 99, high, aside, apart; Vector3 last; int frames, blind; readonly bool[] had;
        public Torn(NestCheck.Player of, Ape ape) { this.of = of; this.ape = ape; mine = ape == of.ape; last = of.loco.Head; had = new[] { !ape.gone[0], !ape.gone[1] }; }
        public void Look(float s)
        {
            var goo = of.goo; if (goo.Now != Goo.Stage.Holds || ape == null) { last = of.loco.Head; return; } if (held < 0) held = s; frames++; float a = goo.Since; int off = (had[0] && ape.gone[0] ? 1 : 0) + (had[1] && ape.gone[1] ? 1 : 0);
            if (off > 0 && one < 0) one = a; if (off > 1 && two < 0) two = a; var w = goo.wreck; if (w.Beheaded && head < 0) head = a; if (w.Stretched && stretched < 0) stretched = a; if (w.Halved && halved < 0) halved = a;
            if (a > Goo.Lifted + 0.1f && a < Goo.Splits) { float k = Vector3.Angle(goo.Hung.q * G.Up, G.Up); tilt = Mathf.Max(tilt, k); low = Mathf.Min(low, k); aside = Mathf.Max(aside, Vector3.Distance(goo.Hung.p, goo.Place_)); }
            if (a < Goo.Drawn) for (int i = 0; i < 3; i++) if (World.Touch(goo.Hung.Apply(V(0, -0.1 - 0.15 * i, 0)), 0.05f, out _, out _) || World.Touch(goo.Lower.Apply(V(0, -0.45, 0)), 0.05f, out _, out _)) { blind++; break; }
            if (!mine) { last = of.loco.Head; return; } Vector3 now = of.loco.Head; fastest = Mathf.Max(fastest, Vector3.Distance(now, last) / Dt); last = now; if (a > 0.5f) for (float r = 0.05f; r < wall; r += 0.05f) if (World.Touch(now, r, out _, out _)) { wall = r; break; } if (w.Beheaded) apart = Mathf.Max(apart, Vector3.Distance(now, goo.Hung.p));
        }
        public override string ToString() => $"held after {held:F2} s; then head off {head:F2}, arms {one:F2} and {two:F2}, body longer {stretched:F2}, in two {halved:F2}; hangs up to {aside:F2} m from its place, tilted {low:F0} to {tilt:F0} degrees, in a wall {blind} of {frames} frames" + (mine ? $"; eyes at most {fastest:F1} m/s, never nearer than {wall:F2} m to a wall, up to {apart:F2} m from the body" : "");
    }
    // Is somebody in one piece, and nothing left of the kill?
    static string Whole(NestCheck.Player of, Ape ape)
    {
        var l = of.arms.Find(ape); var left = of.goo.wreck.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled); var skins = ape.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.transform.parent == ape.transform).ToArray();
        return $"arms {!ape.gone[0]} {!ape.gone[1]}, head {ape.head.gameObject.activeSelf}, skin shown {skins.All(r => r.enabled)}, whole skin {skins.All(r => r.sharedMesh == of.arms.whole || r.sharedMesh == of.arms.wholeOwn)}, clean {l == null || l.neckRed == 0 && l.waistRed == 0 && !l.headless && !l.halved}, pieces left {left} (want 0), strands {of.goo.look.strands.Count(s => s.on)}";
    }

    // The same on somebody else, seen from outside: a test dummy. And on one with a single arm, where the ceiling is low, and when it loses them in the middle of it.
    public static void Dummy()
    {
        Open(); var goo = me.goo; Tunnels.Arrive(3); var c = Cell(c => Plain(c) && Tunnels.LampOf(c) == 1); int d = Way(c); Vector3 along = (C(c + Tunnels.Steps[d]) - C(c)).normalized, side = Vector3.Cross(along, Vector3.up); me.ape.gameObject.SetActive(false); me.there = false;
        Stand(me, C(c) - along * 2.9f + side * 0.9f, C(c)); var x = me.dummies.Spawn(C(c) + along * 0.6f + V(0, 1.2, 0)); x.mode = Dummies.Mode.Stay; Play(1); me.there = false; goo.Call(x.Head + along * 10); float e = t + 60; while (t < e && goo.Now != Goo.Stage.Strikes) Play(Dt); Say($"strikes at {goo.Who} (want {Goo.Puppet + x.index})");
        float start = t, next = 0; int shot = 0; var watch = new Torn(me, x.ape); while (goo.Now is Goo.Stage.Strikes or Goo.Stage.Holds && t < start + 12) { Play(Dt); watch.Look(t - start); if (t - start >= next) { Around($"dummy_{shot:00}"); shot++; next += 0.3f; } }
        Say($"dummy: {watch}; gone {x.Gone}, goo {goo.Now}, arms in it {goo.Limbs}; " + Whole(me, x.ape)); Play(9); Say($"dummy back {!x.Gone}, {Vector3.Distance(x.Head, me.loco.Head):F1} m from you, inside {Tunnels.Inside(x.Head, 0.2f)}; " + Whole(me, x.ape));
        void Around(string name) { Vector3 front = new Vector3(Mathf.Sin(goo.Faces), 0, Mathf.Cos(goo.Faces)), at = goo.Since > 0 ? goo.Place_ : x.ape.Chest.p; Shot(name, at + front * 1.9f + Vector3.Cross(front, G.Up) * 0.75f, at - V(0, 0.15, 0), 78); }
        // one that has lost an arm before, in a tunnel with a low ceiling; and one that is let go in the middle of it
        foreach (string kind in new[] { "one arm", "low", "let go" })
        {
            goo.Clear(); me.arms.blood.Clear(); var k = kind == "low" ? Cell(c => Tunnels.IsLow(c)) : c; int w = Way(k); along = (C(k + Tunnels.Steps[w]) - C(k)).normalized; Stand(me, C(k) - along * 3.4f, C(k)); me.dummies.Clear(); x = me.dummies.Spawn(C(k) + along * 0.3f + V(0, 1.0, 0)); x.mode = Dummies.Mode.Stay; Play(1.5f);
            if (kind == "one arm") { me.arms.Tug(x.ape, 1, x.ape.Posed(1).wrist, G.Up); var b = x.ape.Posed(1); Play(0.1f); me.arms.Tug(x.ape, 1, b.from + (b.wrist - b.from).normalized * 0.95f, G.Up); me.arms.Find(x.ape).heard = 1e9f; Play(0.1f); Say($"arms before: {!x.ape.gone[0]} {!x.ape.gone[1]}"); }
            goo.Call(x.Head + along * 10); e = t + 60; while (t < e && goo.Now != Goo.Stage.Holds) Play(Dt); watch = new Torn(me, x.ape); start = t; next = 0.9f; shot = 0; while (goo.Now == Goo.Stage.Holds && t < start + 12) { Play(Dt); watch.Look(t - start); if (t - start >= next) { Around($"{kind.Replace(' ', '_')}_{shot:00}"); shot++; next += 0.6f; } if (kind == "let go" && t - start > 4.6f) { x.ape.gameObject.SetActive(false); Play(Dt); x.ape.gameObject.SetActive(true); break; } }
            Say($"{kind}: {watch}; " + Whole(me, x.ape)); Play(1.2f); if (kind == "let go") Say("1 s later: " + Whole(me, x.ape) + $", goo {goo.Now}");
        }
    }

    // The gore from near, just when something gives way.
    public static void Close()
    {
        Open(); var goo = me.goo; Tunnels.Arrive(3); var c = Cell(c => Plain(c) && Tunnels.LampOf(c) == 1); int d = Way(c); Vector3 along = (C(c + Tunnels.Steps[d]) - C(c)).normalized; me.ape.gameObject.SetActive(false); me.there = false; Stand(me, C(c) - along * 3.4f, C(c)); var x = me.dummies.Spawn(C(c) + along * 0.6f + V(0, 1.2, 0)); x.mode = Dummies.Mode.Stay; Play(1);
        float e; int shot = 0; { // how long its frames take, the second time it does that
            var w = System.Diagnostics.Stopwatch.StartNew(); var slow = new List<(float ms, string when)>();
            for (int i = 0; i < 2; i++) { slow.Clear(); goo.Call(x.Head + along * 10); e = t + 60; while (t < e && goo.Now != Goo.Stage.Strikes) Play(Dt); while (goo.Now is Goo.Stage.Strikes or Goo.Stage.Holds) { w.Restart(); Play(Dt); slow.Add(((float)w.Elapsed.TotalMilliseconds, $"{goo.Now} {(goo.Now == Goo.Stage.Holds ? goo.Since : goo.Age):F2}")); } goo.Clear(); Play(9); }
            Say($"{slow.Count} frames of it, {slow.Average(s => s.ms):F2} ms on average, the slowest: {string.Join(", ", slow.OrderByDescending(s => s.ms).Take(8).Select(s => $"{s.ms:F1} ms at {s.when}"))}"); me.dummies.Clear(); x = me.dummies.Spawn(C(c) + along * 0.6f + V(0, 1.2, 0)); x.mode = Dummies.Mode.Stay; Play(1); }
        goo.Call(x.Head + along * 10); e = t + 60; while (t < e && goo.Now != Goo.Stage.Holds) Play(Dt);
        foreach (var (from, to, every) in new[] { (Goo.Rips - 0.05f, Goo.Rips + 0.35f, 0.1f), (Goo.Beheads - 0.05f, Goo.Beheads + 0.75f, 0.1f), (Goo.First - 0.12f, Goo.First + 0.28f, 0.1f), (Goo.Stretches + 0.6f, Goo.Splits - 0.02f, 0.18f), (Goo.Splits, Goo.Drawn + 0.3f, 0.1f) })
            for (float a = from; a <= to; a += every)
            {
                while (goo.Since < a && goo.Now == Goo.Stage.Holds) Play(Dt); Vector3 front = new Vector3(Mathf.Sin(goo.Faces), 0, Mathf.Cos(goo.Faces)), side = Vector3.Cross(front, G.Up), at = goo.Hung.Apply(V(0, a < Goo.Stretches ? 0 : -0.3, 0));
                Shot($"close_{shot:00}", at + front * 0.85f - side * 0.55f + V(0, 0.25, 0), at, 62); if (shot % 2 == 0) Shot($"away_{shot:00}", at - side * 1.5f - front * 0.3f + V(0, 0.1, 0), at, 62); shot++;
            }
    }

    // In every kind of place, and wherever in it somebody is caught: do they hang free, and does everything that holds them come out of a wall?
    public static void Places()
    {
        Open(); var goo = me.goo; me.ape.gameObject.SetActive(false); var r = new System.Random(11); Tunnels.Arrive(3); var kinds = new (string name, Func<Vector2Int, bool> f)[] { ("straight", Plain), ("crossing", c => Tunnels.Shape(c) == 15), ("tee", c => Tunnels.Shape(c) is 7 or 11 or 13 or 14), ("corner", c => Tunnels.Shape(c) is 3 or 6 or 9 or 12), ("low", c => Tunnels.IsLow(c)), ("door of a hall", c => !Tunnels.IsLow(c) && !Tunnels.IsHall(c) && Enumerable.Range(0, 4).Any(d => (Tunnels.Open(c) >> d & 1) != 0 && Tunnels.IsHall(c + Tunnels.Steps[d]))) };
        foreach (var (name, f) in kinds)
        {
            int loose = 0, hands = 0, inWall = 0, all = 0, caught = 0, lines = 99; float tilt = 0, apart = 99, head = 99; var bad = new List<string>();
            for (int k = 0; k < 8; k++)
            {
                goo.Clear(); me.dummies.Clear(); me.arms.blood.Clear(); var c = Cell(f); Vector3 at = Vector3.zero; for (int i = 0; i < 60; i++) { at = C(c) + V(r.NextDouble() * 7 - 3.5, 1.2, r.NextDouble() * 7 - 3.5); if (Tunnels.Inside(at, 0.3f) && !World.Touch(at, 0.25f, out _, out _)) break; }
                Stand(me, at + V(0, -1, 0), at + V(1, 0, 0)); me.there = false; var x = me.dummies.Spawn(at); x.mode = Dummies.Mode.Stay; Play(0.6f); goo.Call(x.Head + V(2, 0, 1)); float e = t + 40; while (t < e && goo.Now != Goo.Stage.Holds) Play(Dt); if (goo.Now != Goo.Stage.Holds) continue; caught++;
                while (goo.Now == Goo.Stage.Holds && goo.Since < Goo.Drawn - 0.05f)
                {
                    Play(Dt); float a = goo.Since; all++; bool stuck = false; for (int i = 0; i < 3; i++) { float y = -0.1f - 0.15f * i; stuck |= World.Touch(goo.Hung.Apply(V(0, y, 0)), 0.08f, out _, out _) || World.Touch(goo.Lower.Apply(V(0, -0.45, 0)), 0.05f, out _, out _); } if (stuck) inWall++;
                    for (int i = 0; i < 6; i++) { var g = goo.look.grabs[i]; if (!g.on) continue; hands++; if (!World.Touch(g.root + g.n * 0.2f, 0.25f, out _, out _)) { loose++; if (bad.Count < 6) bad.Add($"{k}:{i} at {a:F1}"); } }
                    if (a > 1.2f && a < Goo.Rips) lines = Mathf.Min(lines, goo.look.strands.Count(s => s.on)); if (a > 1.2f) for (float q = 0.1f; q < apart; q += 0.1f) if (World.Touch(goo.Hung.p, q, out _, out _)) { apart = q; break; } if (goo.wreck.Beheaded) for (float q = 0.05f; q < head; q += 0.05f) if (World.Touch(G.U(x.ape.head.position) + V(0, 0.2, 0), q, out _, out _)) { head = q; break; }
                }
                tilt = Vector3.Angle(goo.Hung.q * G.Up, G.Up); if (k < 2) { Vector3 front = new Vector3(Mathf.Sin(goo.Faces), 0, Mathf.Cos(goo.Faces)), p = goo.Place_; Shot($"{name.Replace(' ', '_')}_{k}", p + front * 1.5f + V(0, 0.1, 0), p - V(0, 0.15, 0), 80); }
            }
            Say($"{name}: caught {caught} of 8; {loose} of {hands} hands come out of the air (want 0) {string.Join(", ", bad)}; in a wall {inWall} of {all} frames (want 0); neck at least {apart:F1} m from a wall, the head {head:F2} m; at least {lines} strands");
        }
    }

    // You run through it, or away from it.
    public static void Through()
    {
        Open(); var goo = me.goo; var r = new System.Random(4); var drop = V(0, Tunnels.Ledge, 0);
        foreach (bool away in new[] { false, true }) foreach (float fast in new[] { 2f, 3.5f, 5, 7 })
        {
            int caught = 0, free = 0, struck = 0; var deep = new List<string>();
            for (int k = 0; k < 8; k++)
            {
                Tunnels.Arrive((byte)r.Next(256)); goo.Clear(); var at = Tunnels.At(Tunnels.Spot(0)); me.loco.headLocal = V(0, 0.95, 0); Stand(me, C(at), C(at + Tunnels.Steps[Way(at)])); goo.Call(me.loco.Head); int to = -1; float on = 0, began = t, most = -99; bool strikes = false, gone = false; Vector3 P() => to < 0 ? C(at) + drop : C(at) + drop + (C(at + Tunnels.Steps[to]) - C(at)) * (on / 8);
                // to the next cell: nearer to its heart until you have been there, and then on
                void Turn_() { var can = Enumerable.Range(0, 4).Where(d => (Tunnels.Open(at) >> d & 1) != 0 && !Tunnels.IsHall(at + Tunnels.Steps[d])).ToList(); if (can.Count == 0) { to = -1; return; } int back = to < 0 ? -1 : (to + 2) % 4; float Far(int d) => goo.look.To(at + Tunnels.Steps[d]); to = away ? can.OrderByDescending(Far).First() : can.Where(d => d != back || can.Count == 1).OrderBy(Far).First(); }
                while (t < began + 40 && goo.Now != Goo.Stage.Holds && !gone)
                {
                    bool runs = !away || -goo.look.At(me.loco.Head) < 2.5f || to >= 0; if (runs) { if (to < 0) Turn_(); on += fast * Dt; if (on >= 8 && to >= 0) { on -= 8; at += Tunnels.Steps[to]; Turn_(); } me.loco.Teleport(P()); } me.loco.velocity = Vector3.zero; Play(Dt); strikes |= goo.Now == Goo.Stage.Strikes;
                    float e = goo.look.At(me.loco.Head - V(0, 0.35, 0)); most = Mathf.Max(most, e); if (most > 1 && e < -6 || away && runs && e < -12) gone = true;
                }
                if (goo.Now == Goo.Stage.Holds) caught++; if (gone) free++; if (strikes) struck++; deep.Add($"{most:F1}");
            }
            Say($"{(away ? "away from" : "through")} it at {fast} m/s: caught {caught} of 8, got away {free}, it struck at {struck}; got so deep: {string.Join(" ", deep)}");
        }
    }

    // ---------------------------------------------------------------- blood and arms

    // Your right hand takes hold of your left arm and pulls it off.
    static void Rip() => Rip(me, Play);
    internal static void Rip(NestCheck.Player me, Action<float, Action> Play, int tries = 2)
    {
        var l = me.arms.Mine; me.grips = new bool[2]; Vector3 Spot(float along) { var a = me.ape.Posed(0); return along <= Ape.UpperLength ? Vector3.Lerp(a.from, a.elbow, along / Ape.UpperLength) : Vector3.Lerp(a.elbow, a.wrist, (along - Ape.UpperLength) / Ape.ForeLength); }
        void Hand(Vector3 x, Vector3 way) { var q = Quaternion.LookRotation(-(me.view * way).normalized, me.view * V(0.1, 1, -0.2)); me.put[1] = new Pose3(x - q * Ape.Held(0.047f), q); }
        Vector3 from = me.ape.Palm(1).p; Play(0.4f, () => { from = Vector3.Lerp(from, Spot(0.36f), 0.2f); Hand(from, V(-0.6, -0.2, -0.8)); }); me.grips[1] = true; Play(0.15f, null); Vector3 pull = (me.view * V(0.9, 0.15, -0.9)).normalized, x = me.ape.Palm(1).Apply(Ape.Held(0.047f)); float s = 0.4f;
        Play(0.45f, () => { Vector3 to = me.ape.Posed(0).from + pull * (l.along + 0.28f); x = Vector3.MoveTowards(x, to, Vector3.Distance(x, to) / Mathf.Max(1, (s -= Dt) / Dt)); Hand(x, V(-0.5, -0.3, -0.8)); });
        if (l.way != Arms.Way.Off) { if (tries > 0) { me.put[1] = null; Play(0.5f, null); Rip(me, Play, tries - 1); return; } Say($"THE ARM IS NOT OFF: {l.way} at {t:F2}"); } Carry(me, V(0.25, -0.25, -0.5), Play);
    }
    static void Carry(Vector3 at) => Carry(me, at, Play); static void Throw(Vector3 v) => Throw(me, v, Play);
    internal static void Carry(NestCheck.Player me, Vector3 at, Action<float, Action> Play) { Vector3 x = me.put[1].Value.p; var q = Quaternion.LookRotation(-(me.view * V(-0.2, 0.1, -1)).normalized, me.view * V(0, 1, 0)); Play(0.5f, () => { x = Vector3.Lerp(x, me.loco.Head + me.view * at, 0.15f); me.put[1] = new Pose3(x, q); }); }
    internal static void Throw(NestCheck.Player me, Vector3 v, Action<float, Action> Play) { me.grips[1] = false; Play(Dt, null); var l = me.arms.Mine; for (int i = 0; i < 4; i++) l.speed[i] = v; me.put[1] = null; }

    public static void Fuse()
    {
        Open(); var goo = me.goo; var blood = me.arms.blood; var l = me.arms.Mine; Tunnels.Arrive(3); var c = Cell(c => Plain(c) && Tunnels.LampOf(c) == 1); int d = Way(c); Vector3 here = C(c), on = (C(c + Tunnels.Steps[d]) - here).normalized, side = Vector3.Cross(on, Vector3.up); var all = new List<string>(); Sounds.Heard += (n, a, v) => all.Add(n);
        float Floor(Vector3 p) => World.FloorUnder(p + V(0, 0.8, 0)); Vector3 On(Vector3 p) { p.y = Floor(p); return p; }
        // it comes to you, and stops for as long as you are not there
        void Meet(float far) { goo.Clear(); me.mimic.Free(); blood.Clear(); me.arms.Died(); me.there = true; Stand(me, here - on * 1.5f + side * 0.2f, here + on * 4); goo.Call(me.loco.Head); float e = t + 60; while (t < e && -goo.look.At(me.loco.Head) > far) Play(Dt); me.Face(goo.look.heart.Spot); }
        // where it is so deep in front of you, on the walkway
        Vector3 In(float deep) { for (float s = 0; s < 16; s += 0.1f) foreach (float q in new[] { 1f, -1 }) { Vector3 p = me.loco.Head + on * (s * q); if (Tunnels.Inside(p, 0.3f) && goo.look.At(p - V(0, 0.9, 0)) > deep) return On(p); } return Vector3.zero; }

        // drops, a spray and a pool
        Meet(3); float was = goo.Drunk, big = goo.look.eaten; int marks = blood.Landed; Vector3 spot = In(1.2f); for (int i = 0; i < 20; i++) blood.Mark(spot + side * (0.02f * i), Vector3.up, 0.1f, 0, 0.1f); Say($"20 drops on it: {goo.Drunk - was:F2} m2 taken in, marks left on the ground {blood.ground.GetComponent<Renderer>().enabled} (want False), {blood.Landed - marks} landed");
        was = goo.Drunk; Vector3 dry = On(me.loco.Head - (spot - me.loco.Head).normalized * 0.5f); blood.Mark(dry, Vector3.up, 0.2f, 0, 0.1f); Play(0.1f); Say($"a drop beside it: taken in {goo.Drunk - was:F2} (want 0), lies there {blood.ground.GetComponent<Renderer>().enabled}");
        was = goo.Drunk; blood.Pool(spot, 0.8f); Play(Dt); Say($"a pool on it: {blood.Pools} pools (want 0), taken in {goo.Drunk - was:F2}, eaten {goo.look.eaten - big:F3}");
        Meet(4.5f); me.there = false; spot = On(me.loco.Head + (goo.look.heart.Spot - me.loco.Head).normalized * 3); blood.Pool(spot, 1.2f); Play(0.5f); was = goo.Drunk; int pools = blood.Pools; float e0 = t; while (t < e0 + 20 && blood.Pools > 0) Play(Dt); Say($"a pool in front of it: {pools} there, gone {blood.Pools == 0} after {t - e0:F1} s, taken in {goo.Drunk - was:F2} m2");

        // an arm
        for (int k = 0; k < 3; k++)
        {
            Meet(6); me.there = false; Rip(); me.there = true; e0 = t; while (-goo.look.At(me.loco.Head) > 3.2f && goo.Now == Goo.Stage.Creeps && t < e0 + 30) Play(Dt); me.there = false; float reach = goo.look.reach; all.Clear(); int limbs = goo.Limbs; Vector3 to = (goo.look.heart.Spot - me.loco.Head).normalized; me.Face(goo.look.heart.Spot);
            if (k == 0) Throw(to * 5.5f + V(0, 2.2, 0)); else if (k == 1) { Throw(to * 1.2f); Play(0.9f); all.Clear(); } 
            float s0 = t, fused = -1, next = 0; int shot = 0; if (k == 2) { me.loco.Teleport(me.loco.origin + to * 3.6f); Carry(V(0.2, -0.85, -0.45)); }
            while (t < s0 + 14 && (fused < 0 || t < fused + 2)) { Play(Dt); if (fused < 0 && l.way == Arms.Way.Fused) { fused = t; next = 0; shot = 0; } if (k < 2 && (fused > 0 || k == 0) && t - (fused > 0 ? fused : s0) >= next && shot < 10) { Vector3 m = l.at[1], eye = Vector3.Lerp(me.loco.Head, m, 0.35f) + V(0, 0.25, 0); Shot($"fuse{k}_{(fused > 0 ? "b" : "a")}{shot:00}", eye, m, 62); shot++; next += fused > 0 ? 0.2f : 0.12f; } }
            Say($"an arm {(k == 0 ? "thrown into it" : k == 1 ? "lying in front of it" : "in your hand, held into it")}: fused {fused > 0} after {fused - s0:F1} s, arms in it {goo.Limbs - limbs} (want 1), reaches {goo.look.reach - reach:F1} m further, still to be seen {l.ape.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(x => x.name == "Arm" && x.enabled)} (want False); heard {string.Join(" ", all.Where(n => n is "gulp" or "suck" or "gurgle" or "splat").GroupBy(x => x).Select(x => x.Key + "x" + x.Count()))}");
            Vector3 big_ = me.loco.Head; if (k == 0) { Play(1.5f); Shot("fuse_after", me.loco.Head, goo.look.heart.Spot, 80); } me.grips = null; me.put[1] = null;
        }

        // blood that lies somewhere draws it there, when you are quiet
        int eaten = 0, got = 0; var when = new List<float>(); for (int k = 0; k < 6; k++)
        {
            Tunnels.Arrive((byte)(k * 31 + 5)); var a = Tunnels.At(Tunnels.Spot(0)); int w = Way(a); goo.Clear(); me.mimic.Free(); blood.Clear(); me.arms.Died(); me.there = true; Stand(me, C(a), C(a + Tunnels.Steps[w])); blood.Pool(On(C(a)), 1.5f); Play(1); var b = TunnelCheck.Path(a, x => !Tunnels.IsHall(x) && (x - a).sqrMagnitude >= 4)[^1]; Stand(me, C(b), C(a)); goo.Clear(); goo.soonest = goo.latest = 1; float s0 = t; while (t < s0 + 90 && blood.Pools > 0 && !goo.Holds) Play(Dt); if (blood.Pools == 0) { eaten++; when.Add(t - s0); } else if (goo.Holds) got++; goo.soonest = goo.latest = 1e6f;
        }
        Say($"a pool two cells away from you, with you standing still: eaten {eaten} of 6 after {string.Join(" ", when.Select(x => $"{x:F0}"))} s, you first {got}");
    }

    // ---------------------------------------------------------------- where it never goes

    public static void Halls()
    {
        Open(); var goo = me.goo; var r = new System.Random(9); int inHall = 0, lives = 0, caught = 0, silent = 0; float over = 0; long looks = 0; int near = 0; var shots = new int[10]; double worst = 0; int most = 0; int oozes = 0, sucks = 0, drains = 0, sent = 0; float ooze = 0, closest = 99, loud = 0; Sounds.Heard += Listen;
        void Listen(string name, Vector3 from, float volume) { if (name == "ooze") { oozes++; ooze = Vector3.Distance(from, me.loco.Head); closest = Mathf.Min(closest, ooze); loud = Mathf.Max(loud, volume); } else if (name == "suck" && from != Vector3.zero) sucks++; }
        for (int k = 0; k < 10; k++)
        {
            Tunnels.Arrive((byte)r.Next(256)); goo.Clear(); var hall = TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), Tunnels.IsHall)[^1]; var ways = Enumerable.Range(0, 4).Where(d => (Tunnels.Open(hall) >> d & 1) != 0 && !Tunnels.IsHall(hall + Tunnels.Steps[d])).ToList(); if (ways.Count == 0) continue; var w = Tunnels.Steps[ways[r.Next(ways.Count)]]; Vector3 to = C(hall + w) - C(hall);
            // you stand in the hall, a step away from the tunnel, and speak all the time
            Stand(me, C(hall) + to.normalized * 3.3f, C(hall + w)); me.voice = 1; goo.Call(C(hall + w) + V(0, 1, 0)); if (!goo.There) goo.Call(me.loco.Head); lives++; for (int i = 0; i < 8; i++) goo.look.Blot(me.loco.Head, 0.1f); var eat = typeof(Goo).GetField("eaten", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (float e = t + 40; t < e;) { eat.SetValue(goo, 1f); int before = oozes; Play(0.2f); if (goo.look.At(C(hall) + to * 0.6f) > 0 && oozes == before) silent++; if (goo.Now is Goo.Stage.Strikes or Goo.Stage.Holds) caught++; if (Tunnels.IsHall(goo.look.heart.at) || Tunnels.IsHall(goo.look.heart.Next)) inHall++; most = Mathf.Max(most, goo.look.Shown); if (goo.look.At(C(hall) + to * 0.6f) > 0) { near++; if (k < 6 && shots[k]++ % 20 == 5) Shot($"hall_{k}_{shots[k]:000}", C(hall) - to.normalized * 1.5f + V(0, 1.7, 0), C(hall + w) + V(0, 1, 0), 80); } for (int i = 0; i < 40; i++) { Vector3 p = C(hall) + V(r.NextDouble() * 8 - 4, 1, r.NextDouble() * 8 - 4); looks++; if (goo.look.At(p) > 0) over++; } }
            if (goo.look.At(C(hall) + to * 0.6f) > 0 && goo.Now == Goo.Stage.Creeps) { Play(3); sent++; sucks = 0; goo.Call(me.loco.Head); if (sucks > 0) drains++; }
        }
        Sounds.Heard -= Listen; Say($"in the hall you hear it {oozes} times, never closer than {closest:F2} m, up to {loud:F2} loud; it lay at the edge and could not be heard {silent} times (want 0); sent away {sent} times while it lay there, and that was heard {drains} times");
        me.voice = 0; worst = me.took.Elapsed.TotalMilliseconds / Math.Max(1, t / Dt); Say($"{lives} times at the edge of a hall, 40 s each: you caught {caught} (want 0), its heart in a hall {inHall} (want 0), goo in a hall at {over} of {looks} places (want 0), it lay right at the edge for {near * 0.2f:F0} s of {lives * 40}; up to {most} cells with skin, {worst:F3} ms a frame");
    }

    // ---------------------------------------------------------------- more than one player

    public static void Guest()
    {
        Open(); guest = Somebody(false, 8); guest.net.myPlayerId = "g"; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port));
        var goo = me.goo; var theirs = guest.goo; Tunnels.Arrive(3); var c = Cell(c => Plain(c) && Tunnels.LampOf(c) == 1); int d = Way(c); Vector3 here = C(c), on = (C(c + Tunnels.Steps[d]) - here).normalized, side = Vector3.Cross(on, Vector3.up); Vector3 a = here - on * 2 + side * 0.9f, b = here + on * 1 - side * 0.9f;
        Stand(me, a, here); Stand(guest, b, here); Play(2); byte gn = guest.net.MyNumber, mn = me.net.MyNumber; Say($"connected {guest.net.Ready}, numbers {mn} {gn}"); Ape Seen(NestCheck.Player who, byte n) => who.net.peers.TryGetValue(n, out var p) ? who.others.Find(p) : null; bool Hid(NestCheck.Player who, byte n) => who.net.peers.TryGetValue(n, out var p) && who.others.Hidden(p);
        float apart = 0, size = 0, ages = 0; int other = 0, frames = 0; void Same() { frames++; if (goo.Now != theirs.Now || goo.Who != theirs.Who) { other++; return; } if (!goo.There) return; apart = Mathf.Max(apart, Vector3.Distance(Tunnels.Close(goo.look.heart.Spot, theirs.look.heart.Spot), theirs.look.heart.Spot)); size = Mathf.Max(size, Mathf.Abs(goo.look.reach - theirs.look.reach)); if (goo.Now is Goo.Stage.Strikes or Goo.Stage.Holds) ages = Mathf.Max(ages, Mathf.Abs(goo.Age - theirs.Age)); }

        foreach (bool mine in new[] { false, true })
        {
            // the one who is meant stands nearer, and the other one goes far back
            var who = mine ? me : guest; var far = mine ? guest : me; byte n = mine ? mn : gn; goo.Clear(); Play(0.5f); Stand(who, here, here + on); Vector3 off = here - on * 30; Stand(far, here, here + on); far.there = false; who.there = true; Play(1); apart = size = ages = other = frames = 0; int died = who.died, otherDied = far.died;
            goo.Call(who.loco.Head); float e = t + 60; while (t < e && goo.Now != Goo.Stage.Strikes) { Play(Dt, Same); } float s0 = t, gone = -1, between = 0, heads = 0; int shot = 0; float next = 0; var ape = Seen(far, n); var own = new Torn(who, who.ape); var other_ = new Torn(far, ape);
            while (t < s0 + 10.5f)
            {
                Play(Dt, Same); own.Look(t - s0); other_.Look(t - s0); if (gone < 0 && Hid(far, n)) gone = t - s0; bool both = who.goo.Holds && far.goo.Now == Goo.Stage.Holds && who.goo.Since is > 1.2f and < Goo.Drawn && far.goo.Since > 1.2f; if (both) { between = Mathf.Max(between, Vector3.Distance(who.goo.Hung.p, far.goo.Hung.p)); if (far.goo.wreck.Beheaded && far.goo.Since > Goo.Beheads + 0.3f) heads = Mathf.Max(heads, Vector3.Distance(G.U(ape.head.position) + G.Up * 0.22f, who.loco.Head)); }
                if (!mine && t - s0 > next && shot < 18) { Vector3 front = new Vector3(Mathf.Sin(far.goo.Faces), 0, Mathf.Cos(far.goo.Faces)), at = far.goo.Since > 0 ? far.goo.Place_ : ape.Chest.p; Shot($"guest_{shot:00}", at + front * 2 - Vector3.Cross(front, G.Up) * 0.75f, at - V(0, 0.15, 0), 78); shot++; next += 0.45f; }
            }
            Say($"{(mine ? "the host" : "the guest")} is caught: {own}; dead {who.died - died} (want 1), the other one dead {far.died - otherDied} (want 0)"); Say($"the other one sees: {other_}; gone after {gone:F2} s; bodies up to {between:F2} m apart, heads {heads:F2} m; both the same but {100f * other / Mathf.Max(1, frames):F1} % of the time, hearts up to {apart:F2} m apart, reach {size:F2} m, clock {ages:F2} s");
            Play(8); ape = Seen(far, n); Say($"8 s later: {Whole(who, who.ape)}; for the other one: {(ape == null ? "nobody there" : Whole(far, ape))}; arms in it {goo.Limbs} and {theirs.Limbs}, goo {goo.Now} and {theirs.Now}"); far.there = true;
        }

        // an arm that the guest throws into it, and one that hears nobody: the guest only speaks
        goo.Clear(); Play(0.5f); me.there = guest.there = true; Stand(me, here - on * 2, here); Stand(guest, here + side * 0.8f, here + on); Play(1); int limbs = goo.Limbs; goo.Call(guest.loco.Head); { float e = t + 60; while (t < e && -goo.look.At(guest.loco.Head) > 3.5f) Play(Dt); } guest.goo.Clear(); Say($"a guest that forgets it knows it again after a moment: {Until(() => guest.goo.There, 1.5f):F2} s");
        // one that comes later sees it where it is, and the owner's order works from the guest
        goo.Clear(); Play(2.5f); Say($"gone for both {!goo.There && !theirs.There}"); guest.net.GiveOrder(Net.Pour, Net.All, guest.loco.Head); Play(0.6f); Say($"somebody who is no owner calls it: comes {goo.There} (want False)");
        me.net.Trust(gn); Play(0.2f); guest.net.GiveOrder(Net.Pour, Net.All, guest.loco.Head); Say($"the owner calls it: {Until(() => goo.There, 1.5f):F2} s, the guest sees it {Until(() => theirs.There, 1.5f):F2} s"); guest.net.GiveOrder(Net.Pour, Net.All, guest.loco.Head); Say($"and sends it away: {Until(() => goo.Now == Goo.Stage.Drains, 1.5f):F2} s, gone {Until(() => goo.Now == Goo.Stage.None && theirs.Now == Goo.Stage.None, 9):F1} s");
        guest.net.Close(); me.net.Close(); guest = null;
        float Until(Func<bool> f, float most) { float s = t; while (t < s + most) { if (f()) return t - s; Play(Dt); } return -1; }
    }

    public static void Run() { Some("ways hunt through grab dummy places fuse halls guest"); }
    public static void Part() => Some(Environment.GetEnvironmentVariable("PARTS") ?? ""); // PARTS: only these
    static void Some(string parts) { foreach (string p in parts.Split(' ')) { var w = System.Diagnostics.Stopwatch.StartNew(); if (p == "ways") { Ways(); Folds(); } else if (p == "hunt") Hunt(); else if (p == "grab") Grab(); else if (p == "dummy") Dummy(); else if (p == "close") Close(); else if (p == "places") Places(); else if (p == "through") Through(); else if (p == "fuse") Fuse(); else if (p == "halls") Halls(); else if (p == "guest") Guest(); else { Say("unknown part " + p); continue; } Say($"{p} took {w.Elapsed.TotalSeconds:F0} s"); } Say("goo check done"); }
}
