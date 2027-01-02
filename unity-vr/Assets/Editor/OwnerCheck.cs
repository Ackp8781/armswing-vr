using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unity.Networking.Transport;
using UnityEditor.SceneManagement;
using UnityEngine;

// The owner's menu without a headset. Run: powers, orders over a real connection on this computer, pictures into SHOT_DIR.
// The proof that somebody is the owner needs the real services: OnlineCheck.RunOwner.
public static class OwnerCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    static readonly bool[] none = new bool[2];
    static readonly Quaternion[] ahead = { Quaternion.identity, Quaternion.identity };

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = "";
        string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        var online = game.online; var loco = game.loco; var others = new Others(game.otherApe);
        var mimic = new Mimic(online.net, new Talk(() => null), loco, game.playerApe, others, game.burst, game.grasp, 1);
        game.menu.Begin(online); var it = game.owner; it.Begin(online, loco, mimic); loco.Teleport(V(0, 0, 3)); loco.headLocal = V(0, 1.6, 0);
        var hands = new Vector3?[] { V(-0.2, 1.15, -0.4), V(0.3, 1.0, -0.3) };
        void Step(bool y = false, bool[] grips = null) => it.Step(Dt, hands, ahead, y, grips ?? none);

        // who gets it
        online.signedIn = true; online.myUser = "somebody"; Step(true); Step(); Say($"somebody else presses Y: nothing opens {!it.Open}");
        it.fly = it.ghost = true; Step(); Say($"and has no powers {!it.fly && !it.ghost}");
        online.isOwner = true; online.myUser = Online.OwnerUser; Step(true); Step(true); Step(); Say($"the owner presses Y: opens {it.Open}"); Step(true); Step(); Say($"again: closes {!it.Open}"); Step(true); Step();

        // the same from the big menu, and what it says while it is not sure
        var big = game.menu; big.openOwner = it.Toggle; it.Toggle(); big.Toggle(loco, Quaternion.identity); online.busy = false; online.notice = ""; for (int i = 0; i < 12; i++) big.Step(loco, new Vector3?[2], ahead, none, 0.35f);
        void Big(string name) { big.Redraw(); G.Place(game.cam.transform, loco.Head, Quaternion.identity); game.cam.fieldOfView = 80; game.mood.Step(5, loco.Head, G.Forward); Checks.Shoot(game.cam, dir + "/big_" + name + ".png", 1100, 900); }
        Big("owner"); online.isOwner = false; Big("asking"); Say($"no button while it is not sure {!big.Press("OWNER MENU")}"); online.myUser = "somebody"; Big("other"); online.myUser = Online.OwnerUser; online.isOwner = true; big.Redraw(); Say($"button opens it {big.Press("OWNER MENU") && it.Open && !big.Open}");

        // the finger presses what it goes through, once
        for (int i = 0; i < 40; i++) Step();
        void Finger(string text, float depth) { Vector3 to = it.Place(text) + it.transform.forward * depth; hands[1] = Quaternion.Inverse(loco.turn) * (G.U(to) - loco.origin) - G.Forward * 0.11f; }
        for (int i = 0; i < 40; i++) { Finger("SPEED", -0.05f + i * 0.002f); Step(); } Say($"finger through SPEED: on {it.fast}, only that {!it.fly && !it.light}");
        for (int i = 0; i < 40; i++) { Finger("SPEED", 0.02f); Step(); } Say($"stays on while the finger is in it {it.fast}");
        for (int i = 0; i < 80; i++) { Finger("SPEED", 0.02f - i * 0.002f); Step(); } Say($"and on the way back {it.fast}");
        for (int i = 0; i < 80; i++) { Finger("SPEED", 0.1f - i * 0.002f); Step(); } Say($"from behind nothing happens {it.fast}");

        // powers
        it.Press("SPEED"); Step(); float Throw() { loco.Teleport(V(0, 0, 3)); for (int f = 0; f < 60; f++) loco.Step(Dt, new Vector3?[] { V(-0.25, 0.85, -0.2), V(0.25, 0.85, -0.2) }); float top = 0; for (int f = 0; f < 150; f++) { float h = 0.85f - 0.5f * G.Smooth(0, 10, f); if (f > 12) h = 1.2f; loco.Step(Dt, new Vector3?[] { V(-0.25, h, -0.2), V(0.25, h, -0.2) }); top = Mathf.Max(top, loco.Head.y); } return top; }
        float plain = Throw(); it.Press("SPEED"); Step(); float fast = Throw(); it.Press("LOW GRAVITY"); Step(); float both = Throw(); it.Press("SPEED"); it.Press("LOW GRAVITY"); Step(); Say($"jump: head at {plain:F1} m, with speed {fast:F1} m, with low gravity too {both:F1} m; afterwards {Throw():F1} m");
        void Fly(Vector2 stick, Quaternion view, float seconds) { for (float s = 0; s < seconds; s += Dt) loco.Glide(Dt, it.Push(view, stick), it.ghost); }
        it.Press("FLY"); Step(); loco.Teleport(V(0, 0, 3)); Fly(new Vector2(0, 1), G.Turn(G.Right, 0.6f), 2); Vector3 up = loco.Head; Fly(Vector2.zero, Quaternion.identity, 3); Say($"flying: up to {up.y:F1} m in 2 s, stays there {Mathf.Abs(loco.Head.y - up.y) < 1.5f}");
        Fly(new Vector2(0, 1), G.Turn(G.Right, 1.5f), 12); Say($"never higher than {loco.Head.y:F1} m"); Fly(new Vector2(0, 1), Quaternion.identity, 20); Say($"stops at the fence {Mathf.Abs(loco.Head.z) <= Locomotion.Edge + 0.01f} ({loco.Head})");
        // a wall between two places: the first solid thing in one of 36 directions
        Vector3 from = V(0, 1.2, 0), way = G.Forward; for (int i = 0; i < 36; i++) { Vector3 d = G.Turn(G.Up, i * 0.1745f) * G.Forward; if (World.Sweep(from, from + d * 9, 0.25f, out var h) && Mathf.Abs(h.n.y) < 0.2f && Vector3.Dot(h.n, d) < -0.9f) { way = d; break; } }
        float Along(bool ghost) { it.ghost = ghost; loco.Teleport(from - loco.headLocal); for (float s = 0; s < 2.5f; s += Dt) loco.Glide(Dt, way * 7, ghost); return Vector3.Dot(loco.Head - from, way); }
        float wall = Along(false), through = Along(true); Say($"through a wall: {wall:F1} m without NO WALLS, {through:F1} m with it"); it.ghost = false;
        for (int i = 0; i < 200; i++) loco.Glide(Dt, V(0, -7, 0), true); Say($"never into the ground: head at {loco.Head.y:F2} m"); it.Press("FLY");
        // platforms: hang in the air on one hand
        it.Press("PLATFORMS"); loco.Teleport(V(0, 4, 3)); hands[0] = V(-0.2, 0.9, -0.3); hands[1] = null; var grip = new[] { true, false }; Step(false, grip);
        for (int i = 0; i < 144; i++) { Step(false, grip); loco.Step(Dt, new[] { hands[0], null }); } float hung = loco.Head.y; for (int i = 0; i < 72; i++) { Step(); loco.Step(Dt, new[] { hands[0], null }); } Say($"platform holds you at {hung:F1} m, let go: {loco.Head.y:F1} m"); it.Press("PLATFORMS"); Step();
        it.Press("NO MIMIC"); Step(); Say($"no mimic {mimic.immune}"); it.Press("NO MIMIC"); Step();

        Orders(game, online, loco, others, it, dir, hands, Step);
        Say("owner check done");
    }

    static void Orders(Game game, Online online, Locomotion loco, Others others, Owner it, string dir, Vector3?[] hands, Action<bool, bool[]> step)
    {
        // the owner is a guest in somebody else's server, with two others
        var host = new Net { myName = "Host", myPlayerId = "h" }; var me = online.net; me.myName = "Boss"; me.myPlayerId = "o"; var c = new Net { myName = "Sleepy Monkey", myPlayerId = "c" };
        host.Open(new NetworkSettings(), true, NetworkEndpoint.LoopbackIpv4, default); var at = NetworkEndpoint.LoopbackIpv4.WithPort(host.Port); online.code = "K7QX2B";
        me.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, at);
        string gotHost = "", gotC = "", kicked = "", taken = ""; int claims = 0; bool lost = false;
        host.Ordered += (w, v) => gotHost += $" {w}:{v.x:F0}"; host.Kicked += id => kicked = id; host.TakenOver += m => taken += " host " + m; host.Claimed += _ => claims++;
        c.Ordered += (w, v) => gotC += $" {w}:{v.x:F0}"; c.TakenOver += m => taken += " c " + m; c.Lost += () => lost = true;
        Stance Stand(Vector3 p) => new Stance { neck = new Pose3(p, Quaternion.identity), left = new Pose3(p + V(-0.3, -0.4, 0.2), Quaternion.identity), right = new Pose3(p + V(0.3, -0.4, 0.2), Quaternion.identity), head = Quaternion.identity };
        Vector3 mine = V(0, 1, 3);
        void Play(float s) { for (float t = 0; t < s; t += Dt) { host.Step(Dt, Stand(V(2.2, 0.9, -1.5))); me.Step(Dt, Stand(mine)); c.Step(Dt, Stand(V(-1.6, 0.9, -1))); others.Step(me, loco.Head); System.Threading.Thread.Sleep(2); } }
        Play(0.8f); c.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, at); Play(0.8f);
        byte cn = c.MyNumber;
        // not proved yet, and somebody who pretends
        me.GiveOrder(Net.Freeze, cn, Vector3.right); c.GiveOrder(Net.Kick, me.MyNumber, Vector3.zero); for (int i = 0; i < 9; i++) c.SendClaim(); Play(0.5f);
        Say($"orders without proof do nothing: {gotC == "" && gotHost == "" && kicked == ""}; nine claims of one player are looked at {claims} times");
        Say($"no title without proof: {host.RankOf(me.MyNumber) == 0 && c.RankOf(me.MyNumber) == 0}");
        host.Trust(me.MyNumber); Play(0.3f); Say($"the title: host {host.RankOf(me.MyNumber)}, other {c.RankOf(me.MyNumber)}, the owner {me.RankOf(me.MyNumber)} (want 4 each)");
        {
            var view = new Others(game.otherApe); loco.Teleport(V(-0.3, -0.6, 1)); view.Step(c, V(-0.3, 1, 0.9)); view.Step(c, V(-0.3, 1, 0.9)); foreach (var a in others.Bodies) a.gameObject.SetActive(false);
            string Above(byte n) => string.Join("/", view.Find(c.peers[n]).GetComponentsInChildren<TextMesh>().Select(x => x.text)); Say($"above the owner {Above(me.MyNumber)}, above the host {Above(0)}");
            game.cam.fieldOfView = 60; G.Place(game.cam.transform, V(-0.3, 1.2, 0.3), Quaternion.LookRotation(-V(0.3, 0, 2.7).normalized, Vector3.up)); game.mood.Step(5, V(-0.3, 1.2, 0.3), V(0.1, 0, 1)); game.playerApe.gameObject.SetActive(false); Checks.Shoot(game.cam, dir + "/owner_title.png", 1100, 1000); game.playerApe.gameObject.SetActive(true);
            foreach (var a in others.Bodies) a.gameObject.SetActive(true); foreach (var a in view.Bodies.ToList()) UnityEngine.Object.DestroyImmediate(a.gameObject);
        } Say($"after the proof the server obeys {me.Obeyed}, and nobody else {!c.Obeyed}"); c.GiveOrder(Net.Kick, me.MyNumber, Vector3.zero); Play(0.3f); Say($"the other one still cannot order anything {kicked == ""}");

        // pictures, and the buttons do what they say
        loco.headLocal = V(0, 1.6, 0); loco.turn = Quaternion.identity; loco.Teleport(V(0, -0.4, 3)); hands[0] = V(-0.12, 1.22, -0.42); hands[1] = V(0.02, 1.36, -0.26);
        void Shot(string name) { step(false, null); for (int i = 0; i < 60; i++) step(false, null); game.cam.fieldOfView = 70; G.Place(game.cam.transform, loco.Head, G.Turn(G.Right, -0.12f)); game.mood.Step(5, loco.Head, G.Forward); Game.PoseAvatar(game.playerApe, loco, Quaternion.identity, hands, ahead, 1); Checks.Shoot(game.cam, dir + "/owner_" + name + ".png", 1100, 1000); }
        if (!it.Open) step(true, null); it.Press("ME"); it.Press("FLY"); Shot("me"); it.Press("FLY");
        online.players.Add(new Online.Player { id = "c", name = "Sleepy Monkey", user = "sleepy7" });
        Say($"players page {it.Press("PLAYERS")}"); Shot("players");
        var pick = me.peers.Keys.OrderBy(k => k).ToList(); it.Press("PICK"); Shot("host"); Say($"the host cannot be kicked {!it.Press("KICK")}"); it.Press("FREEZE"); it.Press("MIMIC"); Play(0.4f); it.Press("BACK");
        me.TakenOver += m => taken += " me " + m; it.Press("MIMIC ME"); Shot("mimic"); foreach (var b in new[] { "BE THE MIMIC", "LET IT TAKE ME", "SCREAM", "MONSTER" }) { it.Press("MIMIC ME"); it.Press(b); Play(0.2f); } c.GiveOrder(Net.Be, c.MyNumber, Vector3.zero); me.GiveOrder(Net.Be, cn, Vector3.zero); Play(0.3f);
        { Vector3 was = loco.Head - loco.turn * loco.headLocal; it.level = () => { if (Tunnels.In(loco.Head)) game.Rise(); else game.Descend(7); }; it.Press("WORLD"); Shot("world"); bool down = it.Press("LEVEL 2"); step(false, null); Say($"LEVEL 2 takes you down: {down && Tunnels.Inside(loco.Head) && Tunnels.There(loco.Head)}"); Shot("world_below");
            { int poured = 0; Vector3 where = default; host.Poured += v => { poured++; where = v; }; bool without = !it.Press("GOO"); it.goo = game.goo; it.Press("WORLD"); step(false, null); Shot("world_goo"); bool pressed = it.Press("GOO"); Play(0.3f); Say($"GOO: no key without it {without}, pressed {pressed}, the host pours it {poured} times (want 1), {Vector3.Distance(where, loco.Head):F1} m from you"); it.goo = null; step(false, null); }
            bool up = it.Press("LEVEL 1"); step(false, null); Say($"LEVEL 1 brings you back: {up && !Tunnels.In(loco.Head)}, dark for a moment {game.grasp.Shut > 0.5f}"); game.grasp.Shut = 0; loco.Teleport(was); step(false, null); } it.Press("DAY"); it.Press("BRING ALL"); it.Press("FREEZE ALL"); Play(0.5f);
        Say($"host got{gotHost} |{taken}; the other got{gotC} (1 bring, 2 freeze, 6 time; me 4, 0, 3, 2 are the wishes for yourself, and nobody else may have a 4)");
        // somebody who comes later has the same time
        var late = new Net { myName = "Late", myPlayerId = "l" }; string gotLate = ""; late.Ordered += (w, v) => gotLate += $" {w}:{v.x:F0}"; late.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, at);
        void With(float s) { for (float t = 0; t < s; t += Dt) { late.Step(Dt, Stand(V(4, 1, 4))); Play(Dt * 0.5f); } } With(0.8f); Say($"somebody who comes later got{gotLate}, and sees the rank {late.RankOf(me.MyNumber)} (want 4)");
        // invisible
        int seen = c.peers.Values.Count(p => p.Read(c.Clock, out var s) && s.neck.p.y > -20); mine = Owner.Nowhere; var eyes = new Others(game.otherApe); Play(0.6f); eyes.Step(c, V(0, 1, 0)); var own = c.peers[me.MyNumber]; Say($"invisible: {seen} seen before, now hidden {eyes.Hidden(own)}, body off {!eyes.Find(own).gameObject.activeSelf}"); mine = V(0, 1, 3); Play(0.6f); eyes.Step(c, V(0, 1, 0)); Say($"and back {!eyes.Hidden(own) && eyes.Find(own).gameObject.activeSelf}");
        // kick
        gotC = ""; me.GiveOrder(Net.Ban, cn, Vector3.zero); Play(0.5f); Say($"ban: told first{gotC}, still connected {!lost}"); Play(1.2f); Say($"then closed {lost}, id for the service {kicked}"); lost = false; c.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, at); Play(1.5f); Say($"and cannot come back {!c.Ready}");
        gotHost = gotLate = ""; me.Close(); With(1); Say($"the owner leaves: everybody can move again, host{gotHost}, other{gotLate}; title gone {host.RankOf(1) == 0 && late.RankOf(1) == 0}"); host.myRank = Ranks.Owner; With(0.5f); Say($"the owner is the host: rank {late.RankOf(0)} (want 4)"); late.Close(); c.Close(); host.Close(); online.net.Close();
        Rank(game, online, loco, it, dir, hands, step);
    }

    // Everybody with every rank tries everything on everybody, in one server.
    static void Rank(Game game, Online online, Locomotion loco, Owner it, string dir, Vector3?[] hands, Action<bool, bool[]> step)
    {
        Say($"the saved list: {Ranks.Write(Ranks.Read("a:3 b:2 c:4 d:0 e:9 :2 f f:1 b:1"))} (want a:3 b:1 f:1)");
        string[] ids = { "h", "own", "adm", "ad2", "mod", "mo2", "cre", "non" }; byte[] rank = { 0, 4, 3, 3, 2, 2, 1, 0 };
        var all = new Net[8]; var got = new string[8]; Peer[] who = null; string kicked = "";
        Stance Stand(Vector3 p) => new Stance { neck = new Pose3(p, Quaternion.identity), left = new Pose3(p + V(-0.3, -0.4, 0.2), Quaternion.identity), right = new Pose3(p + V(0.3, -0.4, 0.2), Quaternion.identity), head = Quaternion.identity };
        void Play(float s) { for (float t = 0; t < s; t += Dt) { for (int i = 0; i < 8; i++) all[i]?.Step(Dt, Stand(V(-2.8 + 0.8 * i, 1, -1.5 - i % 2))); System.Threading.Thread.Sleep(2); } }
        for (int i = 0; i < 8; i++)
        {
            int me = i; var n = all[i] = i == 2 ? online.net : new Net(); n.myName = ids[i]; n.myPlayerId = ids[i]; n.Ordered += (w, v) => got[me] += w + " "; n.TakenOver += m => got[me] += (m == 0 ? 3 : m == 2 ? 4 : m == 3 ? 7 : 8) + " ";
            n.Open(new NetworkSettings(), i == 0, NetworkEndpoint.LoopbackIpv4, i == 0 ? default : NetworkEndpoint.LoopbackIpv4.WithPort(all[0].Port)); Play(0.4f);
        }
        all[0].Kicked += id => kicked += id + " "; for (byte i = 1; i < 8; i++) if (rank[i] > 0) all[0].Trust(all[i].MyNumber, rank[i]); Play(0.5f);
        Say($"everybody knows the ranks {all.All(n => Enumerable.Range(0, 8).All(i => n.RankOf(all[i].MyNumber) == rank[i]))}, each knows their own {Enumerable.Range(1, 7).All(i => all[i].Given == rank[i])}");
        int wrong = 0, tried = 0;
        foreach (byte what in new[] { Net.Bring, Net.Freeze, Net.Mimic, Net.Monster, Net.Yell, Net.Be, Net.Hour, Net.Rerank }) for (int a = 1; a < 8; a++) for (int b = 0; b < 8; b++)
        {
            if (what == Net.Rerank && a == 1 || a == b) continue;
            Array.Clear(got, 0, 8); all[a].GiveOrder(what, all[b].MyNumber, V(what == Net.Freeze ? 0 : 1, 1, 1)); Play(0.06f); tried++;
            bool may = Ranks.May(rank[a], what) && what != Net.Be && (what == Net.Hour || rank[b] < rank[a]), did = (got[b] ?? "").Contains(what.ToString());
            if (may != did) { wrong++; Say($"WRONG: {ids[a]} orders {what} from {ids[b]}: {did}"); }
        }
        Say($"{tried} orders, {wrong} wrong (want 0)");
        for (int a = 2; a < 8; a++) for (int b = 0; b < 8; b++) if (rank[b] >= rank[a] || rank[a] < 2) { all[a].GiveOrder(Net.Kick, all[b].MyNumber, Vector3.zero); all[a].GiveOrder(Net.Ban, all[b].MyNumber, Vector3.zero); } Play(1.5f);
        all[4].GiveOrder(Net.Ban, all[7].MyNumber, Vector3.zero); Play(1.5f); Say($"nobody was thrown out by an equal or a lower rank, and a moderator cannot ban {kicked == "" && all[0].peers.Count == 7}");

        // what the admin sees
        online.isOwner = false; online.given = Ranks.Admin; online.signedIn = true; online.code = "K7QX2B"; online.ranked = Ranks.Read("adm:3 ad2:3 mod:2 mo2:2 cre:1"); var view = new Others(game.otherApe); loco.headLocal = V(0, 1.6, 0); loco.turn = Quaternion.identity; loco.Teleport(V(0, -0.5, 1.6)); hands[0] = V(-0.12, 1.22, -0.42); hands[1] = V(0.3, 1.0, -0.2); step(false, null);
        void Shot(string name) { for (int i = 0; i < 60; i++) { step(false, null); view.Step(online.net, loco.Head); } game.cam.fieldOfView = 70; G.Place(game.cam.transform, loco.Head, G.Turn(G.Right, -0.12f)); game.mood.Step(5, loco.Head, G.Forward); Checks.Shoot(game.cam, dir + "/rank_" + name + ".png", 1100, 1000); }
        if (it.Open) step(true, null); step(false, null); Shot("titles"); step(true, null); step(false, null); Say($"the menu opens for an admin {it.Open}"); Shot("admin_me"); it.Press("PLAYERS"); Shot("players");
        it.Press("PLAYERS"); it.Press("PICK"); Say($"no ranks page {!it.Press("RANKS")}, no dummies {!it.Press("DUMMIES")}");
        typeof(Owner).GetField("chosen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(it, all[1].MyNumber); Shot("admin_owner"); typeof(Owner).GetField("stale", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(it, true); Say($"an admin cannot kick or ban the owner {!it.Press("KICK") && !it.Press("BAN")}");
        typeof(Owner).GetField("chosen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(it, all[5].MyNumber); typeof(Owner).GetField("stale", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(it, true); Shot("admin_mod");
        online.given = Ranks.Moderator; step(false, null); Shot("mod_me"); online.given = Ranks.Creator; step(false, null); Shot("creator_me"); Say($"a creator cannot kick {it.Press("PLAYERS") && it.Press("PICK") && !it.Press("KICK") && !it.Press("FREEZE")}"); it.Press("WORLD"); Shot("creator_world");
        it.fly = it.names = true; online.given = 0; step(false, null); Say($"rank taken away: menu closed {!it.Open}, no powers {!it.fly && !it.names}");
        online.isOwner = true; online.net.myPlayerId = "adm"; step(false, null); step(true, null); step(false, null); it.Press("RANKS"); Shot("ranks"); it.Press("PICK"); Shot("give"); it.Press("PLAYERS"); it.Press("PICK"); Shot("owner_one");

        // throwing out, by those who may; frozen people are free when the one who froze them goes or loses the rank
        Array.Clear(got, 0, 8); all[4].GiveOrder(Net.Freeze, all[7].MyNumber, V(1, 0, 0)); all[3].GiveOrder(Net.Freeze, all[6].MyNumber, V(1, 0, 0)); Play(0.3f); string iced = got[7] + got[6]; all[0].Trust(all[4].MyNumber, 0); Play(0.3f); Say($"frozen {iced}, the moderator loses the rank: {got[7]}, the other stays frozen: {got[6]}"); all[3].Close(); Play(0.5f); Say($"the admin leaves: {got[6]}");
        kicked = ""; byte old = all[5].MyNumber; all[2].GiveOrder(Net.Kick, old, Vector3.zero); Play(1.5f); void Back(int i) { all[i].Close(); all[i].Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, NetworkEndpoint.LoopbackIpv4.WithPort(all[0].Port)); Play(1.2f); }
        Back(5); Say($"kicked {kicked}: can come back {all[5].Ready}, without the rank until it is proved {all[0].RankOf(all[5].MyNumber) == 0}");
        kicked = ""; all[2].GiveOrder(Net.Ban, all[5].MyNumber, Vector3.zero); Play(1.5f); Back(5); Say($"banned {kicked}: cannot come back {!all[5].Ready}"); foreach (var n in all) n.Close();
        foreach (var a in view.Bodies.ToList()) UnityEngine.Object.DestroyImmediate(a.gameObject);
    }
}
