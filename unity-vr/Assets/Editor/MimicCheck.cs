using System;
using System.Collections.Generic;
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
            // the same order as in Game.cs
            if (!still && mimic.Now != Mimic.State.Dead)
            {
                if (mimic.Carries) loco.Carry(Dt, mimic.habits.Went, mimic.habits.High);
                else loco.Step(Dt, mimic.hands);
            }
            mimic.Moved(Dt);
            Game.PoseAvatar(ape, loco, mimic.head, mimic.hands, mimic.turns, Dt);
            var s = ape.Read(loco.turn * mimic.head); if (mimic.Lies) s.neck.p = s.left.p = s.right.p = Owner.Nowhere; net.Step(Dt, s); others.Step(net, loco.Head, null, mimic.stare); burst.Step(Dt, t, loco.Head, G.Forward);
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
        friend.net.myPlayerId = "friend"; it.net.myPlayerId = "it"; friend.net.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); it.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(friend.net.Port));
        friend.mimic.Joined(); it.mimic.Joined();  friend.mimic.firstWait = 1e9f; friend.mimic.untilNextForCheck = 1e9f;
        float t = 0; Vector3 stand = V(9, 0, -9); friend.loco.Teleport(stand); friend.hands[0] = V(-0.25, 0.85, -0.25); friend.hands[1] = V(0.25, 0.85, -0.25); it.loco.Teleport(V(0, 0, 2));
        void Play(float seconds, Action each = null) { for (float end = t + seconds; t < end; t += Dt) { friend.Step(t); it.Step(t); each?.Invoke(); if (++frame % 3 == 0) System.Threading.Thread.Sleep(1); } }

        // 40 s of this player's own way of moving, up and down the lawn
        Play(Environment.GetEnvironmentVariable("SCREAM") != null ? 24 : 40, () => { bool run = t % 8 < 4; Own(it, t, run); it.loco.turn = G.Turn(G.Up, (int)(t / 8) * 2.2f); });
        Say($"learned {it.mimic.habits.Kept} moments; they see each other {it.net.peers.Count} {friend.net.peers.Count}; taken {it.mimic.Now}");

        { int demons = 0; Action<string, Vector3, float> ear = (name, at, loud) => { if (name == "demon") demons++; }; Sounds.Heard += ear; it.net.SendScream(0); Play(0.5f); Sounds.Heard -= ear; Say($"a scream of somebody who is not a mimic is ignored: {demons == 0}"); }
        // the host gives the body away; the player keeps the real hands still
        it.loco.Teleport(V(-3, 0, 4)); it.loco.turn = Quaternion.identity; it.hands[0] = V(-0.25, 0.9, -0.2); it.hands[1] = V(0.25, 0.9, -0.2);
        it.mimic.monster = 0; it.mimic.shortestStay = it.mimic.longestStay = 60; friend.net.Take(it.net.MyNumber);
        float near = 0, all = 0, own = 0, jump = 0, step = 0, control = 0, far = 0, top = 0, arrive = -1, begun = -1, deepest = 0; int fights = 0, jerks = 0; bool was = false; Vector3 a = Vector3.zero, h = Vector3.zero; string line = "";
        float quick = 0; bool pictured = false, foughtPicture = false;
        void Watch()
        {
            if (it.mimic.Now != Mimic.State.Taken) { h = it.loco.Head; return; }
            if (begun < 0) { begun = t; a = it.mimic.hands[0].Value; h = it.loco.Head; }
            float d = Vector3.Distance(new Vector3(it.loco.Head.x, 0, it.loco.Head.z), new Vector3(friend.loco.Head.x, 0, friend.loco.Head.z));
            all += Dt; if (d < 4) near += Dt; if (arrive < 0 && d < 3.3f) arrive = t - begun; if (it.mimic.habits.Yours) own += Dt; far = Mathf.Max(far, d);
            jump = Mathf.Max(jump, Vector3.Distance(it.mimic.hands[0].Value, a) / Dt); if (Vector3.Distance(it.mimic.hands[0].Value, a) / Dt > 12) quick += Dt; a = it.mimic.hands[0].Value; float v = Vector3.Distance(it.loco.Head + it.mimic.Lag, h) / Dt; if (v > 9) { jerks++; if (jerks < 6) Say($"jerk {jerks}: {v:F0} m/s at {t - begun:F2} s, control {it.mimic.Control:F2}, planted {it.loco.anchors[0] != null} {it.loco.anchors[1] != null}, place {it.loco.Head}"); } step = Mathf.Max(step, v); top += v * Dt; h = it.loco.Head + it.mimic.Lag;
            bool now = it.mimic.Control > 0.3f; if (now && !was) fights++; was = now; if (now) control += Dt; deepest = Mathf.Min(deepest, it.loco.Head.y);
            if ((int)(t * 1) != (int)((t - Dt) * 1) && line.Length < 900) line += $" {d:F1}{it.mimic.Goal.PadRight(1)[0]}{(it.mimic.Control > 0.3f ? "*" : "")}({it.loco.Head.x:F0},{it.loco.Head.z:F0})";
            if (!pictured && t - begun > 6 && t - begun < 6.1f) { pictured = true; Shoot(game, it, dir + "/taken.png"); Shoot(game, friend, dir + "/friend_sees.png", it.loco.Head); }
            if (!foughtPicture && it.mimic.Control > 0.7f) { foughtPicture = true; Shoot(game, it, dir + "/fight.png"); }
        }
        bool scream = Environment.GetEnvironmentVariable("SCREAM") != null; if (scream) { it.mimic.shortestStay = it.mimic.longestStay = 2; Play(4); Found(game, it, friend, Play, dir); Say("scream check done"); return; }
        Play(30, Watch); friend.loco.Teleport(V(-10, 0, 8)); Play(34, Watch);
        Say($"taken for {all:F0} s, now {it.mimic.Now}; reached the friend after {arrive:F1} s; within 4 m of the friend {near / all:P0} of the time (the friend went 20 m away half way); own movements {own / all:P0}");
        Say($"distance each second:{line}");
        Say($"way {top:F0} m, fastest {step:F1} m/s, hand at most {jump:F1} m/s ({quick / all:P1} of the time over 12), head never lower than {deepest:F2} m; {fights} moments of own control, {control:F0} s in all");

        Say($"your usual speed {it.mimic.habits.Usual:F1} m/s");
        if (Short) return;

        // fighting back: both hands shaken hard
        Play(3); it.mimic.shortestStay = it.mimic.longestStay = 80; friend.net.Take(it.net.MyNumber); Play(0.5f); float from = t; bool took = it.mimic.Now == Mimic.State.Taken;
        Play(70, () => { if (it.mimic.Now != Mimic.State.Taken) return; for (int i = 0; i < 2; i++) it.hands[i] = V((i == 0 ? -0.25 : 0.25) + 0.15 * Math.Sin(t * 25), 1.1, -0.3); freed = t; });
        Say($"shaking hard: taken {took}, free after {freed - from:F0} s ({it.grasp.Text})");

        // the monster
        it.hands[0] = V(-0.25, 0.85, -0.25); it.hands[1] = V(0.25, 0.85, -0.25); it.loco.Teleport(V(-7.5, 0, 6)); Play(2); it.mimic.monster = 1; it.mimic.shortestStay = it.mimic.longestStay = 3; friend.net.Take(it.net.MyNumber);
        Play(5.5f); Say($"monster: you {it.mimic.Now}, scene at your place {it.burst.Busy}, at the friend's {friend.burst.Busy}, {Vector3.Distance(it.burst.transform.position, friend.burst.transform.position) * 100:F0} cm apart, body hidden for the friend {friend.others.Hidden(friend.net.peers.Values.First())}");
        bool blind = it.mimic.Blind; friend.burst.gameObject.SetActive(false); Play(4); Say($"black {blind}, and alive again {it.mimic.Now} while the monster still stands {it.burst.Busy}"); friend.burst.gameObject.SetActive(true); it.burst.gameObject.SetActive(false); Shoot(game, friend, dir + "/friend_monster.png", G.U(friend.burst.transform.position) + V(0, 1, 0));
        Play(4.5f); Shoot(game, friend, dir + "/friend_monster2.png", G.U(friend.burst.transform.position) + V(0, 1.4, 0)); it.burst.gameObject.SetActive(true);
        Play(14); Say($"afterwards: {it.mimic.Now}, own body back {it.ape.gameObject.activeSelf}, at {it.loco.Head}");
        // somebody who was not taken may not claim to be the monster
        Play(48); it.net.SendTurned(it.loco.Head, 0); Play(0.5f); Say($"a false monster is ignored: {!friend.burst.Busy}; blood gone {!it.burst.Busy}");
        // the owner orders the monster, with the friend far away; and somebody who is immune
        it.mimic.monster = 0; it.loco.Teleport(V(-7.5, 0, 6)); friend.loco.Teleport(V(9, 0, -9)); it.mimic.immune = true; friend.net.Take(it.net.MyNumber, 2); Play(1); bool spared = it.mimic.Now == Mimic.State.You; it.mimic.immune = false;
        friend.net.Take(it.net.MyNumber, 2); Play(8); Say($"ordered: immune player spared {spared}, monster {it.mimic.Now}, the friend sees it {friend.burst.Busy}"); Play(68);
        // the friend leaves in the middle of it
        it.mimic.shortestStay = it.mimic.longestStay = 60; friend.net.Take(it.net.MyNumber); Play(1); took = it.mimic.Now == Mimic.State.Taken; friend.net.Close(); Play(1); Say($"the server closes while taken ({took}): {it.mimic.Now}");

        Say("mimic check done");
    }
    static float freed; static int frame;

    public static void RunScream() { Environment.SetEnvironmentVariable("SCREAM", "1"); Run(); }

    // Found out: it rises, screams, flies at the friend and touches; then the face. And what must not happen.
    static void Found(Game game, Player it, Player friend, Action<float, Action> play, string dir)
    {
        int demons = 0, faces = 0; Action<string, Vector3, float> ear = (name, at, loud) => { if (name == "demon") demons++; if (name == "caught") faces++; }; Sounds.Heard += ear;
        it.hands[0] = V(-0.25, 0.85, -0.25); it.hands[1] = V(0.25, 0.85, -0.25); it.loco.Teleport(V(-3, 0, 6)); friend.loco.Teleport(V(9, 0, -9)); play(1, null);
        it.mimic.monster = 0; it.mimic.shortestStay = it.mimic.longestStay = 60; friend.net.Take(it.net.MyNumber); play(3, null);
        it.mimic.Understood("friend", "Do you want to play?"); bool calm = !it.mimic.Found; Vector3 heads = it.loco.Head; it.mimic.Understood("friend", "Wait, are you a mimic?"); Say($"a question: calm {calm}; asked whether it is a mimic: found out {it.mimic.Found}, screams at once {friend.mimic.Haunted} (want False)");
        Staring(game, it, friend, play, dir); int hearts = 0; float reddest = 0, seenAt = -1; var gaps = new List<float>(); Action<string, Vector3, float> pulse = (name, at, loud) => { if (name == "heart" && friend.mimic.Hunt > 0.1f) { hearts++; if (seenAt >= 0) gaps.Add(t0 - seenAt); seenAt = t0; } }; Sounds.Heard += pulse; float t = 0, high = 0, fast = 0, touch = -1; Vector3 h = it.loco.Head, stays = h; float moved = 0; bool a = false, b = false, c = false; other = 0; var wraith = friend.others.wraith; Vector3 Ghost() => friend.others.wraithAt.neck.p + V(0, 0.2, 0); var bent = Vector2.zero;
        play(9, () =>
        {
            t += Dt; t0 = t; reddest = Mathf.Max(reddest, friend.mimic.Hunt); other = Mathf.Max(other, it.mimic.Hunt); if (friend.mimic.Haunted) { high = Mathf.Max(high, Ghost().y); if (t > 0.1f) fast = Mathf.Max(fast, Vector3.Distance(Ghost(), h) / Dt); h = Ghost(); } moved = Mathf.Max(moved, Vector3.Distance(it.loco.Head, stays));
            if (friend.mimic.Haunted && t > 0.6f) for (int i = 0; i < 2; i++) bent = Vector2.Max(bent, wraith.Bent(i));
            if (!a && t > 0.7f) { a = true; Red(game, friend, it, dir + "/hunted_far.png"); Shoot(game, friend, dir + "/flying.png", Ghost()); Vector3 d = (Ghost() - friend.loco.Head).normalized; var p = friend.loco.origin; friend.loco.origin += (Ghost() - friend.loco.Head) - d * 2.2f; Shoot(game, friend, dir + "/flying_near.png", Ghost()); friend.loco.origin = p; }
            friend.grasp.Step(Dt, 0, -1, false, 0);
            if (!c && t > 0.5f && friend.mimic.Haunted && Vector3.Distance(friend.loco.Head, Ghost()) < 4) { c = true; Red(game, friend, it, dir + "/hunted_near.png"); Sun.Fixed = 360; Red(game, friend, it, dir + "/hunted_day.png"); Sun.Fixed = null; }
            if (friend.grasp.Scares && touch < 0) touch = t;
            if (!b && touch > 0 && t > touch + 0.6f) { b = true; friend.grasp.gameObject.SetActive(true); it.grasp.gameObject.SetActive(false); Shoot(game, friend, dir + "/face.png", friend.loco.Head + V(0, 0, -5)); friend.grasp.gameObject.SetActive(false); it.grasp.gameObject.SetActive(true); }
        });
        Say($"found out: touches after {touch:F1} s, up to {fast:F0} m/s, {high:F1} m high; screams heard {demons > 0}, second scream {faces} (want 1); the face is gone again {!friend.grasp.Scares}; the one it had is {it.mimic.Now} and went {moved:F2} m (want 0)");
        Say($"arms while it flies: at most {bent.x:F0} degrees bent at the elbow, {bent.y:F0} at the wrist");
        Sounds.Heard -= pulse; Say($"hunted: red up to {reddest:F2}, for the one who flies {other:F2} (want 0), {hearts} heart beats, never closer than {(gaps.Count > 0 ? gaps.Min() : 9):F2} s; afterwards {friend.mimic.Hunt:F2} (want 0)");
        // the friend leaves its reach: it gives up when the scream ends
        play(2, null); friend.net.Take(it.net.MyNumber); play(1, null); faces = 0; it.mimic.Attack(friend.net.MyNumber);
        play(14, () => friend.loco.Teleport(Ghost() + V(Ghost().x > 0 ? -20 : 20, 0, 0) - friend.loco.headLocal)); Say($"never reached: {it.mimic.Now}, screaming {friend.mimic.Haunted}, faces {faces}; red now {friend.mimic.Hunt:F2} (want 0)"); faces = 0;
        // the owner orders it
        friend.loco.Teleport(V(9, 0, -9)); it.loco.Teleport(V(-3, 0, 6)); play(26, null); friend.net.Take(it.net.MyNumber, 3); bool did = false; play(10, () => did |= friend.mimic.Haunted); Say($"ordered to scream: {did}, faces {faces} (want 1)");
        play(26, null);
        // the owner wants to be it: the body stays theirs, until somebody finds it out
        faces = 0; it.loco.Teleport(V(-3, 0, 6)); friend.loco.Teleport(V(9, 0, -9)); friend.net.GiveOrder(Net.Be, it.net.MyNumber, Vector3.zero); play(0.5f, null); bool no = it.mimic.Mine; friend.net.Trust(it.net.MyNumber); play(0.3f, null);
        it.net.GiveOrder(Net.Be, it.net.MyNumber, Vector3.zero); play(0.5f, null); bool own = true; Vector3 was = it.loco.Head; play(5, () => { own &= it.mimic.hands[0] == it.hands[0]; t0 += Dt; it.hands[0] = V(-0.25, 1.1 + 0.2 * Math.Sin(t0), -0.3); }); Shoot(game, it, dir + "/be_it.png", friend.loco.Head);
        Say($"owner is the mimic {it.mimic.Mine} (nobody can do that to somebody else {!no}); own hands {own}, stays where they stand {Vector3.Distance(was, it.loco.Head) < 0.5f}");
        play(130, null); bool lasts = it.mimic.Mine; it.mimic.Understood("friend", "How are you?"); bool quiet = !it.mimic.Found; it.mimic.Accused("friend"); did = false; play(20, () => did |= friend.mimic.Haunted); Say($"still after two minutes {lasts}, a question does nothing {quiet}, found out: screams {did}, faces {faces} (want 1), afterwards {it.mimic.Now}, mine {it.mimic.Mine}");
        it.net.GiveOrder(Net.Be, it.net.MyNumber, Vector3.zero); play(0.5f, null); did = it.mimic.Mine; it.mimic.Free(); play(0.5f, null); Say($"again {did}, and stopped {it.mimic.Now}");
        // the headset of the one who says it hears it first, whoever of the two is the host
        void First(Player liar, Player caller, string who, Action take)
        {
            faces = 0; play(26, null); liar.loco.Teleport(V(-3, 0, 6)); caller.loco.Teleport(V(1, 0, 0)); play(4, null); caller.mimic.Accused(Ears.Me); bool nothing = !caller.mimic.stare.On;
            take(); play(1.5f, null); bool taken = liar.mimic.Now == Mimic.State.Taken; caller.mimic.Accused(Ears.Me); bool at = caller.mimic.stare.On; play(0.3f, null); bool knows = liar.mimic.Found; float wait = 0.3f;
            while (!caller.mimic.Haunted && wait < 12) { play(Dt * 0.5f, null); wait += Dt; } float before = wait; while (caller.grasp.Scares == false && wait < 20) { play(Dt * 0.5f, null); wait += Dt; }
            Say($"{who}: without a mimic nothing happens {nothing}; taken {taken}; stares in the same moment {at}, the mimic knows {knows}, screams after {before:F1} s, touches {wait - before:F1} s later, faces {faces} (want 1)"); play(4, null);
        }
        First(it, friend, "the host calls a guest", () => friend.net.Take(it.net.MyNumber)); friend.mimic.monster = 0; friend.mimic.shortestStay = friend.mimic.longestStay = 60; First(friend, it, "a guest calls the host", () => { friend.mimic.Hurry(); friend.mimic.Take(); }); Sounds.Heard -= ear;
        Third(game, it, friend, play);
    }

    // Somebody else stands beside it and must see nothing; and how dying is for the one it gets.
    static void Third(Game game, Player it, Player friend, Action<float, Action> play)
    {
        var third = new Player(game, 9, o => UnityEngine.Object.Instantiate(o, o is Grasp g ? g.transform.parent : null)); third.net.myPlayerId = "third"; third.mimic.Joined(); third.loco.Teleport(V(3, 0, 8)); third.hands[0] = V(-0.25, 0.85, -0.25); third.hands[1] = V(0.25, 0.85, -0.25);
        third.net.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(friend.net.Port)); float clock = 0; play(26, () => third.Step(clock += Dt));
        it.loco.Teleport(V(-3, 0, 6)); friend.loco.Teleport(V(4, 0, -4)); friend.net.Take(it.net.MyNumber); play(2, () => third.Step(clock += Dt)); it.mimic.Attack(friend.net.MyNumber);
        var body = third.others.Find(third.net.peers[it.net.MyNumber]); Vector3 stood = body.body.position; float moved = 0, mine = 0, deadFor = 0, blackFor = 0, deafFor = 0; bool flew = false, saw = false, gone = false; Vector3 spot = it.loco.Head;
        play(13, () =>
        {
            third.Step(clock += Dt); moved = Mathf.Max(moved, Vector3.Distance(stood, body.body.position)); mine = Mathf.Max(mine, Vector3.Distance(spot, it.loco.Head)); flew |= friend.mimic.Haunted; saw |= third.mimic.Haunted || third.mimic.HearsScream || third.mimic.Hunted || it.mimic.Haunted || it.mimic.HearsScream;
            if (friend.mimic.Now == Mimic.State.Dead) { deadFor += Dt; gone |= third.net.peers[0].Read(third.net.Clock, out var s) && s.neck.p.y < -20; } if (friend.mimic.Blind) blackFor += Dt; if (friend.mimic.Deaf > 0.5f) deafFor += Dt;
        });
        Say($"the one who said it sees it fly {flew}; anybody else sees or hears any of it {saw} (want False), for them its body moved {moved:F2} m, for itself {mine:F2} m (want 0)");
        Say($"dead for {deadFor:F1} s, black for {blackFor:F1} s (want 5), deaf for {deafFor:F1} s; the others do not see the body {gone}; now {friend.mimic.Now} at {friend.loco.Head}, hears {friend.mimic.Deaf == 0}");
        Game.Darken(game.cam, true); float seen = Checks.Pixels(game.cam, 64, 64).Max(c => c.maxColorComponent); Game.Darken(game.cam, false); Say($"brightest spot while dead: {seen} (want 0)");
        third.net.Close();
    }

    // From the words until the scream: what the one who said them sees.
    static void Staring(Game game, Player it, Player friend, Action<float, Action> play, string dir)
    {
        var faces = game.playground.faces; var songs = 0; var cracks = 0; Action<string, Vector3, float> ear = (name, at, loud) => { if (name == "stare") songs++; if (name == "neck") cracks++; }; Sounds.Heard += ear;
        var body = friend.others.Find(friend.net.peers.Values.First()); float since = 0, on = -1, gray = -1, turned = -1, all = -1, moved = 0, off = 0; Vector3 stood = Vector3.zero; bool shown = false;
        Action step = () =>
        {
            since += Dt; if (on < 0 && friend.mimic.stare.On) { on = since; stood = body.body.position; } faces.Step(Dt, friend.loco.Head, friend.mimic.stare.On || friend.mimic.Hunted);
            if (gray < 0 && friend.mimic.stare.Gray >= 1) gray = since; if (turned < 0 && friend.mimic.stare.Turned > 0) turned = since; if (all < 0 && faces.toys.All(x => x.awake)) all = since;
            if (friend.mimic.stare.On && on >= 0) moved = Mathf.Max(moved, Vector3.Distance(body.body.position, stood));
            if (!shown && since > 1.6f)
            {
                shown = true; off = Vector3.Angle(G.U(body.head.rotation * Vector3.back), friend.loco.Head - G.U(body.head.position));
                foreach (var x in faces.toys) Say($"  {x.name} at {x.foot.x:F0} {x.foot.z:F0}: turned {x.yaw * Mathf.Rad2Deg:F0}, {Faces.Off(x, friend.loco.Head):F0} degrees from looking at you");
                Mood.Gray = 1; Shoot(game, friend, dir + "/stare_mimic.png", it.loco.Head); var was = friend.loco.origin;
                foreach (var (x, name) in new[] { (faces.toys.First(x => x.name == "gate"), "gate"), (faces.toys.First(x => x.name == "rabbit"), "rabbit"), (faces.toys.First(x => x.name == "duck"), "duck"), (faces.toys.First(x => x.name == "frog"), "frog"), (faces.toys.First(x => x.name == "teddy"), "teddy"), (faces.toys.First(x => x.name == "doll"), "doll"), (faces.toys.First(x => x.name == "elephant"), "elephant"), (faces.toys.First(x => x.name == "worm_head"), "worm") })
                {
                    // from the side, so that it has to turn
                    Vector3 side = G.Turn(G.Up, x.way + 0.9f) * G.Back; float far = x.wide * 2 + (x.wide < 2 ? 0.4f : 3); friend.loco.Teleport(new Vector3(Mathf.Clamp(x.foot.x + side.x * far, -58, 58), 0, Mathf.Clamp(x.foot.z + side.z * far, -58, 58)));
                    for (int i = 0; i < 60; i++) faces.Step(Dt, friend.loco.Head, true); Shoot(game, friend, $"{dir}/stare_{name}.png", x.Face);
                }
                Mood.Gray = 0; friend.loco.origin = was;
            }
        };
        float wait = 0; while (!friend.mimic.Haunted && wait < 12) { play(Dt * 0.5f, step); wait += Dt; }
        Say($"stare: begins after {on:F2} s, gray after {gray:F2} s, the head of the other one turned after {turned:F2} s and is {off:F0} degrees off, the last toy after {all:F2} s; its body moved {moved:F3} m; song {songs > 0}, cracks {cracks}; on the headset of the mimic {it.mimic.stare.On} (want False)");
        play(0.05f, step); Say($"the scream comes after {wait:F1} s; the stare is over {!friend.mimic.stare.On}, hunted {friend.mimic.Hunted}, marked {body.Marked}"); Sounds.Heard -= ear;
    }

    static float t0, other;
    // What the hunted one sees, with the red, the old camera and all.
    static void Red(Game game, Player friend, Player it, string file)
    {
        friend.grasp.gameObject.SetActive(true); it.grasp.gameObject.SetActive(false); friend.grasp.Step(0, 0, -1, false, 0); Mood.Dread = friend.mimic.Hunt;
        for (int i = 0; i < 40; i++) game.camcorder.Step(0.02f, false, false, friend.mimic.Hunt);
        Shoot(game, friend, file, it.loco.Head);
        Mood.Dread = 0; friend.grasp.gameObject.SetActive(false); it.grasp.gameObject.SetActive(true);
    }

    static void Shoot(Game game, Player p, string file, Vector3? at = null)
    {
        Vector3 eye = p.loco.Head; var look = at == null ? p.loco.turn * p.head * G.Turn(G.Right, -0.25f) : Quaternion.LookRotation(-(at.Value - eye).normalized, Vector3.up);
        G.Place(game.cam.transform, eye, look); game.cam.fieldOfView = 90; game.mood.Step(5, eye, look * G.Forward); bool shown = p.grasp.gameObject.activeSelf; if (!shown) game.grasp.gameObject.SetActive(false);
        var before = UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(x => (x, x.gameObject.activeSelf)).ToArray();
        bool own = p.ape.gameObject.activeSelf; foreach (var x in UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name.StartsWith("Player monkey")) x.gameObject.SetActive(x == p.ape && own);
        // everybody sees only their own others
        foreach (var x in UnityEngine.Object.FindObjectsByType<Ape>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.remote) x.gameObject.SetActive(p.net.peers.Values.Any(q => p.others.Find(q) == x && !p.others.Hidden(q)));
        Checks.Shoot(game.cam, file, 1100, 1000); game.grasp.gameObject.SetActive(true); foreach (var (x, on) in before) x.gameObject.SetActive(on);
    }
}
