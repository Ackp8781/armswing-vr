using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

// Feeds made-up arm motion to the real game code and prints jump heights, climbs, slides and escapes.
// They are the same checks the first version of the game had.
public static class Checks
{
    static Locomotion m;
    const float Dt = 1f / 72;
    static readonly Vector3?[] None = { null, null };
    static float Rnd(Random r, double a, double b) => (float)(a + (b - a) * r.NextDouble());
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    static void Say(string s) => Debug.Log("[check] " + s);
    static void Put(Vector3 head) => m.Teleport(head - m.headLocal);
    static float Far(Vector3 h) => Mathf.Max(Mathf.Abs(h.x), Mathf.Abs(h.z));

    public static void All() { SceneMaker.Make(); Run(); Pictures(); Monster(); }
    public static void Everything() { All(); HandCheck.Run(); NetCheck.Run(); }
    public static void MonsterOnly() { SceneMaker.Make(); Monster(); }

    [MenuItem("Game/Run movement checks")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath);
        Physics.SyncTransforms();
        m = new Locomotion();
        foreach (float hz in new[] { 72f, 90, 120 }) foreach (float stroke in new[] { 0.35f, 0.2f, 0.12f }) Jump(hz, stroke);
        Jump(72, 1.2f);
        Gait(); Climb(); Rest();
        Ride("straight slide", V(-4.5, 3.7, -20), V(0, 0, 1));
        Ride("spiral slide", V(7, 5.95, -22), V(0.6, 0, -1));
        Throws(); Escape(); Follow(); Bumpy(); Clip();
        Say("done");
    }

    static void Jump(float hz, float stroke)
    {
        float dt = 1 / hz;
        m.Teleport(Vector3.zero);
        Vector3?[] Hands(float h) => new Vector3?[] { V(-0.25, h, -0.3), V(0.25, h, -0.3) };
        for (int i = 0; i < 2 * hz; i++) m.Step(dt, Hands(0.85f));
        float rest = m.Head.y, peak = 0;
        var r = new Random(1);
        for (float t = 0; t < 2.5f; t += dt)
        {
            float y = t < 0.3f ? 0.85f + 0.45f * G.Smooth(0, 0.3f, t) : 1.3f - 0.45f * G.Smooth(0.3f, 0.3f + stroke, t);
            m.Step(dt, Hands(y + Rnd(r, -0.001, 0.001)));
            if (t > 0.3f) peak = Mathf.Max(peak, m.Head.y);
        }
        Say($"{hz} Hz stroke {stroke:F2}s: rest {rest:F2} jump {peak - rest:F2} end {m.Head.y:F2}");
    }

    // alternate hands: down and back, then up and forward
    static void Gait()
    {
        m.Teleport(Vector3.zero);
        float z0 = m.Head.z;
        for (int f = 0; f < 288; f++)
        {
            var hs = new Vector3?[2];
            for (int i = 0; i < 2; i++) { double a = 2 * Math.PI * (f * Dt * 1.6 + i * 0.5); hs[i] = V(-0.25 + 0.5 * i, 0.95 + 0.15 * Math.Sin(a), -0.25 + 0.3 * Math.Cos(a)); }
            m.Step(Dt, hs);
        }
        Say($"run 4 s: forward {z0 - m.Head.z:F2} m, head height {m.Head.y:F2}");
    }

    // hand over hand up the back of the 8 m block stack, face z = -21
    static void Climb()
    {
        m.Teleport(V(-17.55, -0.8, -21.4));
        float top = 0;
        for (int f = 0; f < 432; f++)
        {
            var hs = new Vector3?[2];
            for (int i = 0; i < 2; i++)
            {
                double p = (f * Dt * 0.8 + i * 0.5) % 1;
                hs[i] = p < 0.6 ? V(-0.2 + 0.4 * i, 1.9 - 0.7 * p / 0.6, 0.55) : V(-0.2 + 0.4 * i, 1.2 + 0.7 * (p - 0.6) / 0.4, 0.2);
            }
            m.Step(Dt, hs);
            top = Mathf.Max(top, m.Head.y);
        }
        Say($"climb 6 s: top head height {top:F2}");
    }

    static void Rest()
    {
        foreach (var (name, at, want) in new[] { ("low deck", V(-4.5, 4.4, -22), 3.45f), ("high deck", V(4.5, 6.8, -22), 5.85f), ("bridge", V(0, 6, -22), 4.64f), ("HELP top", V(-17.55, 9, -20), 8.25f), ("spinner", V(8.5, 2, 8), 0.73f), ("ground", V(0, 1, 0), 0.25f + World.FloorUnder(V(0, 1, 0))) })
        {
            Put(at);
            for (int f = 0; f < 200; f++) m.Step(Dt, None);
            Say($"rest on {name}: head {m.Head.y:F2}, expected {want:F2}");
        }
    }

    static void Ride(string name, Vector3 at, Vector3 v)
    {
        Put(at); m.velocity = v;
        float top = 0, secs = 0;
        for (int f = 0; f < 72 * 12; f++)
        {
            m.Step(Dt, None); top = Mathf.Max(top, m.velocity.magnitude);
            if (m.Head.y < 0.75f) { secs = f * Dt; break; }
        }
        Say($"{name}: down in {secs:F1} s, top speed {top:F1}, ends at {m.Head}");
    }

    // The bumps: what you touch is what you see, nobody creeps down them, and nobody falls through.
    static void Bumpy()
    {
        var r = new Random(9); float off = 0, creep = 0, low = 9; int n = 0;
        for (int k = 0; k < 4000; k++)
        {
            Vector3 u = new Vector3(Rnd(r, -59, 59), 0.5f, Rnd(r, -59, 59));
            if (Physics.Raycast(u, Vector3.down, out var hit, 2, 1) && hit.collider.name == "Map_ground_22") { off = Mathf.Max(off, Mathf.Abs(hit.point.y - Bumps.Height(u.x, u.z))); n++; }
            if (k >= 60) continue;
            Put(G.U(u)); for (int f = 0; f < 100; f++) m.Step(Dt, None);
            Vector3 a = m.Head; if (a.y > 0.6f) continue;
            for (int f = 0; f < 216; f++) m.Step(Dt, None);
            creep = Mathf.Max(creep, Vector3.Distance(a, m.Head)); low = Mathf.Min(low, m.Head.y - Bumps.Height(m.Head.x, -m.Head.z));
        }
        Say($"bumps: touched and drawn differ by {off * 1000:F1} mm at most in {n} places, lying still you move {creep * 100:F1} cm in 3 s at most, lowest head above the ground {low:F2}");
    }

    // wild throws with flailing hands
    static void Throws()
    {
        var r = new Random(2);
        float low = 9, far = 0, fast = 0; int inside = 0, frames = 0;
        var clock = new System.Diagnostics.Stopwatch();
        for (int k = 0; k < 70; k++)
        {
            Put(V(Rnd(r, -54, 54), Rnd(r, 7, 12), Rnd(r, -54, 54)));
            m.velocity = V(Rnd(r, -7, 7), 0, Rnd(r, -7, 7));
            double ph = r.NextDouble() * 6;
            for (int f = 0; f < 220; f++)
            {
                var hs = new Vector3?[2];
                for (int i = 0; i < 2; i++) { double a = f * Dt * 9 + i * 2.5 + ph; hs[i] = V(-0.3 + 0.6 * i + 0.2 * Math.Sin(a * 0.7), 1.2 + 0.45 * Math.Sin(a), -0.35 + 0.35 * Math.Cos(a * 1.3)); }
                Vector3 before = m.Head;
                clock.Start(); m.Step(Dt, hs); clock.Stop(); frames++;
                low = Mathf.Min(low, m.Head.y); far = Mathf.Max(far, Far(m.Head)); fast = Mathf.Max(fast, Vector3.Distance(before, m.Head));
            }
            if (Physics.CheckSphere(G.U(m.Head), 0.12f, 1)) inside++;
        }
        Say($"70 wild throws: lowest head {low:F2}, farthest {far:F1}, ended in a wall {inside}, longest move in a frame {fast:F2} m, {clock.Elapsed.TotalMilliseconds * 1000 / frames:F0} us a frame");
    }

    // try to get out: climb the fence at 24 places, then leap at it from above with hands reaching over
    static void Escape()
    {
        float far = 0, up = 0;
        var ways = new[] { V(1, 0, 0), V(-1, 0, 0), V(0, 0, 1), V(0, 0, -1) };
        for (int k = 0; k < 24; k++)
        {
            Vector3 way = ways[k % 4], along = V(way.z, 0, way.x) * (-50 + 20 * (k / 4)), across = V(-way.z, 0, way.x);
            Put(way * 59.3f + along + V(0, 0.6, 0));
            for (int f = 0; f < 432; f++)
            {
                var hs = new Vector3?[2];
                for (int i = 0; i < 2; i++)
                {
                    double c = (f / 72.0 * 0.8 + i * 0.5) % 1, y = c < 0.6 ? 1.9 - 0.7 * c / 0.6 : 1.2 + 0.7 * (c - 0.6) / 0.4;
                    hs[i] = way * (c < 0.6 ? 0.75f : 0.2f) + V(0, y, 0) + across * (i * 0.4f - 0.2f);
                }
                m.Step(Dt, hs); far = Mathf.Max(far, Far(m.Head)); up = Mathf.Max(up, m.Head.y);
            }
            foreach (float high in new[] { 1f, 5.6f, 9 })
            {
                Put(way * 57 + along + V(0, high, 0)); m.velocity = way * 7 + V(0, 4, 0);
                for (int f = 0; f < 200; f++)
                {
                    Vector3 reach = m.headLocal + way * 0.8f, s = V(0, 0.4 * Math.Sin(f * Dt * 10), 0);
                    m.Step(Dt, new Vector3?[] { reach + s, reach - s }); far = Mathf.Max(far, Far(m.Head));
                }
            }
        }
        Say($"wild escape: 24 climbs and 72 leaps, farthest head {far:F2} (fence 60), highest climb {up:F1}");
    }

    // the buddy follows the player across the map without walking through things
    static void Follow()
    {
        var b = new Buddy(UnityEngine.Object.FindAnyObjectByType<Game>().buddyApe) { pos = V(-15, 0, 18) };
        Vector3 player = V(17, 0.3, -20);
        for (int f = 0; f < 72 * 30; f++) b.Step(Dt, f * Dt, player);
        Say($"buddy after 30 s: {Vector3.Distance(b.pos, V(17, 0, -20)):F1} m from the player");
    }

    // Pictures from the same 24 places as before, plus one down at the player's own chest and hands.
    [MenuItem("Game/Take pictures")]
    public static void Pictures()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath);
        Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>();
        string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";
        Directory.CreateDirectory(dir);
        game.updateLabel.text = "";
        game.playground.Step(0, 4, V(0, 1.6, 0));
        var buddy = new Buddy(game.buddyApe);
        for (int i = 0; i < 90; i++) buddy.Step(Dt, 4, V(0, 1.6, 0));
        for (int i = 0; i < 90; i++) game.monster.Step(Dt, 4 + i * Dt, V(0, 1.6, 0), 1);
        game.playerApe.gameObject.SetActive(false);
        var views = new (string, double[])[] {
            ("start", new[] { 0, .8, 1, 0, 1.8, -10 }), ("over", new[] { 26, 20, 32, -2, 0, -4.0 }), ("fort", new[] { 2, 1.2, -9, 1, 4, -22 }), ("help", new[] { -13, 1.2, -9, -20, 3.5, -20 }),
            ("gate", new[] { 3, 1.0, 45, 0, 3.4, 57 }), ("teddy", new[] { -3.4, .9, 15.5, -5, 2.1, 21 }), ("doll", new[] { -20, 1.0, 22, -23.3, 1.4, 16.4 }), ("spin", new[] { 4, 1.4, 14.5, 11, .8, 12 }),
            ("swing", new[] { -11, 1.0, -1, -18, 2.5, -5 }), ("dome", new[] { 9, 1.0, 0, 17, 2, -5 }), ("pipe", new[] { 20, 1.4, -11, 24, 2.6, -20 }), ("top", new[] { 4.5, 6.9, -20.6, -2, 1, 4 }),
            ("rabbit", new[] { 6.4, 1.3, 18.2, 7, 1.5, 20 }), ("duck", new[] { 10.8, 1.3, 20.6, 10.5, 1.6, 22.5 }), ("frog", new[] { 3.9, 1.1, 20.8, 4.2, 1.1, 22.6 }), ("clown", new[] { 0, 2.4, 49, 0, 3.6, 57 }),
            ("eleph", new[] { 42, 2.2, -38, 45, 3.4, -43 }), ("worm", new[] { 43.5, 1.4, 15, 47, 1.9, 7 }), ("house", new[] { -38, 1.4, -40, -44, 1.6, -48 }), ("net", new[] { 9, 1.4, -34, 6, 3.5, -46 }),
            ("carou", new[] { -36, 1.4, 6, -46, 2.4, 2 }), ("hills", new[] { 30, 1.4, 34, 45, 1.6, 44 }), ("fence", new[] { -52, 1.4, 48, -60, 2.2, 53 }), ("corner", new[] { -54, 1.4, -52, -61, 2.4, -61 }), ("edge", new[] { 57.5, 1.4, 10, 61, 2.0, 22 }), ("bumps", new[] { 4, 0.9, 38, 14, 0, 30 }), ("bumps2", new[] { -30, 1.0, 30, -22, 0.1, 38 }), ("high", new[] { 52, 34, 70, 0, 0, 2.0 }) };
        var cam = game.cam; cam.fieldOfView = 75;
        foreach (var (name, v) in views)
        {
            Vector3 at = G.U(V(v[0], v[1], v[2])), to = G.U(V(v[3], v[4], v[5]));
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
            Light(game, 4, at, to - at);
            Shoot(cam, dir + "/u_" + name + ".png");
            if (name is "gate" or "start" or "carou") { Light(game, 34.5f, at, to - at); Shoot(cam, dir + "/dark_" + name + ".png"); }
        }
        // the buddy from close by: standing, waving and from behind
        for (int i = 0; i < 160; i++) buddy.Step(Dt, 9 + i * Dt, V(0, 1.6, -1.5));
        foreach (var (name, x, y, z) in new[] { ("front", 0.0, 0.9, -1.9), ("quarter", 1.3, 1.0, -2.4), ("back", -0.9, 1.1, -5.4), ("wrist", 0.55, 0.35, -3.1) })
        {
            Vector3 p = G.U(V(x, y, z)), aim = G.U(buddy.pos + (name == "wrist" ? V(0.2, 0.12, 0.1) : V(0, 0.6, 0)));
            cam.fieldOfView = 55; cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(aim - p));
            Light(game, 4, p, aim - p); Shoot(cam, dir + "/ape_" + name + ".png");
        }
        // the player looks down while standing on both hands
        game.playerApe.gameObject.SetActive(true);
        game.playerApe.TuckNeck();
        var loco = new Locomotion(); loco.Teleport(Vector3.zero);
        var hands = new Vector3?[] { V(-0.28, 0.85, -0.38), V(0.28, 0.95, -0.42) };
        var turns = new[] { Quaternion.identity, Quaternion.identity };
        var look = G.Turn(G.Right, -0.75f);
        for (int i = 0; i < 100; i++) { loco.Step(Dt, hands); Game.PoseAvatar(game.playerApe, loco, look, hands, turns, Dt); }
        cam.fieldOfView = 90;
        G.Place(cam.transform, loco.Head, look);
        Light(game, 4, cam.transform.position, cam.transform.forward);
        Shoot(cam, dir + "/u_self.png");
        // and the same monkey from the side
        cam.transform.SetPositionAndRotation(new Vector3(1.4f, 0.9f, 1.4f), Quaternion.LookRotation(new Vector3(-1.4f, -0.4f, -1.2f)));
        Shoot(cam, dir + "/u_side.png");
        // lying on the ground after a fall
        for (int i = 0; i < 200; i++) { loco.Step(Dt, None); }
        hands = new Vector3?[] { V(-0.35, 1.5, -0.35), V(0.35, 1.55, -0.3) };
        for (int i = 0; i < 100; i++) { loco.Step(Dt, None); Game.PoseAvatar(game.playerApe, loco, Quaternion.identity, hands, turns, Dt); }
        Vector3 eye = G.U(loco.Head + V(1.3, 0.25, 0.4)), mid = G.U(loco.Head + V(0, -0.1, 0.2));
        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(mid - eye));
        Shoot(cam, dir + "/u_low.png");
        Debug.Log("[check] pictures done");
    }

    // Close and far pictures of the monster, and what it does while a player walks round it.
    [MenuItem("Game/Check the monster")]
    public static void Monster()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath);
        Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>();
        string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";
        Directory.CreateDirectory(dir);
        game.updateLabel.text = ""; game.playerApe.gameObject.SetActive(false); game.buddyApe.gameObject.SetActive(false);
        var it = game.monster; Vector3 spot = G.U(it.transform.position);
        var skin = (SkinnedMeshRenderer)it.skin; var mesh = new Mesh(); var list = new System.Collections.Generic.List<Vector3>();
        Say($"monster at {spot}, {skin.sharedMesh.triangles.Length / 3} triangles, {skin.sharedMesh.vertexCount} points, {skin.bones.Length} bones");
        // walk round it: feet stay on the ground, the face finds you, nothing breaks
        float low = 9, high = 0, worst = 0, lost = 0, t = 0; int seen = 0, frames = 72 * 60; var clock = new System.Diagnostics.Stopwatch();
        for (int f = 0; f < frames; f++)
        {
            t += Dt; float a = t * 0.35f, away = 4.2f + 2.8f * Mathf.Sin(t * 0.21f);
            Vector3 me = spot + new Vector3(Mathf.Sin(a) * away, 0.9f, Mathf.Cos(a) * away);
            float light = t % 7.3f < 0.9f ? 0 : 1;
            clock.Start(); it.Step(Dt, t, me, light); clock.Stop();
            if (f % 36 != 0) continue;
            Vector3 to = (me - G.U(it.head.position)).normalized, face = G.U(it.head.rotation * Vector3.back);
            float off = Vector3.Angle(to, face); lost = Mathf.Max(lost, off); if (off < 15) seen++;
            skin.BakeMesh(mesh, true); mesh.GetVertices(list);
            float bottom = 9; foreach (var v in list) { float y = skin.transform.TransformPoint(v).y; bottom = Mathf.Min(bottom, y); high = Mathf.Max(high, y); }
            low = Mathf.Min(low, bottom); worst = Mathf.Max(worst, bottom);
        }
        Say($"monster 60 s: lowest point {low * 100:F1} to {worst * 100:F1} cm, highest {high:F2} m, face within 15 degrees of you {seen * 100 / (frames / 36)}% of the time, most {lost:F0}, {clock.Elapsed.TotalMilliseconds * 1000 / frames:F0} us a frame");
        int through = 0; // hands and heads thrown at it from all sides stop at it
        for (int k = 0; k < 360; k++) { Vector3 d = G.Turn(G.Up, k * Mathf.PI / 180) * G.Back * 2; float y = 0.3f + k % 9 * 0.28f; if (!World.Sweep(spot + d + V(0, y, 0), spot - d + V(0, y, 0), 0.05f, out _)) through++; }
        Say($"through the monster: {through} of 360");
        it.yaw = Mathf.Atan2(-spot.x, -spot.z);
        var cam = game.cam; Vector3 way = -spot.normalized;
        void Look(string name, Vector3 eye, Vector3 aim, float wide, float time, float light, Vector3 player)
        {
            for (int i = 0; i < 288; i++) it.Step(Dt, time - (288 - i) * Dt, player, i < 20 ? 0 : light);
            game.playground.Step(0, light > 0 ? 4 : 7.45f, player);
            Vector3 p = G.U(eye), l = G.U(aim) - p; cam.fieldOfView = wide; cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(l));
            Light(game, light > 0 ? time % 30 : 34.5f, p, l); Shoot(cam, dir + "/m_" + name + ".png");
        }
        Vector3 side = new Vector3(way.z, 0, -way.x), start = V(0, 0.9, 0);
        Look("start", start, spot + V(0, 1.4, 0), 75, 12, 1, start);
        Look("mid", spot + way * 6.5f + V(0, 0.9, 0), spot + V(0, 1.5, 0), 60, 13, 1, spot + way * 6.5f + V(0, 0.9, 0));
        Look("full", spot + way * 3.9f + side * 1.2f + V(0, 1.3, 0), spot + V(0, 1.4, 0), 50, 14, 1, spot + way * 7 + V(0, 1, 0));
        Look("face", spot + way * 1.9f + V(0, 2.1, 0), spot + V(0, 2.3, 0), 40, 15, 1, spot + way * 7 + V(0, 1.6, 0));
        Look("side", spot + side * 3.4f + V(0, 1.6, 0), spot + V(0, 1.5, 0), 50, 16, 1, spot + way * 7 + V(0, 1, 0));
        Look("near", spot + way * 2.2f + V(0, 0.95, 0), spot + V(0, 1.75, 0) + way * 0.5f, 85, 17, 1, spot + way * 2.2f + V(0, 0.95, 0));
        Look("bend", spot + side * 3.6f + way * 0.8f + V(0, 1.3, 0), spot + way * 0.6f + V(0, 1.4, 0), 55, 18, 1, spot + way * 2 + V(0, 0.9, 0));
        Look("dark", spot + way * 6.5f + V(0, 0.9, 0), spot + V(0, 1.5, 0), 60, 19, 0, spot + way * 6.5f + V(0, 0.9, 0));
        Look("behind", spot - way * 3.8f + side * 1.5f + V(0, 1.5, 0), spot + V(0, 1.4, 0), 50, 20, 1, spot + way * 7 + V(0, 1, 0));
        Say("monster done");
    }

    // The same places at every hour of the round.
    public static void MakeHours() { SceneMaker.Make(); Hours(); }
    public static void Hours()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); var game = UnityEngine.Object.FindAnyObjectByType<Game>(); string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir); game.updateLabel.text = "";
        var buddy = new Buddy(game.buddyApe); for (int i = 0; i < 90; i++) buddy.Step(Dt, 4, V(0, 1.6, 0)); game.playerApe.gameObject.SetActive(false); for (int i = 0; i < 90; i++) game.monster.Step(Dt, 4 + i * Dt, V(0, 1.6, 0), 1);
        var cam = game.cam; cam.fieldOfView = 80; var line = new System.Text.StringBuilder(); float worst = 0, before = -1;
        var hours = Environment.GetEnvironmentVariable("HOURS")?.Split(' ').Select(int.Parse).ToArray(); // only these, to look at something quickly
        foreach (int s in hours ?? new[] { 0, 185, 205, 220, 250, 300, 362, 430, 470, 495, 512, 530, 570 })
        {
            Sun.Fixed = s; game.playground.Step(0, 4, V(0, 1.6, 0));
            foreach (var (name, v) in new (string, double[])[] { ("start", new[] { 0, .8, 1, 0, 1.8, -10 }), ("gate", new[] { 3, 1.0, 30, 0, 3.4, 57 }), ("beast", new[] { -7, 1.2, -9, -11.8, 1.5, -14.2 }), ("west", new[] { 10, 1.2, 5, -10, 4, -8 + 25 }) })
            {
                Vector3 at = G.U(V(v[0], v[1], v[2])), to = G.U(V(v[3], v[4], v[5])); cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); Light(game, 4, at, to - at); Shoot(cam, $"{dir}/h{s:000}_{name}.png", 720, 540);
            }
        }
        // no jump of the light anywhere: brightness of one place, every half second of the whole round
        Vector3 eye = G.U(V(0, 1.2, 6)); cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(G.U(V(-3, 1.8, -10)) - eye)); float where = 0;
        for (float s = 0; s < Sun.Round; s += 0.5f)
        {
            Sun.Fixed = s; Light(game, 4, eye, cam.transform.forward); float sum = 0; var c = Pixels(cam, 48, 36); foreach (var x in c) sum += x.g; sum /= c.Length;
            if (before >= 0 && Mathf.Abs(sum - before) > worst) { worst = Mathf.Abs(sum - before); where = s; }
            before = sum; if (s % 60 == 0) line.Append($" {s:F0}:{sum * 255:F0}");
        }
        Sun.Fixed = null; Say($"brightness over the round, of 255:{line}; biggest step in half a second {worst * 255:F1} at {where:F0} s");
    }

    // Only the pictures of the playground, after building it again.
    public static void PicturesOnly() { SceneMaker.Make(); Pictures(); }

    static void Light(Game game, float t, Vector3 unityAt, Vector3 unityLook) => game.mood.Step(t, G.U(unityAt), G.U(unityLook.normalized));

    // Bends the real skins through many poses and measures how far any corner goes into the ground.
    static void Clip()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<Game>();
        game.playerApe.TuckNeck();
        var parts = new System.Collections.Generic.Dictionary<string, int>(); // which part went deeper than 6 mm, and how often
        var mesh = new Mesh(); var list = new System.Collections.Generic.List<Vector3>();
        float Deep(Ape ape, float floor)
        {
            var skin = ape.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.BakeMesh(mesh, true); mesh.GetVertices(list);
            float low = 0; int at = -1;
            for (int i = 0; i < list.Count; i++) { var p = skin.transform.TransformPoint(list[i]); float d = (floor > 0 ? floor : Bumps.Height(p.x, p.z)) - p.y; if (d > low) { low = d; at = i; } }
            if (low > 0.006f) { string bone = skin.bones[skin.sharedMesh.boneWeights[at].boneIndex0].name; parts[bone] = parts.GetValueOrDefault(bone) + 1; }
            return low;
        }
        var r = new Random(5);
        foreach (var (name, start, floor) in new[] { ("ground", V(0, 0.3, 4), 0f), ("low deck", V(-4.5, 4.4, -22), 3.2f) })
        {
            float worst = 0, sum = 0; int n = 0, bad = 0;
            for (int k = 0; k < 40; k++)
            {
                Put(start); m.bodyYaw = 0;
                double ph = r.NextDouble() * 6; var turns = new Quaternion[2]; var look = Quaternion.Euler(Rnd(r, -50, 40), Rnd(r, -180, 180), 0);
                float reach = Rnd(r, 0.4, 1.0), slow = Rnd(r, 0.5, 4);
                Vector3 spin = V(Rnd(r, -1.6, 0.5), Rnd(r, -0.7, 0.7), Rnd(r, -0.9, 0.9));
                for (int f = 0; f < 150; f++)
                {
                    var hs = new Vector3?[2];
                    for (int i = 0; i < 2; i++)
                    {
                        double a = f * Dt * slow + i * 2.5 + ph; float s = i == 0 ? -1 : 1;
                        hs[i] = look * V(0.26 * s, 0, -0.3) + V(0, 1.6 - reach + 0.15 * Math.Sin(a), 0.1 * Math.Cos(a)); hs[i] = V(hs[i].Value.x, 1.6 - reach + 0.15 * Math.Sin(a), hs[i].Value.z);
                        turns[i] = look * G.Turn(G.Up, spin.y * s) * G.Turn(G.Right, spin.x + 0.3f * (float)Math.Sin(a)) * G.Turn(G.Back, spin.z * s);
                    }
                    m.Step(Dt, hs); Game.PoseAvatar(game.playerApe, m, look, hs, turns, Dt);
                    if (f < 60 || f % 6 != 0 || (floor > 0 && m.Head.y < floor)) continue;
                    float d = Deep(game.playerApe, floor); worst = Mathf.Max(worst, d); sum += d; n++; if (d > 0.01f) bad++;
                }
            }
            Say($"player on {name}: deepest corner {worst * 100:F1} cm, deeper than 1 cm in {bad} of {n} poses {string.Join(", ", parts)}");
        }
        var b = new Buddy(game.buddyApe) { pos = V(0, 0, 3) }; float deep = 0;
        for (int f = 0; f < 72 * 12; f++) { b.Step(Dt, f * Dt, V(2 * Math.Sin(f * 0.004), 1, 14 - f * 0.012)); if (f > 100 && f % 8 == 0) deep = Mathf.Max(deep, Deep(game.buddyApe, 0)); }
        Say($"buddy walking and waving: deepest corner {deep * 100:F1} cm");
    }

    public static void Shoot(Camera cam, string file, int wide = 960, int high = 640) => File.WriteAllBytes(file, Take(cam, wide, high).EncodeToPNG());

    // What the camera sees, row by row from the bottom.
    public static Color[] Pixels(Camera cam, int wide, int high) => Take(cam, wide, high).GetPixels();

    // Only what is drawn; where there is nothing the picture is transparent, if the camera's background is.
    public static void Cut(Camera cam, string file, int wide, int high) => File.WriteAllBytes(file, Take(cam, wide, high, TextureFormat.ARGB32).EncodeToPNG());

    static Texture2D Take(Camera cam, int wide, int high, TextureFormat kind = TextureFormat.RGB24)
    {
        // outside play mode Unity bends skins only once, so bend them here for every picture
        var made = new System.Collections.Generic.List<GameObject>();
        var skins = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>().Where(s => s.enabled).ToArray();
        foreach (var s in skins)
        {
            var still = new Mesh(); s.BakeMesh(still, true);
            var g = new GameObject("still"); g.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
            g.AddComponent<MeshFilter>().sharedMesh = still; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = s.sharedMaterials; r.sortingOrder = s.sortingOrder; g.layer = s.gameObject.layer;
            var block = new MaterialPropertyBlock(); s.GetPropertyBlock(block); r.SetPropertyBlock(block);
            made.Add(g); s.enabled = false;
        }
        var rt = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(wide, high, kind, false);
        t.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
        RenderTexture.active = null; cam.targetTexture = null;
        rt.Release();
        foreach (var g in made) UnityEngine.Object.DestroyImmediate(g);
        foreach (var s in skins) s.enabled = true;
        return t;
    }
}
