using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

// Plays with several pretend headsets on this computer, without the internet, and takes pictures of the menu.
public static class NetCheck
{
    const float Dt = 1 / 72f;
    static void Say(string s) => Debug.Log("[check] " + s);

    static Stance Dance(int who, float t)
    {
        Quaternion Q(float a, float b, float c) => Quaternion.Euler(60 * Mathf.Sin(t * 1.3f + a + who), 90 * Mathf.Sin(t * 0.7f + b + who), 50 * Mathf.Sin(t + c));
        var at = new Vector3(who * 1.2f - 2, 0.8f + 0.1f * Mathf.Sin(t * 2), 2 + Mathf.Sin(t + who));
        return new Stance { neck = new Pose3(at, Quaternion.Euler(20, 180 + 20 * Mathf.Sin(t), 0)), head = Q(0, 1, 2),
            left = new Pose3(at + new Vector3(-0.3f, -0.3f, -0.4f + 0.2f * Mathf.Sin(t * 3)), Q(1, 2, 3)), right = new Pose3(at + new Vector3(0.3f, -0.2f, -0.4f), Q(2, 3, 4)) };
    }

    static float Off(Stance a, Stance b) => Mathf.Max(Vector3.Distance(a.neck.p, b.neck.p), Vector3.Distance(a.left.p, b.left.p), Vector3.Distance(a.right.p, b.right.p));
    static float Turned(Stance a, Stance b) => Mathf.Max(Quaternion.Angle(a.left.q, b.left.q), Quaternion.Angle(a.right.q, b.right.q), Quaternion.Angle(a.head, b.head), Quaternion.Angle(a.neck.q, b.neck.q));

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath);
        Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>();
        for (int i = 0; i < Net.MaxPlayers; i++) if (!World.Clear(Game.StartSpot(i) + new Vector3(0, 1.0f, 0), 0.5f)) Debug.LogError("[check] error: start spot " + i + " is not clear");
        Players(game);
        Pictures(game);
        Say("net done");
    }

    static void Players(Game game)
    {
        var nets = Enumerable.Range(0, Net.MaxPlayers + 1).Select(i => new Net { myName = "Monkey" + i + "#000" + i, myPlayerId = "id" + i }).ToArray();
        nets[0].Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default);
        var server = NetworkEndpoint.LoopbackIpv4.WithPort(nets[0].Port);
        for (int i = 1; i < Net.MaxPlayers; i++) nets[i].Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, server);
        float t = 0;
        void Play(float seconds, Action each = null)
        {
            for (float end = t + seconds; t < end; t += Dt)
            {
                for (int i = 0; i < nets.Length; i++) nets[i].Step(Dt, Dance(i, t));
                each?.Invoke();
                System.Threading.Thread.Sleep(3); // the connections use real time
            }
        }
        Play(3);
        Say($"8 players: everyone sees {string.Join(" ", nets.Take(8).Select(n => n.peers.Count))} others (want 7 each), names right {nets.Take(8).All(n => n.peers.Values.All(p => p.name == "Monkey" + p.playerId.Substring(2) + "#000" + p.playerId.Substring(2)))}");
        float far = 0, turned = 0; int seen = 0;
        var others = new Others(game.otherApe);
        float skin = 0;
        Play(4, () =>
        {
            foreach (var n in nets.Take(8)) foreach (var p in n.peers.Values)
            {
                if (!p.Read(n.Clock, out var s)) { Debug.LogError("[check] error: a player has no stance"); continue; }
                int who = int.Parse(p.playerId.Substring(2));
                // compared with where that player really was during the last quarter of a second
                float bestP = 9, bestQ = 999;
                for (float back = 0.05f; back < 0.25f; back += 0.01f) { var real = Dance(who, t - back); if (Off(s, real) < bestP) { bestP = Off(s, real); bestQ = Turned(s, real); } }
                far = Mathf.Max(far, bestP); turned = Mathf.Max(turned, bestQ); seen++;
            }
            others.Step(nets[1], Vector3.zero);
            foreach (var p in nets[1].peers.Values)
            {
                p.Read(nets[1].Clock, out var s);
                skin = Mathf.Max(skin, Quaternion.Angle(others.Find(p).hands[0].rotation, G.U(s.left.q)), Quaternion.Angle(others.Find(p).hands[1].rotation, G.U(s.right.q)));
            }
        });
        Say($"{seen} stances: at most {far * 100:F1} cm and {turned:F1} degrees from the real player; shown hands {skin:F2} degrees from what arrived; {others.Count} monkeys drawn (want 7)");

        nets[8].Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, server);
        Play(1.5f);
        Say($"ninth player: got in {nets[8].Ready} (want False)");
        nets[3].Close(); Play(1);
        Say($"after one left: {string.Join(" ", new[] { 0, 1, 2, 4, 5, 6, 7 }.Select(i => nets[i].peers.Count))} others (want 6 each)");
        nets[8].Close(); nets[8].Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, server); Play(1.5f);
        Say($"a new player takes the free place: {nets[8].Ready} as number {nets[8].MyNumber} (want 3)");
        others.Step(nets[1], Vector3.zero);
        Say($"monkeys drawn after that: {others.Count} (want 7)");

        // nonsense from a hostile player must not break the host
        var bad = NetworkDriver.Create(); nets[7].Close(); Play(0.5f);
        var sure = bad.CreatePipeline(typeof(ReliableSequencedPipelineStage)); var fast = bad.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
        bad.Bind(NetworkEndpoint.LoopbackIpv4); var link = bad.Connect(server);
        var r = new Random(1); int sent = 0;
        Play(3, () =>
        {
            bad.ScheduleUpdate().Complete();
            while (bad.PopEvent(out _, out _) != NetworkEvent.Type.Empty) { }
            if (bad.GetConnectionState(link) != NetworkConnection.State.Connected) return;
            if (bad.BeginSend(sent % 5 == 0 ? sure : fast, link, out var w) != 0) return;
            for (int k = r.Next(1, 120); k > 0; k--) w.WriteByte((byte)(k % 9 == 0 ? r.Next(6) : r.Next(256)));
            bad.EndSend(w); sent++; bad.ScheduleFlushSend().Complete();
        });
        bad.Dispose();
        Say($"{sent} nonsense messages: host still running {nets[0].Running}, first player still sees {nets[1].peers.Count} others");
        int lost = 0;
        foreach (int i in new[] { 1, 2, 4, 5, 6, 8 }) nets[i].Lost += () => lost++;
        nets[0].Close(); Play(1);
        Say($"host left: {lost} of 6 players were told, still running {nets.Count(n => n.Running)} (want 0)");
        others.Step(nets[1], Vector3.zero);
        Say($"monkeys left standing: {others.Count} (want 0)");
        foreach (var n in nets) n.Close();
    }

    // Only the menu, after building everything again. Start it with -quit.
    public static void MenuOnly()
    {
        SceneMaker.Make(); EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        Pictures(UnityEngine.Object.FindAnyObjectByType<Game>());
    }

    static void Pictures(Game game)
    {
        string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";
        Directory.CreateDirectory(dir);
        var online = new Online(); var menu = game.menu; var loco = new Locomotion(); loco.Teleport(new Vector3(0, -0.6f, 1));
        menu.Begin(online);
        game.updateLabel.text = ""; game.playerApe.gameObject.SetActive(false);
        var cam = game.cam; cam.fieldOfView = 80;
        G.Place(cam.transform, loco.Head, Quaternion.identity);
        game.mood.Step(4, loco.Head, G.Forward);
        var hands = new Vector3?[] { null, new Vector3(0.25f, 1.2f, -0.2f) };
        var turns = new[] { Quaternion.identity, Quaternion.identity };
        void Shot(string name)
        {
            menu.Redraw();
            menu.Step(loco, hands, turns, new[] { false, false });
            Checks.Shoot(cam, dir + "/menu_" + name + ".png");
        }
        menu.Toggle(loco, Quaternion.identity);
        for (int i = 0; i < 6; i++) { menu.Step(loco, hands, turns, new[] { false, false }, i == 0 ? 0.25f : 0.35f); Checks.Shoot(cam, dir + "/menu_open" + i + ".png"); }
        Shot("off");
        online.signedIn = online.friendsReady = online.needsName = true; online.notice = "";
        // the first start: a name, then a username
        void Keys(string keys) { foreach (char c in keys) if (!menu.Press(c == ' ' ? "SPACE" : c.ToString())) Debug.LogError("[check] error: no key " + c); }
        menu.Redraw(); Say($"first start: name page {menu.Tab == "me"}, no way on without a name {!menu.Press("NEXT")}, no other pages {!menu.Press("SERVERS") && !menu.Press("CLOSE")}"); Shot("me_empty");
        Keys("Big Monkey"); Shot("me"); Say($"next: {menu.Press("NEXT")}, username page {menu.Tab == "user"}"); Keys("bi");
        Say($"too short a username is refused {!menu.Press("DONE")}"); Keys("g_monkey7"); online.notice = "@big_monkey7 is taken. Try another one."; Shot("user");
        menu.Press("BACK"); Say($"back to the name {menu.Tab == "me" && menu.Press("NEXT")}");
        online.needsName = false; online.notice = ""; menu.Redraw(); Say($"afterwards the servers {menu.Tab == "servers"}");
        online.myName = "Big Monkey"; online.myUser = "big_monkey7"; Shot("empty");
        for (int i = 0; i < 12; i++) online.servers.Add(new Online.Server { id = "s" + i, name = i == 1 ? "HonorableCasualFlamingoOfTheNight's playground" : "SleepyMonkey's playground", code = "K7QX2" + (char)('A' + i), players = i % 7 + 1, max = 8 });
        online.notice = "Friend request sent to SleepyMonkey."; Shot("servers");
        // aim at the first JOIN button and pull the trigger
        Vector3 target = G.U(menu.transform.TransformPoint(new Vector3(120 - 13.5f - 60, 46 - 39.8f, 0) * Menu.Scale)), from = loco.ToWorld(hands[1].Value);
        turns[1] = G.U(Quaternion.LookRotation(G.U(target - from))); Shot("aim");
        menu.Step(loco, hands, turns, new[] { false, true });
        Say($"trigger on JOIN starts joining: {online.notice.StartsWith("No connection") || online.busy || online.notice.StartsWith("Joining")} ({online.notice})");
        online.busy = false; online.notice = "";
        Say($"code page opens: {menu.Press("TYPE A CODE")}"); foreach (char c in "K7QX2B") if (!menu.Press(c.ToString())) Debug.LogError("[check] error: no key " + c);
        Shot("code");
        menu.Press("BACK");
        online.friends = new List<Online.Friend> { new() { id = "a", name = "Sneaky Banana", user = "banana22", bond = Online.Bond.AsksYou }, new() { id = "b", name = "WWWWWWWWWWWWWWWW", user = "wwwwwwwwwwwwwwww", online = true, code = "K7QX2B" }, new() { id = "c", name = "Big Monkey", user = "grumpy.potato", online = true, code = "" },
            new() { id = "d", name = "QuietLemur#5150", code = "" }, new() { id = "e", name = "TinyGorilla#9001", bond = Online.Bond.YouAsked } };
        menu.Press("FRIENDS (1)"); Shot("friends");
        menu.Press("UNFRIEND"); Shot("sure");
        menu.Press("ADD BY USERNAME"); foreach (string k in new[] { "s", "n", "e", "a", "k", "y", "_", "1" }) if (!menu.Press(k)) Debug.LogError("[check] error: no key " + k);
        Shot("name");
        menu.Press("SERVERS"); online.code = "K7QX2B"; online.isPublic = true;
        for (int i = 0; i < 8; i++) online.players.Add(new Online.Player { id = "p" + i, name = i == 0 ? online.myName : "Sleepy Monkey", user = "sleepy" + i, me = i == 0, host = i == 1, friend = i == 2 });
        Shot("inside");
        // three other players, seen from inside the server
        menu.Press("CLOSE"); 
        var net = new Net(); var others = new Others(game.otherApe);
        for (byte i = 1; i < 4; i++)
        {
            var p = new Peer { name = "SleepyMonkey" + i + "#1234" }; var s = Dance(i, i * 1.7f);
            Vector3 move = new Vector3((i - 2) * 1.1f, 0.75f, -1.6f) - s.neck.p; s.neck.p += move; s.left.p += move; s.right.p += move;
            s.neck.q = Quaternion.Euler(15, 0, 0); s.head = Quaternion.identity;
            p.Add(0, 0, s); net.peers[i] = p;
        }
        others.Step(net, loco.Head);
        Checks.Shoot(cam, dir + "/menu_others.png");
        Say("menu pictures done");
    }
}
