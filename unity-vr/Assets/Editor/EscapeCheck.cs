using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The way out without a headset: the cubes, the watch, the last ten seconds, alone and with a guest over a real connection on this computer. SHOT_DIR: where pictures go.
public static class EscapeCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    class Player
    {
        public Net net = new Net(); public Locomotion loco = new Locomotion(); public Escape escape; public Bells bells; public Mimic mimic; public Grasp grasp; public Ape ape; public Quaternion view = Quaternion.identity; public Vector3?[] hands = new Vector3?[2];
        public Quaternion[] turns = { Quaternion.identity, Quaternion.identity }; public bool[] grips = new bool[2]; public bool there = true, falls; public int died;
        public Player(Game g, bool first, int seed)
        {
            T Copy<T>(T o, Transform p = null) where T : UnityEngine.Object => first ? o : UnityEngine.Object.Instantiate(o, p);
            grasp = Copy(g.grasp, g.grasp.transform.parent); bells = Copy(g.bells); escape = Copy(g.escape); ape = Copy(g.playerApe); var others = new Others(g.otherApe); if (!first) { bells.beast = UnityEngine.Object.Instantiate(g.bells.beast); ape.gameObject.SetActive(false); }
            mimic = new Mimic(net, new Talk(() => null), loco, ape, others, Copy(g.burst), grasp, seed); mimic.firstWait = 1e9f; mimic.untilNextForCheck = 1e9f;
            loco.headLocal = new Vector3(0, 1.3f, 0); bells.Begin(net, loco, mimic, others, grasp, seed); escape.Begin(net, loco, mimic, null, bells, grasp, ape, seed); escape.Died += () => died++; escape.Below += _ => loco.Teleport(Game.StartSpot(net.MyNumber)); // the tunnels have a check of their own
        }
        public void Step(float t)
        {
            escape.Grab(hands, turns, grips, there); if (falls && !escape.Out) loco.Step(Dt, hands);
            Game.PoseAvatar(ape, loco, view, hands, turns, Dt);
            mimic.Step(Dt, t, view, hands, turns, false, there); net.Step(Dt, new Stance { neck = new Pose3(loco.Head - new Vector3(0, 0.22f, 0), Quaternion.identity), left = new Pose3(loco.Head, Quaternion.identity), right = new Pose3(loco.Head, Quaternion.identity), head = view });
            bells.Step(Dt, t, view, hands, there && !escape.Ending, false); escape.Step(Dt, t, view, there, false);
        }
        public void Face(Vector3 at) { view = Quaternion.LookRotation(-(Quaternion.Inverse(loco.turn) * (at - loco.Head)).normalized, Vector3.up); }
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        var me = new Player(game, true, 3); var it = me.escape; var loco = me.loco; float t = 0; var heard = new List<string>(); Sounds.Heard += (n, a, l) => heard.Add(n); Player guest = null;
        void Play(float s, Action each = null) { int k = 0; for (float end = t + s; t < end; t += Dt) { me.Step(t); guest?.Step(t); each?.Invoke(); if (guest != null && ++k % 3 == 0) System.Threading.Thread.Sleep(1); } }
        void Stand(Player p, Vector3 at, Vector3 look) { p.loco.Teleport(at); p.Face(look); p.hands[0] = p.hands[1] = null; p.grips[0] = p.grips[1] = false; }
        void Shot(string name, float wide = 80) { game.cam.fieldOfView = wide; var q = loco.turn * me.view; G.Place(game.cam.transform, loco.Head, q); Mood.Gray = it.Ending ? 0.35f + 0.65f * it.Broken : it.Broken; game.mood.Step(5, loco.Head, q * G.Forward); me.grasp.Step(0, 0, -1, false, 0); Checks.Shoot(game.cam, dir + "/esc_" + name + ".png", 1100, 1000); }
        // where somebody can stand in front of a cube
        Vector3 Before(Escape.Cube c, float far) { Vector3 best = c.at; float room = -1; for (int i = 0; i < 24; i++) { Vector3 p = c.at + G.Turn(G.Up, i * 0.2618f) * V(0, 0, -far); p.y = World.FloorUnder(p + V(0, 1, 0)); float r = p.y > 0.6f ? 0 : World.Clear(p + V(0, 1.2, 0), 0.35f) && !World.Sweep(p + V(0, 1.3, 0), c.at + (p + V(0, 1.3, 0) - c.at).normalized * (c.half * 1.5f), 0.1f, out _) ? 1 : 0; if (r > room) { room = r; best = p; } } return best; }
        // takes hold of a cube and moves a hand round one of its axes, like somebody who pulls at it
        void Pull(Player p, int k, int axis, float degrees)
        {
            var c = p.escape.cubes[p.escape.chosen[k]]; var holder = c.turn.parent; Vector3 arm = Vector3.zero; arm[(axis + 1) % 3] = c.half * 0.9f; Vector3 way = Vector3.zero; way[axis] = 1;
            Stand(p, Before(c, c.half + 0.7f), c.at); Vector3 L(float a) => Quaternion.Inverse(p.loco.turn) * (G.U(holder.TransformPoint(Quaternion.AngleAxis(a, way) * arm)) - p.loco.origin);
            p.hands[1] = L(0); Play(Dt * 2); p.grips[1] = true; Play(Dt * 2); for (int i = 1; i <= 30; i++) { p.hands[1] = L(degrees * i / 30); Play(Dt); } p.grips[1] = false; Play(0.5f); p.hands[1] = null;
        }
        // the shortest way back to the right one
        List<(int axis, int sign)> Way(byte pose)
        {
            var from = new Dictionary<byte, (byte, int, int)>(); var q = new Queue<byte>(); q.Enqueue(pose); from[pose] = default;
            while (q.Count > 0) { byte p = q.Dequeue(); if (p == 0) break; for (int a = 0; a < 3; a++) foreach (int s in new[] { 1, -1 }) { Vector3 v = Vector3.zero; v[a] = 1; byte n = Escape.Nearest(Quaternion.AngleAxis(90 * s, v) * Escape.Poses[p]); if (!from.ContainsKey(n)) { from[n] = (p, a, s); q.Enqueue(n); } } }
            var way = new List<(int, int)>(); for (byte p = 0; p != pose;) { var (b, a, s) = from[p]; way.Insert(0, (a, s)); p = b; } return way;
        }
        void Mend(Player p, int k) { foreach (var (a, s) in Way(p.escape.cubes[p.escape.chosen[k]].pose)) Pull(p, k, a, 28 * s); }
        string Stale() { int n = 0; for (int i = 0; i < it.cubes.Length; i++) { var c = it.cubes[i]; bool now = it.Now == Escape.Phase.Mend && it.chosen.Contains(i) && c.pose != 0; if (!now && (c.frame.enabled || c.raw.Any(g => g.activeSelf))) n++; } return n + " left over from before (want 0)"; }

        Say($"{Escape.Poses.Length} ways to lie (want 24), {it.cubes.Length} cubes, {Escape.Count} of them wrong: {string.Join(", ", it.chosen.Select(i => it.cubes[i].name + i))}");
        float low = 1e9f, apart = 1e9f; foreach (int a in it.chosen) foreach (int b in it.chosen) if (a < b) apart = Mathf.Min(apart, Vector3.Distance(it.cubes[a].at, it.cubes[b].at)); foreach (var c in it.cubes) low = Mathf.Min(low, World.Clear(Before(c, c.half + 0.7f) + V(0, 1.2, 0), 0.25f) ? 1 : 0); Say($"nearest two are {apart:F0} m apart; every cube can be reached: {low > 0}");
        Say($"near the mouth: {it.chosen.Count(i => Vector3.Distance(it.cubes[i].at, it.mouth) < Escape.Near)} (want 2 or more)"); Play(1);
        // every cube, as it should be and turned
        bool shots = Environment.GetEnvironmentVariable("NO_SHOTS") == null;
        if (shots)
        {
            Sun.Fixed = 400;
            for (int i = 0; i < it.cubes.Length; i++)
            {
                var c = it.cubes[i]; Stand(me, Before(c, c.half + 2.4f), c.at); var was = c.turn.localRotation; bool inside = c.raw[0].activeSelf, f = c.frame.enabled; c.look.localRotation = Quaternion.identity;
                c.turn.localRotation = Quaternion.identity; foreach (var g in c.raw) g.SetActive(false); c.frame.enabled = false; Shot($"c{i:00}a"); c.turn.localRotation = Quaternion.AngleAxis(90, Vector3.right); foreach (var g in c.raw) g.SetActive(true); c.frame.enabled = true; Shot($"c{i:00}b");
                c.turn.localRotation = was; foreach (var g in c.raw) g.SetActive(inside); c.frame.enabled = f;
            }
            Sun.Fixed = null;
        }
        Physics.SyncTransforms();

        // the watch
        Stand(me, V(0, 0, 3), V(0, 1.2, -4)); me.hands[0] = V(-0.02, 1.16, -0.33); me.turns[0] = Quaternion.LookRotation(Vector3.forward) * G.Turn(G.Up, -Mathf.PI / 2) * G.Turn(G.Forward, Mathf.PI / 2 + 0.9f); me.Face(loco.ToWorld(me.hands[0].Value)); Play(0.3f); Shot("watch", 45); Shot("watch_near", 20); Say($"the watch is {Vector3.Distance(G.U(it.watch.position), loco.ToWorld(me.hands[0].Value)):F2} m from the palm"); me.hands[0] = null;

        // turning
        var first = it.cubes[it.chosen[0]]; byte lay = first.pose; Stand(me, Before(first, first.half + 0.7f), first.at); me.hands[1] = Quaternion.Inverse(loco.turn) * (loco.Head + (loco.Head - first.at).normalized * 0.4f - loco.origin); me.grips[1] = true; Play(0.2f); Say($"a grip in the empty air holds nothing: {it.Held == -1}"); me.grips[1] = false;
        Pull(me, 0, first.hinge, 6); Say($"a small pull changes nothing: {first.pose == lay}"); Pull(me, 0, 1, 40); Say($"pulled in another direction it turns the right way: {first.pose == 0}");
        var second = it.cubes[it.chosen[1]]; var right = Way(second.pose)[0]; Pull(me, 1, right.axis, -35 * right.sign); Say($"the wrong way: not right yet {second.pose != 0}"); int steps = 0; for (int k = 1; k < Escape.Count - 1; k++) { steps += Way(it.cubes[it.chosen[k]].pose).Count; Mend(me, k); } Say($"the others mended in {steps} pulls: {it.Done} (want {Escape.Count - 1}), heard {heard.Contains("point")}; all at rest {it.cubes.All(c => c.rests && c.solid.enabled)}");
        Pull(me, 0, 1, 60); Say($"one that fits cannot be turned again: {first.pose == 0}");
        // the body sits while a hand turns it
        var last = it.cubes[it.chosen[Escape.Count - 1]]; Stand(me, Before(last, last.half + 0.7f), last.at); me.falls = true; loco.sits = true; me.hands[1] = Quaternion.Inverse(loco.turn) * (last.at + (loco.Head - last.at).normalized * last.half * 0.9f - loco.origin); me.grips[1] = true; Vector3 head = loco.Head; Play(0.5f); Say($"held: {it.Held == it.chosen[Escape.Count - 1]}, the head went {Vector3.Distance(head, loco.Head):F2} m"); me.falls = false; loco.sits = false; me.grips[1] = false; Play(0.2f);

        // the end: everybody stays where they are
        Shot("watch_far"); var (ax, sg) = Way(last.pose)[0]; Vector3 stood = Vector3.zero; Pull(me, Escape.Count - 1, ax, 28 * sg); stood = Before(last, last.half + 0.7f); Say($"stays in place: {Vector3.Distance(new Vector3(loco.Head.x, 0, loco.Head.z), new Vector3(stood.x, 0, stood.z)):F1} m away (want less than 1)"); Say($"all fit {it.Done}, the world ends {it.Ending}, {it.Left:F1} s, {Vector3.Distance(loco.Head, it.mouth):F0} m from the mouth; music {heard.Contains("escape")}");
        Stand(me, V(2, 0, 24), it.mouth); foreach (float at in new[] { 9f, 6f, 3f, 0.6f }) { while (it.Left > at) Play(Dt); Shot("end" + at); if (at == 3) { var v = me.view; me.view = Quaternion.LookRotation(-V(0.5, 0.05, -1), Vector3.up); Shot("end_park"); me.view = v; } }
        int died = me.died; Play(1); bool face = me.grasp.Scares; Play(2); bool black = me.mimic.Blind; Play(5.2f); Say($"too late: died {me.died - died} (want 1), scare {face}, black {black}, alive again {me.mimic.Now}, back at the start {new Vector2(loco.Head.x, loco.Head.z).magnitude < 3}"); byte seed0 = it.Seed; Play(4); Say($"a new round: {it.Now}, {it.Left:F0} s, {it.Done} fit, broken {it.Broken:F2}, {Stale()}"); Shot("again");
        // through the mouth, on foot, as a body that has to fit through
        for (int k = 0; k < Escape.Count; k++) Mend(me, k); Say($"again all fit: {it.Ending}"); Vector3 go = it.mouth - V(0, 0, 6); go.y = World.FloorUnder(go); Stand(me, go, it.mouth); me.falls = true; float walked = 0;
        while (it.Ending && !it.Out && walked < 9) { loco.velocity = V(0, 0, 4); Play(Dt); walked += Dt; } Say($"walked in after {walked:F1} s: out {it.Out}, at {loco.Head}"); died = me.died; Play(0.5f); Shot("out"); Play(2); Say($"alone it does not wait: {it.Now}; died {me.died - died} (want 0), dark {me.grasp.Shut:F1}"); Play(4); Say($"next round {it.Now}, out {it.Out}, back at the start {new Vector2(loco.Head.x, loco.Head.z).magnitude < 3}"); me.falls = false;
        // no clock while the cubes are wrong
        died = me.died; Stand(me, V(20, 0, 0), V(0, 1, 0)); byte round = it.Seed; Play(60); Say($"a minute later: {it.Now}, the same round {it.Seed == round}, died {me.died - died} (want 0), {Stale()}");

        // with somebody else
        guest = new Player(game, false, 8); guest.net.myPlayerId = "g"; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port));
        Stand(me, V(0, 0, 2), V(0, 1.6, -5)); Stand(guest, V(0, 0, 4), V(0, 1.6, -5)); Play(3.5f); Say($"another room: {Stale()}"); var g2 = guest.escape; bool Same() => it.Seed == g2.Seed && it.Now == g2.Now && Enumerable.Range(0, Escape.Count).All(k => it.chosen[k] == g2.chosen[k] && it.cubes[it.chosen[k]].pose == g2.cubes[g2.chosen[k]].pose);
        Say($"both have the same round: {Same()}, time {it.Left:F1} {g2.Left:F1}"); Mend(guest, 0); Play(0.5f); Say($"the guest mends one: {it.Done} {g2.Done} (want 1 1), same {Same()}"); Mend(me, 1); Play(1.2f); Say($"and the host: {it.Done} {g2.Done} (want 2 2)");
        for (int k = 2; k < Escape.Count; k++) Mend(k % 2 == 0 ? guest : me, k); Play(0.6f); Say($"the end for both: {it.Now} {g2.Now}, {it.Left:F1} {g2.Left:F1} s, {Vector3.Distance(loco.Head, it.mouth):F0} {Vector3.Distance(guest.loco.Head, it.mouth):F0} m away");
        int a0 = me.died, b0 = guest.died; Stand(guest, it.mouth - V(0, 1, 0.2), it.mouth); Play(0.5f); Say($"the guest is out {g2.Out}, the host is not {!it.Out}, it goes on {it.Ending}"); while (it.Ending) Play(0.2f); Play(0.8f); Say($"died: host {me.died - a0}, guest {guest.died - b0} (want 1 0)"); Play(6); Say($"the next one: {it.Now} {g2.Now}, same {Same()}, out {g2.Out}");
        guest.net.Close(); me.net.Close(); Say("escape check done");
    }
}
