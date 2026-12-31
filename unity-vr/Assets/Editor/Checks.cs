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

    public static void All() { SceneMaker.Make(); Run(); Pictures(); }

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
        Throws(); Escape(); Follow();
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
        foreach (var (name, at, want) in new[] { ("low deck", V(-4.5, 4.4, -22), 3.45f), ("high deck", V(4.5, 6.8, -22), 5.85f), ("bridge", V(0, 6, -22), 4.64f), ("HELP top", V(-17.55, 9, -20), 8.25f), ("spinner", V(8.5, 2, 8), 0.73f), ("ground", V(0, 1, 0), 0.25f) })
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
        game.scoreLabel.text = "Orbs: 0/17"; game.updateLabel.text = "";
        game.playground.Step(0, 4, V(0, 1.6, 0));
        var buddy = new Buddy(game.buddyApe);
        for (int i = 0; i < 90; i++) buddy.Step(Dt, 4, V(0, 1.6, 0));
        game.playerApe.gameObject.SetActive(false);
        var views = new (string, double[])[] {
            ("start", new[] { 0, .8, 1, 0, 1.8, -10 }), ("over", new[] { 26, 20, 32, -2, 0, -4.0 }), ("fort", new[] { 2, 1.2, -9, 1, 4, -22 }), ("help", new[] { -13, 1.2, -9, -20, 3.5, -20 }),
            ("gate", new[] { 3, 1.0, 45, 0, 3.4, 57 }), ("teddy", new[] { -3.4, .9, 15.5, -5, 2.1, 21 }), ("doll", new[] { -20, 1.0, 22, -23.3, 1.4, 16.4 }), ("spin", new[] { 4, 1.4, 14.5, 11, .8, 12 }),
            ("swing", new[] { -11, 1.0, -1, -18, 2.5, -5 }), ("dome", new[] { 9, 1.0, 0, 17, 2, -5 }), ("pipe", new[] { 20, 1.4, -11, 24, 2.6, -20 }), ("top", new[] { 4.5, 6.9, -20.6, -2, 1, 4 }),
            ("rabbit", new[] { 6.4, 1.3, 18.2, 7, 1.5, 20 }), ("duck", new[] { 10.8, 1.3, 20.6, 10.5, 1.6, 22.5 }), ("frog", new[] { 3.9, 1.1, 20.8, 4.2, 1.1, 22.6 }), ("clown", new[] { 0, 2.4, 49, 0, 3.6, 57 }),
            ("eleph", new[] { 42, 2.2, -38, 45, 3.4, -43 }), ("worm", new[] { 43.5, 1.4, 15, 47, 1.9, 7 }), ("house", new[] { -38, 1.4, -40, -44, 1.6, -48 }), ("net", new[] { 9, 1.4, -34, 6, 3.5, -46 }),
            ("carou", new[] { -36, 1.4, 6, -46, 2.4, 2 }), ("hills", new[] { 30, 1.4, 34, 45, 1.6, 44 }), ("fence", new[] { -52, 1.4, 48, -60, 2.2, 53 }), ("high", new[] { 52, 34, 70, 0, 0, 2.0 }) };
        var cam = game.cam; cam.fieldOfView = 75;
        game.scoreLabel.gameObject.SetActive(false);
        foreach (var (name, v) in views)
        {
            Vector3 at = G.U(V(v[0], v[1], v[2])), to = G.U(V(v[3], v[4], v[5]));
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
            Shoot(cam, dir + "/u_" + name + ".png");
        }
        // the player looks down while standing on both hands
        game.playerApe.gameObject.SetActive(true); game.scoreLabel.gameObject.SetActive(true);
        game.playerApe.HideHead();
        var loco = new Locomotion(); loco.Teleport(Vector3.zero);
        var hands = new Vector3?[] { V(-0.28, 0.85, -0.38), V(0.28, 0.95, -0.42) };
        var turns = new[] { Quaternion.identity, Quaternion.identity };
        var look = G.Turn(G.Right, -0.75f);
        for (int i = 0; i < 100; i++) { loco.Step(Dt, hands); Game.PoseAvatar(game.playerApe, loco, look, hands, turns, Dt); }
        cam.fieldOfView = 90;
        G.Place(cam.transform, loco.Head, look);
        Shoot(cam, dir + "/u_self.png");
        // and the same monkey from the side
        game.scoreLabel.gameObject.SetActive(false);
        cam.transform.SetPositionAndRotation(new Vector3(1.4f, 0.9f, 1.4f), Quaternion.LookRotation(new Vector3(-1.4f, -0.4f, -1.2f)));
        Shoot(cam, dir + "/u_side.png");
        Debug.Log("[check] pictures done");
    }

    static void Shoot(Camera cam, string file)
    {
        var rt = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(960, 640, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
        File.WriteAllBytes(file, t.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        rt.Release();
    }
}
