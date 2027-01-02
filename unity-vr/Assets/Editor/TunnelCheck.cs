using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The endless tunnels without a headset: whether they hang together and have no holes, whether a body gets through them, that no monster gets into them, and how you get in and out. SHOT_DIR: where pictures go.
public static class TunnelCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    static readonly Vector2Int[] Steps = { new(0, 1), new(1, 0), new(0, -1), new(-1, 0) };
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    // From here to the nearest cell that is so, along the tunnels.
    public static List<Vector2Int> Path(Vector2Int from, Func<Vector2Int, bool> to, int most = 200000)
    {
        var came = new Dictionary<Vector2Int, Vector2Int> { [from] = from }; var q = new Queue<Vector2Int>(); q.Enqueue(from);
        while (q.Count > 0 && came.Count < most) { var c = q.Dequeue(); if (to(c)) { var way = new List<Vector2Int> { c }; while (c != from) way.Add(c = came[c]); way.Reverse(); return way; } for (int d = 0; d < 4; d++) if ((Tunnels.Open(c) >> d & 1) != 0 && !came.ContainsKey(c + Steps[d])) { came[c + Steps[d]] = c; q.Enqueue(c + Steps[d]); } }
        return null;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        var it = game.tunnels; var r = new System.Random(5); Vector3 C(Vector2Int c) => Tunnels.Centre(c);
        // the plan
        int odd = 0, halls = 0, lows = 0, lamps = 0, missing = 0; var ways = new int[5]; const int R = Tunnels.Round / 2;
        for (int j = -R; j < R; j++) for (int i = -R; i < R; i++) { var c = new Vector2Int(i, j); int o = Tunnels.Open(c), n = 0; for (int d = 0; d < 4; d++) { bool a = (o >> d & 1) != 0, b = (Tunnels.Open(c + Steps[d]) >> (d + 2) % 4 & 1) != 0; if (a != b) odd++; if (a) n++; } ways[n]++; if (Tunnels.Open(c + new Vector2Int(Tunnels.Round, -Tunnels.Round)) != o) odd++; if (Tunnels.IsHall(c)) halls++; if (Tunnels.IsLow(c)) lows++; if (Tunnels.LampOf(c) is 1 or 3) lamps++; if (it.shapes[Tunnels.Shape(c)] == null) missing++; }
        var reach = new HashSet<Vector2Int>(); var line = new Queue<Vector2Int>(); line.Enqueue(Vector2Int.zero); reach.Add(Vector2Int.zero); Vector2Int W(Vector2Int c) => new(((c.x + R) % (2 * R) + 2 * R) % (2 * R) - R, ((c.y + R) % (2 * R) + 2 * R) % (2 * R) - R);
        while (line.Count > 0) { var c = line.Dequeue(); for (int d = 0; d < 4; d++) if ((Tunnels.Open(c) >> d & 1) != 0 && reach.Add(W(c + Steps[d]))) line.Enqueue(W(c + Steps[d])); }
        Say($"{4 * R * R} cells before it repeats, by open sides {string.Join(" ", ways)} (want none with 0), {reach.Count} hang together, {halls} halls, {lows} low, {lamps} with light; sides that do not fit {odd}, shapes missing {missing} (want 0 0)");
        var far = new List<int>(); for (int k = 0; k < 256; k++) { Tunnels.Arrive((byte)k); var d = Tunnels.At(Tunnels.Spot(0)); far.Add((Path(d, Tunnels.IsHall)?.Count ?? 999) - 1); } far.Sort(); Say($"from where you arrive to the nearest hall: {far[0] * 8} to {far[^1] * 8} m, mostly {far[128] * 8} m");

        // holes: from inside every shape, rays in all directions have to hit something, and nobody may leave the tunnels
        foreach (int s in Enumerable.Range(1, 33).Where(s => it.shapes[s] != null))
        {
            Vector2Int c = default; bool got = false; for (int k = 0; k < 400000 && !got; k++) { c = new Vector2Int(r.Next(-R, R), r.Next(-R, R)); got = Tunnels.Shape(c) == s; } if (!got) { Say($"no cell with the shape {s}"); continue; } it.Ready(C(c)); int holes = 0, outside = 0;
            for (int k = 0; k < 4000; k++) { Vector3 p = C(c) + V(r.NextDouble() * 7 - 3.5, 0.9 + r.NextDouble() * 0.7, r.NextDouble() * 7 - 3.5); if (!Tunnels.Inside(p, 0.25f) || Physics.CheckSphere(G.U(p), 0.05f)) continue; var w = UnityEngine.Random.onUnitSphere; if (!Physics.Raycast(G.U(p), G.U(w), out var h, 34)) { if (!Tunnels.Inside(p + w * 34)) holes++; } else if (!Tunnels.Inside(G.U(h.point), -0.15f)) outside++; }
            if (holes + outside > 0) Say($"shape {s}: rays that get out {holes}, hits outside {outside}");
        }
        Say($"{Enumerable.Range(1, 33).Count(s => it.shapes[s] != null)} shapes looked at, {it.shapes.Where(m => m != null).Max(m => m.triangles.Length / 3)} triangles at most");

        // a body on its way from where you arrive to the hall
        var me = new NestCheck.Player(game, true, 3); me.grasp.gameObject.SetActive(false); me.ape.gameObject.SetActive(false); var bells = me.bells; bells.nest = null; var loco = me.loco; float t = 0; int sank = 0; it.Sank += () => sank++; double worst = 0;
        void Shot(string name, Vector3 eye, Vector3 at, float view = 85) { game.cam.fieldOfView = view; Vector3 l = (at - eye).normalized; G.Place(game.cam.transform, eye, Quaternion.LookRotation(-l, Vector3.up)); game.mood.Step(t, eye, l); Checks.Shoot(game.cam, dir + "/" + name + ".png", 960, 640); }
        void Under(float dt, bool can = true) { var w = System.Diagnostics.Stopwatch.StartNew(); it.Step(dt, t, loco, can); worst = Math.Max(worst, w.Elapsed.TotalMilliseconds); }
        byte round = (byte)Enumerable.Range(0, 256).First(k => { Tunnels.Arrive((byte)k); var w = Path(Tunnels.At(Tunnels.Spot(0)), Tunnels.IsHall); return w.Count is > 7 and < 16 && w.Any(Tunnels.IsLow); });
        Tunnels.Arrive(round); var start = Tunnels.At(Tunnels.Spot(0)); var way = Path(start, Tunnels.IsHall); loco.headLocal = V(0, 1.0, 0); it.Ready(Tunnels.Spot(0)); loco.Teleport(Tunnels.Spot(0)); Say($"8 places to start are free: {Enumerable.Range(0, 8).Count(k => World.Clear(Tunnels.Spot(k) + V(0, 0.8, 0), 0.25f))}"); float went = 0; int next = 1, stuck = 0;
        for (; t < 90 && next < way.Count; t += Dt)
        {
            Vector3 to = C(way[next]) - loco.Head; to.y = 0; bool end = next == way.Count - 1; if (to.magnitude < (end ? 2.2f : 0.4f)) { next++; continue; } me.Face(loco.Head + to); Vector3 was = loco.Head; float y = World.FloorUnder(loco.Head) + 1.0f - loco.Head.y; loco.Glide(Dt, to.normalized * 5 + Vector3.up * Mathf.Clamp(y * 6, -3, 3), false); went += Vector3.Distance(was, loco.Head); if (Vector3.Distance(was, loco.Head) < 0.01f && ++stuck > 200) { Say($"stuck at {loco.Head - C(Tunnels.At(loco.Head))} in shape {Tunnels.Shape(Tunnels.At(loco.Head))}"); break; }
            Under(Dt); if ((int)(t / 4) != (int)((t - Dt) / 4)) Shot($"walk{(int)(t / 4):00}", loco.Head, loco.Head + to);
        }
        Say($"walked {went:F0} m through {way.Count} cells in {t:F1} s, arrived {next == way.Count}; {it.Many} cells there, {it.Drawn} drawn, slowest step {worst:F1} ms (without the headset's speed)");
        Vector3 hall = C(way[^1]); loco.Teleport(hall + V(0, 1.6, 0) - loco.headLocal); for (int k = 0; k < 72 * 2 && sank == 0; k++, t += Dt) { loco.Step(Dt, new Vector3?[2]); Under(Dt); } Say($"fell into the basin: {sank > 0}, head {loco.Head.y:F2} m high"); Shot("hall", hall + V(2.4, 2.0, 2.4), hall + V(0, 0.8, 0), 95); Shot("hall_up", hall + V(2.2, 1.2, 0), hall + V(-3, 3.6, 0), 95);
        sank = 0; Vector3 rim = hall + V(Tunnels.Basin + 0.6, 0, 0); loco.Teleport(rim + V(0, 1, 0) - loco.headLocal); for (int k = 0; k < 72; k++) { loco.Step(Dt, new Vector3?[2]); Under(Dt); } Say($"beside the basin nothing happens: {sank == 0}");

        // every kind of place, to look at
        foreach (var (name, f) in new (string, Func<Vector2Int, bool>)[] { ("straight", c => Tunnels.Shape(c) == 5 && Tunnels.LampOf(c) == 1), ("straight_dark", c => Tunnels.Shape(c) == 5 && Tunnels.LampOf(c) == 0), ("corner", c => Tunnels.Shape(c) == 3), ("tee", c => Tunnels.Shape(c) == 7), ("cross", c => Tunnels.Shape(c) == 15), ("dead_end", c => Tunnels.Shape(c) == 1), ("low", c => Tunnels.Shape(c) == 32) })
        { var c = Path(start, f)[^1]; it.Ready(C(c)); loco.Teleport(C(c)); Under(Dt); Vector3 eye = C(c) + V(0.9, 1.5, 3.6); Shot(name, name == "low" ? eye + V(0, 0, 1.5) : eye, C(c) + V(-0.2, 1.3, -2)); }
        // so far out that it repeats
        { var c = Path(new Vector2Int(R - 3, 0), c => c.x == R + 1)[^1]; it.Ready(C(c)); loco.Teleport(C(c) + V(0, 0.3, 0)); loco.velocity = V(1, 0, 0.5); int shape = Tunnels.Shape(c); Under(Dt); Say($"past the end: now at cell {Tunnels.At(loco.Head)}, the same shape {Tunnels.Shape(Tunnels.At(loco.Head)) == shape}, still moving {loco.velocity.magnitude > 1}, ground there {Tunnels.There(loco.Head)}"); }
        // between the tunnels
        loco.Teleport(C(start) + V(4, 0.5, 4)); for (int k = 0; k < 90; k++) { t += Dt; Under(Dt); } Say($"put back from between the tunnels: {Tunnels.Inside(loco.Head)}");

        // no monster comes here
        {
            var mimic = me.mimic; void Play(float s, bool bell = true) { for (int i = 0; i < s * 8; i++) { t += 0.125f; mimic.Step(0.125f, t, me.view, me.hands, new[] { Quaternion.identity, Quaternion.identity }, false, true); Under(0.125f); if (bell) bells.Step(0.125f, t, me.view, new Vector3?[2], true, false); me.nest.Step(0.125f, t, me.view, true); } }
            bells.nest = me.nest; Vector3 up = V(0, 0, 3), down = Tunnels.Spot(0); loco.Teleport(down); it.Ready(down); mimic.Free(); bells.Hush(); bells.shortest = bells.longest = 1e6f; bool came = false; int dead = me.died; bells.Voice = _ => 1;
            for (int i = 0; i < 300; i++) { Play(1); came |= bells.Out; } bells.Wake(loco.Head); Play(8); came |= bells.Out; bells.Emerge(loco.Head + V(2, 0, 0), 0, 0.1f, 99); Play(2); came |= bells.Out; Say($"5 minutes in the tunnels, shouting: the hunter came {came}, died {me.died - dead} (want False 0)");
            loco.Teleport(up); Under(Dt); Say($"back in the playground: the sky is there {it.outside.All(x => x.enabled)}"); bool there = false; for (int i = 0; i < 60 && !there; i++) { Play(1); there = bells.Out; } Say($"there the hunter still comes: {there}");
            bells.Hush(); mimic.Free(); Play(0.5f); bells.Emerge(V(9, 0, 9), 0, 0.02f, 99); Play(0.5f); bool hunts = bells.Out; loco.Teleport(down); dead = me.died; Play(25); Say($"it hunts {hunts}, you go down: gone after a while {!bells.Out}, died {me.died - dead} (want 0)");
            loco.Teleport(up); mimic.Free(); bells.Hush(); Play(0.5f); bool into = me.nest.Take(0); for (int i = 0; i < 20 && me.nest.Now != Nest.Stage.Inside; i++) Play(1, false); bool inside = me.nest.Now == Nest.Stage.Inside; loco.Teleport(down); Play(1, false); Say($"it is inside you {into && inside}, you go down: rid of it {!me.nest.Busy && !mimic.nested}"); bells.nest = null;
            // the mimic needs somebody else in the server
            var friend = new Net { myPlayerId = "f" }; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); friend.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port)); mimic.Joined(); mimic.untilNextForCheck = 1e9f;
            void Both(float s, Vector3 other) { for (int i = 0; i < s * 20; i++) { t += 0.05f; mimic.Step(0.05f, t, me.view, me.hands, new[] { Quaternion.identity, Quaternion.identity }, false, true); var st = new Stance { neck = new Pose3(other, Quaternion.identity), left = new Pose3(other, Quaternion.identity), right = new Pose3(other, Quaternion.identity), head = Quaternion.identity }; me.net.Step(0.05f, st); friend.Step(0.05f, st); System.Threading.Thread.Sleep(4); } }
            loco.Teleport(down); Both(2, down + V(1, 1, 0)); mimic.Hurry(); mimic.Take(true); mimic.Take(); bool below = mimic.Now == Mimic.State.Taken; loco.Teleport(up); Both(0.5f, up + V(1, 1, 0)); mimic.Hurry(); mimic.Take(); bool above = mimic.Now == Mimic.State.Taken; loco.Teleport(down); Both(0.5f, down + V(1, 1, 0)); Say($"a mimic takes you: in the tunnels {below} (want False), in the playground {above} (want True), and when you go down with it you are free {mimic.Now == Mimic.State.You}");
            int taken = 0; friend.TakenOver += _ => taken++; for (int i = 0; i < 6; i++) { mimic.untilNextForCheck = 0.01f; Both(0.3f, down + V(1, 1, 0)); } int low = taken; bool mine = mimic.Now == Mimic.State.Taken; mimic.untilNextForCheck = 1e9f; Both(1, up + V(1, 1, 0)); for (int i = 0; i < 6; i++) { mimic.untilNextForCheck = 0.01f; Both(0.3f, up + V(1, 1, 0)); } Say($"the host chooses 6 times while all are down: took {low}, itself {mine} (want 0 False); while the other one is up: {taken} (want 6)");
            friend.Close(); me.net.Close(); mimic.Free(); loco.Teleport(up); Under(Dt);
        }

        // dying down there, and the places over the net
        loco.Teleport(Tunnels.Spot(0) + V(0, 0, 0)); Say($"who dies down there starts again there: {Tunnels.In(Tunnels.Again(loco.Head, 2))}, up here {!Tunnels.In(Tunnels.Again(V(3, 0, 3), 2))}");
        var guest = new Net { myPlayerId = "g" }; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port)); float wrong = 0; int heard = 0;
        foreach (var p in new[] { V(3000.123, 1.2, 4.567), V(1977, 1, -1023.9), V(4023.4, 0.9, 1023.1), V(-59.3, 4, 59.3), V(64, -60, 64) })
        { var st = new Stance { neck = new Pose3(p, Quaternion.identity), left = new Pose3(p + V(0.3, 0, 0), Quaternion.identity), right = new Pose3(p, Quaternion.identity), head = Quaternion.identity }; for (int i = 0; i < 60; i++) { guest.Step(Dt, st); me.net.Step(Dt, st); System.Threading.Thread.Sleep(3); } foreach (var x in me.net.peers.Values) if (x.Read(me.net.Clock, out var got)) { heard++; wrong = Mathf.Max(wrong, Vector3.Distance(got.neck.p, p), Vector3.Distance(got.left.p, p + V(0.3, 0, 0))); } }
        Say($"places over the net: {heard} of 5 heard, off by {wrong * 1000:F1} mm at most"); guest.Close(); me.net.Close(); Say("tunnel check done");
    }
}
