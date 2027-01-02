using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

// Films what was made, with the real game, for a video: one folder of pictures for each scene, and a list of the sounds that were heard. SHOT_DIR: where they go.
// model-src/showcase.py turns that into a video. Each method is one topic.
public static class Showcase
{
    const float Dt = 1f / 72; const int Each = 3, Wide = 1280, High = 720; // 24 pictures a second
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    static Vector3 Floor(Vector3 p) { p.y = World.FloorUnder(p + V(0, 2, 0)); return p; }
    static bool Free(Vector3 p) => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 57 && World.FloorUnder(p + V(0, 2, 0)) < 0.35f && World.Clear(Floor(p) + V(0, 1, 0), 0.5f);

    static Game game; static NestCheck.Player me; static string dir; static float t; static int died;

    // The hunter: how it catches, how it comes down, and its eyes.
    public static void Hunter()
    {
        Open(); var r = new System.Random(21);
        Chase("1 you run straight away", 360, 5, 6, (p, d, s) => p + d * 5 * s, r, false);
        Chase("2 you run in circles", 360, 8, 8, (p, d, s) => p + V(Mathf.Cos(s * 2) - 1, 0, Mathf.Sin(s * 2)) * 2.5f, r, false);
        Chase("3 you run zigzag", 360, 5, 7, (p, d, s) => p + d * 3.2f * s + Vector3.Cross(d, Vector3.up) * (Mathf.Abs(Mathf.Repeat(s, 1.2f) - 0.6f) - 0.6f) * 6, r, false);
        Chase("4 you hop", 360, 5, 7, (p, d, s) => p + d * 4 * s + V(0, 1.2f * Mathf.Sin(Mathf.PI * Mathf.Repeat(s, 1)), 0), r, false);
        Chase("5 what you see at night", 0, 5, 7, (p, d, s) => p + d * 5 * s, r, true);
        int made = 0;
        for (int i = 0; i < 60000 && made < 3; i++)
        {
            Vector3 p = V(r.NextDouble() * 90 - 45, 8, r.NextDouble() * 90 - 45); p.y = World.FloorUnder(p); if (p.y < 2.3f || p.y > 4.6f || !World.Clear(p + V(0, 1, 0), 0.4f)) continue; float q = (float)r.NextDouble() * 6.283f; Vector3 d = V(Mathf.Sin(q), 0, Mathf.Cos(q)), side = Vector3.Cross(d, Vector3.up);
            if (Enumerable.Range(4, 12).Any(k => !Free(p + d * k)) || World.Sweep(p + V(0, 1, 0), p + d * 4 + V(0, 1, 0), 0.25f, out _)) continue; Vector3 eye = default; foreach (float e in new[] { 1f, -1f }) { Vector3 c = p + d * 6 + side * 8 * e; c.y = 3.6f; if (World.Clear(c, 0.4f) && !World.Sweep(c, p + V(0, 0.8, 0), 0.2f, out _) && !World.Sweep(c, Floor(p + d * 6) + V(0, 0.7, 0), 0.2f, out _) && !World.Sweep(c, Floor(p + d * 2.5f) + V(0, 1, 0), 0.1f, out _)) eye = c; } if (eye == default) continue;
            if (Down($"{6 + made} you go down, it follows{(made == 0 ? "" : " " + (made + 1))}", p, d, eye)) made++;
        }
        Eyes("8b eyes before", 0, true); Eyes("9 eyes now, night", 0, false); Eyes("9b eyes now, day", 360, false);
        Sun.Fixed = null; Debug.Log("[check] showcase done");
    }

    // The music and the sounds of the hunter.
    public static void Voice()
    {
        Open(); var bells = me.bells; var r = new System.Random(21);
        Roam("1 looks for somebody", 16.5f, s => 5.5f); Roam("2 you walk away", 11, s => Mathf.Lerp(4, 40, s / 9));
        Chase("3 it sees you", 360, 12, 7, (p, d, s) => p + d * 3 * s, r, false); Chase("4 it leaps", 360, 5, 7, (p, d, s) => p + d * 4 * s + V(0, 1.2f * Mathf.Sin(Mathf.PI * Mathf.Repeat(s, 1)), 0), r, false);
        for (int i = 0, made = 0; i < 60000 && made < 1; i++) if (Tall(r, out var p, out var d, out var eye) && Up("5 it climbs", p, d, eye)) made++;
        Chase("6 what you hear at night", 0, 9, 7, (p, d, s) => p + d * 5 * s, r, true);
        Sun.Fixed = null; Debug.Log("[check] showcase done");
    }

    // The endless tunnels: you walk, turn and look as you would, and see it with your own eyes.
    public static void Tunnels_()
    {
        Open(); Sun.Fixed = 0; var it = game.tunnels; var bells = me.bells; var hands = me.hands; me.ape.gameObject.SetActive(true); Vector2Int start; List<Vector2Int> way; Vector3 C(Vector2Int c) => Tunnels.Centre(c); int sank = 0; it.Sank += () => sank++;
        int found = Enumerable.Range(0, 256).First(k => { Tunnels.Arrive((byte)k); var w = TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), Tunnels.IsHall); return w.Count is > 9 and < 15 && w.Any(Tunnels.IsLow); }); Tunnels.Arrive((byte)found); start = Tunnels.At(Tunnels.Spot(0)); way = TunnelCheck.Path(start, Tunnels.IsHall);
        Vector3 Eye() => me.loco.Head; float beat = 0; Quaternion look = Quaternion.identity; bool real = true;
        // one step of the game with you in it
        void One(Vector3 to, float turn, bool hunts) { look = Quaternion.Slerp(look, Quaternion.LookRotation(-to.normalized, Vector3.up), 1 - Mathf.Exp(-Dt * turn)); me.view = look; it.Step(Dt, t, me.loco, real); me.there = hunts; Step(); me.ape.gameObject.SetActive(false); Film(Eye(), Eye() + look * G.Forward, 78); }
        // along the middle of these cells, this fast. back: you look over your shoulder
        void Go(List<Vector2Int> cells, float fast, float seconds, bool hunts, Func<float, bool> back = null, Func<bool> stop = null)
        {
            var line = cells.Select(c => C(c) + V(0, 0.3, 0)).ToList(); Vector3 P(float far) { for (int k = 0; k + 1 < line.Count; k++) { if (far <= 8) return Vector3.Lerp(line[k], line[k + 1], far / 8); far -= 8; } return line[^1]; }
            float gone = 0; for (float s = 0; s < seconds && gone < (line.Count - 1) * 8 - 2.4f && !(stop?.Invoke() ?? false); s += Dt)
            {
                gone += fast * Dt; Vector3 at = (P(gone - 0.9f) + P(gone) + P(gone + 0.9f)) / 3, on = P(gone + 2.6f) - at; at.y = 0.3f + 0.05f * Mathf.Abs(Mathf.Sin(gone * 1.9f)); me.loco.Teleport(at); if (Mathf.FloorToInt(gone / 1.5f) != Mathf.FloorToInt((gone - fast * Dt) / 1.5f)) Sounds.Play(Tunnels.IsLow(Tunnels.At(at)) ? "splash" : "stone", at, 0.45f, 1, 1);
                Vector3 to = on + V(0, -0.1, 0); if (back != null && back(s)) to = -on; One(to, back != null ? 7 : 4, hunts);
            }
        }
        me.loco.headLocal = V(0, 1.15, 0); bells.Hush(); me.loco.Teleport(Tunnels.Spot(0)); it.Ready(Eye()); look = Quaternion.LookRotation(-(C(way[1]) - C(way[0])).normalized, Vector3.up);
        me.grasp.gameObject.SetActive(true); Begin("1 arrive"); Sounds.Play("splash", null, 0.9f, 0.7f); me.grasp.Tell("LEVEL 2", "", 4); me.loco.Teleport(C(start) + V(0, 0.3, 0)); for (float s = 0; s < 5; s += Dt) { Vector3 f = (C(way[1]) - C(way[0])).normalized; One(G.Turn(G.Up, 0.9f * Mathf.Sin(s * 1.3f)) * f, 5, false); } End();
        me.grasp.gameObject.SetActive(false); Begin("2 walk"); Go(way.Take(way.Count - 1).ToList(), 4.2f, 24, false); End();
        // each kind once more
        foreach (var (name, f) in new (string, Func<Vector2Int, bool>)[] { ("3 crossing", c => Tunnels.Shape(c) == 15), ("4 dead end", c => Tunnels.Shape(c) == 2 && Tunnels.Shape(c + new Vector2Int(1, 0)) == 10), ("5 low", c => Tunnels.Shape(c) == 32), ("6 failing lamp", c => Tunnels.LampOf(c) == 2 && Tunnels.Shape(c) == 5) })
        {
            var c = TunnelCheck.Path(start, f)[^1]; var d = Enumerable.Range(0, 4).First(k => (Tunnels.Open(c) >> k & 1) != 0); var step = new[] { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) }[d]; Vector3 side = C(step) - C(Vector2Int.zero); it.Ready(C(c)); me.loco.Teleport(C(c) + side * 0.95f); look = Quaternion.LookRotation(side.normalized, Vector3.up); bool stays = name[0] is '3' or '6'; for (int k = 0; k < 30; k++) it.Step(Dt, t, me.loco, true);
            Begin(name); for (float s = 0; s < (name[0] == '6' ? 8 : 5); s += Dt) { float k = name[0] == '5' ? s * 0.4f : name[0] == '6' ? 0.1f : s * 0.13f; me.loco.Teleport(C(c) + side * (0.95f - k) + V(0, 0.3, 0)); One(G.Turn(G.Up, name[0] == '3' ? 1.1f * Mathf.Sin(s * 1.6f) : 0) * -side.normalized + V(0, -0.05, 0), 5, false); } End();
        }
        // you run and shout: nothing comes
        {
            var loop = TunnelCheck.Path(start, c => Tunnels.At(Tunnels.Centre(c)) is var d && Mathf.Abs(d.x - start.x) + Mathf.Abs(d.y - start.y) > 9 && !Tunnels.IsHall(d)); it.Ready(C(start)); bells.Voice = _ => 1; bells.Wake(C(start)); look = Quaternion.LookRotation(-(C(loop[1]) - C(loop[0])).normalized, Vector3.up); Begin("7 loud"); Go(loop, 6.5f, 12, true, s => s % 4 > 2.4f); End(bells.Out ? "SOMETHING CAME" : "nothing came");
        }
        // the way out
        {
            var hall = way[^1]; it.Ready(C(way[^3])); me.loco.Teleport(C(way[^3]) + V(0, 0.3, 0)); look = Quaternion.LookRotation(-(C(way[^2]) - C(way[^3])).normalized, Vector3.up); Begin("A hall"); Go(way.Skip(way.Count - 3).ToList(), 3.6f, 9, false); sank = 0; Vector3 a = me.loco.Head, b = C(hall) + V(0, 2.2, 0);
            for (float s = 0; s < 2.5f; s += Dt) One(C(hall) + V(0, 0.7 + 2.2 * G.Smooth(0.8f, 2.0f, s), 0) + V(1.5, 0, 1.5) * Mathf.Sin(s * 1.2f) - Eye(), 4, false); Vector3 f = look * G.Forward;
            for (float s = 0; s < 1.2f && sank == 0; s += Dt) { me.loco.Teleport(Vector3.Lerp(a, b, G.Smooth(0, 0.6f, s)) - V(0, 1.15 + (s > 0.6f ? (s - 0.6f) * (s - 0.6f) * 9 : 0), 0)); One(C(hall) + V(0, 0.4, 0) - Eye() + f * 0.3f, 6, false); }
            me.grasp.gameObject.SetActive(true); me.loco.Teleport(Game.StartSpot(0)); me.grasp.Shut = 1; me.grasp.Tell("LEVEL 1", "", 4); Sounds.Play("splash", null, 1, 0.55f); look = Quaternion.identity; Sun.Fixed = 360; for (float s = 0; s < 4; s += Dt) { me.grasp.Shut = Mathf.MoveTowards(me.grasp.Shut, 0, Dt * 1.5f); One(G.Turn(G.Up, 0.4f * Mathf.Sin(s)) * G.Forward, 5, false); } End($"in the water {sank > 0}");
        }
        // and there they still are
        LevelOne();
        Sun.Fixed = null; Debug.Log("[check] showcase done");
    }
    // The black goo of the tunnels: how it comes, hunts, grabs and eats, with your own eyes and from outside. SCENES: only these, by the first letter of their names.
    public static void Goo_()
    {
        Open(); me.Below(game, true, 3); Sun.Fixed = 0; var goo = me.goo; var blood = me.arms.blood; var limb = me.arms.Mine; goo.soonest = goo.latest = 1e6f; Tunnels.Arrive(3); string only = (Environment.GetEnvironmentVariable("SCENES") ?? "").Replace(" ", ""); Action shoot = null;
        Vector3 C(Vector2Int c) => Tunnels.Centre(c); Vector3 Along(int d) => (C(Tunnels.Steps[d]) - C(Vector2Int.zero)).normalized; bool Has(string n) => only == "" || only.Contains(n[0]); float Off() => -goo.look.At(me.loco.Head - V(0, 0.35, 0));
        const System.Reflection.BindingFlags Inner = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; void Put(string name, object x) => typeof(Goo).GetField(name, Inner).SetValue(goo, x); void Is(string name, object x) => typeof(Goo).GetProperty(name).SetValue(goo, x);
        void Own(float view = 84) => Film(me.loco.Head, me.loco.Head + me.view * G.Forward, view);
        void Play(float s, Action each = null) { for (float e = t + s; t < e;) { Step(); each?.Invoke(); shoot?.Invoke(); } }
        void Turn(Vector3 to, float quick) => me.view = Quaternion.Slerp(me.view, Quaternion.LookRotation(-to.normalized, Vector3.up), 1 - Mathf.Exp(-Dt * quick));
        void Run(float gone) { for (int i = 0; i < 2; i++) { float a = Mathf.Sin(gone * 2.1f + i * Mathf.PI); me.put[i] = new Pose3(me.loco.Head + me.view * V(i == 0 ? -0.28 : 0.28, -0.36 + 0.08 * Mathf.Abs(a), -0.42 - 0.16 * a), me.view); } }
        // it leaves you alone; it stays where it is
        void Spare() => ((Dictionary<byte, float>)typeof(Goo).GetField("spared", Inner).GetValue(goo))[me.net.MyNumber] = 1e6f; void Rest() { Put("goes", false); Put("rest", 1e6f); }
        void Fresh() { shoot = null; me.grasp.Shut = 0; goo.Clear(); me.mimic.Free(); blood.Clear(); me.arms.Died(); me.there = true; me.put[0] = me.put[1] = null; me.grips = null; me.voice = 0; me.grasp.gameObject.SetActive(false); me.ape.gameObject.SetActive(true); }
        // a straight tunnel with a burning lamp, so many cells long
        bool Straight(Vector2Int c, int d, int cells) => Enumerable.Range(0, cells).All(k => Tunnels.Shape(c + Tunnels.Steps[d] * k) == (d % 2 == 0 ? 5 : 10) && !Tunnels.IsHall(c + Tunnels.Steps[d] * (k + 1))) && !Tunnels.IsHall(c - Tunnels.Steps[d]);
        (Vector2Int c, int d) Line(int cells) { var c = TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), c => Tunnels.LampOf(c) == 1 && Enumerable.Range(0, 4).Any(d => Straight(c, d, cells)))[^1]; return (c, Enumerable.Range(0, 4).First(d => Straight(c, d, cells))); }
        // you stand in a straight tunnel, and it comes for you round the corner at its end, until it is so near. Returns where you are, and the way to it
        (Vector2Int c, int d) Meet(int cells, float near)
        {
            var all = new List<Vector2Int>(); TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), c => { if (Tunnels.LampOf(c) == 1 && Enumerable.Range(0, 4).Any(d => Straight(c, d, cells) && !Straight(c, d, cells + 1))) all.Add(c); return all.Count >= 60; });
            foreach (var c in all) foreach (int d in Enumerable.Range(0, 4).Where(d => Straight(c, d, cells) && !Straight(c, d, cells + 1))) for (int k = 0; k < 3; k++)
            {
                Fresh(); GooCheck.Stand(me, C(c), C(c + Tunnels.Steps[d])); goo.Call(me.loco.Head); me.voice = 1; var from = Tunnels.At(goo.look.heart.Spot); Step(); if (goo.look.To(c + Tunnels.Steps[d]) >= goo.look.To(c)) continue;
                for (float e = t + 40; t < e && Off() > near;) Step(); if (Off() <= near && Off() > near - 0.5f && goo.look.To(c + Tunnels.Steps[d]) < goo.look.To(c)) return (c, d);
            }
            Debug.Log("[check] IT NEVER COMES LIKE THAT"); return Line(cells);
        }

        if (Has("1"))
        {
            var (c, d) = Meet(2, 13); Vector3 to = Along(d), at = me.loco.origin; Begin("1 comes");
            for (float s = 0, gone = 0; s < 12 && Off() > 1.1f; s += Dt) { float fast = 1.7f * G.Smooth(2.5f, 3.5f, s); gone += fast * Dt; me.loco.Teleport(at - to * gone + V(0, 0.03 * Mathf.Abs(Mathf.Sin(gone * 2)), 0)); Turn(G.Turn(G.Up, 0.10f * Mathf.Sin(s * 0.9f)) * to, 5); Step(); Own(); } End($"{Off():F1} m away");
        }
        if (Has("2"))
        {
            var (c, d) = Meet(2, 5); Spare(); Put("eaten", 0.45f); for (float e = t + 9; t < e;) { Put("eaten", 0.45f); Step(); } Rest(); me.ape.gameObject.SetActive(false); Vector3 to = Along(d), side = Vector3.Cross(to, Vector3.up), at = C(c) + V(0, Tunnels.Ledge, 0); Begin("2 eyes and hands");
            // first close to an eye, then to a hand: the biggest ones on the walls. They follow you
            T Of<T>(string name) => (T)typeof(GooLook).GetField(name, Inner).GetValue(goo.look); var eyes = Of<Vector4[]>("eyes"); var hands = Of<Vector4[]>("hands"); int count = goo.look.HandsOut;
            void Close(Vector4[] all, int each, int normal, int big, int many, float far, float seconds, float view, int look)
            {
                int best = Enumerable.Range(0, many).Where(i => G.U(all[i * each]).y is > 0.9f and < 2.3f && Mathf.Abs(all[i * each + normal].y) < 0.5f && Vector3.Distance(G.U(all[i * each]), C(c)) < 7).OrderByDescending(i => all[i * each + big].w).FirstOrDefault(); Vector3 spot = G.U(all[best * each]), n = G.U(all[best * each + normal]), aside = Vector3.Cross(n, Vector3.up).normalized, on = G.U(all[best * each + look]);
                for (float s = 0; s < seconds; s += Dt) { int i = Enumerable.Range(0, many).OrderBy(i => (G.U(all[i * each]) - spot).sqrMagnitude).First(); spot = G.U(all[i * each]); on = Vector3.Lerp(on, G.U(all[i * each + look]), 1 - Mathf.Exp(-Dt * 5)); Vector3 eye = spot + n * far + aside * (far * 0.55f * Mathf.Sin(s * 1.5f)) + V(0, 0.06 + 0.10 * Mathf.Sin(s * 0.9f), 0); me.loco.Teleport(eye - V(0, 0.95, 0)); me.view = Quaternion.LookRotation(-(on - eye).normalized, Vector3.up); Step(); me.ape.gameObject.SetActive(false); Own(view); }
            }
            Close(eyes, 3, 2, 0, GooLook.Eyes, 0.62f, 3.4f, 50, 0); Close(hands, 5, 1, 1, count, 1.35f, 4, 62, 2); me.view = Quaternion.LookRotation(-side, Vector3.up); Turn(side, 99);
            for (float s = 0; s < 7; s += Dt) { me.loco.Teleport(at + side * (0.55f * Mathf.Sin(s * 0.5f)) + to * (0.25f * s - 1)); Turn(G.Turn(G.Up, s * 0.9f) * side + V(0, 0.28 * Mathf.Sin(s * 0.8f) - 0.05, 0), 6); Step(); me.ape.gameObject.SetActive(false); Own(58); } End($"{goo.look.EyesOpen} eyes, {goo.look.HandsOut} hands");
        }
        if (Has("3"))
        {
            var start = Tunnels.At(Tunnels.Spot(0)); var cells = TunnelCheck.Path(start, c => Mathf.Abs(c.x - start.x) + Mathf.Abs(c.y - start.y) > 9 && !Tunnels.IsHall(c)); var line = cells.Select(c => C(c) + V(0, Tunnels.Ledge, 0)).ToList(); Vector3 P(float far) { far = Mathf.Max(0, far); for (int k = 0; k + 1 < line.Count; k++) { if (far <= 8) return Vector3.Lerp(line[k], line[k + 1], far / 8); far -= 8; } return line[^1]; }
            for (int k = 0; k < 80; k++) { Fresh(); GooCheck.Stand(me, line[2], line[3]); goo.Call(me.loco.Head); me.voice = 1; for (float e = t + 40; t < e && Off() > 3.2f;) Step(); if (Off() <= 3.2f && goo.look.To(cells[1]) < goo.look.To(cells[3])) break; }
            Begin("3 hunts"); Put("since", 99f); for (float s = 0, gone = 16; s < 11 && gone < line.Count * 8 - 14 && !goo.Holds; s += Dt) { gone += 2.75f * Dt; Vector3 at = (P(gone - 0.9f) + P(gone) + P(gone + 0.9f)) / 3, on = P(gone + 2.6f) - P(gone - 0.5f); at.y = Tunnels.Ledge + 0.05f * Mathf.Abs(Mathf.Sin(gone * 1.9f)); me.loco.Teleport(at); if (Mathf.FloorToInt(gone / 1.5f) != Mathf.FloorToInt((gone - 2.75f * Dt) / 1.5f)) Sounds.Play("stone", at, 0.45f, 1, 1); Turn((s % 4.2f > 1.1f ? -on : on) + V(0, -0.15, 0), 7); Run(gone); Step(); Own(); } End($"{Off():F1} m behind you, caught {goo.Holds}");
        }
        if (Has("4"))
        {
            var (c, d) = Meet(2, 3); me.voice = 1; me.grasp.gameObject.SetActive(true); int before = me.died; float end = -1; Begin("4 grabs you");
            for (float s = 0; s < 14 && (end < 0 || s < end); s += Dt) { if (!goo.Holds && end < 0) Turn(Along(d) + V(0, -0.12, 0), 4); Step(); if (me.died > before) me.grasp.Shut = 1; Own(88); if (end < 0 && me.died > before) end = s + 0.9f; } End($"dead {me.died - before}");
        }
        if (Has("5"))
        {
            var (c, d) = Line(2); Fresh(); Vector3 to = Along(d), side = Vector3.Cross(to, Vector3.up); me.ape.gameObject.SetActive(false); GooCheck.Stand(me, C(c) - to * 7, C(c)); var x = me.dummies.Spawn(C(c) + to * 0.6f + V(0, 1.2, 0)); x.mode = Dummies.Mode.Stay; Play(1); me.there = false; float Far() => -goo.look.At(x.Head - V(0, 0.35, 0));
            goo.Call(x.Head + to * 10); for (float e = t + 60; t < e && Far() > 2.4f;) Step(); Begin("5 outside"); Vector3 eye = C(c) - to * 1.6f + side * 0.9f + V(0, 1.75, 0), at = C(c) + to * 0.6f + V(0, 1.0, 0); float end = -1; var free = (System.Collections.IList)typeof(GooLook).GetField("wave", Inner).GetValue(goo.look); void Aside() { for (int i = free.Count - 1; i >= 0; i--) { var h = (Vector3)free[i].GetType().GetField("wrist").GetValue(free[i]); if (Vector3.Distance(h, eye) < 1.5f || Vector3.Distance(h, Vector3.Lerp(eye, at, 0.5f)) < 0.8f) free.RemoveAt(i); } } for (float s = 0; s < 15 && (end < 0 || s < end); s += Dt) { Aside(); Step(); me.ape.gameObject.SetActive(false); Film(eye, at, 66); if (end < 0 && x.Gone) end = s + 1.5f; } End($"gone {x.Gone}, arms in it {goo.Limbs}"); me.dummies.Clear();
        }
        if (Has("6") || Has("7"))
        {
            var (c, d) = Meet(2, 2.5f); Vector3 to = Along(d), side = Vector3.Cross(to, Vector3.up), at = me.loco.origin, start = at; Spare(); const float Near = 0.9f;
            // seen from outside you need the skin that others see, with a head
            var arms = me.arms; var skins = me.ape.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x => x.sharedMesh == arms.wholeOwn).ToList(); var old = (arms.wholeOwn, arms.bareOwn, arms.sides[0].own, arms.sides[1].own); arms.wholeOwn = arms.whole; arms.bareOwn = arms.bare; foreach (var x in arms.sides) x.own = x.body; foreach (var x in skins) x.sharedMesh = arms.whole;
            var extra = game.otherApe.head.Cast<Transform>().Select(x => UnityEngine.Object.Instantiate(x.gameObject, me.ape.head, false)).ToList(); var tucked = typeof(Ape).GetField("tucked", Inner); tucked.SetValue(me.ape, false); void Head() => me.ape.PoseHead(new Pose3(me.loco.Head - V(0, 0.15f, 0), me.view * G.Turn(G.Up, Mathf.PI)));
            // it comes on, and you stay just in front of it
            void Keep() { if (Off() < Near && Vector3.Dot(start - at, to) < 5) { Vector3 by = -to * Mathf.Min(1.6f * Dt, Near - Off()); at += by; me.loco.Teleport(at); for (int i = 0; i < 2; i++) if (me.put[i] is Pose3 h) me.put[i] = new Pose3(h.p + by, h.q); } Turn(to + V(0, -0.35, 0), 5); } for (float e = t + 4; t < e && Off() > Near;) { Keep(); Step(); } Rest(); for (float e = t + 1; t < e;) { Keep(); Step(); }
            Begin("6 blood"); shoot = () => { Keep(); Head(); Film(at - side * 1.4f - to * 0.9f + V(0, 1.5, 0), at + to * 0.8f + V(0, 0.45, 0), 70); }; Play(0.6f); GooCheck.Rip(me, Play); Play(3.6f); End($"{goo.Drunk:F2} m2 taken in");
            // and the arm after it. In the end one of its hands has the skin of yours
            int limbs = goo.Limbs; Vector3 look = limb.at[1], eye = at - side * 0.9f - to * 0.3f + V(0, 1.45, 0); float s0 = t; var hands = (System.Collections.IList)typeof(GooLook).GetField("wave", Inner).GetValue(goo.look); Begin("7 arm");
            shoot = () => { Head(); Vector3 on = limb.at[1]; if (goo.Limbs > limbs && t > s0 + 3.2f && hands.Count > 0) on = (Vector3)hands[0].GetType().GetField("wrist").GetValue(hands[0]); look = Vector3.Lerp(look, on, 1 - Mathf.Exp(-Dt * (t > s0 + 3.2f ? 3 : 9))); Film(eye, look, 60); }; Play(0.5f); GooCheck.Throw(me, to * 2.0f + V(0, 2.0, 0), Play); Play(5.2f); End($"arms in it {goo.Limbs - limbs}"); shoot = null;
            foreach (var x in extra) UnityEngine.Object.DestroyImmediate(x); tucked.SetValue(me.ape, true); (arms.wholeOwn, arms.bareOwn, arms.sides[0].own, arms.sides[1].own) = old; foreach (var x in skins) x.sharedMesh = arms.wholeOwn;
        }
        if (Has("8"))
        {
            var (c, d) = Meet(2, 5); Vector3 to = Along(d), side = Vector3.Cross(to, Vector3.up); Spare(); me.voice = 0; Put("since", 99f); Put("goes", false); Vector3 spot = me.loco.Head + to * 2.3f + side * 1.3f; spot.y = World.FloorUnder(spot); blood.Pool(spot, 2.4f); Begin("8 pool"); float end = -1; for (float s = 0; s < 16 && (end < 0 || s < end); s += Dt) { Turn(spot - me.loco.Head, 4); Step(); Own(70); if (end < 0 && blood.Pools == 0) end = s + 1.8f; } End($"pools left {blood.Pools}");
        }
        if (Has("9"))
        {
            var (c, d) = Line(3); Vector3 to = Along(d); Fresh(); GooCheck.Stand(me, C(c), C(c) + to * 8); Spare(); Put("heart", new GooLook.Heart { at = c + Tunnels.Steps[d], way = d, off = 6 }); Put("reach", 6f); Put("lived", 0f); Is("Now", Goo.Stage.Creeps); Rest(); for (float e = t + 3; t < e;) Step(); Begin("9 grows");
            for (float s = 0; s < 8.5f; s += Dt) { Put("eaten", 0.001f + G.Smooth(0.2f, 4.5f, s)); Is("Limbs", Mathf.RoundToInt(8 * G.Smooth(0.2f, 5, s))); Turn(G.Turn(G.Up, 0.15f * Mathf.Sin(s * 0.7f)) * to + V(0, -0.08, 0), 4); Step(); Own(); } End($"reaches {goo.look.reach:F1} m");
        }
        if (Has("A"))
        {
            var r = new System.Random(9); bool there = false;
            for (int k = 0; k < 12 && !there; k++)
            {
                Tunnels.Arrive((byte)r.Next(256)); Fresh(); var hall = TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), Tunnels.IsHall)[^1]; var ways = Enumerable.Range(0, 4).Where(d => (Tunnels.Open(hall) >> d & 1) != 0 && !Tunnels.IsHall(hall + Tunnels.Steps[d]) && !Tunnels.IsLow(hall + Tunnels.Steps[d])).ToList(); if (ways.Count == 0) continue; var w = Tunnels.Steps[ways[0]]; Vector3 to = (C(hall + w) - C(hall)).normalized;
                GooCheck.Stand(me, C(hall) + to * 1.6f, C(hall + w)); me.voice = 1; goo.Call(C(hall + w) + V(0, 1, 0)); if (!goo.There) goo.Call(me.loco.Head); for (float e = t + 45; t < e && !there;) { Step(); there = goo.look.At(C(hall) + to * 5.5f) > 0; } if (!there) continue;
                Begin("A hall"); Vector3 at = me.loco.origin; for (float s = 0; s < 5; s += Dt) { me.loco.Teleport(at + to * (0.5f * Mathf.Sin(s * 0.8f))); Turn(G.Turn(G.Up, 0.12f * Mathf.Sin(s * 0.9f)) * to, 5); Step(); Own(); } End($"caught {goo.Holds}");
            }
            if (!there) Debug.Log("[check] IT NEVER CAME TO A HALL"); Tunnels.Arrive(3);
        }
        if (Has("C"))
        {
            // its hands come, and you jump back in time
            var (c, d) = Meet(2, 2.5f); me.voice = 1; Vector3 to = Along(d), at = me.loco.origin; float gone = 0, away = -1; int missed = 0; Begin("C misses");
            for (float s = 0; s < 9 && (away < 0 || away < 2.2f); s += Dt) { if (goo.Now == Goo.Stage.Strikes && away < 0 && goo.Age > 0.12f) { away = 0; missed++; } if (away >= 0) { away += Dt; gone = 3.6f * G.Smooth(0, 0.35f, away) + 1.9f * Mathf.Max(0, away - 0.35f); me.loco.Teleport(at - to * gone); } Turn(to + V(0, -0.1, 0), 5); Step(); Own(80); } End($"missed {missed}, caught {goo.Holds}");
        }
        if (Has("B"))
        {
            var (c, d) = Meet(2, 2); Spare(); me.voice = 0; Vector3 to = Along(d); Begin("B drains"); for (float s = 0; s < 3.6f; s += Dt) { if (s >= 0.8f && s < 0.8f + Dt) goo.Call(me.loco.Head); Turn(to + V(0, -0.1, 0), 4); Step(); Own(); } End($"{goo.Now}");
        }
        // Somebody else is torn to pieces there, seen from where you like: you are told how long it has had them, where they hang, what is in front of them, what is on their left, and how they swing.
        void Tears(string name, Vector2Int c, int d, bool oneArm, Func<float, Vector3, Vector3, Vector3, Vector3, (Vector3 eye, Vector3 at, float view)> from)
        {
            Fresh(); me.dummies.Clear(); Vector3 to = Along(d); me.ape.gameObject.SetActive(false); GooCheck.Stand(me, C(c) - to * 7, C(c)); var x = me.dummies.Spawn(C(c) + to * 0.5f + V(0, 1.1, 0)); x.mode = Dummies.Mode.Stay; Play(1.5f); me.there = false;
            if (oneArm) { me.arms.Tug(x.ape, 1, x.ape.Posed(1).wrist, G.Up); var b = x.ape.Posed(1); Play(0.1f); me.arms.Tug(x.ape, 1, b.from + (b.wrist - b.from).normalized * 0.95f, G.Up); me.arms.Find(x.ape).heard = 1e9f; Play(0.1f); }
            goo.Call(x.Head + to * 10); float Far() => -goo.look.At(x.Head - V(0, 0.35, 0)); for (float e = t + 60; t < e && Far() > 1.9f;) Step(); var free = (System.Collections.IList)typeof(GooLook).GetField("wave", Inner).GetValue(goo.look); var who = new object[] { (byte)(Goo.Puppet + x.index), null }; var find = typeof(Goo).GetMethod("Find", Inner); var hang = typeof(Goo).GetMethod("Hang", Inner);
            Begin(name); Vector3 eye = default, at = default, hung = default; float view = 0, end = -1, had = 0;
            for (float s = 0; s < 18 && (end < 0 || s < end); s += Dt)
            {
                for (int i = free.Count - 1; i >= 0; i--) { var h = (Vector3)free[i].GetType().GetField("wrist").GetValue(free[i]); if (Vector3.Distance(h, eye) < 1.5f || Vector3.Distance(h, Vector3.Lerp(eye, at, 0.5f)) < 0.8f) free.RemoveAt(i); }
                // where they will hang is already known before it has them
                if (goo.Now != Goo.Stage.Holds && end < 0 && (bool)find.Invoke(goo, who)) hang.Invoke(goo, new[] { who[1] }); Step(); me.ape.gameObject.SetActive(false); if (goo.Now == Goo.Stage.Holds) had = goo.Since; else if (end >= 0) had += Dt;
                if (had > 0 && end < 0 && goo.Since < Goo.Drawn - 0.1f) hung = goo.Hung.Apply(V(0, -0.15, 0)) - goo.Place_; Vector3 front = V(Mathf.Sin(goo.Faces), 0, Mathf.Cos(goo.Faces)), p = had > 0 ? goo.Place_ : x.ape.Chest.p + V(0, 0.25, 0); var w = from(had, p, front, Vector3.Cross(front, G.Up), hung); float k = s == 0 ? 1 : 1 - Mathf.Exp(-Dt * 4); eye = Vector3.Lerp(eye, w.eye, k); at = Vector3.Lerp(at, w.at, k); view = Mathf.Lerp(view, w.view, k); Film(eye, at, view); if (end < 0 && x.Gone) end = s + 1.3f;
            }
            End($"gone {x.Gone}, had for {had:F1} s, arms in it {goo.Limbs}"); me.dummies.Clear();
        }
        Vector2Int Some(Func<Vector2Int, bool> f) => TunnelCheck.Path(Tunnels.At(Tunnels.Spot(0)), f)[^1];
        // the whole of them from the front, and when the head comes off, round to the side: there you see the head look at its body
        (Vector3, Vector3, float) Whole(float a, Vector3 p, Vector3 front, Vector3 side, Vector3 swing) { float k = G.Smooth(Goo.Beheads + 0.1f, Goo.Beheads + 1.3f, a); return (p + front * Mathf.Lerp(1.9f, 1.0f, k) + side * Mathf.Lerp(0.45f, 1.35f, k) + V(0, 0.1, 0), p + front * (0.42f * k) - V(0, 0.15, 0), Mathf.Lerp(76, 60, k)); }
        if (Has("D")) { var (c, d) = Line(2); Tears("D front", c, d, false, Whole); }
        if (Has("E"))
        {
            // near, where something gives way next: the neck, the one shoulder, the other one, the waist
            var (c, d) = Line(2); Tears("E close", c, d, false, (a, p, front, side, swing) =>
            {
                Vector3 on = p + swing + V(0, a < 0.6f ? 0 : a < Goo.Beheads + 0.45f ? 0.2f : a < Goo.Second + 0.35f ? 0.1f : -0.18f, 0) + side * (a < Goo.Beheads + 0.45f ? 0 : a < Goo.First + 0.35f ? 0.14f : a < Goo.Second + 0.35f ? -0.14f : 0); float by = a < Goo.Beheads + 0.45f ? -0.55f : a < Goo.First + 0.35f ? 0.6f : a < Goo.Second + 0.35f ? -0.6f : -0.3f;
                return (on + front * (a > Goo.Stretches ? 1.0f : 0.85f) + side * by + V(0, 0.22, 0), on, 62);
            });
        }
        if (Has("F")) { var (c, d) = Line(2); Tears("F one arm", c, d, true, (a, p, front, side, swing) => Whole(a, p, front, -side, swing)); }
        if (Has("G")) { var c = Some(c => Tunnels.IsLow(c) && Tunnels.Open(c) is 5 or 10); Tears("G low", c, Enumerable.Range(0, 4).First(d => (Tunnels.Open(c) >> d & 1) != 0), false, (a, p, front, side, swing) => (p + front * 1.75f + side * (0.5f + 0.08f * a), p + front * (0.05f * a) - V(0, 0.1, 0), 70)); }
        if (Has("H")) { var c = Some(c => Tunnels.Shape(c) == 15 && Tunnels.LampOf(c) == 1); Tears("H crossing", c, Enumerable.Range(0, 4).First(d => !Tunnels.IsHall(c + Tunnels.Steps[d])), false, (a, p, front, side, swing) => (p + front * (2.3f - 0.15f * a) - side * (0.6f + 0.2f * a) + V(0, 0.2, 0), p + front * (0.05f * a) - V(0, 0.15, 0), 66)); }
        Fresh(); Sun.Fixed = null; Debug.Log("[check] showcase done");
    }

    public static void StillThere() { Open(); LevelOne(); Sun.Fixed = null; Debug.Log("[check] showcase done"); } // only the last scene
    static void LevelOne()
    {
        var bells = me.bells; me.grasp.gameObject.SetActive(false); bells.Hush(); bells.Voice = null; me.there = true; var r1 = new System.Random(9); Chase("B level 1", 360, 15, 7, (p, d, s1) => p + d * 3 * s1, r1, true);
    }

    static void Open()
    {
        EditorSceneManager.OpenScene(SceneMaker.ScenePath); Physics.SyncTransforms(); game = UnityEngine.Object.FindAnyObjectByType<Game>(); game.GetComponent<Sounds>().Learn(); game.updateLabel.text = ""; dir = Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";
        me = new NestCheck.Player(game, true, 3); me.bells.nest = null; me.bells.shortest = me.bells.longest = 1e6f; me.bells.Died += () => died++;
    }

    // It knows of nobody and looks round, and you are so far away from it.
    static void Roam(string name, float length, Func<float, float> far)
    {
        Sun.Fixed = 360; var bells = me.bells; me.grasp.gameObject.SetActive(false); me.ape.gameObject.SetActive(false); me.loco.Teleport(V(50, 0, 50)); Quiet(); Vector3 at = Floor(V(0, 0, -3)); bells.Emerge(at, 0, 0.02f, 99); me.there = false; for (int k = 0; k < 72 * 3; k++) Step(); me.ape.gameObject.SetActive(false);
        Begin(name); Vector3 look = bells.Mid, away = V(0.8, 0, 0.6), eye = look;
        for (float s = 0; s < length; s += Dt)
        {
            look = Vector3.Lerp(look, bells.Mid, 1 - Mathf.Exp(-Dt * 4)); Vector3 best = eye; for (int k = 0; k < 12; k++) { Vector3 w = G.Turn(G.Up, (k + 1) / 2 * (k % 2 == 0 ? 0.5f : -0.5f)) * away * far(s) + look; w.x = Mathf.Clamp(w.x, -57, 57); w.z = Mathf.Clamp(w.z, -57, 57); w = Floor(w) + V(0, 1.7, 0); if (World.Clear(w, 0.3f) && !World.Sweep(w, look + V(0, 0.5, 0), 0.1f, out _)) { best = w; break; } }
            eye = s == 0 ? best : Vector3.Lerp(eye, best, 1 - Mathf.Exp(-Dt * 2.5f)); Vector3 flat = eye - look; flat.y = 0; away = flat.normalized; me.loco.Teleport(eye - V(0, 1.2, 0)); Step(); me.ape.gameObject.SetActive(false); Film(eye, look + V(0, 0.4, 0), 60);
        }
        End(); me.there = true;
    }

    // Something high, with a free lawn in front of it, and a place for the camera.
    static bool Tall(System.Random r, out Vector3 p, out Vector3 d, out Vector3 eye)
    {
        p = V(r.NextDouble() * 90 - 45, 8, r.NextDouble() * 90 - 45); p.y = World.FloorUnder(p); d = eye = default; if (p.y < 2.3f || p.y > 4.6f || !World.Clear(p + V(0, 1, 0), 0.4f)) return false; float q = (float)r.NextDouble() * 6.283f; d = V(Mathf.Sin(q), 0, Mathf.Cos(q)); Vector3 a = p, b = d, side = Vector3.Cross(d, Vector3.up);
        if (Enumerable.Range(4, 8).Any(k => !Free(a + b * k))) return false;
        foreach (float e in new[] { 1f, -1f }) { Vector3 c = p + d * 5 + side * 6 * e; c.y = 3.2f; if (World.Clear(c, 0.4f) && !World.Sweep(c, p + V(0, 0.8, 0), 0.2f, out _) && !World.Sweep(c, Floor(p + d * 5) + V(0, 0.7, 0), 0.2f, out _) && !World.Sweep(c, Floor(p + d * 2.5f) + V(0, 1, 0), 0.1f, out _)) { eye = c; return true; } }
        return false;
    }

    // You are up there, and it comes.
    static bool Up(string name, Vector3 p, Vector3 d, Vector3 eye)
    {
        Sun.Fixed = 360; var bells = me.bells; me.grasp.gameObject.SetActive(false); me.loco.headLocal = V(0, 1.0, 0); me.loco.Teleport(p); Quiet(); bells.Emerge(Floor(p + d * 8), Mathf.Atan2(-d.x, -d.z), 0.02f, 99); for (int k = 0; k < 45; k++) Step();
        Begin(name); int before = died; float caught = -1, climbed = 0; Vector3 look = bells.Mid; for (float s = 0; s < 9 && (caught < 0 || s < caught + 0.5f); s += Dt) { if (caught < 0) { me.loco.Teleport(p); me.Face(bells.Where); if (!bells.Knows) bells.Noise(p, 500); } Step(); me.ape.gameObject.SetActive(true); Swing(s, 0.1f); if (caught < 0 && died > before) caught = s; if ((bells.Way * Vector3.up).y < 0.6f) climbed += Dt; look = Vector3.Lerp(look, (bells.Mid + me.loco.Head) / 2, 1 - Mathf.Exp(-Dt * 5)); Film(eye, look, 65); }
        End($"caught after {caught:F1} s, climbed {climbed:F1} s"); me.mimic.Free(); return climbed > 0.5f;
    }

    // ---------------------------------------------------------------- the camera

    static List<string> heard; static string folder; static int shot, step; static Vector3 eye_, at_; static float clock;
    static void Begin(string name) { folder = dir + "/" + name; if (Directory.Exists(folder)) Directory.Delete(folder, true); Directory.CreateDirectory(folder); heard = new List<string>(); shot = step = 0; clock = 0; Sounds.Heard -= Hear; Sounds.Heard += Hear; }
    static void Hear(string n, Vector3 at, float l) { float far = at == Vector3.zero ? 0 : Vector3.Distance(at, eye_), side = far < 0.3f ? 0 : Vector3.Dot((at - eye_) / far, Vector3.Cross(at_ - eye_, Vector3.up).normalized); heard.Add(FormattableString.Invariant($"{clock:F3} {n} {l * Mathf.Min(1, Sounds.HeardNear / Mathf.Max(far, 0.01f)):F4} {Sounds.HeardPitch:F3} {side:F2}")); } // when, what, how loud there, how high, left or right
    static void End(string note = "") { Sounds.Heard -= Hear; File.WriteAllLines(folder + "/sounds.txt", heard); Debug.Log($"[check] {Path.GetFileName(folder)}: {shot} pictures, {clock:F1} s {note}"); }
    static void Film(Vector3 eye, Vector3 at, float view) { eye_ = eye; at_ = at; if (step++ % Each == 0) { game.cam.fieldOfView = view; G.Place(game.cam.transform, eye, Quaternion.LookRotation(eye - at, Vector3.up)); game.mood.Step(shot == 0 ? 5 : Dt * Each, eye, (at - eye).normalized); Checks.Shoot(game.cam, $"{folder}/{shot++:0000}.png", Wide, High); } clock += Dt; }
    static void Step() { me.Step(t); t += Dt; }
    static void Quiet() { me.bells.Hush(); me.mimic.Free(); for (int i = 0; i < 17 * 8; i++) { t += 0.125f; me.bells.Step(0.125f, t, me.view, new Vector3?[2], true, false); } me.bells.Hush(); }
    // the arms of the player swing while he runs
    static void Swing(float s, float fast) { Vector3 h = me.loco.Head; var body = G.Turn(G.Up, G.Heading(me.view) ); for (int i = 0; i < 2; i++) { float a = Mathf.Sin(s * 7 + i * Mathf.PI) * Mathf.Min(1, fast); me.ape.PoseArm(i, new Pose3(h + body * V(i == 0 ? -0.34 : 0.34, -0.5 + 0.12 * Mathf.Cos(s * 7 + i * Mathf.PI), -0.15 - 0.35 * a), body)); } }

    static void Chase(string name, float sun, float start, float need, Func<Vector3, Vector3, float, Vector3> how, System.Random r, bool mine)
    {
        int tries = 0;
        Sun.Fixed = sun; var bells = me.bells; me.grasp.gameObject.SetActive(mine);
        for (int i = 0; i < 20000; i++)
        {
            Vector3 p = Floor(V(r.NextDouble() * 80 - 40, 0, r.NextDouble() * 80 - 40)); float q = (float)r.NextDouble() * 6.283f; Vector3 d = V(Mathf.Sin(q), 0, Mathf.Cos(q)), from = Floor(p - d * start), side = Vector3.Cross(d, Vector3.up); if (!Free(from) || World.Sweep(from + V(0, 1, 0), p + V(0, 1, 0), 0.3f, out _)) continue;
            bool ok = true; for (float s = 0; ok && s < need; s += 0.1f) { Vector3 w = how(p, d, s); ok = Free(w) && (mine || World.Clear(Cam(Floor(w), d, side), 0.4f) && !World.Sweep(Cam(Floor(w), d, side), Floor(w) + V(0, 1, 0), 0.2f, out _)); } if (!ok) continue;
            Vector3 Path(float s) { Vector3 w = how(p, d, s); float y = w.y; w = Floor(w); w.y += y - p.y; return w; }
            me.loco.headLocal = V(0, 1.0, 0); me.loco.Teleport(Path(0)); Quiet(); me.loco.headLocal = V(0, 1.0, 0); bells.Emerge(from, Mathf.Atan2(d.x, d.z), 0.02f, 99); for (int k = 0; k < 45; k++) Step(); if (mine) for (int k = 0; k < 72 * 9 && me.grasp.Scares; k++) { bells.Hush(); Step(); } if (mine) { bells.Emerge(from, Mathf.Atan2(d.x, d.z), 0.02f, 99); for (int k = 0; k < 45; k++) Step(); } Begin(name); int before = died; float caught = -1; Vector3 look = Path(0), cam = Cam(look, d, side), flat = look;
            for (float s = 0; s < need && (caught < 0 || s < caught + (mine ? 2.2f : 0.5f)); s += Dt)
            {
                if (caught < 0) { Vector3 now = Path(s), go = Path(s + 0.1f) - now; go.y = 0; me.loco.Teleport(now); if (!mine) me.Face(me.loco.Head + go.normalized); else me.Face(bells.Where + V(0, 0.9, 0)); } Step(); if (!mine) Swing(s, 1);
                if (caught < 0 && died > before) caught = s; flat = Vector3.Lerp(flat, Floor(me.loco.Head), 1 - Mathf.Exp(-Dt * 6));
                if (mine) { me.ape.gameObject.SetActive(false); Film(me.loco.Head, me.loco.Head + me.view * G.Forward, 75); } else { me.ape.gameObject.SetActive(true); Film(Cam(flat, d, side), (flat + Vector3.Lerp(flat, bells.Mid, caught < 0 ? 1 : 0.5f)) / 2 + V(0, 0.5, 0), Mathf.Clamp(35 + 7 * Vector3.Distance(flat, bells.Mid), 50, 85)); }
            }
            End(caught < 0 ? "NOT CAUGHT" : $"caught after {caught:F1} s"); me.mimic.Free(); if ((caught < 0 || caught < 1.6f) && ++tries < 12) continue; return;
        }
        Debug.Log("[check] NO PLACE for " + name);
    }
    static Vector3 Cam(Vector3 w, Vector3 d, Vector3 side) => w + side * 5.2f + d * 1.5f + V(0, 2.3, 0);

    // You are down already, and it is still up there.
    static bool Down(string name, Vector3 p, Vector3 d, Vector3 eye)
    {
        Sun.Fixed = 360; var bells = me.bells; me.grasp.gameObject.SetActive(false); me.ape.gameObject.SetActive(true); me.loco.headLocal = V(0, 1.0, 0); me.loco.Teleport(p); Quiet(); bells.Emerge(Floor(p + d * 9), Mathf.Atan2(-d.x, -d.z), 0.02f, 99); int before = died; float e = t + 15;
        while (t < e && died == before && !(bells.Out && bells.Mid.y > p.y - 0.3f && !bells.Air)) { me.loco.Teleport(p + d * 0.01f); if (bells.Out && !bells.Knows) bells.Noise(p, 500); if (Vector3.Distance(bells.Mid, me.loco.Head) < 2.2f && bells.Out) me.loco.Teleport(Floor(p + d * 6)); Step(); } if (died > before || t >= e) return false;
        Begin(name); float s = 0, caught = -1; Vector3 look = bells.Mid;
        for (; s < 8 && (caught < 0 || s < caught + 0.5f); s += Dt)
        {
            if (caught < 0) { Vector3 w = Floor(p + d * Mathf.Min(14, 6 + 2.2f * s)); me.loco.Teleport(w); me.Face(s < 0.7f ? bells.Where + V(0, 0.8, 0) : me.loco.Head + d); if (!bells.Knows) bells.Noise(w, 500); } Step(); Swing(s, s < 0.7f ? 0.1f : 1); if (caught < 0 && died > before) caught = s; me.ape.gameObject.SetActive(true);
            look = Vector3.Lerp(look, (bells.Mid * 1.4f + me.loco.Head) / 2.4f, 1 - Mathf.Exp(-Dt * 5)); Film(eye, look, 62);
        }
        End(caught < 0 ? "NOT CAUGHT" : $"caught after {caught:F1} s"); me.mimic.Free(); return caught >= 0;
    }

    // It stands and looks at you while the camera comes closer. before: as it was, with eyes that shine.
    static void Eyes(string name, float sun, bool before)
    {
        Sun.Fixed = sun; me.bells.Hush(); me.mimic.Free(); me.grasp.gameObject.SetActive(false); me.ape.gameObject.SetActive(false); var b = me.bells; var m = b.beast; Vector3 p = Floor(V(0, 0, -3)); for (int k = 0; k < 400 && !Enumerable.Range(0, 9).All(j => Free(p + V(0, 0, j))); k++) p = Floor(V(k % 20 * 2 - 20, 0, k / 20 * 2 - 20));
        b.crawl.Forget(); m.gameObject.SetActive(true); m.gulp = Vector4.zero; m.lamp = b.Lamp(p); Begin(name); var shine = new MaterialPropertyBlock(); shine.SetFloat("_Glow", 1.4f); var rings = m.head.Find("Rings");
        for (float s = 0; s < 3.5f; s += Dt, t += Dt)
        {
            Vector3 eye = p + V(0.35, 2.0, Mathf.Lerp(7.5f, 1.9f, G.Smooth(0, 3, s))); b.crawl.Step(Dt, t, p, Vector3.up, V(0, 0, 1), 0, eye, Mood.LampPower(t));
            if (before) { rings.GetComponent<Renderer>().SetPropertyBlock(shine); foreach (var h in m.halos) h.localScale = new Vector3(1, 1, 0) * (0.03f + 0.17f * G.Smooth(5, 16, eye.z - p.z)) + Vector3.forward; }
            Film(eye, G.U(m.head.position), 50);
        }
        End(); m.gameObject.SetActive(false);
    }
}
