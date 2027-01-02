using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The hunter without a headset: how it finds its way over the whole map, how it gets into somebody, moves about in there and comes out. Alone, and with a guest over a real connection on this computer. SHOT_DIR: where pictures go.
public static class NestCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); RunWay(); Run(); }
    public static void Both() { RunWay(); Run(); }

    public class Player
    {
        public Net net = new Net(); public Locomotion loco = new Locomotion(); public Bells bells; public Nest nest; public Mimic mimic; public Grasp grasp; public Burst burst; public Arms arms; public Ape ape; public Others others;
        public Goo goo; public Tunnels it; public Dummies dummies; public float voice; public readonly System.Diagnostics.Stopwatch took = new System.Diagnostics.Stopwatch(); // only for somebody in the tunnels: voice is how loud you speak, took is the time that the goo needs
        public Quaternion view = Quaternion.identity; public Vector3?[] hands = { V(-0.3, 0.9, -0.45), V(0.3, 0.9, -0.45) }; public bool there = true; public int died; public readonly Pose3?[] put = new Pose3?[2]; public bool[] grips; // put: a hand that is somewhere else than where it hangs by itself. grips: they may take hold of an arm
        readonly Vector3?[] none = new Vector3?[2];
        public Player(Game g, bool first, int seed)
        {
            T Copy<T>(T o, Transform p = null) where T : UnityEngine.Object => first ? o : UnityEngine.Object.Instantiate(o, p);
            grasp = Copy(g.grasp, g.grasp.transform.parent); bells = Copy(g.bells); nest = Copy(g.nest); nest.Learned(); ape = Copy(g.playerApe); others = new Others(g.otherApe); burst = Copy(g.burst); arms = Copy(g.arms);
            if (!first) bells.beast = UnityEngine.Object.Instantiate(g.bells.beast);
            mimic = new Mimic(net, new Talk(() => null), loco, ape, others, burst, grasp, seed); mimic.firstWait = 1e9f; mimic.untilNextForCheck = 1e9f; ape.TuckNeck();
            loco.headLocal = new Vector3(0, 1.2f, 0); bells.Begin(net, loco, mimic, others, grasp, seed); arms.Begin(net, ape, others, grasp, g.camcorder); nest.Begin(net, loco, mimic, others, ape, bells, burst, grasp, arms.blood, g.camcorder, seed); bells.nest = nest; bells.burst = burst; bells.Died += () => died++;
        }
        // With the tunnels and what lives there.
        public Player Below(Game g, bool first, int seed)
        {
            it = first ? g.tunnels : UnityEngine.Object.Instantiate(g.tunnels); goo = first ? g.goo : UnityEngine.Object.Instantiate(g.goo); goo.look.tunnels = it; dummies = new Dummies(net, loco, mimic, g.otherApe, burst, seed); arms.dummies = dummies;
            goo.Begin(net, loco, mimic, others, arms, dummies, ape, grasp, g.camcorder, it, seed); goo.Died += arms.Died; goo.Died += () => died++; goo.Voice = n => n == net.MyNumber ? voice : 0; return this;
        }
        public void Step(float t)
        {
            mimic.Step(Dt, t, view, hands, new[] { Quaternion.identity, Quaternion.identity }, false, true); loco.sits = nest.Holds || goo != null && goo.Holds;
            if (grips != null) arms.Grip(hands, grips, goo == null || !goo.Holds, false); if (goo != null && goo.Holds) loco.velocity = Vector3.zero; else if (loco.sits) { loco.velocity = Vector3.zero; loco.Step(Dt, none); }
            ape.PoseBody(new Pose3(loco.Head - new Vector3(0, 0.15f, 0), G.Turn(G.Up, G.Heading(view) + Mathf.PI))); for (int i = 0; i < 2; i++) ape.PoseArm(i, put[i] ?? new Pose3(loco.Head + view * V(i == 0 ? -0.3 : 0.3, -0.35, -0.45), view));
            net.Step(Dt, ape.Read(view)); others.Step(net, loco.Head); bells.Step(Dt, t, view, none, there, false); nest.Step(Dt, t, view, there);
            if (goo != null) { dummies.Step(Dt, t, view, Vector2.zero); foreach (var d in dummies.all) it.Also(d.Head); it.Step(Dt, t, loco, false); took.Start(); goo.Step(Dt, t, view, there && mimic.Now == Mimic.State.You); took.Stop(); }
            arms.Step(Dt, t, loco.Head, view * G.Forward); burst.Step(Dt, t, loco.Head, view * G.Forward);
        }
        public void Face(Vector3 at) { Vector3 w = at - loco.Head; view = Quaternion.LookRotation(-w.normalized, Vector3.up); }
    }

    static Game Open(out string dir) { EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir); return game; }

    // From everywhere to everywhere, also up on things.
    public static void RunWay()
    {
        var game = Open(out string dir); var me = new Player(game, true, 3); var bells = me.bells; bells.nest = null; me.grasp.gameObject.SetActive(false); float t = 0; var r = new System.Random(4); Sun.Fixed = 360;
        void Shot(string name, Vector3 eye, Vector3 at) { game.cam.fieldOfView = 65; G.Place(game.cam.transform, eye, Quaternion.LookRotation(eye - at, Vector3.up)); game.mood.Step(5, eye, (at - eye).normalized); Checks.Shoot(game.cam, dir + "/" + name + ".png", 800, 800); }
        var goals = new List<Vector3>(); for (int i = 0; i < 9; i++) { Vector3 p = bells.spots[i] + V(1.5, 0, 1.5); p.y = World.FloorUnder(p + V(0, 2, 0)); goals.Add(p); }
        for (int i = 0; i < 60000 && goals.Count < 21; i++) { Vector3 p = V(r.NextDouble() * 100 - 50, 9, r.NextDouble() * 100 - 50); p.y = World.FloorUnder(p); if (p.y > 1.2f && World.Clear(p + V(0, 0.8, 0), 0.4f) && goals.All(g => Vector3.Distance(g, p) > 7)) goals.Add(p); }
        int got = 0, leaps0 = bells.Leaps; double worst = 0, sum = 0; int frames = 0; float fastest = 0, inside = 0, nodes = 0, air = 0, runs = 0, longest = 0, stretch = 0; var slow = new List<string>(); int shots = 0; var high = new List<float>(); var watch = new System.Diagnostics.Stopwatch();
        foreach (var g in goals)
        {
            me.there = true; me.loco.Teleport(g - V(0, 0.5, 0)); me.Face(g + V(1, 0.7, 0)); me.mimic.Free(); int dead = me.died; bells.Hush(); for (int i = 0; i < 60 * 11; i++) { t += Dt; if (i % 8 == 0) me.Step(t); } bells.Wake(g); float began = -1; Vector3 from = default, last = default; float gone = 0, straight = 0, climbed = 0;
            for (float e = t + 50; t < e && me.died == dead; t += Dt)
            {
                me.loco.Teleport(g - V(0, 0.5, 0)); if (!bells.Knows) bells.Noise(g, 500); watch.Restart(); bells.Step(Dt, t, me.view, new Vector3?[2], true, false); double ms = watch.Elapsed.TotalMilliseconds; if (!bells.Out) continue;
                if (began < 0) { began = t; from = last = bells.Mid; straight = Vector3.Distance(from, g); } frames++; sum += ms; worst = Math.Max(worst, ms); float d = Vector3.Distance(last, bells.Mid); gone += d; if (d < 0.5f) fastest = Mathf.Max(fastest, d / Dt); last = bells.Mid;
                var legs = bells.beast.legs; Vector3 up = bells.Way * Vector3.up; if (up.y < 0.5f) { climbed += Dt; }
                for (int k = 1; k < Legs.Nodes; k++) { nodes++; if (World.Touch(G.U(legs.nodes[k].position), 0.07f, out _, out _)) inside++; stretch = Mathf.Max(stretch, Vector3.Distance(legs.nodes[k].position, legs.nodes[k - 1].position)); } if (!bells.Still) { runs++; if (Enumerable.Range(0, 12).Count(i => !legs.Lifted(i)) < 3) air++; }
                if (climbed > 0.25f && shots < 8 && up.y < 0.3f && !high.Contains(g.x)) { high.Add(g.x); Vector3 m = bells.Mid, n = Vector3.ProjectOnPlane(up, Vector3.up).normalized, side = Vector3.Cross(n, Vector3.up); foreach (float q in new[] { 2.2f, -2.2f, 0.4f }) { Vector3 eye = m + n * 2.9f + side * q + V(0, 0.5, 0); if (World.Clear(eye, 0.15f) && !World.Sweep(eye, m + n * 0.4f, 0.05f, out _)) { Shot("climb" + shots++, eye, m); break; } } }
            }
            float took = t - began; if (me.died > dead) got++; else slow.Add($"{g}"); longest = Mathf.Max(longest, took); Say($"to {g}: {straight:F0} m straight, ran {gone:F0} m in {took:F1} s, {climbed:F1} s of it climbing{(me.died > dead ? "" : ", DID NOT GET THERE, stands at " + bells.Mid + " way " + bells.route.way.Count + " whole " + bells.route.Whole + " looked " + bells.route.Looked)}");
        }
        Say($"got to {got} of {goals.Count} places; fastest {fastest:F1} m/s; had to jump {bells.Leaps - leaps0} times; {sum / frames:F2} ms a frame, at most {worst:F1} ms; body inside something {100 * inside / nodes:F1}%; fewer than 3 feet down {100 * air / Mathf.Max(1, runs):F1}%; longest link {stretch:F2} m; slipped {bells.beast.legs.Slid * 1000:F1} mm");
        Sun.Fixed = null; Say("way check done");
    }

    public static void Run()
    {
        var game = Open(out string dir); var me = new Player(game, true, 3); var bells = me.bells; var nest = me.nest; float t = 0; Player guest = null; int buzz = 0; Buzz.Felt += (h, s, l) => buzz++; var heard = new List<string>(); Sounds.Heard += (n, a, l) => heard.Add(n);
        void Play(float s, Action each = null) { int k = 0; for (float end = t + s; t < end; t += Dt) { me.Step(t); guest?.Step(t); each?.Invoke(); if (guest != null && ++k % 3 == 0) System.Threading.Thread.Sleep(1); } }
        void Shot(string name, Vector3 eye, Vector3 at, float view = 60) { game.cam.fieldOfView = view; G.Place(game.cam.transform, eye, Quaternion.LookRotation(eye - at, Vector3.up)); game.mood.Step(5, eye, (at - eye).normalized); Checks.Shoot(game.cam, dir + "/" + name + ".png", 800, 800); }
        void Mine(string name, Player p) { game.cam.fieldOfView = 92; G.Place(game.cam.transform, p.loco.Head, p.view); game.mood.Step(5, p.loco.Head, p.view * G.Forward); Checks.Shoot(game.cam, dir + "/" + name + ".png", 800, 800); }
        void Put(Player p, Vector3 at, float yaw) { at.y = World.FloorUnder(at + V(0, 1, 0)); p.loco.headLocal = V(0, 0.68, 0); p.loco.Teleport(at); p.view = G.Turn(G.Up, yaw); }
        nest.shortest = 60; nest.longest = 62; Sun.Fixed = 360;
        // alone
        Put(me, V(0, 0, 3), 0.2f); Play(20); Say($"alone, after 20 s it is there: {bells.Out} (want False)"); float came = -1, began = t; Play(20, () => { if (came < 0 && bells.Out) came = t - began; }); Say($"came by itself after {20 + came:F0} s; killed {me.died} times (it has to find you first)");
        bells.shortest = bells.longest = 0.1f; bells.Hush(); float e = t + 40; while (t < e && !nest.Busy) { if (!bells.Out) bells.Wake(me.loco.Head); Play(0.05f); }
        Say($"caught to get in: {nest.Now}, holds you {nest.Holds}"); buzz = 0; heard.Clear(); float next = 0.4f; int shot = 0; while (nest.Now == Nest.Stage.Enters) { Play(Dt); if (nest.Age >= next) { Mine($"own{shot++:00}", me); next += 0.55f; } }
        Say($"inside after {Nest.Long} s: {nest.Now}; shook {buzz} times; heard {string.Join(" ", heard.Distinct())}; the beast is hidden {!bells.beast.gameObject.activeSelf}");
        float went = t; shot = 0; next = 5; bool early = false; while (nest.Now == Nest.Stage.Inside && t < went + 70) { Play(Dt); early |= bells.Out; if (nest.Age >= next && shot < 4) { me.view = Quaternion.identity; var l = nest.Lump(0); Mine($"skin_own{shot++}", me); next += 4; } } Say($"stayed {t - went:F1} s (want 60 or more); hunted meanwhile {early} (want False)");
        while (nest.Now == Nest.Stage.Stirs && t < went + 100) Play(Dt); Say($"came out: {me.mimic.Now}, scene runs {me.burst.Busy}, will go on hunting {me.burst.leaves}"); { bool black = me.mimic.Blind, silent = true; float since = t; while (me.mimic.Now == Mimic.State.Dead && t < since + 30) { Play(Dt); silent &= t - since < 0.4f || me.mimic.Now != Mimic.State.Dead || me.mimic.Deaf == 1; } Say($"dead: black at once {black}, silent {silent}, alive again after {t - since:F1} s (want 5) at {me.loco.Head}, own body shown {me.ape.gameObject.activeSelf}"); Play(1.2f); Say($"hears again {me.mimic.Deaf == 0}"); } Play(Mathf.Max(0, Burst.Stands + 0.9f - me.burst.Now)); Mine("out_own", me); Say($"hunts again: {bells.Out}, the other body has gone {me.burst.Left}"); Play(4); Say($"you are back: {me.mimic.Now} (want You)"); me.burst.Stop();

        // with a guest, who gets it
        bells.Hush(); bells.Return(1000); me.arms.blood.Clear(); guest = new Player(game, false, 8); guest.nest.shortest = 60; guest.net.myPlayerId = "g"; me.ape.gameObject.SetActive(false);
        me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port));
        foreach (var x in new Component[] { guest.bells.beast, guest.arms, guest.nest, guest.ape }) foreach (var q in x.GetComponentsInChildren<Renderer>(true)) q.gameObject.layer = 31; game.cam.cullingMask &= ~(1 << 31); foreach (var q in guest.burst.GetComponentsInChildren<Renderer>(true)) q.gameObject.layer = 31;
        Put(me, V(3.6, 0, 1.2), -1.1f); Put(guest, V(0, 0, 3), 0.3f); me.loco.headLocal = V(0, 1.5, 0); Play(1.5f); bells.Return(1000); Vector3 g = guest.loco.Head; bool took = false;
        bells.Emerge(g + V(-1, -g.y, -4), 0, 0.1f, 99); Play(0.3f); for (e = t + 20; t < e && !nest.Busy;) { Play(Dt); if (me.died > 99) break; if (bells.Out && Vector3.Distance(bells.Mid, me.loco.Head) < 1.5f) me.loco.Teleport(V(6, 0, 1)); } took = nest.Busy && nest.Who == 1; if (!took) { nest.End(); bells.Hush(); nest.Take(1); }
        Say($"it chose the guest {took}"); Play(0.15f); next = 0.3f; shot = 0; float apart = 0;
        Vector3 head = guest.loco.Head; while (nest.Now == Nest.Stage.Enters) { Play(Dt); head = guest.loco.Head; if (bells.beast.gameObject.activeSelf && guest.bells.beast.gameObject.activeSelf) apart = Mathf.Max(apart, Vector3.Distance(bells.beast.head.position, guest.bells.beast.head.position)); if (nest.Age >= next) { Shot($"in{shot:00}", head + V(2.0, 0.55, -0.9), head + V(0.15, 0, -0.75), 62); if (shot % 2 == 1) Shot($"face{shot:00}", head + V(0.75, 0.28, -0.75), head + V(0, -0.05, 0), 40); shot++; next += 0.45f; } }
        Say($"guest: {guest.nest.Now} (want Inside), the two pictures of it at most {apart:F2} m apart"); next = 1; shot = 0; while (nest.Now == Nest.Stage.Inside) { Play(Dt); if (nest.Age >= next && shot < 10) { var l = nest.Lump(0); Shot($"skin{shot:00}", head + V(0.25, 0.1, -1.05), head + V(0, -0.27, 0), 52); shot++; next += 2.3f; } }
        Say($"under the skin: {nest.Lumps} lumps, same place for both {Vector3.Distance(nest.Lump(0), guest.nest.Lump(0)):F2} m"); while (nest.Busy && t < 400) Play(Dt); Say($"came out of the guest: host shows it {me.burst.Busy} {me.burst.leaves}, guest {guest.mimic.Now}"); Play(10); Shot("out10", head + V(2.5, 1, -3.2), head + V(0, 0.4, 0));
        Play(Burst.Stands - 10 + 1.2f); Say($"hunts again: host {bells.Out}, guest {guest.bells.Out}"); Shot("out14", bells.Where + V(3, 1.6, -2.4), bells.Where + V(0, 0.9, 0)); Play(4); Say($"guest is back {guest.mimic.Now}, nest {nest.Now} {guest.nest.Now}");
        guest.net.Close(); me.net.Close(); Sun.Fixed = null; Say("nest check done");
    }
}
