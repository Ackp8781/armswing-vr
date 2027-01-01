using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tearing off an arm without a headset: alone, and as a guest in the same server sees it. SHOT_DIR: where pictures go.
public static class ArmCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    class Player
    {
        public Net net; public Locomotion loco; public Ape ape; public Others others; public Arms arms; public Mimic mimic; public Grasp grasp; public Talk talk = new Talk(() => null); public Quaternion view = Quaternion.identity;
        public Vector3?[] hands = { V(-0.26, 1.36, -0.40), V(0.26, 1.36, -0.40) }; public Quaternion[] turns = { Quaternion.identity, Quaternion.identity }; public bool[] grips = new bool[2], spare = new bool[2]; readonly Vector3?[] move = new Vector3?[2]; public bool must; public double ms;
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        public Player(Game g, bool first, Vector3 at, string id)
        {
            T Copy<T>(T o, Transform p = null) where T : UnityEngine.Object => first ? o : UnityEngine.Object.Instantiate(o, p);
            net = first ? g.online.net : new Net(); net.myPlayerId = id; net.myName = id; loco = first ? g.loco : new Locomotion(); ape = Copy(g.playerApe); arms = Copy(g.arms); grasp = Copy(g.grasp, g.grasp.transform.parent); others = new Others(g.otherApe);
            mimic = new Mimic(net, talk, loco, ape, others, Copy(g.burst), grasp, 5); mimic.firstWait = 1e9f; loco.headLocal = V(0, 1.6, 0); loco.Teleport(at); ape.TuckNeck(); arms.Begin(net, ape, others, grasp, first ? g.camcorder : null); if (!first) ape.gameObject.SetActive(false);
        }
        public void Step(float t)
        {
            grasp.Step(Dt, 0, -1, false, 0); spare = arms.Grip(hands, grips, !must, must); for (int i = 0; i < 2; i++) move[i] = hands[i]; arms.Hide(move); loco.sits = arms.Busy; loco.Step(Dt, move); Game.PoseAvatar(ape, loco, view, arms.Shown(move), turns, Dt);
            net.Step(Dt, ape.Read(loco.turn * view)); others.Step(net, loco.Head, talk, mimic.stare); watch.Restart(); arms.Step(Dt, t, loco.Head, loco.turn * view * G.Forward); ms = watch.Elapsed.TotalMilliseconds;
        }
        // Puts the palm there. way: where the fingers point, back: where the back of the hand points, both in the map.
        public void Put(int i, Vector3 at, Vector3 way, Vector3 back) { hands[i] = loco.turn.Inverted() * (at - loco.origin); turns[i] = loco.turn.Inverted() * Quaternion.LookRotation(-way, back) * Game.Grip(i).Inverted(); }
        public Pose3 Palm(int i) => ape.Palm(i);
    }
    // Two players in a server do anything at all with their hands and grips: nothing may break, and both have to see the same in the end.
    public static void RunWild()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = "";
        var b = new Player(game, false, V(1, 0, 2), "b"); var a = new Player(game, true, V(0, 0, 3), "a"); var all = new[] { a, b }; var r = new System.Random(12); float t = 0; double Any(double x, double y) => x + (y - x) * r.NextDouble();
        a.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); b.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(a.net.Port));
        var goal = new Vector3[2, 2]; var until = new float[2, 2]; var seen = new Dictionary<string, int>(); int bad = 0, other = 0, compared = 0; float deepest = 0, fastest = 0; var ways = new Arms.Way[2]; var since = new float[2];
        bool Sane(Vector3 v) => !(float.IsNaN(v.x + v.y + v.z) || v.magnitude > 200);
        for (int f = 0; f < 72 * 70; f++, t += Dt)
        {
            for (int p = 0; p < 2; p++)
            {
                var it = all[p]; var l = it.arms.Mine;
                for (int i = 0; i < 2; i++)
                {
                    if (t > until[p, i]) { until[p, i] = t + (float)Any(0.15, 1.1); goal[p, i] = V(Any(-0.7, 0.7), Any(0.9, 1.75), Any(-0.75, 0.1)); if (r.NextDouble() < 0.35) { var o = it.ape.Posed(1 - i); goal[p, i] = it.loco.turn.Inverted() * (Vector3.Lerp(o.elbow, o.wrist, (float)Any(-0.3, 1)) - it.loco.origin); } if (r.NextDouble() < 0.5) it.grips[i] = !it.grips[i]; if (r.NextDouble() < 0.01) it.hands[i] = null; }
                    it.hands[i] = Vector3.MoveTowards(it.hands[i] ?? goal[p, i], goal[p, i], (float)Any(0.01, 0.05)); it.turns[i] = Quaternion.Slerp(it.turns[i], Quaternion.LookRotation(V(Any(-1, 1), Any(-1, 1), Any(0.2, 1))), 0.03f);
                }
                if (r.NextDouble() < 0.0005) it.must = !it.must; else if (it.must && r.NextDouble() < 0.02) it.must = false; if (r.NextDouble() < 0.001) it.loco.SnapTurn(0.5f);
                if (l.way == Arms.Way.Loose && r.NextDouble() < 0.002) it.arms.Died();
                it.Step(t); string key = l.way.ToString(); seen[key] = seen.GetValueOrDefault(key) + 1; if (l.way != ways[p]) { ways[p] = l.way; since[p] = t; }
                foreach (var x in new[] { it.arms, all[1 - p].arms }) { var y = x == it.arms ? l : x.net_Other(); if (y == null || y.way == Arms.Way.Whole) continue; foreach (var v in y.at) if (!Sane(v)) bad++; if (!Sane(y.Stump) || !Sane(y.End) || !Sane(y.now.hand.p) || !Sane(y.soak)) bad++; if (y.way >= Arms.Way.Off) foreach (var v in y.at) if (v.y < -0.35f) bad++; }
                if (l.way == Arms.Way.Loose) { foreach (var v in l.at) deepest = Mathf.Max(deepest, World.FloorUnder(v + V(0, 0.15, 0)) - v.y); foreach (var v in l.speed) fastest = Mathf.Max(fastest, v.magnitude); }
                var far = all[1 - p].arms.net_Other(); if (t > 3 && t - since[p] > 0.6f) { compared++; var w = far?.way ?? Arms.Way.Whole; if (w != l.way && !(w == Arms.Way.Whole && l.way == Arms.Way.Back)) other++; }
            }
            if (f % 3 == 0) System.Threading.Thread.Sleep(1);
        }
        Say($"wild: {string.Join(", ", seen.Select(x => $"{x.Key} {x.Value / 72f:F0} s"))}; places that make no sense {bad} (want 0); the other one sees something else {100f * other / compared:F1} % of the time; a loose arm was at most {deepest * 100:F0} cm in the ground and {fastest:F0} m/s fast; {a.arms.blood.Drops + b.arms.blood.Drops} drops");
        // and by the wrist, which is the hardest to reach
        b.net.Close(); a.net.Close(); a.must = true; a.Step(t); a.must = false; a.grips[0] = a.grips[1] = false; var m = a.arms.Mine; a.hands[0] = V(-0.26, 1.36, -0.40); a.turns[0] = Quaternion.identity; for (int i = 0; i < 72; i++) { a.hands[1] = V(0.3, 1.4, -0.4); a.Step(t += Dt); }
        for (int i = 0; i < 20; i++) { var o = a.ape.Posed(0); a.Put(1, o.wrist - Quaternion.LookRotation(V(0.5, 0.2, 0.8).normalized, V(0, 1, 0)) * Ape.Held(0.047f), V(-0.5, -0.2, -0.8), V(0, 1, 0)); a.Step(t += Dt); } a.grips[1] = true; a.Step(t += Dt); float hold = m.along, reach = 0;
        for (int i = 0; i < 200 && m.way == Arms.Way.Held; i++) { a.hands[1] += V(0.9, 0, -0.45).normalized * 0.006f; reach = Vector3.Distance(a.loco.ToWorld(a.hands[1].Value), a.ape.Posed(1).from); a.Step(t += Dt); } Say($"by the wrist, {hold:F2} m from the shoulder: {m.way}, with the other hand {reach:F2} m from its own shoulder (an arm is about 0.7 m long)"); Say("wild arm check done");
    }
    static Arms.Limb net_Other(this Arms a) => a.Others.FirstOrDefault();

    static Quaternion Inverted(this Quaternion q) => Quaternion.Inverse(q);

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir); bool shots = Environment.GetEnvironmentVariable("NO_SHOTS") == null;
        Player second = new Player(game, false, V(-0.5, 0, 1.2), "g"), third = new Player(game, false, V(-0.5, 0, 1.2), "h"), guest = null; var me = new Player(game, true, V(0, 0, 3), "me"); var l = me.arms.Mine; float t = 0; var heard = new List<string>(); int felt = 0; float strong = 0; Sounds.Heard += (n, a, v) => heard.Add(n); Buzz.Felt += (h, s, d) => { felt++; strong = Mathf.Max(strong, s); };
        double worst = 0, sum = 0; int frames = 0; var slow = new List<double>();
        void Play(float s, Action each = null, bool quick = false) { int k = 0; for (float end = t + s; t < end - Dt / 2; t += Dt) { each?.Invoke(); me.Step(t); sum += me.ms; frames++; worst = Math.Max(worst, me.ms); slow.Add(me.ms); guest?.Step(t); if (guest != null && !quick && ++k % 3 == 0) System.Threading.Thread.Sleep(1); } }
        void Shot(string name, Vector3 eye, Vector3 to, bool asGuest = false, float wide = 75)
        {
            if (!shots) return;
            var hide = new List<GameObject>(); void Off(GameObject g) { if (g != null && g.activeSelf) { g.SetActive(false); hide.Add(g); } }
            if (asGuest) { Off(me.ape.gameObject); Off(me.arms.gameObject); foreach (var p in me.net.peers.Values) Off(me.others.Find(p)?.gameObject); }
            else if (guest != null) { Off(guest.arms.gameObject); foreach (var p in guest.net.peers.Values) Off(guest.others.Find(p)?.gameObject); }
            game.cam.fieldOfView = wide; var q = Quaternion.LookRotation(-(to - eye).normalized, Vector3.up); G.Place(game.cam.transform, eye, q); game.mood.Step(5, eye, (to - eye).normalized); Vector3 near = me.arms.blood.lamps.OrderBy(x => (x - eye).sqrMagnitude).First(); near = G.U(near); Shader.SetGlobalVector("_Over", new Vector4(near.x, near.y, near.z, Mood.LampPower(5)));
            Checks.Shoot(game.cam, dir + "/arm_" + name + ".png", 1000, 900); foreach (var g in hide) g.SetActive(true);
        }
        void Own(string name, Vector3? to = null) => Shot(name, me.loco.Head, to ?? me.Palm(0).p);
        // the right hand takes the left arm at this place, seen from above, with the fingers round it
        Vector3 Spot(float along) { var a = me.ape.Posed(0); return along <= Ape.UpperLength ? Vector3.Lerp(a.from, a.elbow, along / Ape.UpperLength) : Vector3.Lerp(a.elbow, a.wrist, (along - Ape.UpperLength) / Ape.ForeLength); }
        void Hand(int i, Vector3 x, Vector3 way, Vector3 back) { var q = Quaternion.LookRotation(-way.normalized, back); me.Put(i, x - q * Ape.Held(0.047f), way, back); }
        void Reach(float along) { Vector3 to = Spot(along), from = me.loco.ToWorld(me.hands[1].Value); Play(0.3f, () => { from = Vector3.Lerp(from, to, 0.2f); Hand(1, from, V(-0.6, -0.2, -0.8), V(0.1, 1, -0.2)); }); }
        void Rest() { me.hands[0] = V(-0.26, 1.36, -0.40); me.hands[1] = V(0.26, 1.36, -0.40); me.turns[0] = me.turns[1] = Quaternion.identity; me.grips[0] = me.grips[1] = false; }
        // pulls it so many metres further than the arm is long, in this many seconds
        void Draw(float more, float seconds, float along, Vector3 way) { Vector3 x = me.Palm(1).Apply(Ape.Held(0.047f)); Play(seconds, () => { Vector3 to = me.ape.Posed(0).from + way.normalized * (along + more); x = Vector3.MoveTowards(x, to, Vector3.Distance(x, to) / Mathf.Max(1, (seconds -= Dt) / Dt)); Hand(1, x, V(-0.5, -0.3, -0.8), V(0.1, 1, -0.2)); }); }
        float Low(Arms.Limb b, out float deep) // how far the skin of the loose arm is in the ground at most, and how high its highest point is
        {
            var skin = b.ape.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Arm" && r.enabled); var m = new Mesh(); skin.BakeMesh(m, true); deep = 0; float high = -9; Vector3 low = default; foreach (var v in m.vertices) { Vector3 w = G.U(skin.transform.TransformPoint(v)); float d = World.FloorUnder(w + V(0, 0.3, 0)) - w.y; if (d > deep) { deep = d; low = w; } high = Mathf.Max(high, w.y); } UnityEngine.Object.DestroyImmediate(m); if (deep > 0.02f) Say($"  deepest: {string.Join(" ", b.at.Select(p => $"{Vector3.Distance(p, low) * 100:F0}"))} cm from its four places, which are {string.Join(" ", b.at.Select(p => $"{(p.y - World.FloorUnder(p + V(0, 0.3, 0))) * 100:F1}"))} cm above the ground"); return high;
        }

        Play(1.5f); Say($"the head is {me.loco.Head.y - World.FloorUnder(me.loco.Head):F2} m above the ground, the left hand {me.Palm(0).p.y - World.FloorUnder(me.Palm(0).p):F2} m"); Say($"whole at the start {l.way == Arms.Way.Whole}, prepared {!me.arms.Warming}, blood left from that {me.arms.blood.air.GetComponent<Renderer>().enabled}"); Own("0_whole", me.loco.Head + V(0, -0.5, -0.6));
        heard.Clear(); felt = 0; Reach(0.36f); me.grips[1] = true; Play(0.2f); Say($"took hold {l.way} at {l.along:F2} m from the shoulder, heard {string.Join(" ", heard)}, felt {felt}, this grip is free for other things {me.spare[1]} (want False)"); Own("1_held"); Own("1_held_near", me.Palm(1).p);
        Vector3 pull = V(0.9, 0.15, -0.9); heard.Clear(); Draw(0.05f, 0.5f, l.along, pull); Say($"pulled a little: {l.way}, {l.pull * 100:F1} cm longer, skin whole {!l.split}"); Own("2_stretched", l.now.elbow); me.grips[1] = false; Play(0.4f); Say($"let go: {l.way}, hand {Vector3.Distance(G.U(me.ape.hands[0].position), me.ape.Posed(0).hand.p) * 1000:F1} mm from where it belongs");
        Reach(0.36f); me.grips[1] = true; Play(0.15f); Draw(0.10f, 0.6f, l.along, pull); Play(0.1f); Say($"pulled more: {l.way}, split {l.split}, gap {l.gap * 100:F1} cm, pain {l.pain:F2}"); Own("3_split", l.Stump); me.grips[1] = false; Play(0.5f); Say($"let go: {l.way}, split {l.split}, heard {string.Join(" ", heard.Distinct())}");

        // off
        Play(1); Rest(); Play(0.3f); heard.Clear(); felt = 0; strong = 0; Reach(0.36f); me.grips[1] = true; Play(0.15f); float from_ = t; Draw(0.16f, 0.7f, l.along, pull); Play(0.05f); Own("4_sinews", l.Stump); Say($"almost: {l.way}, gap {l.gap * 100:F1} cm");
        Draw(0.24f, 0.25f, l.along, pull); Own("5_off", (l.Stump + l.End) / 2); Play(0.07f); Own("5_off_b", (l.Stump + l.End) / 2); Play(0.15f); Own("5_off_c", (l.Stump + l.End) / 2); Say($"torn off: {l.way}, gone {me.ape.gone[0]}, pain {l.pain:F2}, {me.arms.blood.Drops} drops, {me.arms.blood.Landed} marks; heard {string.Join(" ", heard.Distinct())}; felt {felt}, up to {strong:F2}");
        var hold = V(0.22, 1.38, -0.50); Play(1.2f, () => Hand(1, Vector3.Lerp(me.Palm(1).Apply(Ape.Held(0.047f)), me.loco.origin + hold, 0.08f), V(-0.2, 0, -1), V(0, 1, 0))); Own("6_in_hand", (l.at[1] + l.at[2]) / 2); Own("6_in_hand_b", l.End); Own("6_stump", l.Stump);
        float most = 0; for (int i = 0; i < 3; i++) most = Mathf.Max(most, Mathf.Abs(Vector3.Distance(l.at[i], l.at[i + 1]) - new[] { 0.1438f, Ape.ForeLength, 0.159f }[i])); Say($"in the hand: its bones are at most {most * 1000:F1} mm too long or too short, hand closed {me.ape.Closed(1):F2}");
        // the arm that is gone cannot hold on to the ground
        Vector3 was = me.loco.origin; Play(0.6f, () => { me.hands[0] = V(-0.3, 1.3 - 1.2 * ((t * 2) % 1), -0.3); }); Say($"a hand that is gone pushes: body moved {Vector3.Distance(was, me.loco.origin) * 100:F1} cm (want 0), holds on {me.loco.anchors[0] != null}"); me.hands[0] = V(-0.26, 1.36, -0.40);
        // pressed on the ground in the other hand
        float worstDeep = 0; from_ = t; Play(1.4f, () => { Hand(1, me.loco.origin + V(0.3, 1.38f - 0.75f * Mathf.Clamp01(t - from_), -0.5), V(-0.2, 0, -1), V(0, 1, 0)); }); Low(l, out worstDeep); Say($"held down on the ground: {worstDeep * 100:F1} cm of it in the ground, body at {was.y * 100:F0}, now {me.loco.origin.y * 100:F0} cm"); Own("7_on_ground", l.at[1]); Play(0.8f, () => Hand(1, me.loco.origin + hold, V(-0.2, 0, -1), V(0, 1, 0)));
        // thrown
        for (int k = 0; k < 10; k++) { float f = k / 10f; Hand(1, me.loco.origin + hold + V(-0.1 * f, 0.5 * f, -0.5 * f), V(-0.2, 0, -1), V(0, 1, 0)); Play(Dt); } me.grips[1] = false; Play(Dt); Vector3 start = l.at[1]; float fast = l.speed.Max(v => v.magnitude); from_ = t; float quiet = -1, high = 0; heard.Clear();
        Play(0.25f); Own("8_thrown", l.at[1]); Play(6, () => { high = Mathf.Max(high, l.at.Max(p => p.y)); if (quiet < 0 && l.rests) quiet = t - from_; }); float top = Low(l, out float deep); Say($"thrown: {l.way}, {fast:F1} m/s, {Vector3.Distance(start, l.at[1]):F1} m far, {high:F1} m high, lies still after {quiet:F1} s, highest point {top * 100:F0} cm, at most {deep * 100:F1} cm in the ground; heard {string.Join(" ", heard.Distinct())}");
        Vector3 mid = (l.at[1] + l.at[2]) / 2; Shot("9_lies", mid + V(0.5, 0.9, 0.9), mid); Shot("9_lies_near", l.End + V(0.25, 0.4, 0.35), l.End);
        // picked up and put back on
        me.loco.Teleport(new Vector3(mid.x, 0, mid.z + 0.45f)); Play(0.5f); Play(0.5f, () => Hand(1, Vector3.Lerp(me.Palm(1).Apply(Ape.Held(0.047f)), (l.at[1] + l.at[2]) / 2, 0.15f), V(-0.3, -0.6, -0.8), V(0, 1, -0.5))); me.grips[1] = true; Play(0.1f); Say($"picked up: {l.way} at {l.along:F2} m"); Play(0.6f, () => Hand(1, Vector3.Lerp(me.Palm(1).Apply(Ape.Held(0.047f)), me.loco.origin + hold, 0.1f), V(-0.2, 0, -1), V(0, 1, 0))); Own("10_again", l.at[1]);
        heard.Clear(); Play(2, () => { if (l.way != Arms.Way.Off) return; Vector3 x = me.Palm(1).Apply(Ape.Held(0.047f)); Hand(1, x + Vector3.ClampMagnitude(l.Stump - l.End, 0.02f), V(-0.8, 0, -0.5), V(0, 1, 0)); }); Say($"torn end held to the shoulder: {l.way} (want Off), {Vector3.Distance(l.End, l.Stump) * 100:F0} cm between them, gone {me.ape.gone[0]}");
        // it never comes back by itself
        void Off(int side = 0) { Rest(); Play(0.5f); Reach(0.36f); me.grips[1] = true; Play(0.15f); Draw(0.26f, 0.4f, l.along, pull); }
        me.grips[1] = false; Rest(); Play(90); Say($"90 s later: {l.way} (want Loose), gone {me.ape.gone[0]}"); me.arms.Died(); me.loco.Teleport(V(4, 0, -4)); Play(0.1f); Say($"died: {l.way}, gone {me.ape.gone[0]}, clean {!l.dirty && l.soak.x < -11 && l.soak.w == 0}"); Own("12_new_body", me.loco.Head + V(0, -0.5, -0.6));
        // the pool: standing still
        var blood = me.arms.blood; blood.Clear(); me.loco.Teleport(V(0, 0, 3)); Play(1.5f); Off(); Play(0.3f); me.grips[1] = false; Rest(); var feet = me.loco.Head; foreach (float s in new[] { 2f, 4f, 8f, 16f, 20f }) { Play(s); Say($"pool after {l.since:F0} s: {blood.Pools}, the widest reaches {blood.Reach:F2} m"); Shot($"40_pool_{l.since:F0}", feet + V(1.9, 1.3, 2.4), feet + V(-0.2, -0.9, 0)); } Own("41_down", feet + V(-0.2, -1, -0.5)); Shot("41_top", feet + V(0, 3.2, 0.3), feet);
        // the hand that is left, pressed into it: blood on the palm, none on its back
        int Bloody(Arms.Limb b, int part) => b.stain == null ? 0 : Enumerable.Range(0, me.arms.spots.Length).Count(i => me.arms.spots[i].part == part && b.stain[i] > 0.5f);
        Vector3 side = me.loco.Head; me.arms.Died(); me.loco.Teleport(V(4, 0, -4)); Play(1); me.arms.Died(); Say($"new body, before: {string.Join(" ", Enumerable.Range(0, 5).Select(i => Bloody(l, i)))} spots"); heard.Clear(); felt = 0; me.hands[0] = V(-0.3, 1.5, -0.2); me.loco.Teleport(V(side.x, 0, side.z + 2)); from_ = t; side.z += 1.2f; side.y = World.FloorUnder(side); Play(1, () => me.Put(1, side + V(0, 0.5 - 0.55 * Mathf.Clamp01((t - from_) * 2), 0), V(0, 0, -1), V(0, 1, 0))); Say($"right hand {me.Palm(1).p.y - World.FloorUnder(me.Palm(1).p):F3} m above the ground: {string.Join(" ", Enumerable.Range(0, 5).Select(i => Bloody(l, i)))} bloody spots of left hand, right hand, left arm, right arm, rest; heard {string.Join(" ", heard.Distinct())}, felt {felt}"); Shot("42_press", me.loco.Head, me.Palm(1).p, false, 45);
        Play(0.5f, () => me.Put(1, me.loco.Head + V(0.12, -0.1, -0.45), V(0, 1, -0.1), V(0, 0, -1))); Shot("43_palm", me.loco.Head, me.Palm(1).p, false, 45); Play(0.5f, () => me.Put(1, me.loco.Head + V(0.12, -0.1, -0.45), V(0, 1, 0.1), V(0, 0, 1))); Shot("43_back", me.loco.Head, me.Palm(1).p, false, 45); me.loco.Teleport(V(side.x, 0, side.z - 0.6)); Play(1.5f); Say($"lying in it: {string.Join(" ", Enumerable.Range(0, 5).Select(i => Bloody(l, i)))} spots"); me.hands[0] = V(-0.3, 1.5, -0.2); me.loco.Teleport(V(4, 0, -4)); Play(0.2f); Shot("44_body", me.loco.Head + V(0.3, 0.5, -1.3), me.loco.Head + V(0, -0.2, 0));
        Rest(); Play(Arms.Stained + 30); Say($"{Arms.Stained + 30} s later: {string.Join(" ", Enumerable.Range(0, 5).Select(i => Bloody(l, i)))} spots, dirty {l.dirty}");
        // running while it bleeds
        blood.Clear(); me.arms.Died(); me.loco.Teleport(V(0, 0, 3)); Off(); me.grips[1] = false; Rest(); me.loco.Teleport(V(0, 0, 3)); for (int i = 0; i < 40; i++) { Play(0.1f); me.loco.Teleport(V(-0.15 * i, 0, 3)); } Say($"running: {blood.Pools} pools"); Shot("45_trail", V(1.5, 2.2, 5), V(-3, 0, 3)); me.arms.Died();
        me.loco.Teleport(V(0, 0, 3)); Play(1.5f);
        // the other way round, and when the body stops being yours
        Rest(); Play(0.3f); var r = me.ape.Posed(1); Vector3 at = Vector3.Lerp(r.elbow, r.wrist, 0.2f); Play(0.3f, () => Hand(0, at, V(0.6, -0.2, -0.8), V(-0.1, 1, -0.2))); me.grips[0] = true; Play(0.15f); Vector3 y = me.Palm(0).Apply(Ape.Held(0.047f)); Play(0.5f, () => { y += V(-0.9, 0.15, -0.9).normalized * 0.016f; Hand(0, y, V(0.5, -0.3, -0.8), V(-0.1, 1, -0.2)); }); Say($"the left hand tears off the right arm: {l.way} side {l.side}"); Own("13_right", (l.Stump + l.End) / 2); me.must = true; Play(Dt * 2); Say($"somebody else takes the body: {l.way} (want Loose)"); me.must = false; me.arms.Died(); Rest(); Play(1);
        Say($"cost of all this: {sum / frames:F3} ms a frame on this computer, 1 in 100 over {slow.OrderByDescending(x => x).ElementAt(slow.Count / 100):F2}, at most {worst:F1}");

        // in a server: what the guest sees
        me.loco.Teleport(V(0, 0, 3)); guest = second; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port)); Rest(); Play(2);
        Arms.Limb There() { var p = guest.net.peers.Values.FirstOrDefault(); var a = p == null ? null : guest.others.Find(p); return a == null ? null : guest.arms.Find(a); } Vector3 eye = me.loco.Head + V(-0.35, -0.1, -1.25);
        float apart = 0; Reach(0.36f); me.grips[1] = true; Play(0.3f); var g_ = There(); Say($"the guest sees it held: {g_?.way}"); Shot("20_held", eye, me.loco.Head + V(0, -0.3, 0), true); Draw(0.16f, 0.7f, l.along, pull); Play(0.15f); g_ = There(); Say($"the guest sees it stretch: pull {g_.pull * 100:F1} cm, mine {l.pull * 100:F1}, split {g_.split}"); Shot("21_sinews", eye + V(0, 0, 0.35), me.loco.Head + V(0, -0.3, -0.1), true);
        Draw(0.24f, 0.25f, l.along, pull); Play(0.17f); Shot("22_off", eye, me.loco.Head + V(0, -0.35, -0.1), true); Play(1, () => Hand(1, Vector3.Lerp(me.Palm(1).Apply(Ape.Held(0.047f)), me.loco.origin + hold, 0.08f), V(-0.2, 0, -1), V(0, 1, 0))); Play(0.3f); for (int i = 0; i < 4; i++) apart = Mathf.Max(apart, Vector3.Distance(l.at[i], g_.at[i])); Say($"off for the guest too: {g_.way}, at most {apart * 100:F0} cm apart, {guest.arms.blood.Drops} drops there"); Shot("23_in_hand", eye, me.loco.Head + V(0, -0.35, -0.1), true);
        for (int k = 0; k < 10; k++) { float f = k / 10f; Hand(1, me.loco.origin + hold + V(0.3 * f, 0.3 * f, -0.3 * f), V(-0.2, 0, -1), V(0, 1, 0)); Play(Dt); } me.grips[1] = false; apart = 0; Play(0.4f); for (int i = 0; i < 4; i++) apart = Mathf.Max(apart, Vector3.Distance(l.at[i], g_.at[i])); Play(6); float still = 0; for (int i = 0; i < 4; i++) still = Mathf.Max(still, Vector3.Distance(l.at[i], g_.at[i])); Say($"thrown: {g_.way} there, {apart * 100:F0} cm apart in the air, {still * 100:F1} cm when it lies"); Shot("24_lies", l.at[1] + V(-0.5, 1, -0.9), l.at[1], true);
        // somebody who comes later
        guest.net.Close(); Play(1); second.arms.gameObject.SetActive(false); guest = third; for (int i = 0; i < 6; i++) guest.Step(t); /* prepared, as behind the loading screen */ guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port)); Play(3); g_ = There(); still = 0; if (g_ != null) for (int i = 0; i < 4; i++) still = Mathf.Max(still, Vector3.Distance(l.at[i], g_.at[i])); Say($"who comes later sees: {g_?.way} (mine {l.way}), {still * 100:F1} cm apart, drops there {guest.arms.blood.Drops}");
        // the guest puts a hand into the pool of the other one
        { var p = guest; Vector3 x = me.loco.Head + V(0.1, 0, 0.1); x.y = World.FloorUnder(x); p.ape.gameObject.SetActive(true); p.loco.Teleport(V(x.x, 0, x.z + 0.7)); Play(1.5f, () => { p.loco.Teleport(V(x.x, 0, x.z + 0.7)); p.Put(1, x + V(0, 0.01, 0), V(0, 0, -1), V(0, 1, 0)); }); var mine = me.net.peers.Values.Select(q => me.others.Find(q)).Where(a => a != null).Select(a => me.arms.Find(a)).FirstOrDefault(c => c != null); Say($"the guest touches my pool: {Bloody(mine, 1)} bloody spots on its right hand here, {Bloody(p.arms.Mine, 1)} there; pools {me.arms.blood.Pools} here, {p.arms.blood.Pools} there, the widest reaches {me.arms.blood.Reach:F2} and {p.arms.blood.Reach:F2} m"); p.ape.gameObject.SetActive(false); p.Put(1, x + V(0, 0.6, 0), V(0, 1, 0), V(0, 0, 1)); Play(0.5f); Shot("46_guest", x + V(0, 0.9, -0.9), x + V(0, 0.6, 0), false, 50); }
        me.arms.Died(); Play(3); Say($"died: mine {l.way}, there {There()?.way}, its arm gone there {There()?.ape.gone[0]}");
        // the guest does it, and leaves in the middle of it
        var other = me.arms; Vector3 z; { var p = guest; var a = p.ape.Posed(0); Vector3 x = Vector3.Lerp(a.elbow, a.wrist, 0.2f); void H(Vector3 at_) { var q = Quaternion.LookRotation(-V(-0.6, -0.2, -0.8).normalized, V(0.1, 1, -0.2)); p.Put(1, at_ - q * Ape.Held(0.047f), V(-0.6, -0.2, -0.8), V(0.1, 1, -0.2)); } H(x); Play(0.3f); p.grips[1] = true; Play(0.3f); z = x; Play(0.5f, () => { z += pull.normalized * 0.016f; H(z); }); Play(0.3f); }
        var seen = me.net.peers.Values.Select(p => me.others.Find(p)).Where(a => a != null).Select(a => me.arms.Find(a)).FirstOrDefault(b => b != null); Say($"the guest tears: {guest.arms.Mine.way}, I see {seen?.way}"); Shot("30_guest", me.loco.Head, guest.loco.Head + V(0, -0.3, 0)); guest.net.Close(); Play(1.5f); Say($"the guest left: still there {seen?.ape != null}"); me.net.Close(); Say("arm check done");
    }
}
