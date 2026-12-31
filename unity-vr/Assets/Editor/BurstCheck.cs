using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

// Plays the shapeshifter without a headset: touched, frightened, torn open, gone, and the monkey back again. Prints what happened and saves pictures.
// BURST_AT: seconds to take pictures of, separated by spaces. FILM_DIR: every frame of the whole scene, 24 for each second.
public static class BurstCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static string Dir => Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

    public static void MakeAndRun() { SceneMaker.Make(); Run(); }
    public static void MakeAndLook() { SceneMaker.Make(); Look(); }
    public static void MakeAndAll() { SceneMaker.Make(); Look(); Run(); }

    static Game Open()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); Directory.CreateDirectory(Dir);
        var game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.updateLabel.text = ""; return game;
    }

    // The whole way, as in the game.
    public static void Run()
    {
        var game = Open(); var it = game.burst; var buddy = new Buddy(game.buddyApe); Vector3 me = V(0, 0.95, 0), view = V(0, 0, -1); float t = 0; bool there = true;
        for (int i = 0; i < 3; i++) it.Step(Dt, t, me, view, true, buddy, game.buddyApe, game.playerApe); Say($"drawn once behind the black: switched off again {!it.gameObject.activeSelf && !it.Busy}");
        var skins = new[] { it.skin, it.face, it.gore, it.monster }.Cast<SkinnedMeshRenderer>().ToArray();
        Say($"shapeshifter: {string.Join(", ", skins.Select(s => $"{s.transform.parent.name}/{s.name} {s.sharedMesh.triangles.Length / 3}"))} triangles, {it.bones.Length} + {it.beast.Length} bones, {it.drops.GetComponent<MeshFilter>().sharedMesh.vertexCount / 4} drops, switched off at the start {!it.gameObject.activeSelf}");
        foreach (var h in game.playerApe.hands) h.position = new Vector3(0, -50, 0);
        void Step() { t += Dt; there = it.Step(Dt, t, me, view, true, buddy, game.buddyApe, game.playerApe); game.buddyApe.gameObject.SetActive(there); if (there) buddy.Step(Dt, t, me); }
        for (int i = 0; i < 72 * 8; i++) Step();
        float before = Vector3.Distance(me, buddy.pos); bool calm = !it.Busy && !buddy.scared;
        // a hand near it but not on it, then on its chest
        game.playerApe.hands[1].position = game.buddyApe.body.position + game.buddyApe.body.forward * -0.5f; Step(); bool near = buddy.scared;
        game.playerApe.hands[1].position = game.buddyApe.body.position - game.buddyApe.body.up * 0.2f; Step(); bool felt = buddy.scared; float at = t;
        while (!it.Busy && t < at + 5) Step();
        Vector3 spot = G.U(it.transform.position);
        Say($"touch: keeps calm alone {calm}, a hand 50 cm away does nothing {!near}, a hand on it frightens it {felt}; it starts {t - at:F1} s later, {before:F1} m away before and {Vector2.Distance(new Vector2(me.x, me.z), new Vector2(spot.x, spot.z)):F1} m after; the monkey is hidden {!game.buddyApe.gameObject.activeSelf}");
        // the whole show
        var clock = new System.Diagnostics.Stopwatch(); int frames = 0; var mesh = new Mesh(); var list = new System.Collections.Generic.List<Vector3>(); float low = 9, high = 0, close = 9, bad = 0, bad2 = 0, all = 0, deep = 0; Vector3 last = default; float jump = 0, jumpAt = 0; string deepest = "", lowest = "";
        while (it.Busy && frames < 72 * 80)
        {
            clock.Start(); Step(); clock.Stop(); frames++; float now = it.Now; if (!it.Busy) break;
            if (it.monster.enabled && now < Burst.Sinks) { var h = it.beast[4].position; if (now > Burst.Tears + 0.1f) { float d = (h - last).magnitude / Dt; if (d > jump) { jump = d; jumpAt = now; } } last = h; close = Mathf.Min(close, Vector3.Distance(h, G.U(me))); }
            if (frames % 24 != 0 || now > Burst.Sinks + 1) continue;
            foreach (var s in skins.Where(s => s.enabled))
            {
                s.BakeMesh(mesh, true); mesh.GetVertices(list); var m = s.transform.localToWorldMatrix; bool beast = s == it.monster;
                foreach (var v in list) { var p = m.MultiplyPoint3x4(v); if (float.IsNaN(p.x + p.y + p.z) || (p - it.transform.position).magnitude > 6) bad++; float under = World.FloorUnder(G.U(p) + V(0, 0.3, 0)) - p.y; if (now >= Burst.Sinks) continue; if (beast) { if (now > 6 && -under < low) { low = -under; Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out var hit, 3, 1, QueryTriggerInteraction.Ignore); lowest = $"{now:F1} s, {G.U(p)}, on {(hit.collider ? hit.collider.name : "nothing")}"; } high = Mathf.Max(high, p.y); } else if (now > 10 && s.enabled) { all++; if (under > 0.05f) { bad2++; if (under > deep) { deep = under; deepest = $"{s.name} at {now:F1} s"; } } } }
            }
        }
        Say($"show: {frames * Dt:F0} s, {clock.Elapsed.TotalMilliseconds * 1000 / frames:F0} us a frame, places that make no sense {bad}, the monster's lowest point {low * 100:F1} cm from the ground ({lowest}), highest {high:F2} m, its head comes within {close:F2} m of you and moves {jump:F1} m/s at most (at {jumpAt:F1} s), {bad2 / all * 100:F2} % of the remains more than 5 cm in the ground, at most {deep * 100:F1} cm ({deepest})");
        Say($"afterwards: the monkey is back {there}, {Vector3.Distance(me, buddy.pos):F1} m away and {Vector3.Angle(view, buddy.pos - me):F0} degrees from where you look; all switched off {!it.gameObject.activeSelf}, red light off {game.mood.guestPower == 0}");
        foreach (var h in game.playerApe.hands) h.position = new Vector3(0, -50, 0);
        at = t; while (!it.Busy && t < at + 400) { view = (buddy.pos - me).normalized; Step(); } float alone = t - at; for (int i = 0; i < 72 * 6; i++) Step();
        bool busy = it.Busy; there = it.Step(Dt, t, me, view, false, buddy, game.buddyApe, game.playerApe);
        Say($"left alone with it: starts by itself after {alone:F0} s {busy}; when you join a server in the middle of it, it stops {!it.Busy && !it.gameObject.activeSelf && !there && game.mood.guestPower == 0}");
        // in odd places: on a hill, by the fence, between toys
        foreach (var (name, p) in new[] { ("by the fence", V(0, 0, 57)), ("in the corner", V(-57, 0, -57)), ("by the slide", V(4, 0, -20)), ("on the mat", V(-10.5, 0, 10)) })
        {
            it.Stop(); buddy.Appear(p + V(0, World.FloorUnder(p + V(0, 1, 0)), 0)); Vector3 to = (V(0, 0, 0) - p).normalized; me = p + to * 1.2f + V(0, 0.95, 0); for (int i = 0; i < 72; i++) Step();
            it.Frighten(); at = t; while (!it.Busy && t < at + 5) Step(); for (int i = 0; i < 72 * 13; i++) Step();
            Say($"{name}: starts after {13} s of film at {G.U(it.transform.position)}, {Vector2.Distance(new Vector2(me.x, me.z), new Vector2(it.transform.position.x, -it.transform.position.z)):F1} m from you, still {it.Busy}");
        }
        it.Stop(); Say("shapeshifter done");
    }

    // Pictures: what you see when it happens in front of you.
    public static void Look()
    {
        var game = Open(); var it = game.burst; game.playerApe.gameObject.SetActive(false); var buddy = new Buddy(game.buddyApe); Vector3 stand = V(1.5, 0, 3.5); buddy.Appear(stand + V(0, World.FloorUnder(stand + V(0, 1, 0)), 0)); Vector3 me = stand + V(-0.5, 0.95, -2.65); me.y += World.FloorUnder(me);
        for (int i = 0; i < 400; i++) buddy.Step(Dt, 4 + i * Dt * 0.01f, me);
        var cam = game.cam; var it2 = it.transform;
        void Snap(string file, string view, float t, int wide = 960, int high = 720)
        {
            Vector3 L(double x, double y, double z) => it2.TransformPoint(V(x, y, -z)); Vector3 p = G.U(me), aim = L(0, 0.75, 0);
            if (view == "near") { p = L(0.35, 0.85, 1.5); aim = L(0, 0.45, 0); } else if (view == "side") { p = L(2.7, 1.0, 1.2); aim = L(0, 0.7, 0.25); } else if (view == "wide") { p = L(-1.6, 1.4, 3.4); aim = L(0, 0.95, 0.2); } else if (view == "top") { p = L(0.6, 2.3, 2.0); aim = L(0, 0, 0.4); } else if (view == "up") aim = L(0, 1.25, 0); else if (view == "head") { p = it.beast[4].position + it2.rotation * V(-0.25, 0.1, -1.1); aim = it.beast[4].position; } else if (view == "guts") { p = L(0.25, 0.55, 1.35); aim = L(0.02, 0.05, 0.62); }
            cam.fieldOfView = view == "eye" || view == "up" ? 72 : 50; cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(aim - p)); game.mood.Step(t, G.U(p), G.U((aim - p).normalized)); Checks.Shoot(cam, file, wide, high);
        }
        it2.SetPositionAndRotation(G.U(buddy.pos), Quaternion.identity); Vector3 way = me - buddy.pos; float yaw = Mathf.Atan2(way.x, way.z); G.Place(it2, buddy.pos, G.Turn(G.Up, yaw));
        Snap(Dir + "/b_live.png", "near", 4);
        it.Begin(game.buddyApe, buddy.pos, yaw); game.buddyApe.gameObject.SetActive(false); Snap(Dir + "/b_start.png", "near", 4);
        string film = Environment.GetEnvironmentVariable("FILM_DIR");
        if (film != null) { Directory.CreateDirectory(film); for (int i = 0; i < 24 * 23; i++) { it.Show(i / 24f, 1 / 24f, 4 + i / 24f, me); Snap($"{film}/f_{i:0000}.png", i > 24 * 8 ? "up" : "eye", 4 + i / 24f, 800, 600); } return; }
        foreach (var part in (Environment.GetEnvironmentVariable("BURST_AT") ?? "eye 0.4 1.5 2.6 3.1 3.6 4.1 4.6 5.2 6.2 7 8 9.2 10.8 11.6 14 21 near 2.2 2.9 3.3 3.8 4.4 5 side 3.5 5.2 6.4 7.8 9 11.5 top 4.2 6 13 40").Split(' ').Aggregate(("eye", 0), (state, word) =>
        {
            if (!float.TryParse(word, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float now)) return (word, 0);
            it.Show(now, 0, 4 + now, me); Snap($"{Dir}/b_{state.Item1}_{now:00.0}.png", state.Item1, 4 + now); return state;
        }).Item1.Take(0)) { }
        Say("shapeshifter pictures done");
    }
}
