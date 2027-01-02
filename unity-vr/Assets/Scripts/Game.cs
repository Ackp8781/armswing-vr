using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.InputSystem.InputDevice;

// Reads the headset and controllers and runs everything once per frame.
// Press your hands on the ground or anything in the playground and push to move, jump and climb.
// Right thumbstick left/right snap-turns 30 degrees. The menu button on the left controller opens the menu.
public class Game : MonoBehaviour
{
    const string UpdateUrl = "https://ackp8781.github.io/armswing-vr/version.json";

    public Camera cam;
    public Playground playground;
    public Mood mood;
    public Menu menu;
    public Ape playerApe, otherApe;              // the second one is the model for the other players
    public Vector3[] lamps;                      // in map coordinates
    public Camcorder camcorder;
    public TextMesh updateLabel;
    public TextAsset versionCode;
    [System.NonSerialized] public bool waiting; // the loading screen still covers everything, so you cannot move or press anything yet

    public readonly Locomotion loco = new Locomotion();
    public readonly Online online = new Online();
    Others others;
    public Burst burst;
    public Grasp grasp;
    public Mimic mimic;
    public Owner owner;
    public Dummies dummies;
    public Bells bells;
    public Nest nest;
    public Arms arms;
    public Escape escape;
    public Tunnels tunnels;
    public Goo goo;
    bool told, frozen, wasOnline;
    readonly bool[] grips = new bool[2]; Vector2 leftStick; bool yDown;
    public Feel feel;
    readonly bool[] triggers = new bool[2];
    bool menuWasDown;
    float settled;                      // seconds in the playground, so the name screen does not come up at once
    readonly Vector3?[] hands = new Vector3?[2], noHands = new Vector3?[2];
    readonly Quaternion[] handTurns = { Quaternion.identity, Quaternion.identity };
    Quaternion headTurn = Quaternion.identity;
    float t;
    bool snapReady = true, aWasDown;
    string updateApk = "";

    [System.Serializable] class VersionInfo { public int code = 0; public string name = "", apk = ""; }

    void Start()
    {
        others = new Others(otherApe);
        feel = new Feel(loco, lamps);
        mimic = new Mimic(online.net, online.talk, loco, playerApe, others, burst, grasp, System.Environment.TickCount);
        menu.Begin(online);
        owner.Begin(online, loco, mimic);
        owner.dummies = dummies = new Dummies(online.net, loco, mimic, otherApe, burst, System.Environment.TickCount);
        menu.openOwner = owner.Toggle;
        bells.Begin(online.net, loco, mimic, others, grasp, System.Environment.TickCount + 1);
        bells.Voice = n => n == online.net.MyNumber ? online.talk.MyVoice : online.net.peers.TryGetValue(n, out var p) ? online.talk.Voice(p.playerId) : 0;
        arms.Begin(online.net, playerApe, others, grasp, camcorder); arms.dummies = dummies; mimic.Died += arms.Died; bells.Died += arms.Died;
        nest.Begin(online.net, loco, mimic, others, playerApe, bells, burst, grasp, arms.blood, camcorder, System.Environment.TickCount + 3); bells.nest = nest; bells.burst = burst;
        escape.Begin(online.net, loco, mimic, arms, bells, grasp, playerApe, System.Environment.TickCount + 2); escape.Died += arms.Died;
        owner.level = () => { if (Tunnels.In(loco.Head)) Rise(); else Descend((byte)Random.Range(0, 256)); };
        escape.Below += Descend; tunnels.Sank += Rise;
        goo.Begin(online.net, loco, mimic, others, arms, dummies, playerApe, grasp, camcorder, tunnels, System.Environment.TickCount + 4); goo.Voice = bells.Voice; goo.Died += arms.Died; owner.goo = goo;
        online.net.Ordered += Obey;
        online.RankIs += rank => { grasp.Tell(rank > 0 ? Ranks.Title(rank) : "RANK REMOVED", "", 5); Sounds.Play(rank > 0 ? "bell" : "close", null, 0.7f, 0.7f); Buzz.Both(0.6f, 0.3f); };
        online.Joined += () => { arms.Open(); mimic.Joined(); if (!told) { told = true; if (Parrot.Allowed) grasp.Tell("THE MIMIC CAN REPEAT YOUR VOICE", "Off switch: menu, MIMIC VOICE", 6); } loco.Teleport(StartSpot(online.net.MyNumber)); Sounds.Play("notice", null, 0.5f, 0.6f); Buzz.Both(0.4f, 0.2f); };
        _ = online.SignIn();
        playerApe.TuckNeck();
        updateLabel.text = "";
        StartCoroutine(CheckForUpdate());
    }

    void OnEnable() => Application.onBeforeRender += PlaceCamera;
    void OnDisable() => Application.onBeforeRender -= PlaceCamera;

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        Sounds.quiet = waiting;
        StandOnFloor();
        Headset(ref loco.headLocal, ref headTurn);
        if (!waiting && !mimic.Blind) Buttons(); else { yDown = false; for (int i = 0; i < 2; i++) grips[i] = triggers[i] = false; leftStick = Vector2.zero; }
        for (int i = 0; i < 2; i++) if (waiting) hands[i] = null; else ReadHand(i);
        bool yours = (mimic.Now == Mimic.State.You || mimic.Mine); // your body does what you want
        bool may = yours && !nest.Holds && !goo.Holds && !waiting && !menu.Open && !owner.Open; var free = arms.Grip(hands, grips, may, !yours);
        owner.Step(dt, hands, handTurns, yDown, free); others.allNames = owner.names;
        if (owner.Open) arms.Open(); // it hangs on one hand, and the other one presses
        mimic.Step(dt, t, headTurn, hands, handTurns, menu.Open, !waiting); // the body may listen to somebody else
        if (blind != (mimic.Blind && !waiting)) { blind = !blind; Darken(cam, blind); }
        Sounds.Deaf = mimic.Deaf; online.talk.Deaf = mimic.Deaf > 0.5f;
        arms.Hide(mimic.hands); mimic.busy = arms.Busy;
        escape.Grab(mimic.hands, mimic.turns, free, may && !owner.Open && !frozen); loco.sits = arms.Busy || escape.Held >= 0 || nest.Holds || goo.Holds;
        if (frozen || escape.Out) loco.velocity = Vector3.zero;
        else if (goo.Holds) loco.velocity = Vector3.zero; // it carries you, see GooKill.cs
        else if (nest.Holds) { loco.velocity = new Vector3(0, Mathf.Min(0, loco.velocity.y), 0); loco.Step(Mathf.Min(dt, 0.05f), noHands); } // it has you, and you only sink to the ground
        else if (mimic.Carries) loco.Carry(Mathf.Min(dt, 0.05f), mimic.habits.Went, mimic.habits.High);
        else if (owner.Flies && (mimic.Now == Mimic.State.You || mimic.Mine)) loco.Glide(Mathf.Min(dt, 0.05f), owner.Push(loco.turn * headTurn, dummies.driven != null ? Vector2.zero : leftStick), owner.ghost);
        else if (mimic.Now != Mimic.State.Dead) loco.Step(Mathf.Min(dt, 0.05f), mimic.hands);
        mimic.Moved(dt);
        PoseAvatar(playerApe, loco, mimic.head, arms.Shown(mimic.hands), mimic.turns, dt);
        PlaceCamera();
        // what the owner of a server did to you ends with it
        if (online.net.Running != wasOnline) { wasOnline = online.net.Running; frozen = false; Sun.Fixed = null; owner.Fresh(); dummies.Clear(); arms.Open(); goo.Clear(); }
        if (!online.isOwner && dummies.all.Count > 0) dummies.Clear();
        online.Step(dt);
        var mine = playerApe.Read(loco.turn * mimic.head);
        if (owner.hidden || mimic.Lies) mine.neck.p = mine.left.p = mine.right.p = Owner.Nowhere;
        online.net.Step(dt, mine);
        others.Step(online.net, loco.Head, online.talk, mimic.stare);
        dummies.Step(dt, t, loco.turn * headTurn, leftStick);
        online.talk.Step(dt, loco.Head, loco.turn * headTurn);
        if (!waiting) settled += dt;
        if (settled > 2 && online.needsName && !menu.Open && !menu.later) menu.Toggle(loco, headTurn); // first time: choose a name
        if (dummies.all.Count > 0) foreach (var d in dummies.all) tunnels.Also(d.Head);
        tunnels.Step(dt, t, loco, !waiting && mimic.Now == Mimic.State.You && !owner.ghost && !goo.Holds);
        goo.Step(dt, t, headTurn, !waiting && mimic.Now == Mimic.State.You && !owner.ghost && !owner.hidden);
        bells.Step(dt, t, mimic.head, mimic.hands, !waiting && !menu.Open && !menu.Choosing && !mimic.stare.On && !mimic.Hunted && !escape.Ends, menu.Open);
        nest.Step(dt, t, mimic.head, !waiting && !mimic.stare.On && !mimic.Hunted && !escape.Ends);
        escape.Step(dt, t, mimic.head, !waiting, menu.Open || menu.Choosing);
        menu.Step(loco, arms.Left(hands), handTurns, triggers, dt);
        arms.Step(dt, t, loco.Head, loco.turn * headTurn * G.Forward);
        burst.Step(dt, t, loco.Head, loco.turn * headTurn * G.Forward);
        playground.Step(dt, t, loco.Head);
        playground.faces.Step(dt, loco.Head, (mimic.stare.On || mimic.Hunted) && !escape.Ends); // the clown has to keep its mouth where it is
        Mood.Gray = Mathf.Max(mimic.stare.Gray, escape.Ends ? 0.35f + 0.65f * escape.Broken : escape.Broken); Mood.Dread = mimic.Hunt; mood.Step(t, loco.Head, loco.turn * headTurn * G.Forward);
        feel.Step(dt, t, loco.Head, online);
        if (!waiting) camcorder.Step(dt, menu.Open, Sounds.Every(t, dt, 38, 33.1f) && Sun.Lamps(Sun.Now) > 0.5f, Mathf.Max(mimic.Hunt, 0.8f * escape.Broken));
        Sounds.quiet = false; // the loading screen is not part of this
    }

    // Dead: nothing at all is drawn, so it is as black as the headset can be.
    bool blind; static Color night;
    public static void Darken(Camera cam, bool on) { if (on) night = cam.backgroundColor; cam.cullingMask = on ? 0 : -1; cam.backgroundColor = on ? Color.black : night; }

    // The owner of the game wants something, or somebody with another rank, and the host has made sure that it is really them.
    void Obey(byte what, Vector3 v)
    {
        if (what == Net.Hour) { Sun.Fixed = v.x < 0 ? null : Mathf.Repeat(v.x, Sun.Round); Sounds.Play("bell", null, 0.5f, 0.6f); Buzz.Both(0.2f, 0.25f); }
        else if (what == Net.Freeze)
        {
            if (frozen == v.x > 0) return;
            frozen = v.x > 0; grasp.Tell(frozen ? "FROZEN" : "", "", 3); Sounds.Play(frozen ? "lampoff" : "lampon", null, 0.8f, 0.6f); Buzz.Both(0.7f, 0.2f);
        }
        else if (what == Net.Bring && mimic.Now != Mimic.State.Dead)
        {
            Vector3 head = Tunnels.Keep(new Vector3(v.x, Mathf.Clamp(v.y, Locomotion.HeadRadius, Owner.Ceiling), v.z)); if (Tunnels.In(head)) tunnels.Ready(head);
            loco.Teleport(head - loco.turn * loco.headLocal); Sounds.Play("jump", null, 0.7f, 0.7f); Buzz.Both(0.6f, 0.15f);
        }
        else if (what is Net.Kick or Net.Ban) { Sounds.Play("bang", null, 0.7f, 0.8f); Buzz.Both(0.8f, 0.3f); grasp.Tell(what == Net.Ban ? "BANNED" : "THROWN OUT", "", 6); _ = online.Leave(what == Net.Ban ? "You were banned from that server." : "You were removed."); }
    }

    // Through the mouth of the clown: everybody who got out in the same round comes out at the same place down there.
    public void Descend(byte round)
    {
        Tunnels.Arrive(round); Vector3 at = Tunnels.Spot(online.net.MyNumber); tunnels.Ready(at); loco.Teleport(at); grasp.Tell("LEVEL 2", "", 4); Sounds.Play("splash", null, 0.9f, 0.7f); Buzz.Both(0.8f, 0.2f);
    }
    // Through the black water of a hall, back to the playground.
    public void Rise()
    {
        loco.Teleport(StartSpot(online.net.MyNumber)); grasp.Shut = 1; grasp.Tell("LEVEL 1", "", 4); Sounds.Play("splash", null, 1, 0.55f); Sounds.Play("breath", null, 0.8f, 1.2f); Buzz.Both(1, 0.4f);
    }

    // Players start in a ring, so nobody begins inside somebody else.
    public static Vector3 StartSpot(int number) => G.Turn(G.Up, number * Mathf.PI * 2 / Net.MaxPlayers) * new Vector3(0, 0, 1.6f);

    void OnDestroy() { online.talk.Leave(); online.net.Close(); }
    void OnApplicationPause(bool away) => online.talk.Hush(away);

    // Asks the website for the newest version. If newer, shows a notice;
    // pressing A opens the APK download, which installs over this app and keeps it.
    IEnumerator CheckForUpdate()
    {
        using var req = UnityWebRequest.Get(UpdateUrl);
        yield return req.SendWebRequest();
        if (req.result != UnityWebRequest.Result.Success) yield break;
        var info = JsonUtility.FromJson<VersionInfo>(req.downloadHandler.text);
        if (info == null || info.code <= int.Parse(versionCode.text)) yield break;
        updateApk = info.apk;
        updateLabel.text = "Update " + info.name + ": press A";
        Sounds.Play("request", null, 0.4f, 0.8f); Buzz.Both(0.4f, 0.12f);
    }

    // Heights are measured from the real floor. The loading screen uses this too.
    public static void StandOnFloor()
    {
        SubsystemManager.GetSubsystems(inputs);
        foreach (var s in inputs) if (s.GetTrackingOriginMode() != TrackingOriginModeFlags.Floor) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
    }
    static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();

    // Where the headset is in the player's own space. False, and nothing changes, when it is not known.
    public static bool Headset(ref Vector3 at, ref Quaternion turn)
    {
        var d = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
        bool known = d.TryGetFeatureValue(CommonUsages.centerEyePosition, out var p);
        if (known) at = G.U(p);
        if (d.TryGetFeatureValue(CommonUsages.centerEyeRotation, out var q)) turn = G.U(q);
        return known;
    }

    void PlaceCamera()
    {
        Headset(ref loco.headLocal, ref headTurn);
        G.Place(cam.transform, loco.Head + (mimic?.Lag ?? Vector3.zero), loco.turn * headTurn);
    }

    static bool Read<T>(InputDevice d, string control, out T value) where T : struct
    {
        value = default;
        if (d?.TryGetChildControl(control) is not InputControl<T> c) return false;
        value = c.ReadValue();
        return true;
    }

    // The aim point of the controller, not the grip, is where the palm is.
    void ReadHand(int i)
    {
        hands[i] = null;
        var d = i == 0 ? XRController.leftHand : XRController.rightHand;
        if (d == null || !d.isTracked.isPressed || !Read(d, "pointerPosition", out Vector3 p) || !Read(d, "pointerRotation", out Quaternion q)) return;
        if (q.x == 0 && q.y == 0 && q.z == 0 && q.w == 0) return; // no data yet
        hands[i] = G.U(p); handTurns[i] = G.U(q);
    }

    // A trigger has to be let go a little further than it was pulled, so it never rattles.
    public static bool Trigger(int i, bool before) => Read(i == 0 ? XRController.leftHand : XRController.rightHand, "trigger", out float pull) && pull > (before ? 0.4f : 0.6f);

    void Buttons()
    {
        var right = XRController.rightHand;
        float x = Read(right, "thumbstick", out Vector2 stick) ? stick.x : 0;
        if (Mathf.Abs(x) > 0.7f && snapReady) { loco.SnapTurn(-Mathf.Sign(x) * Mathf.PI / 6); snapReady = false; }
        if (Mathf.Abs(x) < 0.3f) snapReady = true;
        bool down = Read(right, "primaryButton", out float a) && a > 0.5f;
        if (down && !aWasDown && updateApk != "") { Sounds.Play("press", null, 0.6f); Buzz.Hand(1, 0.5f, 0.04f); Application.OpenURL(updateApk); }
        aWasDown = down;
        for (int i = 0; i < 2; i++) triggers[i] = Trigger(i, triggers[i]);
        bool menuDown = Read(XRController.leftHand, "menu", out float m) && m > 0.5f;
        if (menuDown && !menuWasDown && !(menu.Open && menu.Choosing)) menu.Toggle(loco, headTurn);
        menuWasDown = menuDown;
        yDown = Read(XRController.leftHand, "secondaryButton", out float y) && y > 0.5f;
        if (!Read(XRController.leftHand, "thumbstick", out leftStick)) leftStick = Vector2.zero;
        for (int i = 0; i < 2; i++) grips[i] = Read(i == 0 ? XRController.leftHand : XRController.rightHand, "grip", out float g) && g > (grips[i] ? 0.4f : 0.6f);
    }

    // Controllers are held with the thumbs up and the palms facing each other, but the hand model lies palm down.
    // So each hand is always rolled a quarter turn inwards from its controller.
    public static Quaternion Grip(int i) => G.Turn(G.Forward, (i == 0 ? -1 : 1) * Mathf.PI / 2);

    public static void PoseAvatar(Ape ape, Locomotion loco, Quaternion headTurn, Vector3?[] hands, Quaternion[] handTurns, float dt)
    {
        // The body follows the way you look, even when you look straight down.
        var view = loco.turn * headTurn;
        Vector3 look = view * G.Forward, flat = new Vector3(look.x, 0, look.z);
        if (flat.magnitude < 0.35f) { flat = view * G.Up * (look.y < 0 ? 1 : -1); flat.y = 0; }
        loco.bodyYaw = G.LerpAngle(loco.bodyYaw, Mathf.Atan2(-flat.x, -flat.z), Mathf.Min(1, dt * 8));
        var facing = G.Turn(G.Up, loco.bodyYaw);
        FitBody(loco.Head, facing, out var neck, out float lean);
        // The model faces +Z and the player looks along -Z, so turn it half way round.
        ape.PoseBody(new Pose3(neck, facing * G.Turn(G.Right, -lean) * G.Turn(G.Up, Mathf.PI)));
        for (int i = 0; i < 2; i++)
        {
            if (hands[i] == null) { ape.HangArm(i); continue; }
            // A planted hand rests on the surface; a free hand follows the controller.
            Vector3 hand = loco.ToWorld(hands[i].Value);
            if (loco.anchors[i] != null) hand = loco.anchors[i].Value + loco.normals[i] * (Ape.PalmHeight - loco.skins[i]);
            else if (loco.stopped[i] != null) hand = loco.stopped[i].Value;
            ape.PoseArm(i, new Pose3(hand, loco.turn * handTurns[i] * Grip(i)));
        }
    }

    // Balls along the back, from the neck down: distance and size. They stand for the torso.
    static readonly Vector2[] Spine = { new(0.06f, 0.10f), new(0.18f, 0.125f), new(0.31f, 0.115f), new(0.42f, 0.09f), new(0.49f, 0.06f) };

    // How deep the torso would be in the ground or in something solid.
    static float Buried(Vector3 neck, Quaternion facing, float lean)
    {
        Vector3 down = facing * new Vector3(0, -Mathf.Cos(lean), Mathf.Sin(lean));
        float worst = 0;
        foreach (var s in Spine)
        {
            Vector3 at = neck + down * s.x;
            worst = Mathf.Max(worst, s.y - at.y);
            if (World.Touch(at, s.y, out _, out float depth)) worst = Mathf.Max(worst, depth);
        }
        return worst;
    }

    public static readonly Vector3 NeckFromHead = new Vector3(0, -0.22f, 0.05f); // high above the ground, in the direction the body faces
    // Near the ground the body leans, so it trails behind the hands and never goes through the floor.
    static void FitBody(Vector3 head, Quaternion facing, out Vector3 neck, out float lean)
    {
        const float Drop = 0.22f, Room = 0.14f, Flat = 1.52f;
        float raise = Mathf.Clamp(Room - (head.y - Drop - World.FloorUnder(head)), 0, 0.12f);
        neck = head + facing * new Vector3(0, raise - Drop, 0.05f + raise * 1.1f);
        lean = 0.1f;
        if (Buried(neck, facing, lean) < 0.002f) return;
        float bad = lean, good = Flat;
        for (float a = 0.25f; a <= Flat; a += 0.12f) { if (Buried(neck, facing, a) < 0.002f) { good = a; break; } bad = a; }
        for (int i = 0; i < 5; i++) { float mid = (bad + good) / 2; if (Buried(neck, facing, mid) < 0.002f) good = mid; else bad = mid; }
        lean = good;
        neck.y += Mathf.Min(Buried(neck, facing, lean), 0.08f);
    }
}
