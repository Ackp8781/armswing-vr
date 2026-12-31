using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Starts the game the way the headset does: the loading screen first, then the real playground behind it.
// Start it with -executeMethod LoadCheck.Run and without -quit; it closes Unity itself.
// With FILM_DIR set it also saves every frame, 20 for each second, and film.txt says at which frame the glass is hit and broken.
public static class LoadCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static string Dir => Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";

    static readonly Vector3 Eye = new Vector3(0, 1.6f, 0);
    static readonly Pose3 Still = new Pose3(Vector3.zero, Quaternion.identity);

    public static void MakeAndRun() { SceneMaker.Make(); Run(); }
    public static void MakeFace() { SceneMaker.Make(); Face(); }
    public static void MakeAndLook() { SceneMaker.Make(); Look(); }

    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        Timing(); Moves(); NoGround();
        // this project enters play mode without reloading the code, so the event survives
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Play(); };
        double end = EditorApplication.timeSinceStartup + 90;
        EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > end) { Say("error: loading took too long"); EditorApplication.Exit(2); } };
        EditorSceneManager.OpenScene(SceneMaker.LoadingPath);
        EditorApplication.EnterPlaymode();
    }

    static Loading Fresh() { EditorSceneManager.OpenScene(SceneMaker.LoadingPath); return Object.FindAnyObjectByType<Loading>(); }

    // The show itself, with made-up loading speeds: quick, slow, and stuck half way. The playground takes half a second to open.
    static void Timing()
    {
        foreach (var (name, real) in new (string, Func<float, float>)[] { ("quick", t => 1), ("slow", t => t / 20), ("stuck half way", t => t < 13 ? Mathf.Min(0.5f, t) : 1) })
        {
            var it = Fresh();
            float t = 0, before = 0, ahead = 0, back = 0, top = 0, bottom = 1, opened = -1, faceSeen = -1, barSeen = -1, glass = -1, away = 99, away1 = 99; int flashes = 0, most = 0, place = 0; bool rising = true, closer = true;
            var turns = new System.Collections.Generic.List<float>(); var fails = new System.Collections.Generic.List<float>(); var steps = new System.Collections.Generic.List<float>(); bool lit = false;
            while (!it.Gone && t < 60)
            {
                t += Dt; float r = Mathf.Clamp01(real(t));
                if (it.Open && opened < 0) opened = t;
                it.Step(Dt, r, opened > 0 && t > opened + 0.5f, Still, Eye, Quaternion.identity);
                ahead = Mathf.Max(ahead, it.Shown - r); back = Mathf.Max(back, before - it.Shown); before = it.Shown;
                if (faceSeen < 0 && it.Light > 0.5f && it.monster.gameObject.activeSelf) faceSeen = t;
                if (barSeen < 0 && it.BarSeen > 0.5f) barSeen = t;
                if (glass < 0 && it.End > 0) glass = t;
                if (lit && it.Light < 0.05f && it.End <= 0) fails.Add(t);
                lit = it.Light > 0.9f || lit && it.Light >= 0.05f;
                // it may only move while nobody can see it, and then it has to be closer
                if (it.End <= 0) { if (Mathf.Abs(it.Away - away1) > 0.001f) { if (it.monster.gameObject.activeSelf && steps.Count > 0) closer = false; if (it.Away > away) closer = false; steps.Add(it.Away); away = it.Away; } away1 = it.Away; }
                place = it.Place;
                // a flash is light that goes up by a tenth and down again
                float l = it.Light;
                if (rising) { top = Mathf.Max(top, l); if (l < top - 0.1f) { rising = false; bottom = l; flashes++; turns.Add(t); most = Mathf.Max(most, turns.Count(x => x > t - 1)); } }
                else { bottom = Mathf.Min(bottom, l); if (l > bottom + 0.1f) { rising = true; top = l; } }
            }
            Say($"loading {name}: over after {t:F1} s, bar {it.Shown * 100:F0}%, never ahead {ahead < 0.001f}, never back {back <= 0}, face after {faceSeen:F1} s, bar after {barSeen:F1} s, light fails at {string.Join(" ", fails.Select(x => x.ToString("F1")))} s, eyes at {string.Join(" ", steps.Select(x => x.ToString("F2")))} m, only ever closer and only in the dark {closer}, at the glass after {glass:F1} s, {flashes} flashes, most in one second {most}");
        }
    }

    static void Moves()
    {
        // a trigger skips the rest: once to the glass, twice through it
        var it = Fresh(); float t = 0;
        for (; t < 1.5f; t += Dt) it.Step(Dt, 1, false, Still, Eye, Quaternion.identity);
        float at = it.Shown; it.Skip(); float first = t;
        while (it.End <= 0 && t < 20) { it.Step(Dt, 1, true, Still, Eye, Quaternion.identity); t += Dt; }
        float glass = t; for (int i = 0; i < 20; i++) { it.Step(Dt, 1, true, Still, Eye, Quaternion.identity); t += Dt; }
        it.Skip(); float second = t; while (!it.Gone && t < 20) { it.Step(Dt, 1, true, Still, Eye, Quaternion.identity); t += Dt; }
        Say($"trigger at {first:F1} s with the bar at {at * 100:F0}%: at the glass {glass - first:F1} s later, bar {it.Shown * 100:F0}%; trigger again: over {t - second:F1} s later, monster gone {!it.monster.gameObject.activeSelf}, lamp gone {!it.lamp.gameObject.activeSelf}, light {it.Light}");
        // turning round and walking away: everything comes along, and also in the playground, where you stand somewhere else
        it = Fresh();
        foreach (var (name, rig, eye, turn) in new[] { ("turned round", Still, Eye, 3.0f), ("sat down and moved", Still, new Vector3(0.9f, 1.1f, -0.6f), 3.0f), ("small look aside", Still, new Vector3(0.9f, 1.1f, -0.6f), 3.4f), ("in the playground", new Pose3(new Vector3(4, -1.2f, 7), G.Turn(G.Up, 2)), new Vector3(0.9f, 1.1f, -0.6f), 3.4f) })
        {
            for (int i = 0; i < 200; i++) it.Step(Dt, 0.5f, false, rig, eye, G.Turn(G.Up, turn));
            Vector3 me = rig.Apply(eye), ahead = rig.q * G.Turn(G.Up, turn) * G.Forward;
            string See(string what, Vector3 where) { Vector3 to = G.U(where) - me; return $"{what} {Vector2.Angle(new Vector2(to.x, to.z), new Vector2(ahead.x, ahead.z)):F0} degrees beside, {Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg:F0} up, {to.magnitude:F2} m"; }
            Say($"{name}: {See("glass", it.glass.transform.position)}; {See("its eyes", (it.monster.halos[0].position + it.monster.halos[1].position) / 2)}; {See("lamp", it.lamp.TransformPoint(0, -Loading.Cable, 0))}; cover {Vector3.Distance(it.cover.transform.position, G.U(me)):F3} m from your eyes");
        }
    }

    // Nothing may be seen of the ground, or of the legs that would stand on it.
    static void NoGround()
    {
        var it = Fresh(); it.cam.fieldOfView = 100;
        Say("all that is there: " + string.Join(", ", Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include).Select(r => r.name).OrderBy(x => x)));
        float worst = 0, eyes = 0; float t = 0;
        while (it.End < Loading.Hit1 - 0.2f && t < 40)
        {
            it.Step(Dt, t / 14, it.Open, Still, Eye, Quaternion.identity); t += Dt;
            if (it.Light < 0.95f || Mathf.Repeat(t, 1.7f) > Dt) continue;
            it.glass.enabled = false; // the word and the bar may be there
            foreach (float down in new[] { 0f, 60f })
            {
                it.cam.transform.SetPositionAndRotation(Eye, Quaternion.Euler(down, 0, 0));
                var c = Checks.Pixels(it.cam, 200, 200);
                for (int i = 0; i < c.Length; i++)
                {
                    var ray = it.cam.ViewportPointToRay(new Vector3((i % 200 + 0.5f) / 200, (i / 200 + 0.5f) / 200, 0)).direction;
                    float up = Mathf.Asin(ray.normalized.y) * Mathf.Rad2Deg, bright = Mathf.Max(c[i].r, Mathf.Max(c[i].g, c[i].b));
                    if (up < -40) worst = Mathf.Max(worst, bright); else if (up > 0) eyes = Mathf.Max(eyes, bright);
                }
            }
            it.glass.enabled = true;
        }
        Say($"brightest spot more than 40 degrees down while the lamp is on: {worst * 255:F0} of 255 (above your eyes: {eyes * 255:F0})");
    }

    // Pictures of every moment without play mode, to see how a change looks.
    public static void Look()
    {
        Directory.CreateDirectory(Dir);
        var it = Fresh(); float t = 0; int wide = 1100, high = 1000; it.cam.fieldOfView = 84;
        // the same view as the picture that the headset shows while the app starts
        for (; t < 0.7f; t += Dt) it.Step(Dt, 1, it.Open, Still, Eye, Quaternion.identity);
        it.cam.transform.SetPositionAndRotation(Eye, Quaternion.identity); it.cam.fieldOfView = 27.9f; Checks.Shoot(it.cam, $"{Dir}/g_same.png", 1600, 900); it.cam.fieldOfView = 84;
        foreach (var (name, now) in new (string, Func<bool>)[]
        {
            ("first", () => true), ("bar", () => t > 3.2f), ("dip", () => it.Light < 0.35f), ("eyes", () => it.Light <= 0), ("closer", () => it.Light > 0.95f), ("glass", () => it.End > 0.6f), ("away", () => it.End > 1.24f),
            ("crack", () => it.End > Loading.Hit1 + 0.02f), ("creep", () => it.End > 2.0f), ("break", () => it.End > Loading.Hit2 + 0.05f), ("through", () => it.End > Loading.Hit2 + 0.18f), ("through2", () => it.End > Loading.Hit2 + 0.27f), ("last", () => it.End > Loading.Map - 0.05f),
        })
        {
            for (; !now() && t < 40; t += Dt) it.Step(Dt, 1, it.Open, Still, Eye, Quaternion.identity);
            Checks.Shoot(it.cam, $"{Dir}/g_{name}.png", wide, high);
        }
        // the end once more, as a row of small pictures
        it = Fresh(); it.cam.fieldOfView = 84; int k = 0;
        for (t = 0; !it.Gone && t < 40; t += Dt)
        {
            it.Step(Dt, 1, it.Open, Still, Eye, Quaternion.identity);
            if (it.End > 0.85f + k * 0.075f && k < 30) Checks.Shoot(it.cam, $"{Dir}/e_{k++:00}.png", 440, 400);
        }
        Say($"looked, {t:F1} s");
    }

    static void Set(object it, string field, float value) => it.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(it, value);
    static float Get(object it, string field) => Get<float>(it, field);
    static T Get<T>(object it, string field) => (T)it.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(it);

    // About as much as you see in the headset.
    static void Wide(string file, int wide = 1100, int high = 1000)
    {
        var cam = Camera.main; float before = cam.fieldOfView;
        cam.fieldOfView = 84; Checks.Shoot(cam, file, wide, high); cam.fieldOfView = before;
    }

    static async void Play()
    {
        int code = 1;
        Application.targetFrameRate = 72;
        try
        {
            var it = Object.FindAnyObjectByType<Loading>();
            float start = Time.realtimeSinceStartup, openedAt = -1; int shot = 0, frames = 0, both = 0, none = 0, pushed = 0, seen = 0; Game game = null; var heard = new System.Collections.Generic.SortedSet<string>();
            // when to take a picture
            (string name, Func<bool> now)[] shots =
            {
                ("first", () => Get(it, "t") > 0.72f), ("bar", () => it.Shown > 0.2f), ("eyes", () => it.Light == 0), ("closer", () => it.Place == 1 && it.Light > 0.9f), ("dark", () => it.Open && game != null),
                ("glass", () => it.End > 0.6f), ("crack", () => it.End > Loading.Hit1 + 0.03f), ("break", () => it.End > Loading.Hit2 + 0.06f), ("through", () => it.End > Loading.Hit2 + 0.2f), ("map", () => it.End > Loading.Map + 0.4f),
            };
            float Age() => Time.realtimeSinceStartup - start;
            string film = Environment.GetEnvironmentVariable("FILM_DIR"); int pictures = 0; var clock = System.Diagnostics.Stopwatch.StartNew();
            void Film()
            {
                if (film == null) return;
                Wide($"{film}/f_{pictures++:0000}.png", 880, 800);
                // the loading screen never counts more than a twentieth of a second for one frame, so slower than that gives an even film
                System.Threading.Thread.Sleep(Mathf.Max(0, 54 - (int)clock.ElapsedMilliseconds)); clock.Restart();
            }
            float hit = 0;
            while (it != null && Age() < 60)
            {
                await System.Threading.Tasks.Task.Yield();
                if (it == null) break;
                foreach (var s in Object.FindObjectsByType<AudioSource>()) if (s.isPlaying) heard.Add($"{s.clip.name} ({s.clip.length:F1} s, {s.clip.loadState}, {Vector3.Distance(s.transform.position, Camera.main.transform.position):F1} m away)");
                frames++; int on = Camera.allCameras.Length; if (on > 1) both++; if (on < 1) none++;
                if (game == null) { game = Object.FindAnyObjectByType<Game>(); if (game != null) openedAt = Age(); }
                // the playground stays hidden, and you cannot move, until the glass is broken
                else if (it.End > 0 && it.End < Loading.Map - 0.05f) { if (!game.waiting) pushed++; if (game.cam.cullingMask != 1 << Loading.Layer) seen++; }
                bool now = shot < shots.Length && shots[shot].now();
                // the game has just set its own light for this frame, and the loading screen's light comes after that; so do it now, without moving on
                if ((now || film != null) && game != null) it.Step(0, 1, true, new Pose3(game.loco.origin, game.loco.turn), Get<Vector3>(it, "head"), Get<Quaternion>(it, "look"));
                if (now) { Wide($"{Dir}/l_{shot}_{shots[shot].name}.png"); shot++; }
                foreach (float blow in new[] { Loading.Hit1, Loading.Hit2 }) if (film != null && hit < blow && it.End >= blow) File.AppendAllText(film + "/film.txt", pictures + "\n");
                hit = it.End; Film();
            }
            float over = Age();
            for (int i = 0; i < 24 && film != null; i++) { await System.Threading.Tasks.Task.Yield(); Film(); }
            await System.Threading.Tasks.Task.Yield();
            Wide(Dir + "/l_game.png");
            var left = Object.FindObjectsByType<Loading>(); var monsters = Object.FindObjectsByType<Monster>(); var cams = Camera.allCameras;
            Say($"playground open after {openedAt:F1} s, shown after {over:F1} s and {frames} frames, {shot} of {shots.Length} moments seen, two cameras at once {both}, no camera {none}, too early to move {pushed} or to see {seen}");
            Say($"left over: {left.Length} loading screens, {monsters.Length} monster, {cams.Length} camera, it is the game's {cams[0] == game.cam} and sees everything {game.cam.cullingMask == -1}, you can move {!game.waiting}, you stand at {game.loco.Head}, scene {SceneManager.GetActiveScene().name}, priority {Application.backgroundLoadingPriority}, one listener {Object.FindObjectsByType<AudioListener>().Length == 1}, sounds played: {string.Join(", ", heard)}, still to be heard {Object.FindObjectsByType<AudioSource>().Length}");
            bool right = shot == shots.Length && left.Length == 0 && monsters.Length == 0 && cams.Length == 1 && cams[0] == game.cam && game.cam.cullingMask == -1 && !game.waiting && both == 0 && none == 0 && pushed == 0 && seen == 0;
            // the playground with its real sounds: twelve seconds at the start
            heard.Clear(); var wave = new float[1024]; float loudest = 0; int cut = 0, most = 0; start = Time.realtimeSinceStartup;
            while (Age() < 12)
            {
                await System.Threading.Tasks.Task.Yield();
                int playing = 0; foreach (var s in Object.FindObjectsByType<AudioSource>()) if (s.isPlaying) { playing++; heard.Add(s.clip.name); }
                most = Mathf.Max(most, playing); AudioListener.GetOutputData(wave, 0); foreach (float x in wave) { loudest = Mathf.Max(loudest, Mathf.Abs(x)); if (Mathf.Abs(x) > 1) cut++; }
            }
            Say($"sounds in the playground: {string.Join(", ", heard)}; most at once {most}, loudest {loudest:F2}, too loud in {cut} samples, listeners {Object.FindObjectsByType<AudioListener>().Count(x => x.enabled)}");
            // the player of this computer never chose a name, so by now the game has to ask for it by itself
            bool asks = !game.online.signedIn || game.menu.Open == game.online.needsName && (!game.menu.Open || game.menu.Tab == "me"); right &= asks;
            Say($"name screen: signed in {game.online.signedIn}, no name yet {game.online.needsName}, board open {game.menu.Open} on page {game.menu.Tab}: {asks}"); Wide(Dir + "/l_name.png");
            // the show itself breaks: the playground has to open and be shown anyway
            Say("now a broken loading screen; the errors that follow are meant to happen");
            SceneManager.LoadScene("Loading");
            for (it = null; it == null || SceneManager.GetActiveScene().name != "Loading"; it = Object.FindAnyObjectByType<Loading>()) await System.Threading.Tasks.Task.Yield();
            it.glass = null; start = Time.realtimeSinceStartup;
            Set(it, "ready", Loading.Patience - 4); Set(it, "age", Loading.Longest - 2);
            while (it != null && Age() < 20) await System.Threading.Tasks.Task.Yield();
            await System.Threading.Tasks.Task.Yield();
            game = Object.FindAnyObjectByType<Game>();
            bool saved = it == null && SceneManager.GetActiveScene().name == "Playground" && Camera.allCamerasCount == 1 && game.cam.cullingMask == -1 && !game.waiting;
            Say($"broken loading screen: the playground is there after {Age():F1} s (6 s of patience left): {saved}");
            code = saved && right ? 0 : 1;
        }
        catch (Exception e) { Debug.LogException(e); }
        Say("loading screen " + (code == 0 ? "works" : "FAILED"));
        EditorApplication.Exit(code);
    }

    // The monster's head and its two hands without anything behind them, for the menu (model-src/menu/pictures.py makes the pictures out of them).
    public static void MenuParts()
    {
        Directory.CreateDirectory(Dir);
        var it = Fresh(); var m = it.monster; var cam = it.cam;
        foreach (var r in new[] { it.cover, it.glass, it.lamp.GetComponent<Renderer>() }) r.gameObject.SetActive(false);
        foreach (var r in m.GetComponentsInChildren<Renderer>()) if (r != m.skin) r.enabled = false; // the rings of its eyes are drawn by the menu, because they move
        cam.backgroundColor = new Color(0, 0, 0, 0); cam.cullingMask = -1; cam.nearClipPlane = 0.05f;
        Vector3 eye = new Vector3(0, 1.75f, 0), eyes = new Vector3(0, 1.6f, -1.5f);
        var s = m.strings = new Monster.Strings { eyes = eyes, still = true, reach = 1, facing = G.Forward, claw = 0.25f, power = 0.035f, sky = 0.55f };
        m.yaw = 0; m.lamp = new Vector3(0.1f, 1.0f, -0.95f); // light from below
        for (int i = 0; i < 2; i++) { float side = i == 0 ? 1 : -1; s.palms[i] = new Vector3(side * 0.42f, 1.25f, -1.05f); s.fingers[i] = new Vector3(-side, -0.18f, 0).normalized; }
        for (int i = 0; i < 400; i++) m.Step(Dt, 10 + i * Dt, eye, 1);
        void Look(string name, Vector3 at, float half, int size)
        {
            Vector3 way = (at - eye).normalized; Mood.OnlyLamp(1, eye, way, 0.25f);
            cam.fieldOfView = 2 * Mathf.Atan(half / Vector3.Distance(at, eye)) * Mathf.Rad2Deg; cam.transform.SetPositionAndRotation(G.U(eye), Quaternion.LookRotation(G.U(way)));
            Checks.Cut(cam, $"{Dir}/{name}.png", size, size);
            if (name == "head") foreach (var h in m.halos) Say("eye in the head picture: " + cam.WorldToViewportPoint(h.position).ToString("F4"));
        }
        Look("head", eyes + new Vector3(0, 0.0f, 0), 0.30f, 1024);
        // each hand straight from the front
        m.lamp = new Vector3(0, 1.5f, -0.45f); s.power = 0.05f; m.Step(Dt, 20, eye, 1); cam.farClipPlane = 1.25f; // nothing of the body behind them
        for (int i = 0; i < 2; i++) { var other = s.palms[1 - i]; s.palms[1 - i] = new Vector3(0, 0, -3); m.Step(Dt, 20, eye, 1); eye = new Vector3(s.palms[i].x * 0.45f, s.palms[i].y + 0.05f, 0); Look("hand" + i, new Vector3(s.palms[i].x * 0.45f, s.palms[i].y - 0.04f, s.palms[i].z), 0.30f, 1024); s.palms[1 - i] = other; }
        Say("menu parts done");
    }

    // The monster's face in the dark, for the picture that the headset shows while the app starts (model-src/loading/pictures.py adds the word).
    public static void Face()
    {
        Directory.CreateDirectory(Dir);
        var it = Fresh();
        foreach (var r in new[] { it.cover, it.glass, it.lamp.GetComponent<Renderer>() }) r.gameObject.SetActive(false);
        // under the night sky, and not held by the loading screen
        var m = it.monster; m.skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/monster.mat");
        m.transform.position = Vector3.zero; Vector3 eye = new Vector3(0, 2.36f, 2.6f);
        m.lamp = new Vector3(0, 5.2f, 0.9f);
        float t = 10; for (int i = 0; i < 4000 && (i < 300 || Get(m, "tilt") != 0 || Mathf.Abs(Get(m, "swing")) > 0.004f); i++) m.Step(Dt, t += Dt, eye, 0.07f);
        // hardly more than its eyes; the whole head is above the middle, because there is a word below it
        Vector3 aim = G.U(m.head.position) + new Vector3(0, -0.33f, 0), way = (aim - eye).normalized;
        Mood.OnlyLamp(0.11f, eye, way);
        it.cam.fieldOfView = 2 * Mathf.Atan(0.74f / Vector3.Distance(aim, eye)) * Mathf.Rad2Deg; it.cam.transform.SetPositionAndRotation(G.U(eye), Quaternion.LookRotation(G.U(way)));
        Checks.Shoot(it.cam, Dir + "/face.png", 1600, 900);
        Say("face done");
    }
}
