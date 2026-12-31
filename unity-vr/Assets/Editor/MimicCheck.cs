using System;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The mimic without a headset: two players over a real connection on this computer. One is the host and a friend, the other one is taken.
// SHOT_DIR: where pictures go.
public static class MimicCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static bool Short => Environment.GetEnvironmentVariable("SHORT") != null;
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    class Player
    {
        public Net net = new Net(); public Locomotion loco = new Locomotion(); public Others others; public Burst burst; public Grasp grasp; public Ape ape; public Mimic mimic;
        public Vector3?[] hands = new Vector3?[2]; public Quaternion[] turns = { Quaternion.Inverse(Game.Grip(0)), Quaternion.Inverse(Game.Grip(1)) }; public Quaternion head = Quaternion.identity;
        public Player(Game g, int seed, Func<UnityEngine.Object, UnityEngine.Object> copy)
        {
            others = new Others(g.otherApe); burst = (Burst)copy(g.burst); grasp = (Grasp)copy(g.grasp); ape = (Ape)copy(g.playerApe);
            mimic = new Mimic(net, new Talk(() => null), loco, ape, others, burst, grasp, seed);
        }
        public void Step(float t, bool still = false)
        {
            mimic.Step(Dt, t, head, hands, turns, false, true);
            if (!still && mimic.Now != Mimic.State.Dead) loco.Step(Dt, mimic.hands);
            mimic.Moved(Dt);
            Game.PoseAvatar(ape, loco, mimic.head, mimic.hands, mimic.turns, Dt);
            net.Step(Dt, ape.Read(loco.turn * mimic.head)); others.Step(net, loco.Head); burst.Step(Dt, t, loco.Head, G.Forward);
        }
    }

    // This player runs with quick short strokes close to the body, and rests with one hand waving.
    static void Own(Player p, float t, bool run)
    {
        for (int i = 0; i < 2; i++)
        {
            double a = 2 * Math.PI * (t * 2.3 + i * 0.5), side = i == 0 ? -1 : 1;
            p.hands[i] = run ? V(side * 0.18, 0.96 + 0.13 * Math.Sin(a), -0.22 + 0.22 * Math.Cos(a)) : i == 0 ? V(-0.2, 0.85, -0.25) : V(0.35 + 0.1 * Math.Sin(t * 9), 1.55, -0.35);
        }
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        bool first = true; UnityEngine.Object Copy(UnityEngine.Object o) => first ? o : UnityEngine.Object.Instantiate(o, o is Grasp g ? g.transform.parent : null);
        var it = new Player(game, 4, Copy); first = false; var friend = new Player(game, 5, Copy);
        friend.grasp.gameObject.SetActive(false); friend.ape.gameObject.SetActive(false);
        friend.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); it.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(friend.net.Port));
        friend.mimic.Joined(); it.mimic.Joined(); friend.mimic.firstWait = 1e9f; friend.mimic.untilNextForCheck = 1e9f;
        float t = 0; Vector3 stand = V(9, 0, -9); friend.loco.Teleport(stand); friend.hands[0] = V(-0.25, 0.85, -0.25); friend.hands[1] = V(0.25, 0.85, -0.25); it.loco.Teleport(V(0, 0, 2));
        void Play(float seconds, Action each = null) { for (float end = t + seconds; t < end; t += Dt) { friend.Step(t); it.Step(t); each?.Invoke(); System.Threading.Thread.Sleep(1); } }

        // 40 s of this player's own way of moving, up and down the lawn
        Play(40, () => { bool run = t % 8 < 4; Own(it, t, run); it.loco.turn = G.Turn(G.Up, (int)(t / 8) * 2.2f); });
        Say($"learned {it.mimic.habits.Kept} moments; they see each other {it.net.peers.Count} {friend.net.peers.Count}; taken {it.mimic.Now}");

        // the host gives the body away; the player keeps the real hands still
        it.loco.Teleport(V(-3, 0, 4)); it.loco.turn = Quaternion.identity; it.hands[0] = V(-0.25, 0.9, -0.2); it.hands[1] = V(0.25, 0.9, -0.2);
        it.mimic.monster = 0; it.mimic.shortestStay = it.mimic.longestStay = 60; friend.net.Take(it.net.MyNumber);
        float near = 0, all = 0, own = 0, jump = 0, step = 0, control = 0, far = 0, top = 0, arrive = -1, begun = -1, deepest = 0; int fights = 0, jerks = 0; bool was = false; Vector3 a = Vector3.zero, h = Vector3.zero; string line = "";
        bool pictured = false, foughtPicture = false;
        void Watch()
        {
            if (it.mimic.Now != Mimic.State.Taken) { h = it.loco.Head; return; }
            if (begun < 0) { begun = t; a = it.mimic.hands[0].Value; h = it.loco.Head; }
            float d = Vector3.Distance(new Vector3(it.loco.Head.x, 0, it.loco.Head.z), new Vector3(friend.loco.Head.x, 0, friend.loco.Head.z));
            all += Dt; if (d < 4) near += Dt; if (arrive < 0 && d < 3.3f) arrive = t - begun; if (it.mimic.habits.Yours) own += Dt; far = Mathf.Max(far, d);
            jump = Mathf.Max(jump, Vector3.Distance(it.mimic.hands[0].Value, a) / Dt); a = it.mimic.hands[0].Value; float v = Vector3.Distance(it.loco.Head + it.mimic.Lag, h) / Dt; if (v > 9) { jerks++; if (jerks < 6) Say($"jerk {jerks}: {v:F0} m/s at {t - begun:F2} s, control {it.mimic.Control:F2}, planted {it.loco.anchors[0] != null} {it.loco.anchors[1] != null}, place {it.loco.Head}"); } step = Mathf.Max(step, v); top += v * Dt; h = it.loco.Head + it.mimic.Lag;
            bool now = it.mimic.Control > 0.3f; if (now && !was) fights++; was = now; if (now) control += Dt; deepest = Mathf.Min(deepest, it.loco.Head.y);
            if ((int)(t * 1) != (int)((t - Dt) * 1) && line.Length < 900) line += $" {d:F1}{it.mimic.Goal.PadRight(1)[0]}{(it.mimic.Control > 0.3f ? "*" : "")}({it.loco.Head.x:F0},{it.loco.Head.z:F0})";
            if (!pictured && t - begun > 6 && t - begun < 6.1f) { pictured = true; Shoot(game, it, dir + "/taken.png"); Shoot(game, friend, dir + "/friend_sees.png", it.loco.Head); }
            if (!foughtPicture && it.mimic.Control > 0.7f) { foughtPicture = true; Shoot(game, it, dir + "/fight.png"); }
        }
        Play(30, Watch); friend.loco.Teleport(V(-10, 0, 8)); Play(34, Watch);
        Say($"taken for {all:F0} s, now {it.mimic.Now}; reached the friend after {arrive:F1} s; within 4 m of the friend {near / all:P0} of the time (the friend went 20 m away half way); own movements {own / all:P0}");
        Say($"distance each second:{line}");
        Say($"way {top:F0} m, fastest {step:F1} m/s, hand at most {jump:F1} m/s, head never lower than {deepest:F2} m; {fights} moments of own control, {control:F0} s in all");

        if (Short) return;

        // fighting back: both hands shaken hard
        Play(3); it.mimic.shortestStay = it.mimic.longestStay = 80; friend.net.Take(it.net.MyNumber); Play(0.5f); float from = t; bool took = it.mimic.Now == Mimic.State.Taken;
        Play(70, () => { if (it.mimic.Now != Mimic.State.Taken) return; for (int i = 0; i < 2; i++) it.hands[i] = V((i == 0 ? -0.25 : 0.25) + 0.15 * Math.Sin(t * 25), 1.1, -0.3); freed = t; });
        Say($"shaking hard: taken {took}, free after {freed - from:F0} s ({it.grasp.Text})");

        // the monster
        it.hands[0] = V(-0.25, 0.85, -0.25); it.hands[1] = V(0.25, 0.85, -0.25); it.loco.Teleport(V(-7.5, 0, 6)); Play(2); it.mimic.monster = 1; it.mimic.shortestStay = it.mimic.longestStay = 3; friend.net.Take(it.net.MyNumber);
        Play(5.5f); Say($"monster: you {it.mimic.Now}, scene at your place {it.burst.Busy}, at the friend's {friend.burst.Busy}, {Vector3.Distance(it.burst.transform.position, friend.burst.transform.position) * 100:F0} cm apart, body hidden for the friend {friend.others.Hidden(friend.net.peers.Values.First())}");
        friend.burst.gameObject.SetActive(false); Play(2.5f); Shoot(game, it, dir + "/dead.png", G.U(it.burst.transform.position) + V(0, 1, 0)); friend.burst.gameObject.SetActive(true); it.burst.gameObject.SetActive(false); Shoot(game, friend, dir + "/friend_monster.png", G.U(friend.burst.transform.position) + V(0, 1, 0));
        Play(6); Shoot(game, friend, dir + "/friend_monster2.png", G.U(friend.burst.transform.position) + V(0, 1.4, 0)); it.burst.gameObject.SetActive(true);
        Play(14); Say($"afterwards: {it.mimic.Now}, own body back {it.ape.gameObject.activeSelf}, at {it.loco.Head}");
        // somebody who was not taken may not claim to be the monster
        Play(48); it.net.SendTurned(it.loco.Head, 0); Play(0.5f); Say($"a false monster is ignored: {!friend.burst.Busy}; blood gone {!it.burst.Busy}");
        // the owner orders the monster, with the friend far away; and somebody who is immune
        it.mimic.monster = 0; it.loco.Teleport(V(-7.5, 0, 6)); friend.loco.Teleport(V(9, 0, -9)); it.mimic.immune = true; friend.net.Take(it.net.MyNumber, true); Play(1); bool spared = it.mimic.Now == Mimic.State.You; it.mimic.immune = false;
        friend.net.Take(it.net.MyNumber, true); Play(8); Say($"ordered: immune player spared {spared}, monster {it.mimic.Now}, the friend sees it {friend.burst.Busy}"); Play(68);
        // the friend leaves in the middle of it
        it.mimic.shortestStay = it.mimic.longestStay = 60; friend.net.Take(it.net.MyNumber); Play(1); took = it.mimic.Now == Mimic.State.Taken; friend.net.Close(); Play(1); Say($"the server closes while taken ({took}): {it.mimic.Now}");

        Say("mimic check done");
    }
    static float freed;

    static void Shoot(Game game, Player p, string file, Vector3? at = null)
    {
        Vector3 eye = p.loco.Head; var look = at == null ? p.loco.turn * p.head * G.Turn(G.Right, -0.25f) : Quaternion.LookRotation(-(at.Value - eye).normalized, Vector3.up);
        G.Place(game.cam.transform, eye, look); game.cam.fieldOfView = 90; game.mood.Step(5, eye, look * G.Forward); bool shown = p.grasp.gameObject.activeSelf; if (!shown) game.grasp.gameObject.SetActive(false);
        bool own = p.ape.gameObject.activeSelf; foreach (var x in UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name.StartsWith("Player monkey")) x.gameObject.SetActive(x == p.ape && own);
        // everybody sees only their own others
        foreach (var x in UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.remote) x.gameObject.SetActive(p.net.peers.Values.Any(q => p.others.Find(q) == x && !p.others.Hidden(q)));
        Checks.Shoot(game.cam, file, 1100, 1000); game.grasp.gameObject.SetActive(true);
    }
}
