using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

// The loading screen: a small scene of its own, so it is there at once. A face looks at you out of the dark, through a pane of glass
// with LOADING scratched into it. The weak lamp above fails every five seconds, and each time the light comes back the face is closer.
// When the playground is loaded it stands right behind the glass, breaks it and comes through, and then you are in the playground.
// Everything hangs around your eyes, so there is no ground to see. A trigger skips the rest once the playground is loaded.
public class Loading : MonoBehaviour
{
    public Camera cam;
    public Renderer cover, glass;           // the cover is black, all around your head, and hides the playground until the glass is broken
    public Transform lamp;                  // turns round the end of its cable
    public Monster monster;

    public const int Layer = 30;            // everything here is on this layer, so the playground can be left out while nobody sees it
    public const float Shortest = 6;        // the bar takes at least this many seconds
    public const float Patience = 15, Longest = 9; // the playground opens after this long, and is shown after this long, whatever happens to the show
    // In metres, and seen from your eyes: how far the glass is, where the lamp is, how long its cable is, and where the glass is hit
    public const float Pane = 0.85f, Cable = 1.3f;
    public static readonly Vector3 Bulb = new Vector3(0, 0.56f, -1.02f);
    public static readonly Vector2 Blow = new Vector2(0.012f, 0.24f);

    public const float First = 4, Every = 5;                        // the lamp fails at this time, and then again and again
    const float Out = 0.30f, Stare = 0.48f, Back = 0.66f;           // dark; only its eyes are left; nothing at all, while it moves; light again
    const float BarAt = 1.6f;
    // The end, in seconds after the light came back for the last time: it hits the glass twice, comes through, everything is dark, and the playground appears.
    public const float Hit1 = 1.40f, Hit2 = 2.20f, Black = 2.58f, Map = 2.75f, Full = 3.65f;
    // What it does behind the glass: at this time, so far its eyes are behind it, so far its head is thrown forward, so far its mouth is torn open.
    static readonly Vector4[] Acts =
    {
        new(0, 0.17f, 0, 0), new(0.95f, 0.15f, 0.03f, 0.1f), new(1.25f, 0.42f, -0.35f, 0.5f), new(Hit1, 0.035f, 0.32f, 0.3f),
        new(1.6f, 0.17f, 0, 0.2f), new(2.0f, 0.50f, -0.45f, 1), new(Hit2, 0.0f, 0.30f, 1), new(Black, -0.52f, -0.05f, 1), new(99, -0.52f, 0, 1),
    };
    static readonly int DoneId = Shader.PropertyToID("_Done"), ShowId = Shader.PropertyToID("_Show"), TintId = Shader.PropertyToID("_Color"), LightId = Shader.PropertyToID("_Light"),
        BreathId = Shader.PropertyToID("_Breath"), HitId = Shader.PropertyToID("_Hit"), BrokenId = Shader.PropertyToID("_Broken");

    public float Shown { get; private set; }        // how full the bar is
    public float BarSeen { get; private set; }      // and how much you see of it
    public float Light { get; private set; }        // how bright the lamp is
    public int Place { get; private set; }          // how many times it has come closer
    public float Away { get; private set; }         // how far its eyes are from yours, in metres
    public bool Open { get; private set; }          // it is dark: the playground may open now, behind the cover
    public float End { get; private set; }          // seconds since it stands right behind the glass, 0 before that
    public bool Gone => End >= Full;                // everything has been shown

    readonly List<XRDisplaySubsystem> screens = new List<XRDisplaySubsystem>();
    MaterialPropertyBlock block;
    AsyncOperation work;
    Game game;
    Vector3 head = new Vector3(0, 1.6f, 0), at;     // at: where your eyes were when everything was hung up around them
    Quaternion look = Quaternion.identity;
    float t, waited, ready, age, yaw, next = First, dark = -1, lit = 99; // dark and lit: seconds since the lamp failed and since it came back
    int frames;
    bool begun, chase, last, held = true;           // held: a trigger that was already down when the app started does not count

    void Start()
    {
        DontDestroyOnLoad(gameObject);
        Step(0, 0, false, new Pose3(Vector3.zero, Quaternion.identity), head, look);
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
        // the playground opens in the dark before the end, and also when the show got stuck for whatever reason
        if (real >= 1 && (Open || (ready += dt) > Patience)) work.allowSceneActivation = true;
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
        if (Pulled() && real >= 1) Skip();
        Step(dt, real, false, new Pose3(Vector3.zero, Quaternion.identity), head, look);
    }

    // Has a trigger just been pulled?
    bool Pulled()
    {
        bool before = held;
        held = Game.Trigger(0, held) || Game.Trigger(1, held);
        return held && !before;
    }

    // The first time: the bar is full, so the lamp fails at once and it comes to the glass. The second time: it breaks the glass at once.
    public void Skip()
    {
        if (End > 0) { if (End < Hit2) End = Hit2 - 0.001f; }
        else { Shown = 1; if (dark >= 0 && dark < Stare) last = true; }
    }

    // The playground is there. From here on its own camera looks at everything.
    void Arrived(Scene scene, LoadSceneMode mode)
    {
        game = FindAnyObjectByType<Game>();
        if (game == null) return;
        game.waiting = true;
        cam.enabled = false; cam.GetComponent<AudioListener>().enabled = false;
        Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;
        frames = 0; waited = 0;
    }

    void LateUpdate()
    {
        if (game == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (Gone || (age += dt) > Longest) { Destroy(gameObject); return; }
        bool there = ++frames > 12 && (waited += dt) > 0.3f; // the first pictures of the playground are slow, so they stay behind the dark
        Game.Headset(ref head, ref look);
        if (Pulled()) Skip();
        Step(dt, 1, there, new Pose3(game.loco.origin, game.loco.turn), head, look);
        game.waiting = End < Map;
        game.cam.cullingMask = there && End < Map ? 1 << Layer : -1;
    }

    void OnDestroy()
    {
        if (game == null) return;
        game.waiting = false;
        game.cam.cullingMask = -1;
    }

    // One moment of the show. real: how much of the playground is loaded, 0 to 1. there: the playground is open and runs, behind the cover.
    // rig is the player's own space in the world; eye and view are in that space.
    public void Step(float dt, float real, bool there, Pose3 rig, Vector3 eye, Quaternion view)
    {
        t += dt;
        // everything hangs still, and comes along when you turn or move away; near the end it stays right in front of you
        float turn = G.Wrap(G.Heading(view) - yaw), off = Vector3.Distance(eye, at);
        if (Mathf.Abs(turn) > 0.6f || off > (End > 0 ? 0.06f : 0.3f)) chase = true;
        if (Mathf.Abs(turn) < 0.05f && off < 0.04f) chase = false;
        float k = t < 0.35f ? 1 : chase ? 1 - Mathf.Exp(-dt * 4) : 0;
        yaw += turn * k; at = Vector3.Lerp(at, eye, k);
        var here = new Pose3(rig.Apply(at), rig.q * G.Turn(G.Up, yaw)); // you look along its -z

        // the bar comes a little later than the face. It never runs back and never gets ahead of the work
        BarSeen = G.Smooth(BarAt, BarAt + 1, t);
        if (t > BarAt + 0.4f) Shown = Mathf.Max(Shown, Mathf.Min(real, Shown + dt / Shortest));

        // the lamp fails every five seconds, and once more as soon as everything is loaded
        float was = End;
        if (dark < 0) lit += dt;
        if (End > 0) End += dt;
        else if (dark < 0)
        {
            if (t > next || Shown >= 1 && lit > 0.7f) { dark = 0; Sounds.Play("lampoff", Lamp, 0.6f, 0.9f, 0.8f); Buzz.Both(0.25f, 0.05f); last = Shown >= 1; next = t + Every + 0.3f * Mathf.Sin(Place * 2.4f + 1); }
        }
        else
        {
            float before = dark;
            dark += dt;
            if (before < Stare && dark >= Stare) { Place++; Open |= last; }
            if (last && !there) dark = Mathf.Min(dark, Back - 0.1f); // opening the playground takes a moment
            if (dark >= Back) { Sounds.Play("lampon", Lamp, 0.6f, 0.9f, 0.8f); Buzz.Both(0.15f + 0.05f * Mathf.Min(Place, 5), 0.06f); dark = -1; lit = 0; if (last) End = 0.0001f; }
        }
        Light = dark >= 0 ? Failing(dark) : Mathf.Min(1, lit < 0.05f ? lit * 12 : 0.6f + (lit - 0.05f) * 1.5f);
        Light *= G.Smooth(0, 0.4f, t) * (1 - G.Smooth(Black - 0.12f, Black - 0.02f, End)) * (0.97f + 0.03f * Mathf.Sin(t * 9) * Mathf.Sin(t * 5.3f));

        // the lamp swings a little, and a lot after the glass was hit
        float hit = End > Hit1 ? End - Hit1 : 0, ring = 0.12f * Mathf.Exp(-hit * 0.5f) * Mathf.Sin(hit * 2.7f);
        G.Place(lamp, here.Apply(Bulb + new Vector3(0, Cable, 0)), here.q * G.Turn(G.Back, 0.030f * Mathf.Sin(t * 2.7f)) * G.Turn(G.Right, 0.020f * Mathf.Sin(t * 2.6f + 1) + ring));
        Vector3 bulb = G.U(lamp.TransformPoint(0, -Cable, 0));

        // it comes a good deal closer at first and less and less after that, but never as close as at the very end
        bool behind = End > 0 || last && dark >= Stare;
        Vector4 act = Act(End);
        Away = behind ? Pane + act.y : 1.03f + 1.17f * Mathf.Pow(0.55f, Place);
        float high = Away * 0.17f, palm = Mathf.Min(Pane + 0.012f, Away - 0.06f);
        var s = monster.strings ??= new Monster.Strings();
        s.eyes = here.Apply(new Vector3(0, high, -Away));
        s.nod = act.z; s.gape = act.w; s.still = Place == 0 || behind; s.bend = 1;
        // from far away you see little more than its eyes and forehead, near the glass all of its face
        float far = G.Smooth(1.0f, 2.2f, Away);
        s.power = Mathf.Lerp(0.015f, 0.016f, far); s.sky = Mathf.Lerp(0.42f, 0.32f, far); s.dark = s.eyes.y - Mathf.Lerp(1.05f, 0.82f, far); s.gloom = Mathf.Lerp(0.40f, 0.52f, far);
        s.reach = behind ? 1 : 0; s.facing = here.q * G.Back; s.claw = 0.03f + 0.6f * G.Smooth(Hit2, Black, End);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1;
            s.palms[i] = here.Apply(new Vector3(side * 0.31f, 0.02f + 0.03f * side, -palm)); s.fingers[i] = here.q * new Vector3(side * 0.22f, 1, 0).normalized;
        }
        monster.yaw = G.Heading(here.q); monster.lamp = bulb;
        monster.Step(dt, t, rig.Apply(eye), Light);
        bool seen = dark < Stare && End < Black;
        if (monster.gameObject.activeSelf != seen) monster.gameObject.SetActive(seen);
        if (lamp.gameObject.activeSelf != End < Black) lamp.gameObject.SetActive(End < Black);
        // your torch hardly reaches it from far away, and lights up its face when it comes through the glass
        if (End < Black) Mood.OnlyLamp(Light, rig.Apply(eye), rig.q * view * G.Forward, Away > 1 ? Mathf.Lerp(0.20f, 0.08f, G.Smooth(1.05f, 1.7f, Away)) : Mathf.Lerp(0.5f, 0.20f, G.Smooth(0.45f, 0.9f, Away)));

        // the glass, with everything that is on it
        float breath = behind ? G.Smooth(0.30f, 0.16f, act.y) * (0.5f - 0.5f * Mathf.Cos(End * 4.4f)) : 0, bright = G.Smooth(0, 0.4f, t) * (0.75f + 0.25f * Light) * (1 - 0.5f * G.Smooth(0, 0.6f, End)); // at the end nothing keeps you from looking into its mouth
        G.Place(glass.transform, here.Apply(new Vector3(0, 0, -Pane)), here.q);
        block ??= new MaterialPropertyBlock();
        block.Clear();
        block.SetFloat(DoneId, Shown); block.SetVector(ShowId, new Vector4(bright, bright * BarSeen, 1 - G.Smooth(Full - 0.35f, Full, End), 0));
        Vector3 shine = glass.transform.InverseTransformPoint(G.U(bulb));
        block.SetVector(LightId, new Vector4(shine.x, shine.y, shine.z, Light)); block.SetVector(BreathId, new Vector4(0, high - 0.24f, 0.11f, breath * 0.10f));
        // the first blow cracks it round the place, and the cracks creep on until the second one
        block.SetVector(HitId, new Vector4(Blow.x, Blow.y, End < Hit1 ? 0 : 0.27f * Mathf.Min(1, (End - Hit1) / 0.07f) + 0.12f * G.Smooth(Hit1 + 0.1f, Hit2, End), 0));
        block.SetFloat(BrokenId, Mathf.Max(0, End - Hit2));
        glass.SetPropertyBlock(block);

        // the lamp hums, it breathes louder the closer it is, and then it breaks the glass
        Vector3 pane = here.Apply(new Vector3(0, high, -Pane));
        Sounds.Hold("loading lamp", "hum", bulb, 0.12f * Light, 0.9f, 0.6f);
        if (End < Map) Sounds.Hold("loading breath", "breath", pane, 0.75f * G.Smooth(2.4f, 0.9f, Away), 0.85f, 0.8f);
        bool At(float when) => was < when && End >= when;
        if (At(Hit1) && End < Hit2 - 0.1f) { Sounds.Play("crack", pane, 0.8f, 0.9f); Sounds.Play("bang", pane, 0.9f, 0.9f); Buzz.Both(0.8f, 0.15f); }
        if (At(Hit2)) { Sounds.Play("smash", pane, 0.9f); Sounds.Play("bang", pane, 1, 0.8f); Sounds.Play("roar", pane, 0.9f, 0.75f); Buzz.Both(1, 0.4f); }
        if (At(Hit2 + 0.45f)) { Sounds.Play("shards", here.Apply(new Vector3(0, -1.4f, -Pane)), 0.6f); Buzz.Both(0.3f, 0.2f); }

        cover.transform.position = G.U(rig.Apply(eye));
        block.Clear(); block.SetColor(TintId, new Color(0, 0, 0, 1 - G.Smooth(Map, Full, End)));
        cover.SetPropertyBlock(block);
    }

    Vector3 Lamp => G.U(lamp.TransformPoint(0, -Cable, 0));

    // The lamp fails: one short dip, then dark.
    static float Failing(float s) => s < 0.10f ? Mathf.Lerp(1, 0.3f, s / 0.10f) : s < 0.18f ? Mathf.Lerp(0.3f, 0.7f, (s - 0.10f) / 0.08f) : Mathf.Lerp(0.7f, 0, (s - 0.18f) / (Out - 0.18f));

    // Where it is between two of its acts. It gets faster and faster until it hits the glass.
    static Vector4 Act(float s)
    {
        int i = 1;
        while (i < Acts.Length - 1 && s >= Acts[i].x) i++;
        float k = Mathf.InverseLerp(Acts[i - 1].x, Acts[i].x, s);
        return Vector4.Lerp(Acts[i - 1], Acts[i], Acts[i].x is Hit1 or Hit2 ? k * k : k * k * (3 - 2 * k));
    }
}
