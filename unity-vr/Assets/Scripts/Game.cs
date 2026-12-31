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
// Right thumbstick left/right snap-turns 30 degrees.
public class Game : MonoBehaviour
{
    const string UpdateUrl = "https://ackp8781.github.io/armswing-vr/version.json";

    public Camera cam;
    public Playground playground;
    public Ape playerApe, buddyApe;
    public Transform[] orbs;
    public TextMesh scoreLabel, updateLabel;
    public TextAsset versionCode;

    public readonly Locomotion loco = new Locomotion();
    Buddy buddy;
    readonly Vector3?[] hands = new Vector3?[2];
    readonly Quaternion[] handTurns = { Quaternion.identity, Quaternion.identity };
    Quaternion headTurn = Quaternion.identity;
    float[] orbHeights;
    float t;
    int score;
    bool snapReady = true, aWasDown;
    string updateApk = "";

    [System.Serializable] class VersionInfo { public int code = 0; public string name = "", apk = ""; }

    void Start()
    {
        buddy = new Buddy(buddyApe);
        playerApe.HideHead();
        orbHeights = new float[orbs.Length];
        for (int i = 0; i < orbs.Length; i++) orbHeights[i] = orbs[i].position.y;
        scoreLabel.text = "Orbs: 0/" + orbs.Length;
        updateLabel.text = "";
        StartCoroutine(CheckForUpdate());
    }

    void OnEnable() => Application.onBeforeRender += PlaceCamera;
    void OnDisable() => Application.onBeforeRender -= PlaceCamera;

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        var systems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(systems);
        foreach (var s in systems) if (s.GetTrackingOriginMode() != TrackingOriginModeFlags.Floor) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
        ReadHead();
        Buttons();
        for (int i = 0; i < 2; i++) ReadHand(i);
        loco.Step(Mathf.Min(dt, 0.05f), hands);
        PoseAvatar(playerApe, loco, headTurn, hands, handTurns, dt);
        PlaceCamera();
        buddy.Step(dt, t, loco.Head);
        Orbs();
        playground.Step(dt, t, loco.Head);
    }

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
        updateLabel.text = "Update " + info.name + " available - press A to download";
    }

    void ReadHead()
    {
        var d = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
        if (d.TryGetFeatureValue(CommonUsages.centerEyePosition, out var p)) loco.headLocal = G.U(p);
        if (d.TryGetFeatureValue(CommonUsages.centerEyeRotation, out var q)) headTurn = G.U(q);
    }

    void PlaceCamera()
    {
        ReadHead();
        G.Place(cam.transform, loco.Head, loco.turn * headTurn);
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

    void Buttons()
    {
        var right = XRController.rightHand;
        float x = Read(right, "thumbstick", out Vector2 stick) ? stick.x : 0;
        if (Mathf.Abs(x) > 0.7f && snapReady) { loco.SnapTurn(-Mathf.Sign(x) * Mathf.PI / 6); snapReady = false; }
        if (Mathf.Abs(x) < 0.3f) snapReady = true;
        bool down = Read(right, "primaryButton", out float a) && a > 0.5f;
        if (down && !aWasDown && updateApk != "") Application.OpenURL(updateApk);
        aWasDown = down;
    }

    public static void PoseAvatar(Ape ape, Locomotion loco, Quaternion headTurn, Vector3?[] hands, Quaternion[] handTurns, float dt)
    {
        // The body follows the way you look, even when you look straight down.
        var view = loco.turn * headTurn;
        Vector3 look = view * G.Forward, flat = new Vector3(look.x, 0, look.z);
        if (flat.magnitude < 0.35f) { flat = view * G.Up * (look.y < 0 ? 1 : -1); flat.y = 0; }
        loco.bodyYaw = G.LerpAngle(loco.bodyYaw, Mathf.Atan2(-flat.x, -flat.z), Mathf.Min(1, dt * 8));
        var facing = G.Turn(G.Up, loco.bodyYaw);
        Vector3 neck = loco.Head + facing * new Vector3(0, -0.22f, 0.05f);
        // Near the ground the body leans, so it trails behind the hands.
        float room = (neck.y - World.FloorUnder(neck)) / Ape.BodyLength, lean = Mathf.Max(0.1f, Mathf.Acos(Mathf.Clamp(room, 0.17f, 1)));
        // The model faces +Z and the player looks along -Z, so turn it half way round.
        ape.PoseBody(new Pose3(neck, facing * G.Turn(G.Right, -lean) * G.Turn(G.Up, Mathf.PI)));
        for (int i = 0; i < 2; i++)
        {
            if (hands[i] == null) { ape.HangArm(i); continue; }
            // A planted hand rests on the surface; a free hand follows the controller.
            Vector3 hand = loco.ToWorld(hands[i].Value);
            if (loco.anchors[i] != null) hand = loco.anchors[i].Value + loco.normals[i] * (Ape.PalmHeight - loco.skins[i]);
            ape.PoseArm(i, new Pose3(hand, loco.turn * handTurns[i]));
        }
    }

    void Orbs()
    {
        for (int i = 0; i < orbs.Length; i++)
        {
            if (!orbs[i].gameObject.activeSelf) continue;
            Vector3 p = orbs[i].position;
            p.y = orbHeights[i] + Mathf.Sin(t * 2 + p.x) * 0.15f;
            orbs[i].position = p;
            Vector3 at = G.U(p);
            bool near = Vector3.Distance(at, loco.Head) < 0.7f;
            foreach (var h in hands) near |= h != null && Vector3.Distance(loco.ToWorld(h.Value), at) < 0.35f;
            if (!near) continue;
            orbs[i].gameObject.SetActive(false);
            score++;
            scoreLabel.text = "Orbs: " + score + "/" + orbs.Length;
        }
    }
}
