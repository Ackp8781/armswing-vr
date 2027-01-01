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

        Say($"greets once {it.Greet() && !it.Greet()}");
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
        host.Trust(me.MyNumber); Play(0.3f); Say($"after the proof the server obeys {me.Obeyed}, and nobody else {!c.Obeyed}"); c.GiveOrder(Net.Kick, me.MyNumber, Vector3.zero); Play(0.3f); Say($"the other one still cannot order anything {kicked == ""}");

        // pictures, and the buttons do what they say
        loco.headLocal = V(0, 1.6, 0); loco.turn = Quaternion.identity; loco.Teleport(V(0, -0.4, 3)); hands[0] = V(-0.12, 1.22, -0.42); hands[1] = V(0.02, 1.36, -0.26);
        void Shot(string name) { step(false, null); for (int i = 0; i < 60; i++) step(false, null); game.cam.fieldOfView = 70; G.Place(game.cam.transform, loco.Head, G.Turn(G.Right, -0.12f)); game.mood.Step(5, loco.Head, G.Forward); Game.PoseAvatar(game.playerApe, loco, Quaternion.identity, hands, ahead, 1); Checks.Shoot(game.cam, dir + "/owner_" + name + ".png", 1100, 1000); }
        if (!it.Open) step(true, null); it.Press("ME"); it.Press("FLY"); Shot("me"); it.Press("FLY");
        online.players.Add(new Online.Player { id = "c", name = "Sleepy Monkey", user = "sleepy7" });
        Say($"players page {it.Press("PLAYERS")}"); Shot("players");
        var pick = me.peers.Keys.OrderBy(k => k).ToList(); it.Press("PICK"); Shot("host"); Say($"the host cannot be kicked {!it.Press("KICK")}"); it.Press("FREEZE"); it.Press("MIMIC"); Play(0.4f); it.Press("BACK");
        me.TakenOver += m => taken += " me " + m; it.Press("MIMIC ME"); Shot("mimic"); foreach (var b in new[] { "BE THE MIMIC", "LET IT TAKE ME", "SCREAM", "MONSTER" }) { it.Press("MIMIC ME"); it.Press(b); Play(0.2f); } c.GiveOrder(Net.Be, c.MyNumber, Vector3.zero); me.GiveOrder(Net.Be, cn, Vector3.zero); Play(0.3f);
        it.Press("WORLD"); Shot("world"); it.Press("DAY"); it.Press("BRING ALL"); it.Press("FREEZE ALL"); Play(0.5f);
        Say($"host got{gotHost} |{taken}; the other got{gotC} (1 bring, 2 freeze, 6 time; me 4, 0, 3, 2 are the wishes for yourself, and nobody else may have a 4)");
        // somebody who comes later has the same time
        var late = new Net { myName = "Late", myPlayerId = "l" }; string gotLate = ""; late.Ordered += (w, v) => gotLate += $" {w}:{v.x:F0}"; late.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, at);
        void With(float s) { for (float t = 0; t < s; t += Dt) { late.Step(Dt, Stand(V(4, 1, 4))); Play(Dt * 0.5f); } } With(0.8f); Say($"somebody who comes later got{gotLate}");
        // invisible
        int seen = c.peers.Values.Count(p => p.Read(c.Clock, out var s) && s.neck.p.y > -20); mine = Owner.Nowhere; var eyes = new Others(game.otherApe); Play(0.6f); eyes.Step(c, V(0, 1, 0)); var own = c.peers[me.MyNumber]; Say($"invisible: {seen} seen before, now hidden {eyes.Hidden(own)}, body off {!eyes.Find(own).gameObject.activeSelf}"); mine = V(0, 1, 3); Play(0.6f); eyes.Step(c, V(0, 1, 0)); Say($"and back {!eyes.Hidden(own) && eyes.Find(own).gameObject.activeSelf}");
        // kick
        gotC = ""; me.GiveOrder(Net.Kick, cn, Vector3.zero); Play(0.5f); Say($"kick: told first{gotC}, still connected {!lost}"); Play(1.2f); Say($"then closed {lost}, id for the service {kicked}"); lost = false; c.Open(new NetworkSettings(), false, NetworkEndpoint.LoopbackIpv4, at); Play(1.5f); Say($"and cannot come back {!c.Ready}");
        gotHost = gotLate = ""; me.Close(); With(1); Say($"the owner leaves: everybody can move again, host{gotHost}, other{gotLate}"); late.Close(); c.Close(); host.Close();
    }
}
