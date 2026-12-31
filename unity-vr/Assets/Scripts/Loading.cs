using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

// The loading screen: a small scene of its own, so it is there at once. You stand in the dark while the playground loads.
// The name gets scratched into the air, the bar fills up, and each time the lamp goes out the monster comes back closer.
// When everything is there the lamp dies, and the dark opens into the playground. A trigger skips the rest once the playground is loaded.
public class Loading : MonoBehaviour
{
    public Camera cam;
    public Transform signs;                 // the name, the bar and the words, all around the height of your eyes
    public Renderer title, bar, shade, cover; // the shade is a soft dark patch behind the bar; the cover is black, all around your head
    public TextMesh words, tip;
    public Monster monster;
    public Transform lamp;                  // the bulb and its light on the ground; the monster stands right under it

    public const float Shortest = 3.5f;     // the bar takes at least this many seconds
    public const float LampHeight = 5.75f, Patience = 15;
    const float Fall = 0.25f, Stare = 0.17f, Gap = 0.13f, LastStare = 0.75f; // the lamp goes out, it stares at you in the dark, then nothing at all
    static readonly float[] Away = { 7.5f, 4.8f, 3.25f };  // how far the monster is, in metres
    static readonly float[] From = { 0, 0.30f, 0.62f };   // and how full the bar is when it goes there

    static readonly string[] Tips =
    {
        "Press a hand on the ground and push to move.", "Push down hard with both hands to jump.", "Push off walls and bars to climb.",
        "Menu button, left controller: servers, codes and friends.", "Right stick: turn.", "Slides and roofs are slippery.",
        "It turns to you when its lamp goes out.", "Do not go under the dying lamp.", "Nobody has left the playground yet.",
    };
    static readonly int Done = Shader.PropertyToID("_Done"), Show = Shader.PropertyToID("_Show"), Tint = Shader.PropertyToID("_Color");

    public float Shown { get; private set; }  // how full the bar is
    public float Light { get; private set; }  // how bright the lamp is
    public int Place { get; private set; } = -1;
    public bool Over { get; private set; }    // everything has been shown; the playground may open

    readonly List<XRDisplaySubsystem> screens = new List<XRDisplaySubsystem>();
    MaterialPropertyBlock block;
    AsyncOperation work;
    Game game;
    Vector3 head = new Vector3(0, 1.6f, 0), at;   // at: where you stood when the signs were hung up
    Quaternion look = Quaternion.identity;
    float t, waited, ready, lampAge, yaw, open;
    int frames, firstTip, said = -1;
    bool begun, on, chase, held = true;           // held: a trigger that was already down when the app started does not count

    void Start()
    {
        DontDestroyOnLoad(gameObject);
        firstTip = Random.Range(0, Tips.Length);
        Step(0, 0, head, look);
    }

    void OnEnable() { Application.onBeforeRender += PlaceCamera; SceneManager.sceneLoaded += Arrived; }
    void OnDisable() { Application.onBeforeRender -= PlaceCamera; SceneManager.sceneLoaded -= Arrived; }

    void PlaceCamera()
    {
        if (game != null) return;
        Game.Headset(ref head, ref look);
        G.Place(cam.transform, head, look);
    }

    void Update()
    {
        if (game != null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), real = work == null ? 0 : Mathf.Clamp01(work.progress / 0.89f); // stops at 0.9 until the scene may open
        // the playground opens after the show, and also when the show got stuck for whatever reason
        if (real >= 1 && (Over || (ready += dt) > Patience))
        {
            work.allowSceneActivation = true;
            Open(0, new Pose3(Vector3.zero, Quaternion.identity), head);
            return;
        }
        // let the first pictures out before the work starts
        if (++frames == 3)
        {
            Application.backgroundLoadingPriority = ThreadPriority.Normal;
            work = SceneManager.LoadSceneAsync("Playground");
            work.allowSceneActivation = false;
        }
        Game.StandOnFloor();
        bool seen = Game.Headset(ref head, ref look);
        G.Place(cam.transform, head, look);
        // nobody can see anything until the headset knows where it is
        if (!begun)
        {
            SubsystemManager.GetSubsystems(screens);
            begun = seen || screens.Count == 0 || (waited += dt) > 6;
            if (!begun) return;
        }
        bool pulled = Game.Trigger(0, held) || Game.Trigger(1, held);
        if (pulled && !held && real >= 1) Skip();
        held = pulled;
        Step(dt, real, head, look);
    }

    // Straight to the end: the bar is full and the lamp has been out for long enough.
    public void Skip() { Shown = 1; Place = Away.Length - 1; on = false; lampAge = 99; }

    // The playground is there. From here on its own camera looks at everything.
    void Arrived(Scene scene, LoadSceneMode mode)
    {
        game = FindAnyObjectByType<Game>();
        if (game == null) return;
        cam.enabled = false;
        Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;
        frames = 0; waited = 0;
    }

    void LateUpdate()
    {
        if (game == null) return;
        // the first pictures of the playground are slow, so they stay behind the dark
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (++frames > 12 && (waited += dt) > 0.3f) open += dt / 1.1f;
        if (open >= 1) Destroy(gameObject);
        else Open(open, new Pose3(game.loco.origin, game.loco.turn), game.loco.headLocal);
    }

    // One moment of the loading screen. real: how much of the playground is loaded, 0 to 1. eye and view are in the player's own space.
    public void Step(float dt, float real, Vector3 eye, Quaternion view)
    {
        t += dt;
        // the signs hang still, and come along when you turn or walk away from them
        float turn = G.Wrap(G.Heading(view) - yaw);
        if (Mathf.Abs(turn) > 0.6f || Vector3.Distance(eye, at) > 0.45f) chase = true;
        if (Mathf.Abs(turn) < 0.05f && Vector3.Distance(eye, at) < 0.05f) chase = false;
        float k = t < 0.35f ? 1 : chase ? 1 - Mathf.Exp(-dt * 4) : 0;
        yaw += turn * k; at = Vector3.Lerp(at, eye, k); monster.yaw += turn * k;

        // the bar never runs back and never gets ahead of the work
        if (t > 0.5f) Shown = Mathf.Max(Shown, Mathf.Min(real, Shown + dt / Shortest));

        int want = 0;
        while (want + 1 < From.Length && Shown >= From[want + 1]) want++;
        lampAge += dt;
        bool last = Shown >= 1 && Place == Away.Length - 1;
        if (on && (Place != want || last) && lampAge > (last ? 1.2f : 0.5f)) { on = false; lampAge = 0; }
        bool moved = !on && !last && lampAge > (Place < 0 ? 0.75f : Fall + Stare + Gap);
        if (moved) { on = true; lampAge = 0; Place = want; }
        float stare = last ? LastStare : Stare;
        Over |= last && !on && lampAge > Fall + stare + Gap;
        Light = Place < 0 ? 0 : on ? Mathf.Min(1, lampAge < 0.05f ? lampAge * 14 : 0.7f + (lampAge - 0.05f)) * (0.96f + 0.04f * Mathf.Sin(t * 9) * Mathf.Sin(t * 5.3f)) : Out(lampAge);

        var here = new Pose3(new Vector3(at.x, 0, at.z), G.Turn(G.Up, yaw));
        Vector3 spot = here.Apply(new Vector3(0, 0, -Away[Mathf.Max(Place, 0)]));
        lamp.position = monster.transform.position = G.U(spot);
        monster.lamp = here.Apply(new Vector3(0, LampHeight, 0.9f - Away[Mathf.Max(Place, 0)])); // a little in front of it, so it shines on its face
        monster.Step(moved ? 0.4f : dt, t, eye, Light); // it has already begun to bend down when the light comes back
        bool there = Place >= 0 && (on || lampAge < Fall + stare);
        if (monster.gameObject.activeSelf != there) monster.gameObject.SetActive(there);
        Mood.OnlyLamp(Light, eye, view * G.Forward);

        int percent = Mathf.FloorToInt(Shown * 100 + 0.001f);
        if (percent != said) { said = percent; words.text = "Loading " + percent + "%"; }
        string hint = Tips[(firstTip + (int)(t / 7)) % Tips.Length];
        if (tip.text != hint) tip.text = hint;
        Hang(new Pose3(Vector3.zero, Quaternion.identity), G.Smooth(0.3f, 0.9f, t), Mathf.Clamp01((t - 0.25f) / 1.0f));
    }

    // One short dip, then dark.
    static float Out(float s) => s < 0.09f ? Mathf.Lerp(1, 0.3f, s / 0.09f) : s < 0.16f ? Mathf.Lerp(0.3f, 0.55f, (s - 0.09f) / 0.07f) : Mathf.Lerp(0.55f, 0, (s - 0.16f) / (Fall - 0.16f));

    // The dark opens. part: 0 is all black, 1 is gone. rig is the player's own space in the world.
    public void Open(float part, Pose3 rig, Vector3 eye)
    {
        cover.enabled = true;
        cover.transform.position = G.U(rig.Apply(eye));
        Set(cover, Tint, new Color(0, 0, 0, 1 - G.Smooth(0.2f, 1, part)));
        Hang(rig, 1 - G.Smooth(0, 0.5f, part), 1);
    }

    void Hang(Pose3 rig, float bright, float scratched)
    {
        G.Place(signs, rig.Apply(at), rig.q * G.Turn(G.Up, yaw));
        Set(title, bright, scratched); Set(bar, bright, Shown); Set(shade, Tint, new Color(0, 0, 0, 0.85f * bright));
        words.color = new Color(0.94f, 0.87f, 0.74f, bright);
        tip.color = new Color(0.62f, 0.56f, 0.50f, bright);
    }

    void Set(Renderer r, float bright, float done)
    {
        block ??= new MaterialPropertyBlock();
        block.Clear(); block.SetFloat(Show, bright); block.SetFloat(Done, done); r.SetPropertyBlock(block);
    }

    void Set(Renderer r, int id, Color c)
    {
        block ??= new MaterialPropertyBlock();
        block.Clear(); block.SetColor(id, c); r.SetPropertyBlock(block);
    }
}
