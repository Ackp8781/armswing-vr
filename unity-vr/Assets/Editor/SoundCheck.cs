using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor.SceneManagement;
using UnityEngine;

// Plays through the game without a headset and writes down every sound and every shake of the controllers.
public static class SoundCheck
{
    const float Dt = 1f / 72;
    static readonly Dictionary<string, (int count, float loud)> heard = new Dictionary<string, (int, float)>();
    static readonly string[] Lasting = { "wind", "rush", "crickets", "ghost", "hum", "breath", "tape", "static" }; // without play mode these start anew every frame, so they are not counted
    static int left, right; static float strongest, now; static readonly List<float> times = new List<float>();
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    static void Clear() { heard.Clear(); times.Clear(); left = right = 0; strongest = now = 0; }
    static void Tell(string what)
    {
        int most = times.Count == 0 ? 0 : times.Max(t => times.Count(x => x >= t && x < t + 1));
        Say($"{what}: {string.Join(", ", heard.OrderBy(h => h.Key).Select(h => Lasting.Contains(h.Key) ? $"{h.Key} ({h.Value.loud:F2})" : $"{h.Key} x{h.Value.count} ({h.Value.loud:F2})"))}; most in one second {most}; shakes left {left} right {right}, strongest {strongest:F2}");
        Clear();
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); var bank = game.GetComponent<Sounds>(); bank.Learn(); game.updateLabel.text = "";
        // every name in the code is there, and nothing is there for nothing
        var names = new HashSet<string>(); string code = string.Join("\n", Directory.GetFiles("Assets/Scripts", "*.cs").Select(File.ReadAllText));
        foreach (Match m in Regex.Matches(code, @"Sounds\.(Play|Hold)\(([^;]*?);")) foreach (Match n in Regex.Matches(m.Groups[2].Value, "\"([a-z ]+)\"")) names.Add(n.Groups[1].Value);
        foreach (Match m in Regex.Matches(code, "f, \"([a-z]+)\", ")) names.Add(m.Groups[1].Value);
        foreach (var k in new[] { "soft", "wood", "metal", "stone", "grass" }) names.Add(k);
        var have = bank.groups.Select(g => g.name).ToHashSet();
        Say($"sounds: {have.Count} in the game, never used: {string.Join(" ", have.Except(names))}; words in the code that are no sound: {string.Join(" ", names.Except(have))}; early ones missing: {string.Join(" ", Sounds.Early.Except(have))}");
        Say($"empty or not loaded: {string.Join(" ", bank.groups.SelectMany(g => g.clips).Where(c => c == null || c.length < 0.04f).Select(c => c?.name))}; {bank.groups.Sum(g => g.clips.Length)} recordings, {bank.groups.SelectMany(g => g.clips).Sum(c => c.length):F0} s");
        var kinds = game.playground.kinds; Say("the solid shapes are made of: " + string.Join(", ", kinds.GroupBy(k => k).OrderBy(k => k.Key).Select(k => new[] { "soft", "wood", "metal", "stone", "grass" }[k.Key] + " " + k.Count())) + $" triangles, {kinds.Length == game.playground.solid.sharedMesh.triangles.Length / 3}");
        foreach (var (what, at, n) in new[] { ("lawn", V(2, 0.1, 3), Vector3.up), ("fort deck", V(-4.5, 3.5, -22), Vector3.up), ("HELP block", V(-17.55, 9, -20), Vector3.up), ("fence", V(0, 2, 59.9), V(0, 0, -1)), ("slide", V(-4.5, 9, -18), Vector3.up) })
        { float y = World.FloorUnder(at + Vector3.up * 0.2f); Say($"{what}: {World.Surface(n.y > 0 ? new Vector3(at.x, y, at.z) : at, n)}"); }

        foreach (var hill in game.playground.GetComponentsInChildren<MeshCollider>().Where(c => c.name.StartsWith("Map_hill"))) { var top = G.U(hill.bounds.center) + Vector3.up * 9; top.y = World.FloorUnder(top); Say($"{hill.name}, {top.y:F1} m high: {World.Surface(top, Vector3.up)}"); }

        Action<string, Vector3, float> ear = (name, at, loud) => { heard.TryGetValue(name, out var h); heard[name] = (h.count + 1, Mathf.Max(h.loud, loud)); if (!Lasting.Contains(name)) times.Add(now); };
        Action<int, float, float> skin = (hand, power, time) => { if (hand == 0) left++; else right++; strongest = Mathf.Max(strongest, power); };
        Sounds.Heard += ear; Buzz.Felt += skin;
        try { Body(game); Night(game); Beast(game); Board(game); Friend(game); Tape(game); }
        finally { Sounds.Heard -= ear; Buzz.Felt -= skin; }
        Say("sound check done");
    }

    static void Body(Game game)
    {
        var m = new Locomotion(); var feel = new Feel(m, game.burst.lamps); var none = new Vector3?[] { null, null }; var online = new Online(); Clear();
        void Step(Vector3?[] hands) { now += Dt; m.Step(Dt, hands); feel.Step(Dt, 1, m.Head, online); }
        Vector3?[] Hands(double h) => new Vector3?[] { V(-0.25, h, -0.3), V(0.25, h, -0.3) };
        m.Teleport(Vector3.zero); for (int i = 0; i < 144; i++) Step(Hands(0.85)); Clear();
        var r = new System.Random(3); for (int i = 0; i < 72 * 5; i++) Step(Hands(0.85 + 0.002 * r.NextDouble())); Tell("resting on trembling hands for 5 s");
        for (int f = 0; f < 288; f++)
        {
            var hs = new Vector3?[2]; for (int i = 0; i < 2; i++) { double a = 2 * Math.PI * (f * Dt * 1.6 + i * 0.5); hs[i] = V(-0.25 + 0.5 * i, 0.95 + 0.15 * Math.Sin(a), -0.25 + 0.3 * Math.Cos(a)); }
            Step(hs);
        }
        Tell("running for 4 s, 13 steps");
        m.Teleport(Vector3.zero); for (int i = 0; i < 100; i++) Step(Hands(0.85)); Clear();
        for (float t = 0; t < 2; t += Dt) Step(Hands(t < 0.3f ? 0.85 + 0.45 * G.Smooth(0, 0.3f, t) : 1.3 - 0.45 * G.Smooth(0.3f, 0.45f, t))); Tell("one jump");
        m.Teleport(V(2, 5, 3) - m.headLocal); for (int i = 0; i < 144; i++) Step(none); Tell("falling 5 m on your head");
        m.Teleport(V(-4.5, 3.7, -20) - m.headLocal); m.velocity = V(0, 0, 1); for (int i = 0; i < 216; i++) Step(none); Tell("the straight slide");
        m.SnapTurn(0.5f); Tell("turning");
        now = 0;
    }

    static void Night(Game game)
    {
        var feel = new Feel(new Locomotion(), game.burst.lamps); var online = new Online(); Clear();
        for (now = 0; now < 94; now += Dt) { feel.Step(Dt, now, V(0, 1, 0), online); game.playground.Step(Dt, now, V(0, 1, 0)); }
        Tell("94 s of night at the start");
        // one whole round of day and night, a few steps a second
        foreach (var (what, from, to) in new[] { ("night until dawn", 100, 185), ("dawn", 185, 240), ("day", 240, 470), ("dusk", 470, 540) })
        { for (Sun.Fixed = now = from; now < to; now += 0.05f) { Sun.Fixed = now; feel.Step(0.05f, now, V(0, 1, 0), online); } Tell(what); }
        Sun.Fixed = null;
        for (now = 0; now < 30; now += Dt) game.playground.Step(Dt, now, G.U(game.playground.swings[0].position)); Tell("30 s at the swings");
    }

    static void Beast(Game game)
    {
        var it = game.monster; Vector3 spot = G.U(it.transform.position), away = V(0, 0, 1);
        for (now = 0; now < 60; now += Dt) { game.playground.Step(Dt, now, spot); it.Step(Dt, now, spot + away * Mathf.Max(2, 20 - now * 0.6f) + V(0, 1, 0), game.playground.LampOn ? Mood.LampPower(now) : 0); }
        Tell("walking up to the monster in 30 s and staying 30 s");
        var burst = game.burst; var buddy = new Buddy(game.buddyApe); Vector3 me = V(0, 0.95, 0), view = V(0, 0, -1); foreach (var h in game.playerApe.hands) h.position = new Vector3(0, -50, 0);
        void Step() { now += Dt; bool there = burst.Step(Dt, now, me, view, true, buddy, game.buddyApe, game.playerApe); game.buddyApe.gameObject.SetActive(there); if (there) buddy.Step(Dt, now, me); }
        for (now = 0; now < 20;) Step(); Tell("20 s with the company monkey");
        burst.Frighten(); while (!burst.Busy) Step(); Tell("frightened"); while (burst.Busy) Step(); Tell("the shapeshifter");
    }

    static void Board(Game game)
    {
        var menu = game.menu; var online = new Online(); menu.Begin(online); var m = new Locomotion(); m.Teleport(Vector3.zero); var pull = new[] { false, false }; now = 0;
        Vector3 hand = m.headLocal + V(0.2, -0.3, -0.3); var turns = new[] { Quaternion.identity, Quaternion.identity };
        menu.Toggle(m, Quaternion.identity); void Step() { now += Dt; menu.Step(m, new Vector3?[] { null, hand }, turns, pull, Dt); }
        for (int i = 0; i < 150; i++) Step(); Tell("the menu opens");
        // slowly across the whole board, and then a pull of the trigger on the tab for friends
        for (int i = 0; i < 288; i++) { turns[1] = G.Turn(G.Up, 0.7f - i / 288f * 1.4f) * G.Turn(G.Right, 0.35f * Mathf.Sin(i * 0.05f)); Step(); } Tell("pointing all over it for 4 s");
        Vector3 key = game.menu.GetComponentsInChildren<Renderer>().First(x => x.name.StartsWith("CLOSE")).transform.position; Vector3 way = (G.U(key) - m.ToWorld(hand)).normalized;
        turns[1] = Quaternion.FromToRotation(G.Forward, way); Step(); Clear(); pull[1] = true; Step(); Tell($"pressing CLOSE (menu open: {menu.Open})");
    }

    // Also takes pictures: calm, disturbed, long after, and with the menu open.
    static void Tape(Game game)
    {
        var it = game.camcorder; string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir); game.menu.gameObject.SetActive(false); game.burst.gameObject.SetActive(false); game.cam.fieldOfView = 90; now = 0;
        game.cam.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 6), Quaternion.Euler(-4, 0, 0)); game.mood.Step(5, V(0, 1.5, -6), V(0, 0, -1)); Checks.Shoot(game.cam, dir + "/cam_without.png", 1200, 1100);
        float most = 0, last = -9, whole = 0; int close = 0;
        void Run(float seconds, float fear, bool menu = false) { for (float end = now + seconds; now < end; now += Dt) { whole += Dt; float was = it.Trouble; it.Step(Dt, menu, false, fear); if (was < 0.05f && it.Trouble >= 0.05f) { if (whole - last < 1) close++; last = whole; } most = Mathf.Max(most, it.Trouble); } }
        Run(0.2f, 0); Checks.Shoot(game.cam, dir + "/cam_start.png", 1200, 1100); Run(3.0f, 0); Checks.Shoot(game.cam, dir + "/cam_calm.png", 1200, 1100); Run(56.8f, 0); Tell("one minute of tape");
        Run(30, 1); while (it.Trouble < 0.9f && now < 200) Run(0.01f, 1); Checks.Shoot(game.cam, dir + "/cam_fear.png", 1200, 1100); Tell("half a minute beside the monster");
        Run(2000, 0); Checks.Shoot(game.cam, dir + "/cam_late.png", 1200, 1100); Run(1, 0, true); Say($"with the menu open: letters hidden {!it.marks.gameObject.activeSelf}, strength {it.Shown:F2}; two disturbances within a second {close}, strongest {most:F2}; clock {Camcorder.Clock(3725)}");
        now = 0; Clear();
    }

    static void Friend(Game game)
    {
        var net = new Net(); var others = new Others(game.buddyApe); others.Step(net, Vector3.up); Tell("nobody else here");
    }
}
