using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The bells and the hunter without a headset: alone, and with a guest over a real connection on this computer. SHOT_DIR: where pictures go.
public static class BellCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    class Player
    {
        public Net net = new Net(); public Locomotion loco = new Locomotion(); public Bells bells; public Mimic mimic; public Grasp grasp; public Quaternion view = Quaternion.identity; public Vector3?[] hands = new Vector3?[2]; public bool there = true;
        public Player(Game g, bool first, int seed)
        {
            T Copy<T>(T o, Transform p = null) where T : UnityEngine.Object => first ? o : UnityEngine.Object.Instantiate(o, p);
            grasp = Copy(g.grasp, g.grasp.transform.parent); bells = Copy(g.bells); var ape = Copy(g.playerApe); ape.gameObject.SetActive(false); var others = new Others(g.otherApe);
            if (!first) bells.beast = UnityEngine.Object.Instantiate(g.bells.beast);
            mimic = new Mimic(net, new Talk(() => null), loco, ape, others, Copy(g.burst), grasp, seed); mimic.firstWait = 1e9f; mimic.untilNextForCheck = 1e9f;
            loco.headLocal = new Vector3(0, 1.6f, 0); bells.Begin(net, loco, mimic, others, grasp, seed);
        }
        public void Step(float t)
        {
            mimic.Step(Dt, t, view, hands, new[] { Quaternion.identity, Quaternion.identity }, false, there); net.Step(Dt, new Stance { neck = new Pose3(loco.Head - new Vector3(0, 0.22f, 0), Quaternion.identity), left = new Pose3(loco.Head, Quaternion.identity), right = new Pose3(loco.Head, Quaternion.identity), head = view });
            bells.Step(Dt, t, view, hands, there, false);
        }
        public void Face(Vector3 at) { Vector3 w = at - loco.Head; view = Quaternion.LookRotation(-w.normalized, Vector3.up); }
    }

    // What it sees and hears: it must go for that one and for nobody else.
    public static void RunSense()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = "";
        var me = new Player(game, true, 3); var bells = me.bells; var guest = new Player(game, false, 8); guest.net.myPlayerId = "g"; float t = 0; var heard = new List<string>(); Sounds.Heard += (n, a, l) => heard.Add(n);
        me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port)); float[] voice = new float[2]; bells.Voice = n => n < 2 ? voice[n] : 0;
        void Play(float s, Action each = null) { int k = 0; for (float end = t + s; t < end; t += Dt) { me.Step(t); guest.Step(t); each?.Invoke(); if (++k % 3 == 0) System.Threading.Thread.Sleep(1); } }
        Vector3 Floor(Vector3 p) { p.y = World.FloorUnder(p + V(0, 2, 0)); return p; } var r = new System.Random(7);
        bool Free(Vector3 p) => World.FloorUnder(p + V(0, 2, 0)) < 0.3f && World.Clear(Floor(p) + V(0, 1, 0), 0.6f);
        // a place for it, looking along +z, and a place for somebody at this angle and distance, with or without something in between
        bool Find(float angle, float far, bool open, out Vector3 at, out Vector3 who)
        {
            for (int i = 0; i < 20000; i++) { at = Floor(V(r.NextDouble() * 70 - 35, 0, r.NextDouble() * 70 - 35)); who = Floor(at + V(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * far); if (!Free(at) || !Free(who)) continue; bool clear = true, shut = true; for (float h = 0.4f; h < 1.6f; h += 0.3f) for (int k = -2; k < 3; k++) { bool hit = World.Sweep(at + V(k * 0.5, h, 0), who + V(0, 1.6, 0), 0.04f, out _); clear &= !hit; shut &= hit; } if (open ? clear : shut) return true; }
            at = who = default; Say("NO PLACE"); return false;
        }
        Vector3 away = Floor(V(52, 0, -52));
        // it stands there, and after this long: whom does it know of?
        string Go(Vector3 at, Vector3 mine, Vector3 theirs, float s, Action each = null)
        {
            bells.Hush(); voice[0] = voice[1] = 0; me.mimic.Free(); guest.mimic.Free(); Stand2(me, mine); Stand2(guest, theirs); Play(0.1f); for (int i = 0; i < 17 * 8; i++) { t += 0.125f; bells.Step(0.125f, t, me.view, me.hands, true, false); } Play(1.2f); bells.Hush(); heard.Clear();
            bells.Emerge(at, 0, 0.05f, 99); int who = -1; float took = 0, from = t; Play(s, () => { each?.Invoke(); if (who < 0 && bells.Aware) { who = bells.Prey; took = t - from; } }); return who < 0 ? "nobody" : $"{(who == 0 ? "host" : "guest")} after {took:F1} s";
        }
        void Stand2(Player p, Vector3 at) { p.loco.Teleport(at); p.hands[0] = p.hands[1] = null; }
        Vector3 a, b; const float Pi = Mathf.PI;
        Find(0, 14, true, out a, out b); Say($"14 m in front of it, still: {Go(a, b, away, 1)} (want host)"); Say($"runs: after 1 s {Vector3.Distance(bells.Where, a):F1} m from where it stood"); Play(0.7f); Say($"growls when it notices {heard.Count(x => x == "growl") > 0}, for the guest too {guest.bells.Out}");
        Find(0, 26, true, out a, out b); Say($"26 m in front of it, still: {Go(a, b, away, 0.6f)} (want nobody)");
        Find(Pi, 9, true, out a, out b); Say($"9 m behind it, still: {Go(a, b, away, 1)} (want nobody)");
        int n = 0; Say($"9 m behind it, somebody who runs: {Go(a, b, away, 1.4f, () => me.loco.Teleport(b + V(Mathf.Sin(n++ * 0.05f) * 2f, 0, 0)))} (want host)");
        n = 0; Say($"9 m behind it, somebody who creeps: {Go(a, b, away, 1, () => me.loco.Teleport(b + V(Mathf.Sin(n++ * 0.016f) * 0.8f, 0, 0)))} (want nobody)");
        Find(0, 12, false, out a, out b); Say($"12 m away behind something, still: {Go(a, b, away, 0.8f)} (want nobody)");
        Say($"the same, and speaks: {Go(a, b, away, 1.4f, () => voice[0] = 0.5f)} (want host)"); Say($"the same place, the guest: {Go(a, away, b, 1.4f, () => voice[1] = 0.5f)} (want guest)");
        // the nearest one is silent behind its back, the other one further away in front of it
        Vector3 c; do Find(0, 15, true, out a, out b); while (!Free(c = Floor(a + V(0, 0, -6)))); Say($"host silent 6 m behind it, guest 15 m in front: {Go(a, c, b, 1)} (want guest)");
        Say($"host in front at 15 m, guest speaks loudly 6 m behind: {Go(a, b, c, 1, () => voice[1] = 1)} (either, and only one)");
        // it loses somebody: it goes to where that one was, and then looks elsewhere
        Find(0, 14, true, out a, out b); Go(a, b, away, 1.1f); me.there = false; float near = 99, forgot = -1, since = t; Play(25, () => { near = Mathf.Min(near, Vector3.Distance(bells.Mid, b)); if (forgot < 0 && !bells.Knows) forgot = t - since; }); Say($"lost: goes to where you were, {near:F1} m from there, looks round after {forgot:F1} s, knows of nobody {!bells.Aware}");
        bells.Noise(b, 200); Say($"a noise: goes there {bells.Knows}"); near = 99; Play(25, () => near = Mathf.Min(near, Vector3.Distance(bells.Mid, b))); Say($"came {near:F1} m near to it");
        float way = 0, top = 0, still = 0; Vector3 was = bells.Mid; var seen = new HashSet<Vector2Int>(); double worst = 0; var watch = new System.Diagnostics.Stopwatch(); int out_ = 0;
        for (int i = 0; i < 72 * 150; i++) { t += Dt; watch.Restart(); bells.Step(Dt, t, me.view, me.hands, true, false); worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds); if (!bells.Out) out_++; float d = Vector3.Distance(was, bells.Mid); way += d; if (bells.Aware == false) top = Mathf.Max(top, d < 0.5f ? d / Dt : 0); if (d < 0.001f) still += Dt; was = bells.Mid; seen.Add(new Vector2Int(Mathf.RoundToInt(was.x / 10), Mathf.RoundToInt(was.z / 10))); }
        Say($"150 s with nobody near: went {way:F0} m, at most {top:F1} m/s, stood {still:F0} s, was in {seen.Count} parts of 10 m, away {out_ / 72} s, leaps {bells.Leaps}, slowest frame {worst:F1} ms");
        guest.net.Close(); me.net.Close(); Say("sense check done");
    }

    // Does it catch somebody who keeps moving, and does it ever fly? PICS: also takes pictures for a video.
    public static void RunChase()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = "";
        var me = new Player(game, true, 3); var bells = me.bells; float t = 0; int died = 0; bells.Died += () => died++; var r = new System.Random(11); int floats = 0, air = 0, frames = 0; float head = 0; int heads = 0, lands = 0; Sounds.Heard += (n, a, l) => { if (n == "land") lands++; };
        Vector3 Floor(Vector3 p) { p.y = World.FloorUnder(p + V(0, 2, 0)); return p; } bool Free(Vector3 p) => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 57 && World.FloorUnder(p + V(0, 2, 0)) < 0.35f && World.Clear(Floor(p) + V(0, 1, 0), 0.5f);
        void Step() { me.Step(t); t += Dt; if (!bells.Out) return; frames++; if (bells.Air) air++; else if (!Physics.CheckSphere(G.U(bells.Mid), 1.06f, 1)) floats++; if (bells.Aware && !bells.Air) { head += Vector3.Dot(G.U(bells.beast.head.position) - bells.Mid, bells.Way * G.Back); heads++; } }
        // from: where it stands. path: where the feet of the player are after so many seconds
        float Chase(Vector3 from, float tall, Func<float, Vector3> path, float most, out float gap)
        {
            bells.Hush(); me.mimic.Free(); me.loco.headLocal = V(0, tall, 0); me.loco.Teleport(path(0)); for (int i = 0; i < 17 * 8; i++) { t += 0.125f; bells.Step(0.125f, t, me.view, me.hands, true, false); } bells.Hush();
            Vector3 to = path(0) - from; bells.Emerge(from, Mathf.Atan2(to.x, to.z), 0.02f, 99); for (int i = 0; i < 60; i++) Step(); int before = died; gap = 0;
            for (float s = 0; s < most; s += Dt) { me.loco.Teleport(path(s)); Step(); if (died > before) { Vector3 h = me.loco.Head; gap = Vector3.Distance(G.U(bells.beast.head.position), h); return s; } } return -1;
        }
        void Many(string name, float tall, Func<Vector3, Vector3, float, Vector3> how, float need, float start)
        {
            int got = 0, all = 0; float sum = 0, longest = 0, gaps = 0, widest = 0; float[] off = { floats, air, frames };
            for (int i = 0; i < 4000 && all < 12; i++)
            {
                Vector3 p = Floor(V(r.NextDouble() * 90 - 45, 0, r.NextDouble() * 90 - 45)); float q = (float)r.NextDouble() * 6.283f; Vector3 d = V(Mathf.Sin(q), 0, Mathf.Cos(q)), from = Floor(p - d * start); bool ok = Free(from) && !World.Sweep(from + V(0, 1, 0), p + V(0, 1, 0), 0.2f, out _); for (float s = 0; ok && s < need; s += 0.1f) { Vector3 w = how(p, d, s); ok = Free(w); } if (!ok) continue;
                all++; float took = Chase(from, tall, s => { Vector3 w = how(p, d, Mathf.Min(s, need)); float y = w.y; w = Floor(w); w.y += y - p.y; return w; }, need, out float gap); if (took >= 0) { got++; sum += took; longest = Mathf.Max(longest, took); gaps += gap; widest = Mathf.Max(widest, gap); }
            }
            Say($"{name}: caught {got} of {all}, after {sum / Mathf.Max(1, got):F1} s, at most {longest:F1}; its head then {gaps / Mathf.Max(1, got):F1} m from yours, at most {widest:F1}; in the air {100 * (air - off[1]) / Mathf.Max(1, frames - off[2]):F0}%, floated in {floats - off[0]} frames (want 0)");
        }
        foreach (float tall in new[] { 1.6f, 0.9f })
        {
            Many($"head {tall} m up, runs straight away at 4 m/s", tall, (p, d, s) => p + d * 4 * s, 4, 6); Many($"head {tall} m up, runs straight away at 6 m/s", tall, (p, d, s) => p + d * 6 * s, 5, 5);
            Many($"head {tall} m up, in circles at 5 m/s", tall, (p, d, s) => p + V(Mathf.Cos(s * 2) - 1, 0, Mathf.Sin(s * 2)) * 2.5f, 8, 7); Many($"head {tall} m up, zigzag at 5 m/s", tall, (p, d, s) => p + d * 3.2f * s + Vector3.Cross(d, Vector3.up) * (Mathf.Abs(Mathf.Repeat(s, 1.2f) - 0.6f) - 0.6f) * 6, 5, 6);
            Many($"head {tall} m up, hops at 4 m/s, 1.2 m high", tall, (p, d, s) => p + d * 4 * s + V(0, 1.2f * Mathf.Sin(Mathf.PI * Mathf.Repeat(s, 1)), 0), 5, 6);
        }
        Say($"its head is {head / heads:F2} m in front of its hips");
        // up on something high: it comes up, and then the player jumps down and runs
        int down = 0, tries = 0; float over = 0; var notes = new List<string>(); floats = air = frames = 0; lands = 0;
        for (int i = 0; i < 60000 && tries < 10; i++)
        {
            Vector3 p = V(r.NextDouble() * 90 - 45, 8, r.NextDouble() * 90 - 45); p.y = World.FloorUnder(p); if (p.y < 1.8f || p.y > 5 || !World.Clear(p + V(0, 1, 0), 0.4f)) continue; float q = (float)r.NextDouble() * 6.283f; Vector3 d = V(Mathf.Sin(q), 0, Mathf.Cos(q)); if (Enumerable.Range(4, 10).Any(k => !Free(p + d * k) ) || World.Sweep(p + V(0, 1, 0), p + d * 4 + V(0, 1, 0), 0.25f, out _)) continue;
            tries++; bells.Hush(); me.mimic.Free(); me.loco.headLocal = V(0, 1.2, 0); me.loco.Teleport(p); for (int k = 0; k < 17 * 8; k++) { t += 0.125f; bells.Step(0.125f, t, me.view, me.hands, true, false); } bells.Hush(); Vector3 from = Floor(p + d * 9); bells.Emerge(from, Mathf.Atan2(-d.x, -d.z), 0.02f, 99); int before = died; float e = t + 25;
            while (t < e && died == before && !(bells.Out && bells.Mid.y > p.y - 0.9f && Vector3.Distance(bells.Mid, p) < 5)) { me.loco.Teleport(p); if (bells.Out && !bells.Knows) bells.Noise(p, 500); Step(); } bool came = died == before && t < e; float high = bells.Mid.y, jumped = t, at = p.y, fast = 0; Vector3 w = p; int f0 = floats, a0 = air;
            // you are down there already, and run on
            me.grasp.gameObject.SetActive(false); w = Floor(p + d * 6); float top = bells.Mid.y, lowest = top, ground = -1, sink = 0; Vector3 last = bells.Mid;
            while (came && t < jumped + 7 && died == before) { float s = t - jumped; Vector3 n = Floor(p + d * Mathf.Min(13, 6 + 3 * s)); me.loco.Teleport(n); if (!bells.Knows) bells.Noise(n, 500); Step(); sink = Mathf.Max(sink, Mathf.Abs(bells.Mid.y - last.y) / Dt); if (!bells.Air) { lowest = Mathf.Min(lowest, bells.Mid.y); } last = bells.Mid; if (ground < 0 && bells.Mid.y < World.FloorUnder(n + V(0, 0.5, 0)) + 0.9f) ground = t - jumped; }
            if (came && died > before) down++; notes.Add(came ? $"{p.y:F1} m: {(died > before ? $"caught {t - jumped:F1} s after you were down, it was down after {ground:F1} s, {sink:F1} m/s up or down at most" : $"not caught, {Vector3.Distance(bells.Mid, me.loco.Head):F1} m away at {bells.Mid}")}, floated {floats - f0}, fell {(air - a0) * Dt:F1} s" : died > before ? $"{p.y:F1} m: caught up there" : $"{p.y:F1} m: NEVER CAME UP, at {bells.Mid}");
        }
        Say($"jumped down from something high, {tries} times: {string.Join("; ", notes)}"); Say($"floated in {floats} of {frames} frames (want 0), landed {lands} times"); Say("chase check done");
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        var me = new Player(game, true, 3); var bells = me.bells; var loco = me.loco; float t = 0; var heard = new List<string>(); Sounds.Heard += (n, a, l) => heard.Add(n); Player guest = null;
        void Play(float s, Action each = null) { int k = 0; for (float end = t + s; t < end; t += Dt) { me.Step(t); guest?.Step(t); each?.Invoke(); if (guest != null && ++k % 3 == 0) System.Threading.Thread.Sleep(1); } }
        void Stand(Player p, Vector3 at, Vector3 look) { p.loco.Teleport(at); p.Face(look); p.hands[0] = p.hands[1] = null; }
        void Shot(string name) { game.cam.fieldOfView = 80; G.Place(game.cam.transform, loco.Head, me.view); game.mood.Step(5, loco.Head, me.view * G.Forward); Checks.Shoot(game.cam, dir + "/bell_" + name + ".png", 1100, 1000); }
        // stands in front of a bell and strikes it with the right hand
        void Ring(Player p, int i) { Vector3 b = bells.Bell(i), from = b + V(0, 0, 0.8); Stand(p, new Vector3(from.x, World.FloorUnder(from), from.z), b); Vector3 L(Vector3 w) => w - p.loco.origin; for (int k = 0; k < 20; k++) { p.hands[1] = L(b + V(0, 0, 0.6 - k * 0.04)); Play(Dt); } p.hands[1] = null; }

        Say($"{bells.spots.Length} places; bell {bells.Bell(0).y - World.FloorUnder(bells.Bell(0) + V(0.9, 0, 0.9)):F2} m above the ground");
        int same = 0; for (int i = 0; i < 4; i++) for (int j = 0; j < i; j++) if (Vector3.Distance(bells.Bell(i), bells.Bell(j)) < 10) same++; Say($"bells too near to each other: {same} (want 0)");
        Play(20); Say($"nothing comes without a bell: {!bells.Out}");
        Vector3 b0 = bells.Bell(0); Stand(me, new Vector3(b0.x, World.FloorUnder(b0 + V(0, 0, 2)), b0.z + 2), b0); Play(1); Shot("waits");

        Ring(me, 0); Say($"struck: {bells.Done} (want 1), heard {heard.Contains("bell")}"); Play(1); Shot("struck");
        float from_ = t; Play(14, () => { }); Say($"the hunter came: {bells.Out || me.grasp.Scares}");
        // wait for it with the back turned, then look at it
        if (!bells.Out) { bells.Wake(loco.Head); Play(2); }
        float start = Vector3.Distance(bells.Where, loco.Head); Play(1.5f, () => { if (bells.Out) me.Face(loco.Head * 2 - bells.Where - V(0, 1.5, 0)); }); Say($"with the back turned: from {start:F1} to {Vector3.Distance(bells.Where, loco.Head):F1} m");
        // it comes just as fast when it is looked at, and never jumps
        if (!bells.Out || Vector3.Distance(bells.Where, loco.Head) < 8) { bells.Hush(); Play(1); bells.Wake(loco.Head); Play(0.3f); }
        Vector3 was = bells.Where; float moved = 0; int jumps = 0; Play(4, () => { if (!bells.Out) return; me.Face(bells.Where + V(0, 1.6, 0)); float d = Vector3.Distance(was, bells.Where); if (d > 0.9f) jumps++; else moved += d; was = bells.Where; });
        Say($"looked at for 4 s: walked {moved:F2} m (up to {4 * Bells.Fast:F0}, less because it gets you), jumps {jumps} (want 0), {bells.beast.legs.Steps} steps, feet slipped {bells.beast.legs.Slid * 1000:F1} mm"); if (bells.Out) { Play(0.5f, () => me.Face(bells.Where + V(0, 1.6, 0))); Shot("hunter"); game.mood.Step(5, loco.Head, me.view * G.Forward); }
        // turned away again it gets you
        float caught = -1; from_ = t; if (!bells.Out) bells.Wake(loco.Head);
        Play(45, () => { if (caught < 0 && !bells.Knows) bells.Noise(loco.Head, 500); if (bells.Out) me.Face(loco.Head * 2 - bells.Where - V(0, 1.6, 0)); if (caught < 0 && me.grasp.Scares) caught = t - from_; }); while (me.mimic.Now == Mimic.State.Dead) Play(Dt); Say($"caught after {caught:F1} s, and back at the start {new Vector2(loco.Head.x, loco.Head.z).magnitude < 3}");
        // all over the map, from many places
        int came = 0, got = 0; var r = new System.Random(4); var far = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            Vector3 p = bells.spots[i % bells.spots.Length] + V(2, 0, 2); p.y = World.FloorUnder(p + V(0, 2, 0)); me.there = true; Stand(me, p, p + V(1, 1.6, 0)); me.mimic.Free(); Play(7); me.mimic.Free(); bells.Wake(loco.Head); bool c = false, g = false; Vector3 last = Vector3.zero;
            me.mimic.Free(); for (float e = t + 40; t < e && !g;) Play(0.1f, () => { c |= bells.Out; if (!bells.Knows) bells.Noise(loco.Head, 500); g |= me.grasp.Scares; if (bells.Out) { last = bells.Where; me.Face(loco.Head * 2 - bells.Where - V(0, 1.6, 0)); } }); if (c) came++; if (g) got++; else far.Add($"{p} {Vector3.Distance(last, loco.Head):F1}");
        }
        Say($"from 10 places: came {came}, got you {got} {string.Join("; ", far)}");
        // on top of something high
        Vector3 top = default; for (int i = 0; i < 4000 && top == default; i++) { Vector3 p = V(r.NextDouble() * 60 - 30, 6, r.NextDouble() * 60 - 30); p.y = World.FloorUnder(p); if (p.y > 1.5f && p.y < 4 && World.Clear(p + V(0, 1.1, 0), 0.5f)) top = p; }
        Stand(me, top, top + V(1, 1.6, 0)); me.mimic.Free(); Play(7); me.mimic.Free(); bells.Wake(loco.Head); bool high = false; Play(45, () => { high |= me.grasp.Scares; if (bells.Out) me.Face(loco.Head * 2 - bells.Where - V(0, 1.6, 0)); }); Say($"on a platform {top.y:F1} m up it got you: {high}");

        // with somebody else
        guest = new Player(game, false, 8); guest.net.myPlayerId = "g"; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port));
        Stand(me, V(0, 0, 2), V(0, 1.6, -5)); Stand(guest, V(0, 0, 4), V(0, 1.6, -5)); Play(9);
        Say($"same bells for both: {bells.Seed == guest.bells.Seed && Enumerable.Range(0, 4).All(i => Vector3.Distance(bells.Bell(i), guest.bells.Bell(i)) < 0.1f)}");
        Ring(guest, 1); Play(0.5f); Say($"the guest strikes one: host {bells.Done}, guest {guest.bells.Done} (want 1 1)");
        bool both = false; bool hit = false; bells.Wake(guest.loco.Head); float apart = 0; Play(40, () => { if (bells.Out && guest.bells.Out) { both = true; apart = Mathf.Max(apart, Vector3.Distance(bells.Where, guest.bells.Where)); guest.Face(guest.loco.Head * 2 - bells.Where); } hit |= guest.grasp.Scares; }); Say($"both see it {both}, at most {apart:F1} m apart; it got the lonely guest {hit}");
        for (int i = 0; i < 4; i++) { Ring(i % 2 == 0 ? me : guest, i); Play(0.8f); }
        Say($"all struck: {bells.Done} {guest.bells.Done}, light {bells.Rest:F0} {guest.bells.Rest:F0}, hunter {bells.Out} {guest.bells.Out}"); Stand(me, V(0, 0, 2), V(0, 1.6, -5)); Play(3); Shot("light");
        byte old = bells.Seed; Play(46); Say($"a new round: {bells.Done} {guest.bells.Done} struck, other places {old != bells.Seed}, same for both {bells.Seed == guest.bells.Seed}"); Shot("dark"); Sun.Fixed = 360; Shot("day"); Sun.Fixed = null;
        guest.net.Close(); me.net.Close(); Say("bell check done");
    }
}
