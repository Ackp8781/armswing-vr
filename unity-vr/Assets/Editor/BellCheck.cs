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
            grasp.Step(Dt, 0, -1, false, 0); net.Step(Dt, new Stance { neck = new Pose3(loco.Head - new Vector3(0, 0.22f, 0), Quaternion.identity), left = new Pose3(loco.Head, Quaternion.identity), right = new Pose3(loco.Head, Quaternion.identity), head = view });
            bells.Step(Dt, t, view, hands, there, false);
        }
        public void Face(Vector3 at) { Vector3 w = at - loco.Head; view = Quaternion.LookRotation(-w.normalized, Vector3.up); }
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
        // stared at it stays, but for a jump now and then
        if (!bells.Out) { bells.Wake(loco.Head); Play(2); }
        Vector3 was = bells.Where; float moved = 0; int jumps = 0; Play(4, () => { if (!bells.Out) return; me.Face(bells.Where + V(0, 1.6, 0)); float d = Vector3.Distance(was, bells.Where); if (d > 0.9f) jumps++; else moved += d; was = bells.Where; });
        Say($"looked at for 4 s: crept {moved:F2} m (want about 0), jumps {jumps}"); if (bells.Out) { Play(0.5f, () => me.Face(bells.Where + V(0, 1.6, 0))); Shot("hunter"); game.mood.Step(5, loco.Head, me.view * G.Forward); }
        // turned away again it gets you
        float caught = -1; from_ = t; if (!bells.Out) bells.Wake(loco.Head);
        Play(45, () => { if (bells.Out) me.Face(loco.Head * 2 - bells.Where - V(0, 1.6, 0)); if (caught < 0 && me.grasp.Scares) caught = t - from_; }); Say($"caught after {caught:F1} s, and back at the start {new Vector2(loco.Head.x, loco.Head.z).magnitude < 3}");
        // all over the map, from many places
        int came = 0, got = 0; var r = new System.Random(4); var far = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            Vector3 p = bells.spots[i % bells.spots.Length] + V(2, 0, 2); p.y = World.FloorUnder(p + V(0, 2, 0)); me.there = true; Stand(me, p, p + V(1, 1.6, 0)); Play(7); bells.Wake(loco.Head); bool c = false, g = false; Vector3 last = Vector3.zero;
            for (float e = t + 40; t < e && !g;) Play(0.1f, () => { c |= bells.Out; g |= me.grasp.Scares; if (bells.Out) { last = bells.Where; me.Face(loco.Head * 2 - bells.Where - V(0, 1.6, 0)); } }); if (c) came++; if (g) got++; else far.Add($"{p} {Vector3.Distance(last, loco.Head):F1}");
        }
        Say($"from 10 places: came {came}, got you {got} {string.Join("; ", far)}");
        // on top of something high
        Vector3 top = default; for (int i = 0; i < 4000 && top == default; i++) { Vector3 p = V(r.NextDouble() * 60 - 30, 6, r.NextDouble() * 60 - 30); p.y = World.FloorUnder(p); if (p.y > 1.5f && p.y < 4 && World.Clear(p + V(0, 1.1, 0), 0.5f)) top = p; }
        Stand(me, top, top + V(1, 1.6, 0)); Play(7); bells.Wake(loco.Head); bool high = false; Play(45, () => { high |= me.grasp.Scares; if (bells.Out) me.Face(loco.Head * 2 - bells.Where - V(0, 1.6, 0)); }); Say($"on a platform {top.y:F1} m up it got you: {high}");

        // with somebody else
        guest = new Player(game, false, 8); guest.net.myPlayerId = "g"; me.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); guest.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(me.net.Port));
        Stand(me, V(0, 0, 2), V(0, 1.6, -5)); Stand(guest, V(0, 0, 4), V(0, 1.6, -5)); Play(3.5f);
        Say($"same bells for both: {bells.Seed == guest.bells.Seed && Enumerable.Range(0, 4).All(i => Vector3.Distance(bells.Bell(i), guest.bells.Bell(i)) < 0.1f)}");
        Ring(guest, 1); Play(0.5f); Say($"the guest strikes one: host {bells.Done}, guest {guest.bells.Done} (want 1 1)");
        bool both = false; bool hit = false; bells.Wake(guest.loco.Head); float apart = 0; Play(40, () => { if (bells.Out && guest.bells.Out) { both = true; apart = Mathf.Max(apart, Vector3.Distance(bells.Where, guest.bells.Where)); guest.Face(guest.loco.Head * 2 - bells.Where); } hit |= guest.grasp.Scares; }); Say($"both see it {both}, at most {apart:F1} m apart; it got the lonely guest {hit}");
        for (int i = 0; i < 4; i++) { Ring(i % 2 == 0 ? me : guest, i); Play(0.8f); }
        Say($"all struck: {bells.Done} {guest.bells.Done}, light {bells.Rest:F0} {guest.bells.Rest:F0}, hunter {bells.Out} {guest.bells.Out}"); Stand(me, V(0, 0, 2), V(0, 1.6, -5)); Play(3); Shot("light");
        byte old = bells.Seed; Play(46); Say($"a new round: {bells.Done} {guest.bells.Done} struck, other places {old != bells.Seed}, same for both {bells.Seed == guest.bells.Seed}"); Shot("dark"); Sun.Fixed = 360; Shot("day"); Sun.Fixed = null;
        guest.net.Close(); me.net.Close(); Say("bell check done");
    }
}
