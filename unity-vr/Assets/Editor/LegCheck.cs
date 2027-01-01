using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

// The twelve legs of the monster without a headset: does it walk on them, do standing feet stay where they are, and do they reach the ground? SHOT_DIR: where pictures go.
public static class LegCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    public static void MakeAndRun() { SceneMaker.Make(); Run(); }

    public static void Run()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms();
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; game.playerApe.gameObject.SetActive(false); string dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build"; Directory.CreateDirectory(dir);
        void Shot(string name, Vector3 eye, Vector3 at, float view = 60) { game.cam.fieldOfView = view; G.Place(game.cam.transform, eye, Quaternion.LookRotation(eye - at, Vector3.up)); game.mood.Step(5, eye, (at - eye).normalized); Checks.Shoot(game.cam, dir + "/leg_" + name + ".png", 800, 800); }

        var m = game.bells.beast; var legs = m.legs; m.gameObject.SetActive(true); m.strings = new Monster.Strings { stands = true, bend = 0, nod = 0.15f }; m.lamp = game.bells.lamps[0];
        Say($"{legs.thigh.Length} legs; {((SkinnedMeshRenderer)m.skin).sharedMesh.vertexCount} and {((SkinnedMeshRenderer)legs.skin).sharedMesh.vertexCount} corners, {((SkinnedMeshRenderer)m.skin).sharedMesh.triangles.Length / 3} and {((SkinnedMeshRenderer)legs.skin).sharedMesh.triangles.Length / 3} triangles");
        float t = 0, yaw = 0; int sounds = 0, buzzes = 0; Sounds.Heard += (n, a, l) => sounds++; Buzz.Felt += (h, s, l) => buzzes++;
        // walks from one place to another as the hunter does; the longest time a foot hangs, how far feet are from what they stand on, and how many stand
        void Walk(string name, Vector3 from, Vector3 to, float speed, Action<float> each = null)
        {
            Vector3 at = from, way = to - from; way.y = 0; float length = way.magnitude; way /= length; yaw = Mathf.Atan2(way.x, way.z); legs.Forget(); int steps0 = legs.Steps, least = 12; float gap = 0, reach = 0, bent = 0; int stuck = 0, all = 0; sounds = buzzes = 0; float began = t;
            for (float gone = 0; gone < length; gone += speed * Dt, t += Dt)
            {
                at = from + way * gone; at.y = World.FloorUnder(at + V(0, from.y + 1, 0)); G.Place(m.transform, at, G.Turn(G.Up, yaw)); m.yaw = yaw; m.Step(Dt, t, at + way * 4 + V(0, 1.5, 0), 1); legs.Step(Dt, m.transform.rotation, at.y, G.U(at + way * 4 + V(0, 1.5, 0)));
                int down = Enumerable.Range(0, 12).Count(i => !legs.Lifted(i)); if (gone > 0.2f) least = Mathf.Min(least, down);
                for (int i = 0; i < 12; i++) { if (!legs.Lifted(i)) { Vector3 f = G.U(legs.Foot(i)); float best = World.Touch(f, 0.075f * 0.82f + 0.03f, out _, out _) ? 0 : 1; gap += best; } reach = Mathf.Max(reach, Vector3.Distance(legs.Foot(i), legs.hips.position)); }
                for (int k = 1; k < Legs.Nodes; k++) { all++; if (World.Touch(G.U(legs.nodes[k].position), 0.09f, out _, out _)) stuck++; if (k > 1) bent = Mathf.Max(bent, Vector3.Angle(legs.nodes[k].forward, legs.nodes[k - 1].forward)); }
                each?.Invoke(gone);
            }
            Say($"{name}: {speed} m/s, {(legs.Steps - steps0) / (t - began):F0} steps a second, never fewer than {least} feet down, slipped {legs.Slid * 1000:F1} mm, standing feet not touching anything {gap / Mathf.Max(1, (t - began) / Dt) / 12 * 100:F1}%, furthest foot {reach:F2} m, body inside something {100f * stuck / all:F1}%, bent at most {bent:F0} degrees, sounds {sounds / (t - began):F0} and shakes {buzzes / 2 / (t - began):F0} a second");
        }
        Vector3 a = V(0, 0, 4), b = V(0, 0, -6); Sun.Fixed = 360; bool shot = false;
        Walk("slow", a, a + V(0, 0, -5), 1.35f, g => { if (g > 2.5f && !shot) { shot = true; Vector3 p = G.U(m.transform.position); Shot("front", p + V(0.6, 1.5, -3.6), p + V(0, 1.3, 0)); Shot("side", p + V(3.6, 1.6, 0.3), p + V(0, 1.3, 0)); Shot("back", p + V(-2.2, 2.4, 2.8), p + V(0, 1.1, 0)); Shot("belly", p + V(1.7, 1.5, 0.2), p + V(0, 0.6, 0.9), 60); Shot("waist", p + V(1.5, 1.5, -1.3), p + V(0, 1.25, 0.1), 45); Shot("waist2", p + V(-1.6, 1.5, 0.9), p + V(0, 1.25, 0.1), 45); Shot("top", p + V(0.1, 5, 1.2), p + V(0, 0, 1), 60); } });
        int n = 0; Walk("fast", a, b, 4.1f, g => { if (g > 5 + n * 0.28f && n < 6) { Vector3 p = G.U(m.transform.position); Shot("run" + n++, p + V(3.4, 1.4, -1.2), p + V(0, 1.2, 0)); } });
        // everywhere on the map, through things too
        var r = new System.Random(3); for (int i = 0; i < 5; i++) { Vector3 p = game.bells.spots[i] + V(1, 0, 1), q = game.bells.spots[i + 5]; p.y = World.FloorUnder(p + V(0, 1, 0)); var way = (q - p).normalized; Walk("across the map " + i, p, p + way * 8, 3); }
        // round in a circle, so the body has to follow
        { Vector3 mid = V(0, 0, -1); legs.Forget(); bool done = false; for (float g = 0; g < 9; g += 2.7f * Dt, t += Dt) { float q = g / 1.6f; Vector3 p = mid + V(Mathf.Cos(q) * 1.6f, 0, Mathf.Sin(q) * 1.6f); p.y = World.FloorUnder(p + V(0, 1, 0)); yaw = Mathf.Atan2(-Mathf.Sin(q), Mathf.Cos(q)); G.Place(m.transform, p, G.Turn(G.Up, yaw)); m.yaw = yaw; m.Step(Dt, t, mid + V(0, 1.6, 0), 1); legs.Step(Dt, m.transform.rotation, p.y, null); if (g > 8.5f && !done) { done = true; Shot("circle", mid + V(3.4, 4.2, 3.4), mid + V(0, 0.5, 0), 60); Shot("circle2", mid + V(-4, 1.6, 2), mid + V(0, 0.9, 0), 60); } } }
        // next to a wall
        Vector3 wall = V(Locomotion.Edge - 1.05f, 0, 3); shot = false; Walk("at the fence", wall + V(0, 0, 2), wall + V(0, 0, -2), 1.35f, g => { if (g > 2 && !shot) { shot = true; Vector3 p = G.U(m.transform.position); Shot("fence", p + V(-3, 1.9, -2.2), p + V(0.3, 1.1, 0)); } });
        Sun.Fixed = null; { Vector3 p = G.U(m.transform.position); Shot("night", p + V(-2, 1.5, -3), p + V(0, 1.4, 0)); }
        m.gameObject.SetActive(false);

        // out of a player
        var burst = game.burst; Vector3 here = V(0, 0, 4), eye = here + V(0.4, 1.5, 4.2); here.y = World.FloorUnder(here + V(0, 1, 0)); game.playerApe.gameObject.SetActive(true); burst.Begin(game.playerApe, here, 0); game.playerApe.gameObject.SetActive(false);
        float[] when = { 8.0f, 8.9f, 9.5f, 10.2f, 11.2f, 13, 14.5f, 16, 17.5f, 19, 20.3f, 21.5f, 22.3f }; int k = 0; float furthest = 0, strayed = 0; var apart = new float[burst.bones.Length, burst.bones.Length]; Sun.Fixed = 360;
        for (float s = 0; s < 23; s += Dt) { burst.Step(Dt, t += Dt, eye, V(0, 0, -1)); if (k < 1) strayed = 0; for (int i = 0; s > 13 && s < 19 && i < burst.bones.Length; i++) for (int q = 0; q < i; q++) if (burst.strand[i] == burst.strand[q]) { float d = Vector3.Distance(burst.bones[i].position, burst.bones[q].position); if (s < 13.03f) apart[i, q] = d; else strayed = Mathf.Max(strayed, Mathf.Abs(d - apart[i, q])); } if (burst.beastRoot != null && s > 13 && s < 19) furthest = Mathf.Max(furthest, new Vector2(burst.beastRoot.localPosition.x, burst.beastRoot.localPosition.z).magnitude); if (k < when.Length && s >= when[k]) { Shot($"burst{k:00}", eye, here + V(0, 1.1, 0), 62); k++; } }
        Say($"{burst.strand.Distinct().Count()} pieces and strings; {string.Join(", ", Enumerable.Range(0, burst.bones.Length).GroupBy(i => burst.strand[i]).Where(g => g.Count() > 1).Select(g => g.Count()))} bones in the long ones");
        Say($"out of a player: it walks up to {furthest:F2} m from where it came out, {burst.legs.Steps} steps, slipped {burst.legs.Slid * 1000:F1} mm; strings stretched by {strayed * 100:F1} cm; legs gone afterwards {!burst.legs.skin.enabled}");
        Sun.Fixed = null; Say("leg check done");
    }
}
