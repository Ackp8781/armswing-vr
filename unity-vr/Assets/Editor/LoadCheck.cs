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
public static class LoadCheck
{
    const float Dt = 1f / 72;
    static void Say(string s) => Debug.Log("[check] " + s);
    static string Dir => Environment.GetEnvironmentVariable("SHOT_DIR") ?? "Build";

    public static void MakeAndRun() { SceneMaker.Make(); Run(); }
    public static void MakeFace() { SceneMaker.Make(); Face(); }

    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        Timing();
        // this project enters play mode without reloading the code, so the event survives
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Play(); };
        double end = EditorApplication.timeSinceStartup + 75;
        EditorApplication.update += () => { if (EditorApplication.timeSinceStartup > end) { Say("error: loading took too long"); EditorApplication.Exit(2); } };
        EditorSceneManager.OpenScene(SceneMaker.LoadingPath);
        EditorApplication.EnterPlaymode();
    }

    // The show itself, with made-up loading speeds: quick, slow, and stuck half way.
    static void Timing()
    {
        foreach (var (name, real) in new (string, Func<float, float>)[] { ("quick", t => 1), ("slow", t => t / 20), ("stuck half way", t => t < 9 ? Mathf.Min(0.5f, t) : 1) })
        {
            EditorSceneManager.OpenScene(SceneMaker.LoadingPath);
            var it = Object.FindAnyObjectByType<Loading>();
            float t = 0, before = 0, ahead = 0, back = 0, lastLight = 0, top = 0, bottom = 1; int flashes = 0, most = 0; bool rising = true;
            var turns = new System.Collections.Generic.List<float>(); var places = new System.Collections.Generic.List<string>(); int place = -1;
            while (!it.Over && t < 60)
            {
                t += Dt; float r = Mathf.Clamp01(real(t));
                it.Step(Dt, r, new Vector3(0, 1.6f, 0), Quaternion.identity);
                ahead = Mathf.Max(ahead, it.Shown - r); back = Mathf.Max(back, before - it.Shown); before = it.Shown;
                if (it.Place != place) { place = it.Place; places.Add($"{t:F1} s at {G.U(it.monster.transform.position).magnitude:F1} m"); }
                // a flash is light that goes up by a tenth and down again
                float l = it.Light;
                if (rising) { top = Mathf.Max(top, l); if (l < top - 0.1f) { rising = false; bottom = l; flashes++; turns.Add(t); most = Mathf.Max(most, turns.Count(x => x > t - 1)); } }
                else { bottom = Mathf.Min(bottom, l); if (l > bottom + 0.1f) { rising = true; top = l; } }
                lastLight = l;
            }
            Say($"loading {name}: over after {t:F1} s, bar {it.Shown * 100:F0}%, never ahead {ahead < 0.001f}, never back {back <= 0}, light at the end {lastLight:F2}, {flashes} flashes, most in one second {most}; monster {string.Join(", ", places)}");
        }
        // a trigger skips the rest
        EditorSceneManager.OpenScene(SceneMaker.LoadingPath);
        var skipped = Object.FindAnyObjectByType<Loading>();
        for (int i = 0; i < 100; i++) skipped.Step(Dt, 1, new Vector3(0, 1.6f, 0), Quaternion.identity);
        float at = skipped.Shown; bool seen = skipped.monster.gameObject.activeSelf;
        skipped.Skip(); skipped.Step(Dt, 1, new Vector3(0, 1.6f, 0), Quaternion.identity);
        Say($"skipped at {at * 100:F0}%, monster there {seen}: over at once {skipped.Over}, bar {skipped.Shown * 100:F0}%, monster gone {!skipped.monster.gameObject.activeSelf}, light {skipped.Light}");
        // turning round and walking away: the signs come along
        var load = Object.FindAnyObjectByType<Loading>();
        foreach (var (name, eye, turn) in new[] { ("turned round", new Vector3(0, 1.6f, 0), 3.0f), ("sat down and moved", new Vector3(0.9f, 1.1f, -0.6f), 3.0f), ("small look aside", new Vector3(0.9f, 1.1f, -0.6f), 3.4f) })
        {
            for (int i = 0; i < 200; i++) load.Step(Dt, 1, eye, G.Turn(G.Up, turn));
            Vector3 to = load.title.transform.position - G.U(eye); var ahead = G.Turn(G.Up, turn) * G.Forward;
            float off = Vector2.Angle(new Vector2(to.x, to.z), new Vector2(ahead.x, -ahead.z));
            Say($"{name}: the name is {off:F0} degrees beside where you look and {to.y:F2} m above your eyes");
        }
    }

    static float Get(object it, string field) => (float)it.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(it);

    static async void Play()
    {
        int code = 1;
        Application.targetFrameRate = 72;
        try
        {
            var it = Object.FindAnyObjectByType<Loading>();
            float start = Time.realtimeSinceStartup; int shot = 0, frames = 0, both = 0, none = 0;
            // when to take a picture: how far the bar is
            (string name, Func<bool> now)[] shots =
            {
                ("title", () => Get(it, "t") > 0.72f), ("far", () => it.Place == 0 && it.Shown > 0.2f), ("dark", () => it.Place == 0 && it.Light == 0),
                ("mid", () => it.Place == 1 && it.Light > 0.9f), ("near", () => it.Place == 2 && it.Shown >= 1 && Get(it, "lampAge") > 1.1f), ("stare", () => it.Shown >= 1 && it.Light == 0 && Get(it, "lampAge") > 0.6f), ("black", () => it.Over),
            };
            float Age() => Time.realtimeSinceStartup - start;
            while (SceneManager.GetActiveScene().name != "Playground" && Age() < 40)
            {
                await System.Threading.Tasks.Task.Yield();
                if (it == null) break;
                frames++; int on = Camera.allCameras.Length; if (on > 1) both++; if (on < 1) none++;
                if (shot < shots.Length && shots[shot].now()) { Checks.Shoot(Camera.main, $"{Dir}/l_{shot}_{shots[shot].name}.png"); shot++; }
            }
            Say($"playground open after {Age():F1} s and {frames} frames, {shot} of {shots.Length} moments seen, two cameras at once {both}, no camera {none}");
            var game = Object.FindAnyObjectByType<Game>(); float opened = Time.realtimeSinceStartup; int k = 0;
            while (it != null && Time.realtimeSinceStartup - opened < 20)
            {
                await System.Threading.Tasks.Task.Yield();
                if (it == null) break;
                if (Get(it, "open") >= new[] { 0, 0.3f, 0.6f, 9 }[k]) { Checks.Shoot(Camera.main, $"{Dir}/l_{7 + k}_open.png"); k++; }
            }
            await System.Threading.Tasks.Task.Yield();
            Checks.Shoot(Camera.main, $"{Dir}/l_9_game.png");
            var left = Object.FindObjectsByType<Loading>(); var monsters = Object.FindObjectsByType<Monster>(); var cams = Camera.allCameras;
            Say($"dark opened {Time.realtimeSinceStartup - opened:F1} s later; left over: {left.Length} loading screens, {monsters.Length} monster, {cams.Length} camera, it is the game's {cams[0] == game.cam}, you stand at {game.loco.Head}, scene {SceneManager.GetActiveScene().name}, priority {Application.backgroundLoadingPriority}");
            // the show itself breaks: the playground has to open anyway
            Say("now a broken loading screen; the errors that follow are meant to happen");
            SceneManager.LoadScene("Loading");
            for (it = null; it == null || SceneManager.GetActiveScene().name != "Loading"; it = Object.FindAnyObjectByType<Loading>()) await System.Threading.Tasks.Task.Yield();
            it.words = null; start = Time.realtimeSinceStartup;
            typeof(Loading).GetField("ready", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(it, Loading.Patience - 4);
            while (it != null && Age() < 20) await System.Threading.Tasks.Task.Yield();
            await System.Threading.Tasks.Task.Yield();
            bool saved = it == null && SceneManager.GetActiveScene().name == "Playground" && Camera.allCamerasCount == 1;
            Say($"broken loading screen: the playground is open after {Age():F1} s (4 s of patience left): {saved}");
            code = saved && shot == shots.Length && left.Length == 0 && monsters.Length == 1 && cams.Length == 1 && cams[0] == game.cam && both == 0 && none == 0 ? 0 : 1;
        }
        catch (Exception e) { Debug.LogException(e); }
        Say("loading screen " + (code == 0 ? "works" : "FAILED"));
        EditorApplication.Exit(code);
    }

    // The monster's face in the dark, for the picture that the headset shows while the app starts (model-src/loading/pictures.py adds the word).
    public static void Face()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene(SceneMaker.LoadingPath);
        var it = Object.FindAnyObjectByType<Loading>();
        it.signs.gameObject.SetActive(false); it.lamp.gameObject.SetActive(false);
        for (int i = 0; i < 400; i++) it.Step(Dt, 0.2f, new Vector3(0, 1.6f, 0), Quaternion.identity);
        var m = it.monster; Vector3 spot = G.U(m.transform.position), eye = spot + new Vector3(0, 2.36f, 2.6f);
        m.lamp = spot + new Vector3(0, 5.2f, 0.9f);
        float t = 10; for (int i = 0; i < 4000 && (i < 300 || Get(m, "tilt") != 0 || Mathf.Abs(Get(m, "swing")) > 0.004f); i++) m.Step(Dt, t += Dt, eye, 0.07f);
        // hardly more than its eyes; the whole head is above the middle, because there is a word below it
        Vector3 aim = G.U(m.head.position) + new Vector3(0, -0.33f, 0), way = (aim - eye).normalized;
        Mood.OnlyLamp(0.11f, eye, way);
        it.cam.fieldOfView = 2 * Mathf.Atan(0.74f / Vector3.Distance(aim, eye)) * Mathf.Rad2Deg; it.cam.transform.SetPositionAndRotation(G.U(eye), Quaternion.LookRotation(G.U(way)));
        Checks.Shoot(it.cam, Dir + "/face.png", 1600, 900);
        Say("face done");
    }
}
