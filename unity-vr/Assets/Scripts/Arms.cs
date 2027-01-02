using System;
using System.Collections.Generic;
using UnityEngine;

// Arms that come off. Press the grip with your hand on your other arm, and you hold it: it goes where your hand goes. Pull, and it gets longer; the skin splits,
// strands of flesh still hold it for a moment, and then it is off and you have it in your hand. You can throw it and pick it up, but it never goes back on: only who dies starts again with two arms, see Died.
// Until then you bleed, and a huge pool gathers under you (Blood.cs). Whoever touches it, with whatever part of the body, has blood on that part, see Soil.
// An arm that is not there cannot push you off the ground. Only you can do this to yourself, and the goo in the tunnels, which takes both (Goo.cs). An arm that gets into the goo is gone for good.
// Every headset works out for itself how everybody's arms look, from where the hands are. Only the moments that matter are sent, see Net.Torn.
// Everything is in map coordinates. Places along an arm are metres from the shoulder.
public class Arms : MonoBehaviour
{
    // What model-src/arms/arms.py made for one side: the body without this arm (as others see it, as you see yourself), the arm, and what is raw on either end.
    // middle, way: of the tear on the resting monkey. shreds: four loose strips on the body and four on the arm: where they hang, and where they point.
    [Serializable] public class Side { public Mesh body, own, arm, stump, end; public Vector3 middle, way; public Vector3[] shreds; }
    public Side[] sides;                           // left, right
    public Mesh whole, wholeOwn, bare, bareOwn;    // bare: without either arm
    public Material fur, bloody, shade, flesh;
    public Blood blood;
    // Places all over the skin that can get bloody. rest: on the resting monkey, in Unity space, local: seen from its bone, wide: how far the blood spreads from there. part: 0 left hand, 1 right hand, 2 left forearm, 3 right forearm, 4 the rest.
    [Serializable] public struct Spot { public Vector3 rest, local; public int bone, part; public float wide; }
    public Spot[] spots; public const int MostSpots = 32; // the shader has room for so many
    public Vector3[] neckRing, waistRing;          // places round the neck and the waist, on the resting monkey: there the goo tears them apart, see Wreck.cs

    public enum Way : byte { Whole, Held, Back, Off, Loose, Fused }

    // How much longer than it is an arm gets before the skin splits, before the bone leaves its joint, and before it comes off.
    public const float Splits = 0.07f, Cracks = 0.12f, Comes = 0.19f;
    // You cannot reach so far when you hold it by the wrist, so there it takes less.
    public static float Ease(float along) => Mathf.Lerp(1, 0.6f, Mathf.InverseLerp(0.40f, 0.63f, along));
    public const float Near = 0.18f;               // this far from the middle of an arm a hand can still take hold of it
    public const float Stained = 75;               // seconds: blood from a pool stays on the skin for so long before it slowly goes
    const float Taut = 0.05f, Thin = 0.047f;       // how long a torn arm stays stretched; half the thickness of an arm in a hand
    const float Upper = 0.2808f, Cut = 0.137f;     // where the elbow is, and where it tears
    static readonly float Fore = Ape.ForeLength;
    static readonly float[] Long = { Upper - Cut, Ape.ForeLength, 0.159f }, Thick = { 0.050f, 0.045f, 0.040f, 0.026f }; // of the loose arm: from the tear to the elbow, the wrist, the fingers
    static readonly Vector3 Fingers = new Vector3(0, -0.005f, -0.06f); static readonly Vector3 Reaching = new Vector3(0, -0.052f, -0.15f).normalized; // of a hand, in hand space; the second one is the way there from the wrist
    static readonly Quaternion Straight = Quaternion.LookRotation(new Vector3(0, -1, 0), new Vector3(0, 0, -1)); // how a hand lies on a forearm when the wrist is not bent
    static readonly Vector4 Dry = new Vector4(-12, -12, 0, 0);

    internal class Parts
    {
        public Transform stump, stumpFore, sleeve, upper, fore, twist, hand; public readonly Transform[] shreds = new Transform[8]; public readonly Vector3[] tips = new Vector3[8], speeds = new Vector3[8]; public bool hang;
        public SkinnedMeshRenderer raw, end, skin; public Sinews sinews;
    }

    public class Limb
    {
        public Ape ape; public bool own, split, cracked, flip, rests, silent, dirty, goo; public int side; public Way way; public string key;
        public float along, pull, most, gap, stray, stretch = 1, age, since = 99, calm, wring, heard, tellIn, twitchIn, curl = 0.3f, wantCurl = 0.3f, dripIn, beatIn, poolIn, endIn, trailIn, pain, creep;
        public Ape.Arm now, from; public Vector3 slip, back, takenBack, heldBack; public Quaternion late = Quaternion.identity;
        public readonly Vector3[] at = new Vector3[4], speed = new Vector3[4], taken = new Vector3[4]; public Vector3[] goal;
        public Vector4 soak = Dry;
        public float[] stain, stained; public readonly float[] dipped = { 9, 9, 9, 9, 9 }; // how bloody each of the spots is, 0 to 1, and for how long since it was in a pool; the same for each part
        internal Parts[] parts = new Parts[2]; internal SkinnedMeshRenderer[] skins; internal Transform[][] bones; internal Material[][] looks; internal bool[] mine; internal bool wet;
        public Limb twin; internal Limb first;     // the other arm of the same monkey, when that comes off too, and the way back from there
        public bool headless, halved; public float neckRed, waistRed; // the goo has torn off the head, and has torn the body in two; how far the blood has come from there, in metres
        public Vector3? by; public Vector3 into;   // where the hand of the goo is that has it, and which way the wall is that it goes into. goo: that is who took it
        public bool Attached => way is Way.Whole or Way.Held or Way.Back;
        public Vector3 Stump, End;                 // the middle of the raw flesh on the body and on the arm
    }

    readonly Dictionary<Ape, Limb> limbs = new Dictionary<Ape, Limb>(); readonly List<Ape> lost = new List<Ape>();
    readonly List<(float at, byte who, Net.Torn t)> news = new List<(float, byte, Net.Torn)>();
    readonly System.Random dice = new System.Random(31);
    Net net; global::Others others; Grasp grasp; Camcorder film; MaterialPropertyBlock block; float clock; int warm;
    static readonly int SoakId = Shader.PropertyToID("_Soak"), TouchId = Shader.PropertyToID("_Touch"), TouchedId = Shader.PropertyToID("_Touched"); readonly Vector4[] touch = new Vector4[MostSpots];
    [NonSerialized] public int clasp = -1;         // this hand of yours holds something else, see Escape.cs
    public Limb Mine { get; private set; }
    static bool Twin(Limb l) => l.twin != null && l.twin.way != Way.Whole;
    public bool Busy => Mine.way is Way.Held or Way.Off; // one hand holds the other arm, so neither of them holds you up

    float Any(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    Vector3 Ball() => new Vector3(Any(-1, 1), Any(-1, 1), Any(-1, 1));

    public void Begin(Net net, Ape mine, global::Others others, Grasp grasp, Camcorder film)
    {
        this.net = net; this.others = others; this.grasp = grasp; this.film = film; block = new MaterialPropertyBlock();
        net.PoolIs += (at, area, idle) => blood.Pool(at, area, idle);
        Mine = Of(mine); Mine.own = true; net.TornIs += (who, t) => news.Add((clock + 0.1f, who, t)); // the picture of the others is a tenth of a second old, see Peer
    }

    internal Limb Of(Ape ape)
    {
        if (limbs.TryGetValue(ape, out var l)) return l;
        limbs[ape] = l = new Limb { ape = ape, key = "arm" + limbs.Count };
        l.skins = Array.FindAll(ape.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.sharedMesh == whole || r.sharedMesh == wholeOwn);
        l.bones = Array.ConvertAll(l.skins, r => r.bones); l.looks = Array.ConvertAll(l.skins, r => r.sharedMaterials); l.mine = Array.ConvertAll(l.skins, r => r.sharedMesh == wholeOwn);
        return l;
    }
    public IEnumerable<Limb> Others { get { foreach (var l in limbs.Values) if (!l.own) yield return l; } } // for the checks
    public Limb Find(Ape ape) => limbs.TryGetValue(ape, out var l) ? l : null;

    // ---------------------------------------------------------------- your own hands

    readonly bool[] was = new bool[2], spare = new bool[2]; readonly Vector3?[] all = new Vector3?[2], some = new Vector3?[2]; readonly bool[] missing = new bool[2]; bool strays;

    // What your grips do, before anything else uses them. may: you can do this now. must: the body is not yours any more, so you let go of everything.
    // Returns the grips that are still free for other things.
    public bool[] Grip(Vector3?[] hands, bool[] grips, bool may, bool must)
    {
        var l = Mine; int h = 1 - l.side; float along;
        if (l.by != null) { } // the goo has it, and your other hand as well
        else if (must) Open();
        else if (l.way == Way.Whole)
        {
            for (int i = 0; i < 2 && may && l.way == Way.Whole; i++) if (grips[i] && !was[i] && hands[i] != null && hands[1 - i] != null && On(l.ape.Posed(1 - i), l.ape.Palm(i), out along)) { Grab(l, 1 - i, along, true); Tell(l, true); }
        }
        else if (l.way == Way.Held)
        {
            if (!may || !grips[h] || hands[h] == null) { LetGo(l); Tell(l, true); }
            else if (l.pull > Comes * Ease(l.along)) { TearOff(l, true); Tell(l, true); }
        }
        else if (l.way == Way.Off)
        {
            if (!grips[h]) { Drop(l); Tell(l, true); }
        }
        else if (l.way == Way.Loose)
        {
            if (may && grips[h] && !was[h] && hands[h] != null && OnLoose(l, l.ape.Palm(h), out along)) { PickUp(l, along, null); Tell(l, true); }
        }
        for (int i = 0; i < 2; i++) { was[i] = grips[i]; spare[i] = grips[i] && !(i == 1 - l.side && l.way is Way.Held or Way.Off); }
        return spare;
    }

    // Takes away the hand that is not there, before the body moves with its hands. One that is pulled far from where you really have it cannot hold on to anything either.
    public void Hide(Vector3?[] hands)
    {
        strays = Mine.way == Way.Held && Mine.stray > (strays ? 0.08f : 0.12f);
        for (int i = 0; i < 2; i++) { all[i] = hands[i]; missing[i] = Lacks(i) || strays && Mine.side == i; if (missing[i]) hands[i] = null; }
    }
    // The same hands with it, for showing the body: what is left of the arm still moves as you move.
    public Vector3?[] Shown(Vector3?[] hands) { if (!missing[0] && !missing[1]) return hands; for (int i = 0; i < 2; i++) if (!missing[i]) all[i] = hands[i]; return all; }
    bool Lacks(int i) => Mine.way >= Way.Off && Mine.side == i || Twin(Mine) && Mine.twin.way >= Way.Off && Mine.twin.side == i;
    // And without it, for the menu.
    public Vector3?[] Left(Vector3?[] hands) { for (int i = 0; i < 2; i++) some[i] = Lacks(i) ? null : hands[i]; return some; }
    // Lets go of the arm, whether it is still on the body or not. What is torn off stays off.
    public void Open() { if (Mine.by != null) return; if (Mine.way == Way.Held) LetGo(Mine); else if (Mine.way == Way.Off) Drop(Mine); else return; Tell(Mine, true); }
    // You have died, and start again with two arms and a clean skin.
    public void Died() { Mend(Mine); Clean(Mine); if (Twin(Mine)) Restore(Mine.twin); if (Mine.way != Way.Whole) { Restore(Mine); Tell(Mine, true); } }

    // Is this hand on that arm? along: where.
    static bool On(Ape.Arm a, Pose3 palm, out float along)
    {
        Vector3 x = palm.Apply(Ape.Held(Thin * 0.6f)); float best = Near, place = -1;
        void Try(Vector3 p, Vector3 q, float from, float length) { float k = Mathf.Clamp01(Vector3.Dot(x - p, q - p) / Mathf.Max(1e-5f, (q - p).sqrMagnitude)), far = Vector3.Distance(x, Vector3.Lerp(p, q, k)); if (far < best) { best = far; place = from + k * length; } }
        Try(Vector3.Lerp(a.from, a.elbow, 0.55f), a.elbow, Upper * 0.55f, Upper * 0.45f); Try(a.elbow, a.wrist, Upper, Fore); Try(a.wrist, Vector3.Lerp(a.wrist, a.hand.p, 0.6f), Upper + Fore - 0.01f, 0);
        along = Mathf.Min(place, Upper + Fore - 0.01f); return along >= 0;
    }
    static bool OnLoose(Limb l, Pose3 palm, out float along)
    {
        Vector3 x = palm.Apply(Ape.Held(Thin * 0.6f)); float best = Near + 0.04f; along = -1; float[] from = { Cut, Upper, Upper + Fore - 0.01f };
        for (int i = 0; i < 3; i++) { Vector3 p = l.at[i], q = l.at[i + 1]; float k = Mathf.Clamp01(Vector3.Dot(x - p, q - p) / Mathf.Max(1e-5f, (q - p).sqrMagnitude)), far = Vector3.Distance(x, Vector3.Lerp(p, q, k)); if (far < best) { best = far; along = from[i] + (i < 2 ? k * Long[i] : 0); } }
        return along >= 0;
    }

    // ---------------------------------------------------------------- what can happen

    static Vector3 Point(Ape.Arm a, float along) => along <= Upper ? Vector3.Lerp(a.from, a.elbow, along / Upper) : Vector3.Lerp(a.elbow, a.wrist, (along - Upper) / Fore);
    static Vector3 Hold(Limb l) => l.by ?? l.ape.Palm(1 - l.side).Apply(Ape.Held(Thin));
    void Shake(Limb l, float strong, float seconds) { if (l.own && !l.silent) Buzz.Both(strong, seconds); }
    void Say(Limb l, string what, Vector3 at, float loud, float pitch = 1, float near = 2) { if (!l.silent) Sounds.Play(what, at, loud, pitch, near); }

    void Grab(Limb l, int side, float along, bool fresh)
    {
        if (along > Upper - 0.02f && along < Upper + 0.06f) along = Upper; // the elbow itself
        l.side = side; l.along = along; l.way = Way.Held; l.age = l.pull = l.most = l.gap = l.stray = l.creep = 0; l.split = l.cracked = false; l.stretch = 1; l.now = l.ape.Posed(side);
        l.slip = Point(l.now, along) - Hold(l);
        if (!fresh) return;
        Say(l, "soft", Hold(l), 0.6f, 0.85f, 1); if (l.own) { if (!l.goo) Buzz.Hand(1 - side, 0.5f, 0.06f); Buzz.Hand(side, l.goo ? 1 : 0.3f, 0.06f); }
    }

    void Split(Limb l)
    {
        l.split = true; Wear(l); Raw(l, 0); l.since = 99;
        if (l.silent) return;
        Vector3 way = (l.now.elbow - l.now.from).normalized; Say(l, "rip", l.Stump, 0.7f, 1.25f); Say(l, "wet", l.Stump, 0.9f); Shake(l, 0.8f, 0.12f);
        blood.Spray(l.Stump, way * 0.9f, 0.9f, 22, 0.0060f, 6); blood.Mist(l.Stump, way * 0.5f, 2, 0.05f);
    }

    void Crack(Limb l)
    {
        l.cracked = true; Say(l, "snap", l.Stump, 1, 0.8f); Say(l, "neck", l.Stump, 0.9f, 0.7f); Shake(l, 1, 0.1f);
        if (!l.silent) blood.Spray(l.Stump, (l.now.elbow - l.now.from).normalized * 1.3f, 1.1f, 16, 0.0065f, 5);
    }

    // It is off, and the other hand has it.
    void TearOff(Limb l, bool fresh, bool? flip = null)
    {
        if (!l.split) { bool quiet = l.silent; l.silent = true; Split(l); l.silent = quiet; }
        var a = l.now; Vector3 up = (a.elbow - a.from).normalized, f = (a.wrist - a.elbow).normalized;
        l.at[0] = a.elbow - up * Long[0]; l.at[1] = a.elbow; l.at[2] = a.wrist; l.at[3] = a.hand.Apply(Fingers); for (int i = 0; i < 4; i++) l.speed[i] = up * (i == 0 ? 1.6f : 0.6f);
        l.back = Square(a.low, f); l.wring = Mathf.Clamp(Vector3.SignedAngle(l.back, a.roll, f) * Mathf.Deg2Rad / 0.85f, -2.4f, 2.4f); l.late = Quaternion.identity; l.late = Quaternion.Inverse(Limp(l).hand.q) * a.hand.q;
        l.since = 0; l.rests = false; l.goal = null; l.beatIn = l.dripIn = 0; l.twitchIn = 0.5f; l.ape.gone[l.side] = true;
        if (l.by != null) Fuse(l, l.into); else Take(l, flip);
        if (!fresh) { l.since = 40; l.soak[l.side] = 13; l.soak[3 - l.side] = 1; return; }
        Say(l, "rip", l.Stump, 1, 0.9f, 3); Say(l, "splat", l.Stump, 1, 1, 3); Say(l, "snap", l.Stump, 1, 0.9f, 3); Say(l, "wet", l.End, 1, 0.8f); if (!(l.first ?? l).headless) Say(l, "moan", l.ape.Chest.p, 0.45f, 1.15f, 3); Shake(l, 1, 0.45f); l.pain = 1;
        if (l.silent) return;
        blood.Spray(l.Stump, up * 2.3f + new Vector3(0, 0.5f, 0), 1.5f, 60, 0.0075f, 14); blood.Spray(l.End, -up * 1.4f, 1.1f, 26, 0.0065f, 8, 0.15f); blood.Mist(l.Stump, up * 1.4f, 7, 0.10f); blood.Throw(l.Stump, up * 2 + new Vector3(0, 0.8f, 0), 1.2f, 5);
        l.poolIn = l.endIn = 0; l.trailIn = 0.5f;
        if (l.own) film?.Tear(1);
    }

    // The hand closes round it, and turns it so that it lies across the palm.
    void Take(Limb l, bool? flip)
    {
        var palm = l.ape.Palm(1 - l.side); int s = l.along > Upper ? 1 : 0; Vector3 way = (l.at[s + 1] - l.at[s]).normalized, axis = palm.q * G.Right;
        l.flip = flip ?? Vector3.Dot(way, axis) < 0; if (l.flip) axis = -axis;
        l.way = Way.Off; l.age = l.calm = 0; l.rests = false; l.goal = null; l.ape.lift[1 - l.side] = Vector3.zero; for (int i = 0; i < 4; i++) l.taken[i] = palm.Undo(l.at[i]);
        Vector3 f = (l.at[2] - l.at[1]).normalized, own = s == 1 ? l.back : Square(Quaternion.FromToRotation(f, way) * l.back, way); var undo = Quaternion.Inverse(palm.q);
        l.takenBack = undo * own; l.heldBack = undo * (Quaternion.FromToRotation(way, axis) * own);
    }

    void PickUp(Limb l, float along, bool? flip)
    {
        l.along = Mathf.Max(along, Cut + 0.03f); Take(l, flip);
        Say(l, "wet", Hold(l), 0.6f, 1, 1.2f); if (l.own) Buzz.Hand(1 - l.side, 0.6f, 0.08f);
    }

    void Drop(Limb l)
    {
        l.way = Way.Loose; l.age = l.calm = 0; l.rests = false; l.goal = null; for (int i = 0; i < 4; i++) l.speed[i] = Vector3.ClampMagnitude(l.speed[i], 9);
        Say(l, "soft", l.at[1], 0.3f, 1, 1); if (l.own && !l.silent) Buzz.Hand(1 - l.side, 0.25f, 0.04f);
    }

    // The hand opens before it is off: it goes where it belongs.
    void LetGo(Limb l)
    {
        l.from = l.now; l.creep = l.gap; l.way = Way.Back; l.age = 0;
    }

    // The goo has it: it goes into the wall with the hand that pulled it off, or it sinks into the wall where it lies, and is never seen again.
    public const float Swallows = 1.5f;            // seconds until it is gone
    [NonSerialized] public Func<Vector3, float> deep; // how deep in the goo a place is, in metres, see GooLook.At
    public event Action<Limb> Eaten;               // it takes this one now
    void Fuse(Limb l, Vector3 into)
    {
        l.way = Way.Fused; l.age = l.calm = 0; l.rests = false; l.goal = null; l.into = into.sqrMagnitude > 0.01f ? into.normalized : -G.Up; if (!l.silent) Eaten?.Invoke(l);
    }

    // Two arms, as if nothing had happened; only the blood takes a while to go.
    void Restore(Limb l)
    {
        if (l.way == Way.Whole) return;
        var p = l.parts[l.side]; if (p != null) { p.raw.enabled = p.end.enabled = p.skin.enabled = false; p.sinews.Hide(); p.hang = false; }
        l.way = Way.Whole; l.age = 0; l.since = 99; l.split = l.cracked = false; l.pull = l.gap = l.stray = 0; l.goal = null; l.by = null; l.goo = false; l.ape.gone[l.side] = false; l.ape.holds[0] = l.ape.holds[1] = 0; Wear(l); l.ape.Lay(l.side, l.ape.Posed(l.side));
    }

    // ---------------------------------------------------------------- how it looks

    static Vector3 Square(Vector3 v, Vector3 to) { v -= to * Vector3.Dot(v, to); return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.Cross(to, Mathf.Abs(to.y) < 0.9f ? G.Up : G.Right).normalized; }
    static Pose3 RestUpper(int side) { float s = side == 0 ? 1 : -1; Vector3 a = Ape.Mirror(Ape.Shoulder, s), b = Ape.Mirror(Ape.Elbow, s); return new Pose3(a, Ape.Frame(a, b, G.Forward)); }
    static Pose3 RestFore(int side) { float s = side == 0 ? 1 : -1; Vector3 a = Ape.Mirror(Ape.Elbow, s), b = Ape.Mirror(Ape.HandJoint, s); return new Pose3(a, Ape.Frame(a, b, G.Forward)); }
    static Vector3 Carry(Pose3 bone, float stretch, int side, Vector3 rest) { Vector3 p = RestUpper(side).Undo(rest); p.y *= stretch; return bone.Apply(p); }

    // The arm when something takes it at this place and pulls it there: first the elbow gets straight, then it gets longer.
    static Ape.Arm Pulled(Ape.Arm r, Vector3 x, float along, float gap, out float pull)
    {
        Vector3 to = x - r.from; float far = Mathf.Max(to.magnitude, 0.05f); Vector3 dir = to / far; pull = Mathf.Max(0, far - along); gap = Mathf.Min(gap, pull); far -= gap;
        var o = r; o.from = r.from + dir * gap; Vector3 f; float rest;
        if (along <= Upper) { o.elbow = x + dir * (Upper - along); f = Quaternion.FromToRotation(r.elbow - r.from, dir) * (r.wrist - r.elbow).normalized; rest = Fore; }
        else
        {
            float b = along - Upper;
            if (far >= along) o.elbow = o.from + dir * (far * Upper / along);
            else
            {
                float k = Mathf.Clamp((Upper * Upper - b * b + far * far) / (2 * far), -Upper, Upper); Vector3 side = r.elbow - r.from; side -= dir * Vector3.Dot(side, dir);
                o.elbow = o.from + dir * k + (side.magnitude > 0.02f ? side.normalized : Square(r.back, dir)) * Mathf.Sqrt(Mathf.Max(0, Upper * Upper - k * k));
            }
            f = (x - o.elbow).normalized; rest = Vector3.Distance(o.elbow, x) + Upper + Fore - along;
        }
        o.wrist = o.elbow + f * rest; var q = Quaternion.FromToRotation(r.wrist - r.elbow, f); o.hand = Ape.HandAt(o.wrist, q * r.hand.q);
        o.back = Quaternion.FromToRotation(r.elbow - r.from, o.elbow - o.from) * r.back; o.low = q * r.low; o.roll = q * r.roll; return o;
    }

    // The loose arm from its four places.
    static Ape.Arm Limp(Limb l)
    {
        Vector3 u = (l.at[1] - l.at[0]).normalized, f = (l.at[2] - l.at[1]).normalized, tip = (l.at[3] - l.at[2]).normalized, low = Square(l.back, f);
        var q = Ape.Frame(Vector3.zero, f, low) * G.Turn(G.Up, l.wring) * Straight; q = Quaternion.FromToRotation(q * Reaching, tip) * q * l.late;
        return new Ape.Arm { from = l.at[1] - u * Upper, elbow = l.at[1], wrist = l.at[2], back = Square(Quaternion.FromToRotation(f, u) * low, u), low = low, roll = G.Turn(f, l.wring * 0.85f) * low, hand = Ape.HandAt(l.at[2], q) };
    }

    internal static SkinnedMeshRenderer Skin(string name, Mesh mesh, Transform parent, Transform[] bones, Transform root, params Material[] looks)
    {
        var s = new GameObject(name).AddComponent<SkinnedMeshRenderer>(); s.transform.SetParent(parent, false); s.sharedMesh = mesh; s.sharedMaterials = looks; s.bones = bones; s.rootBone = root; s.quality = SkinQuality.Bone4; s.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.5f);
        s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s.receiveShadows = false; s.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; s.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; s.enabled = false; return s;
    }

    Parts Have(Limb l, int side)
    {
        if (l.parts[side] != null) return l.parts[side];
        var p = l.parts[side] = new Parts(); var s = sides[side]; string n = side == 0 ? "L" : "R"; var root = new GameObject("Torn arm " + n).transform; root.SetParent(l.ape.transform, false);
        Transform Bone(string name) { var t = new GameObject(name).transform; t.SetParent(root, false); return t; }
        p.stump = Bone("Stump"); p.stumpFore = Bone("Stump fore"); p.sleeve = Bone("Sleeve"); p.upper = Bone("Upper"); p.fore = Bone("Fore"); p.twist = Bone("Twist"); p.hand = Bone("Hand"); for (int i = 0; i < 8; i++) p.shreds[i] = Bone("Shred " + i);
        p.raw = Skin("Raw shoulder", s.stump, root, new[] { l.ape.body, p.stump, p.shreds[0], p.shreds[1], p.shreds[2], p.shreds[3] }, p.stump, flesh);
        p.end = Skin("Raw end", s.end, root, new[] { p.sleeve, p.upper, p.shreds[4], p.shreds[5], p.shreds[6], p.shreds[7] }, p.upper, flesh);
        // the bones of the whole monkey, in the same order; what is not on the arm goes with the sleeve
        var bones = Array.ConvertAll(l.bones[0], b => b == l.ape.upper[side] ? p.upper : b == l.ape.fore[side] ? p.fore : b == l.ape.twist[side] ? p.twist : b == l.ape.hands[side] ? p.hand : p.sleeve);
        p.skin = Skin("Arm", s.arm, root, bones, p.upper, bloody, shade); p.sinews = new Sinews(root, flesh, 5 + side);
        return p;
    }

    // Puts on the skin that fits: whole, or without the arms that are torn.
    void Wear(Limb any)
    {
        var l = any.first ?? any; var torn = new Parts[2]; for (int s = 0; s < 2; s++) if (l.split && l.side == s || l.twin != null && l.twin.split && l.twin.side == s) torn[s] = Have(l, s);
        for (int i = 0; i < l.skins.Length; i++)
        {
            bool own = l.mine[i] || l.headless; var one = sides[torn[0] != null ? 0 : 1]; // the skin that you see of yourself ends at the neck
            l.skins[i].sharedMesh = torn[0] == null && torn[1] == null ? own ? wholeOwn : whole : torn[0] != null && torn[1] != null ? own ? bareOwn : bare : own ? one.own : one.body;
            l.skins[i].bones = Array.ConvertAll(l.bones[i], b => { for (int s = 0; s < 2; s++) if (torn[s] != null) { if (b == l.ape.upper[s]) return torn[s].stump; if (b == l.ape.fore[s]) return torn[s].stumpFore; } return b; });
            for (int h = 0; h < 2; h++) Ape.Close(l.skins[i], h, l.ape.Closed(h));
        }
    }

    // The goo tears somebody to pieces. Without a head they wear the skin that ends at the neck; once the body is in two, both halves are shown instead of it (Wreck.cs).
    public void Behead(Ape ape) { var l = Of(ape); if (l.headless) return; l.headless = true; Wear(l); ape.head.gameObject.SetActive(false); }
    public void Halve(Ape ape) { var l = Of(ape); l.halved = true; foreach (var r in l.skins) r.enabled = false; }
    void Mend(Limb l) { l.neckRed = l.waistRed = 0; if (l.halved) { l.halved = false; foreach (var r in l.skins) r.enabled = true; } if (l.headless) { l.headless = false; Wear(l); l.ape.head.gameObject.SetActive(true); } }
    // Somebody else starts again, whole and clean. You yourself have died, see above.
    public void Anew(Ape ape) { if (!limbs.TryGetValue(ape, out var l)) return; bool q = l.silent; l.silent = true; Mend(l); if (Twin(l)) Restore(l.twin); Restore(l); Clean(l); l.silent = q; }

    // Places what is raw on both ends, the strips that hang on them, and the loose arm.
    void Raw(Limb l, float dt)
    {
        var p = Have(l, l.side); var rest = l.ape.Posed(l.side); bool on = l.Attached; var s = sides[l.side]; var upper = RestUpper(l.side); var undo = Quaternion.Inverse(upper.q);
        // what is left of the arm on the body: it points to the arm as long as that hangs on it, and then to where you would have it
        Vector3 dir = (on ? l.now.elbow : rest.elbow) - rest.from; l.stretch = dt > 0 ? Mathf.MoveTowards(l.stretch, 1, dt * 4) : Mathf.Min(1.35f, Vector3.Distance(l.now.from, l.now.elbow) / Upper);
        var stump = new Pose3(rest.from, Ape.Frame(rest.from, rest.from + dir, on ? l.now.back : rest.back)); float open = on ? G.Smooth(0, 0.03f, l.gap) : 1, longer = Vector3.Distance(l.now.from, l.now.elbow) / Upper;
        G.Place(p.stump, stump.p, stump.q); p.stump.localScale = new Vector3(1, l.stretch, 1);
        // the last bit of skin that the elbow moves goes with the stump once it is open, and what belongs to the chest on the other side goes with the arm
        var fore = RestFore(l.side); Pose3 a = new Pose3(l.now.elbow, Ape.Frame(l.now.elbow, l.now.wrist, l.now.low)), b = new Pose3(stump.Apply(upper.Undo(fore.p)), stump.q * undo * fore.q); G.Place(p.stumpFore, Vector3.Lerp(a.p, b.p, open), Quaternion.Slerp(a.q, b.q, open));
        var arm = new Pose3(l.now.from, Ape.Frame(l.now.from, l.now.elbow, l.now.back)); a = l.ape.Chest; b.q = arm.q * undo; b.p = arm.p - b.q * upper.p; G.Place(p.sleeve, Vector3.Lerp(a.p, b.p, open), Quaternion.Slerp(a.q, b.q, open));
        Ape.Lay(l.now, p.upper, p.fore, p.twist, p.hand); Ape.Close(p.skin, l.side, on ? l.ape.Closed(l.side) : l.curl);
        l.Stump = Carry(stump, l.stretch, l.side, s.middle); l.End = Carry(arm, longer, l.side, s.middle);

        Shreds(p, 0, stump, l.stretch, l.side, dt); Shreds(p, 4, arm, longer, l.side, dt); p.hang = true;
        var turn = Quaternion.FromToRotation(G.Up, s.way); int snapped = p.sinews.Step(dt, clock, new Pose3(l.Stump, stump.q * undo * turn), new Pose3(l.End, arm.q * undo * turn), l.gap, !on);
        if (snapped > 0 && on) { Vector3 mid = (l.Stump + l.End) / 2; Say(l, "wet", mid, 0.5f, 1.3f, 1.5f); if (!l.silent) blood.Spray(mid, Vector3.zero, 1, 5 * snapped, 0.005f, 1); if (l.own) Buzz.Both(0.7f, 0.05f); }
        p.raw.enabled = true; p.end.enabled = p.skin.enabled = l.way != Way.Fused || l.age < Swallows;
    }

    void Shreds(Parts p, int first, Pose3 bone, float stretch, int side, float dt)
    {
        const float Length = 0.055f; var turn = bone.q * Quaternion.Inverse(RestUpper(side).q);
        for (int i = first; i < first + 4; i++)
        {
            Vector3 root = Carry(bone, stretch, side, sides[side].shreds[i * 2]), way = turn * sides[side].shreds[i * 2 + 1], want = root + way * Length;
            if (!p.hang || dt <= 0 || (p.tips[i] - want).sqrMagnitude > 0.09f) { p.tips[i] = want; p.speeds[i] = Vector3.zero; }
            // a wet strip: it swings after everything that moves it, and hangs down
            for (float left = Mathf.Min(dt, 0.05f); left > 0.0001f; left -= 0.008f) { float h = Mathf.Min(left, 0.008f); p.speeds[i] += ((want - p.tips[i]) * 190 - p.speeds[i] * 11 - G.Up * 9.8f) * h; p.tips[i] += p.speeds[i] * h; }
            Vector3 to = p.tips[i] - root; if (to.magnitude < 0.01f || Vector3.Angle(to, way) > 75) to = Vector3.RotateTowards(way, to, 75 * Mathf.Deg2Rad, 0);
            G.Place(p.shreds[i], root, Quaternion.FromToRotation(way, to) * turn);
        }
    }

    // ---------------------------------------------------------------- every frame

    // The host tells whoever comes later about the pools that are there, one after the other.
    readonly Dictionary<byte, int> told = new Dictionary<byte, int>(); readonly List<byte> left = new List<byte>(); float poolTellIn;
    void Welcome(float dt)
    {
        if (!net.Hosting) { told.Clear(); return; }
        if ((poolTellIn -= dt) > 0) return;
        poolTellIn = 0.12f; left.Clear(); foreach (var k in told.Keys) if (!net.peers.ContainsKey(k)) left.Add(k); foreach (var k in left) told.Remove(k);
        foreach (var k in net.peers.Keys)
        {
            told.TryGetValue(k, out int i); while (i < blood.puddles.Length && !blood.Tells(i, out _, out _, out _)) i++;
            if (i < blood.puddles.Length && blood.Tells(i, out var at, out float area, out float idle) && net.SendPool(k, at, area, idle)) i++;
            told[k] = i;
        }
    }

    // Call it when all monkeys stand where they are now.
    public void Step(float dt, float t, Vector3 eye, Vector3 view)
    {
        clock += dt; Warm(eye, view); Welcome(dt);
        for (int i = 0; i < news.Count; i++) if (news[i].at <= clock) { var n = news[i]; news.RemoveAt(i--); if (net.peers.TryGetValue(n.who, out var peer) && others.Find(peer) is Ape ape && ape != null && ape.isActiveAndEnabled) Heard(Of(ape), n.t); }
        lost.Clear(); foreach (var k in limbs.Keys) if (k == null) lost.Add(k); foreach (var k in lost) limbs.Remove(k);
        // whoever comes near a pool may touch it
        foreach (var a in others.Bodies) Near_(a); if (dummies != null) foreach (var a in dummies.Bodies) Near_(a);
        foreach (var l in limbs.Values)
        {
            Soil(l, dt);
            if (l.way == Way.Whole && !Twin(l) && !l.wet && !l.dirty && l.neckRed <= 0 && l.pain <= 0 && l.ape.Closed(0) + l.ape.Closed(1) == 0) continue;
            // nobody who cannot be seen has anything torn, and when no word comes any more it is over
            if (!l.own && (l.way != Way.Whole || Twin(l)) && (!l.ape.isActiveAndEnabled || clock - l.heard > 6)) { bool q = l.silent; l.silent = true; if (Twin(l)) Restore(l.twin); Restore(l); l.silent = q; }
            if (l.own && deep != null && l.way is Way.Loose or Way.Off && Sinks(l, out var into)) { if (l.way == Way.Off) Drop(l); Fuse(l, into); Tell(l, true); }
            if (Twin(l)) Live(l.twin, dt); Live(l, dt);
            if (l.own && !l.goo && l.way is not (Way.Whole or Way.Back) && (l.tellIn -= dt) <= 0) Tell(l, false);
        }
        float hurts = Mathf.Max(Mine.pain, Twin(Mine) ? Mine.twin.pain : 0); grasp?.Hurt(Mine.goo || Mine.headless || Mine.twin?.goo == true ? 0.14f * hurts * hurts : 0.85f * hurts, // you have to see what the goo does to you
            0.5f + 0.5f * Mathf.Sin(clock * Mathf.PI * 2 / 0.64f));
        blood.Step(dt, t, eye);
    }

    void Live(Limb l, float dt)
    {
        l.age += dt; l.since += dt; var rest = l.ape.Posed(l.side); int h = 1 - l.side; float hurts = 0;
        if (l.way == Way.Held)
        {
            Vector3 x = Hold(l) + l.slip * (1 - G.Smooth(0, 0.15f, l.age)); l.now = Pulled(rest, x, l.along, l.gap, out l.pull); l.stray = Vector3.Distance(x, Point(rest, l.along));
            float ease = Ease(l.along), much = l.pull / ease; if (!l.split && much > Splits) Split(l); if (!l.cracked && much > Cracks) Crack(l);
            l.gap = Mathf.MoveTowards(l.gap, l.split ? Mathf.Max(0, l.pull - Taut * ease) : 0, dt * 1.5f); l.now = Pulled(rest, x, l.along, l.gap, out _);
            hurts = 0.25f * G.Smooth(0, Splits, much) + 0.35f * G.Smooth(Splits, Comes, much);
            // it creaks with every bit that it gets longer, and shakes more and more
            if (l.pull > l.most + 0.017f) { l.most = l.pull; Say(l, l.split ? "wet" : "slime", Point(l.now, 0.1f), 0.25f + 0.6f * Mathf.Clamp01(much / Comes), l.split ? 1.1f : 0.75f + l.pull * 3, 1.5f); }
            l.most = Mathf.Min(l.most, l.pull + 0.03f);
            if (l.own && l.pull > 0.005f && (l.creep += dt) > 0.05f) { l.creep = 0; Buzz.Both(0.10f + 0.75f * Mathf.Clamp01(much / Comes), 0.06f); }
            if (l.by != null && much > Comes) TearOff(l, true);
        }
        else if (l.way == Way.Back)
        {
            float k = G.Smooth(0, 0.18f, l.age); l.now = Ape.Arm.Mix(l.from, rest, k); l.gap = l.creep * (1 - k);
            if (k >= 1)
            {
                bool torn = l.split; Vector3 at = l.Stump; Restore(l);
                if (torn) { Say(l, "splat", at, 0.8f, 1.1f); Say(l, "slime", at, 0.8f, 0.9f); Say(l, "neck", at, 0.6f, 1.1f); Shake(l, 0.9f, 0.12f); if (!l.silent) blood.Spray(at, Vector3.zero, 1, 12, 0.006f, 4); }
            }
        }
        else if (l.way == Way.Off) { InHand(l, dt); l.now = Limp(l); }
        else if (l.way == Way.Fused) { if (l.age < Swallows) { Drawn(l, dt); l.now = Limp(l); } }
        else if (l.way == Way.Loose) { if (l.goal != null) Glide(l, dt); else if (!l.rests) Fall(l, dt, -1); l.now = Limp(l); }

        if (l.way != Way.Whole && l.split) { Raw(l, dt); if (!l.Attached) Bleed(l, dt); }
        if (l.way is Way.Held or Way.Back && !l.split) l.ape.Lay(l.side, l.now);

        // hands, pain, and blood on the skin
        if (l.first == null && !l.goo && !Twin(l))
        {
            bool grips = l.way is Way.Held or Way.Off; l.ape.Close(h, Mathf.MoveTowards(l.ape.Closed(h), grips || l.own && clasp == h ? 1 : 0, dt * 9)); if (!l.ape.gone[l.side]) l.ape.Close(l.side, Mathf.MoveTowards(l.ape.Closed(l.side), l.own && clasp == l.side ? 1 : 0, dt * 9));
            l.ape.holds[h] = l.way == Way.Off ? Thin : 0;
        }
        if (l.way >= Way.Off && l.since < 30) hurts = Mathf.Exp(-l.since / 2.4f); l.pain = Mathf.MoveTowards(l.pain, hurts, dt * (hurts > l.pain ? 4 : 0.9f));
        Soak(l, dt);
    }

    // ---------------------------------------------------------------- blood from the ground

    public Dummies dummies;
    void Near_(Ape ape) { if (ape != null && ape.isActiveAndEnabled && !limbs.ContainsKey(ape) && blood.Around(ape.Chest.p, 1.6f)) Of(ape); }
    void Clean(Limb l) { if (l.stain != null) Array.Clear(l.stain, 0, l.stain.Length); l.dirty = false; l.soak = Dry; l.pain = 0; Soak(l, 0); }

    // Every spot of the skin that is in a pool gets bloody, and stays so for a while. It is the spot that touched it, and nothing else.
    void Soil(Limb l, float dt)
    {
        bool lost = l.way >= Way.Off, near = l.ape.isActiveAndEnabled && blood.Around(l.ape.Chest.p, 1.6f), loose = lost && blood.Around(l.at[1], 0.9f);
        if (!l.dirty && !near && !loose) return;
        if (l.stain == null) { l.stain = new float[spots.Length]; l.stained = new float[spots.Length]; }
        for (int i = 0; i < 5; i++) l.dipped[i] += dt;
        bool any = false; var far = lost ? l.parts[l.side].skin.bones : null;
        for (int i = 0; i < spots.Length; i++)
        {
            var s = spots[i]; bool off = lost && s.part < 4 && (s.part & 1) == l.side; l.stained[i] += dt;
            if (off ? loose : near)
            {
                Vector3 p = G.U((off ? far : l.bones[0])[s.bone].TransformPoint(s.local));
                if (blood.In(p, s.part < 2 ? 0.035f : 0.05f))
                {
                    if (l.dipped[s.part] > 0.35f) Dip(l, s.part, p, off);
                    l.dipped[s.part] = 0; l.stained[i] = 0; l.stain[i] = Mathf.MoveTowards(l.stain[i], 1, dt * 7);
                }
            }
            if (l.stained[i] > Stained) l.stain[i] = Mathf.MoveTowards(l.stain[i], 0, dt * 0.04f);
            any |= l.stain[i] > 0;
        }
        l.dirty = any;
    }

    // A part of somebody has just come down in a pool.
    void Dip(Limb l, int part, Vector3 at, bool off)
    {
        if (l.silent) return;
        Say(l, "wet", at, part < 2 ? 0.55f : 0.4f, Any(1.05f, 1.3f), 1.2f); blood.Spray(at + G.Up * 0.02f, G.Up * 0.9f, 0.6f, 6, 0.005f, 0);
        if (l.own && !off) { if (part < 4) Buzz.Hand(part & 1, 0.4f, 0.06f); else Buzz.Both(0.25f, 0.06f); }
    }

    void Soak(Limb l, float dt)
    {
        var s = l.soak; bool torn = l.way >= Way.Off, open = l.split && l.way == Way.Held;
        int a = l.side, h = 3 - l.side; // places in the vector: the torn shoulder, and the hand that did it
        s[a] = torn ? Mathf.MoveTowards(s[a], 13, dt * (s[a] < 0 ? 60 : 5)) : open ? Mathf.MoveTowards(s[a], 3.5f, dt * (s[a] < 0 ? 60 : 4)) : Mathf.MoveTowards(s[a], -12, dt * 1.6f);
        if (!l.goo) s[h] = torn ? Mathf.MoveTowards(s[h], 1, dt * 2) : open ? Mathf.MoveTowards(s[h], 0.45f, dt) : Mathf.MoveTowards(s[h], 0, dt * 0.09f);
        if (!torn && !open) { s[1 - a] = Mathf.MoveTowards(s[1 - a], -12, dt * 1.6f); s[5 - h] = Mathf.MoveTowards(s[5 - h], 0, dt * 0.09f); }
        if (Twin(l)) s[l.twin.side] = Mathf.Max(s[l.twin.side], l.twin.soak[l.twin.side]);
        l.soak = s; bool wet = s != Dry || l.dirty || l.neckRed > 0 || l.waistRed > 0;
        if (l.first != null) { if (l.parts[a] != null) { block.Clear(); block.SetVector(SoakId, s); block.SetFloat(TouchedId, 0); l.parts[a].skin.SetPropertyBlock(block); } return; } // the body belongs to the first one
        if (wet != l.wet) { l.wet = wet; for (int i = 0; i < l.skins.Length; i++) l.skins[i].sharedMaterials = wet ? Array.ConvertAll(l.looks[i], m => m == fur ? bloody : m) : l.looks[i]; }
        if (!wet) return;
        int many = 0; Ring(neckRing, l.neckRed); Ring(waistRing, l.waistRed); if (l.dirty) for (int i = 0; i < spots.Length && many < MostSpots; i++) if (l.stain[i] > 0) { Vector4 v = spots[i].rest; v.w = spots[i].wide * l.stain[i]; touch[many++] = v; }
        void Ring(Vector3[] at, float far) { if (far > 0) foreach (var p in at) { Vector4 v = G.U(p); v.w = far; touch[many++] = v; } }
        void Put(Renderer r) { r.GetPropertyBlock(block); block.SetVector(SoakId, l.soak); block.SetFloat(TouchedId, many); block.SetVectorArray(TouchId, touch); r.SetPropertyBlock(block); }
        foreach (var r in l.skins) Put(r); if (l.way != Way.Whole && l.parts[l.side] != null) Put(l.parts[l.side].skin);
    }

    // It pumps out of the shoulder with every beat of the heart, for most of a minute, and runs down in between. All of it gathers under you. After that it gets less, but it never stops.
    void Bleed(Limb l, float dt)
    {
        if (l.silent) return;
        var s = sides[l.side]; var rest = l.ape.Posed(l.side); Vector3 out_ = (rest.elbow - rest.from).normalized, in_ = (l.at[0] - l.at[1]).normalized;
        if (l.since < 45 && (l.beatIn -= dt) <= 0)
        {
            l.beatIn = 0.64f + l.since * 0.01f; float strong = Mathf.Exp(-l.since / 14); blood.Spray(l.Stump + out_ * 0.02f, out_ * (0.5f + 2.3f * strong) + G.Up * (0.9f * strong), 0.16f + 0.25f * strong, 8 + (int)(34 * strong), 0.0075f, 5, 0.2f);
            if (l.own) { Sounds.Play("heart", null, 0.25f + 0.65f * strong, 1.15f); Buzz.Hand(l.side, 0.15f + 0.4f * strong, 0.07f); }
            if (strong > 0.3f) Say(l, "wet", l.Stump, 0.3f * strong, 1.4f, 1);
        }
        // it gathers on the ground under you, and somewhere else again when you have moved
        float flow = 0.62f * Mathf.Exp(-l.since / 16) + 0.004f; l.poolIn -= dt; l.endIn -= dt; l.trailIn -= dt; Vector3 under = Under(l.Stump);
        if (l.Stump.y - under.y < 2.5f && !blood.Feed(under, flow * dt) && l.since < 75)
        {
            if (l.poolIn <= 0) { l.poolIn = 1.3f; blood.Pool(under, flow * 0.3f); }
            else if (l.trailIn <= 0) { l.trailIn = 0.22f; blood.Mark(under + new Vector3(Any(-0.1f, 0.1f), 0, Any(-0.1f, 0.1f)), G.Up, Any(0.10f, 0.22f), 0, 0.5f); }
        }
        // and the arm loses what is in it where it lies
        if (l.rests && l.since < 75) { under = Under(l.End); float less = 0.07f * Mathf.Exp(-l.since / 16); if (!blood.Feed(under, less * dt) && l.endIn <= 0) { l.endIn = 9; blood.Pool(under, less); } }
        if ((l.dripIn -= dt) <= 0)
        {
            l.dripIn = Mathf.Min(0.6f, 0.035f + l.since * 0.008f); blood.Spray(l.Stump + out_ * 0.02f, Vector3.zero, 0.12f, l.since < 20 ? 2 : 1, 0.007f, 1); if (l.since < 25 && !l.rests && l.way != Way.Fused) blood.Spray(l.End + in_ * 0.02f, in_ * 0.2f, 0.15f, 1, 0.006f, 1);
        }
    }

    // ---------------------------------------------------------------- the loose arm: four balls on a string

    // In the hand: one piece of it is held fast, the rest hangs.
    void InHand(Limb l, float dt)
    {
        var palm = l.ape.Palm(1 - l.side); int s = l.along > Upper ? 1 : 0; float from = l.along - (s == 1 ? Upper : Cut), k = G.Smooth(0, 0.22f, l.age);
        Vector3 x = palm.Apply(Ape.Held(Thin)), axis = palm.q * (l.flip ? -G.Right : G.Right), a = x - axis * from, b = a + axis * Long[s];
        // the ground turns it in the hand
        if (Out(ref a, Thick[s]) | Out(ref b, Thick[s + 1])) { axis = (b - a).normalized; a = x - axis * from; b = a + axis * Long[s]; }
        // in a hollow the hand has to stay higher
        Vector3 more = World.Out(a, Thick[s]), other = World.Out(b, Thick[s + 1]); if (other.magnitude > more.magnitude) more = other;
        ref Vector3 lift = ref l.ape.lift[1 - l.side]; lift = Vector3.ClampMagnitude((lift + more * 0.5f) * Mathf.Exp(-dt * 2), 0.15f);
        a = Vector3.Lerp(palm.Apply(l.taken[s]), a, k); b = Vector3.Lerp(palm.Apply(l.taken[s + 1]), b, k);
        if (dt > 0) { l.speed[s] = Vector3.Lerp(l.speed[s], (a - l.at[s]) / dt, 0.4f); l.speed[s + 1] = Vector3.Lerp(l.speed[s + 1], (b - l.at[s + 1]) / dt, 0.4f); }
        l.at[s] = a; l.at[s + 1] = b; Fall(l, dt, s);
        Vector3 f = (l.at[2] - l.at[1]).normalized, way = (b - a).normalized, own = Square(palm.q * Vector3.Slerp(l.takenBack, l.heldBack, k), way); l.back = s == 1 ? own : Square(Quaternion.FromToRotation(way, f) * own, f);
        l.late = Quaternion.Slerp(l.late, Quaternion.identity, 1 - Mathf.Exp(-dt * 7)); if (!Flat(l, dt)) l.wring *= Mathf.Exp(-dt * 0.8f); Twitch(l, dt);
    }

    // ---------------------------------------------------------------- what the goo takes, see Goo.cs

    // The goo has somebody, and one of its hands has this arm at the wrist and is here now; into: the way to the wall it came out of. Pulled far enough, the arm comes off, and the hand takes it along.
    // Every headset does the same by itself, so nothing of it is told to the others. Returns true when this arm is gone.
    public bool Tug(Ape ape, int side, Vector3 hand, Vector3 into)
    {
        var l = Of(ape); l.heard = clock; if (l.by == null && l.way is Way.Held or Way.Back) { bool q = l.silent; l.silent = true; Restore(l); l.silent = q; } else if (l.way == Way.Off) Drop(l);
        if (l.way != Way.Whole && l.side != side) l = l.twin ??= new Limb { ape = ape, own = l.own, first = l, key = l.key + "b", parts = l.parts, skins = l.skins, bones = l.bones, looks = l.looks, mine = l.mine };
        if (l.way == Way.Whole) { l.goo = true; l.soak = Dry; l.by = hand; l.into = into; Grab(l, side, GooHolds, true); return false; }
        if (!l.goo) return true;                   // it was off before
        l.by = hand; l.into = into; return l.way == Way.Fused;
    }
    public const float GooHolds = Upper + 0.300f;  // along the arm, just above the hand
    // It has lost whoever it had. What is not off yet heals.
    public void Free(Ape ape) { if (!limbs.TryGetValue(ape, out var l)) return; if (l.twin != null) One(l.twin); One(l); void One(Limb x) { if (x.by == null) return; x.by = null; if (x.way == Way.Held) { x.goo = false; LetGo(x); } } }
    public bool Has(Ape ape, int side) => !ape.gone[side];
    // Arms that lie about or are carried, for something that smells them.
    public IEnumerable<Vector3> Lying { get { foreach (var l in limbs.Values) if (l.way is Way.Loose or Way.Off && l.ape.isActiveAndEnabled) yield return l.at[1]; } }

    // Does it touch the goo? into: the way into the wall there.
    bool Sinks(Limb l, out Vector3 into)
    {
        into = -G.Up; if (l.age < 0.12f) return false;
        for (int i = 0; i < 4; i++) if (deep(l.at[i]) > 0.25f && World.Touch(l.at[i], Thick[i] + 0.16f, out var n, out _)) { into = -n; return true; }
        return false;
    }

    void Drawn(Limb l, float dt)
    {
        if (dt <= 0) return; Vector3 old = (l.at[2] - l.at[1]).normalized;
        if (l.by is Vector3 hand)
        {
            // by the wrist, and the rest flies after it
            l.at[2] = Vector3.Lerp(l.at[2], hand, 1 - Mathf.Exp(-dt * 30)); l.at[3] = Vector3.Lerp(l.at[3], l.at[2] + l.into * Long[2], 1 - Mathf.Exp(-dt * 9)); l.at[3] = l.at[2] + (l.at[3] - l.at[2]).normalized * Long[2];
            for (int i = 1; i >= 0; i--)
            {
                Vector3 was = l.at[i]; l.speed[i].y -= 9.8f * dt; l.speed[i] *= 1 - Mathf.Min(0.5f, 1.5f * dt); Vector3 to = l.at[i] + l.speed[i] * dt - l.at[i + 1];
                l.at[i] = l.at[i + 1] + (to.sqrMagnitude > 1e-6f ? to.normalized : -l.into) * Long[i]; l.speed[i] = Vector3.ClampMagnitude((l.at[i] - was) / dt, 9);
            }
        }
        else
        {
            // it goes down slowly where it lies, the hand last, and its fingers still move
            float k = l.age / Swallows; for (int i = 0; i < 4; i++) l.at[i] += l.into * (dt * (0.16f + 0.5f * k * k) * (i == 3 ? 0.7f : 1));
            for (int i = 0; i < 3; i++) { Vector3 d = l.at[i + 1] - l.at[i]; l.at[i + 1] = l.at[i] + d.normalized * Long[i]; } Twitch(l, dt);
        }
        Vector3 f = (l.at[2] - l.at[1]).normalized; l.back = Square(Quaternion.FromToRotation(old, f) * l.back, f); l.late = Quaternion.Slerp(l.late, Quaternion.identity, 1 - Mathf.Exp(-dt * 7));
    }

    static bool Out(ref Vector3 p, float r)
    {
        Vector3 move = World.Out(p, r); p += move; if (p.y >= -0.3f) return move != Vector3.zero;
        p.y = r; return true;
    }

    readonly Vector3[] before = new Vector3[4]; readonly bool[] touched = new bool[4]; readonly Vector3[] hitWay = new Vector3[4];
    // held: this ball and the next one do not move by themselves, or -1.
    void Fall(Limb l, float dt, int held)
    {
        if (dt <= 0) return;
        dt = Mathf.Min(dt, 0.05f); int parts = Mathf.Max(2, Mathf.CeilToInt(dt / 0.008f)); float h = dt / parts; var p = l.at; var v = l.speed; bool Free(int i) => held < 0 || i != held && i != held + 1;
        Vector3 old = (p[2] - p[1]).normalized; float hard = 0; Vector3 spot = p[0], way = G.Up;
        void Pull(int i, int j, float length, bool least)
        {
            Vector3 d = p[j] - p[i]; float far = Mathf.Max(d.magnitude, 1e-4f); if (least && far >= length) return;
            float a = Free(i) ? 1 : 0, b = Free(j) ? 1 : 0; if (a + b == 0) return;
            d *= (far - length) / far / (a + b); p[i] += d * a; p[j] -= d * b;
        }
        for (int n = 0; n < parts; n++)
        {
            for (int i = 0; i < 4; i++)
            {
                before[i] = p[i]; touched[i] = false; if (!Free(i)) continue;
                v[i].y -= 9.8f * h; v[i] *= 1 - 0.5f * h; Vector3 to = p[i] + v[i] * h;
                // nothing gets through a wall, however fast
                if ((to - p[i]).sqrMagnitude > Thick[i] * Thick[i] * 0.4f && World.Sweep(p[i], to, Thick[i] * 0.8f, out var stop)) { hard = Hit(i, stop.n); to = stop.at; }
                p[i] = to;
            }
            for (int k = 0; k < 6; k++)
            {
                for (int i = 0; i < 3; i++) Pull(i, i + 1, Long[i], false);
                Pull(0, 2, 0.27f, true); Pull(1, 3, 0.38f, true); // an elbow and a wrist only bend so far
                if (k == 2 || k == 5) for (int i = 0; i < 4; i++) if (Free(i)) { Vector3 move = k == 5 ? World.Out(p[i], Thick[i]) : World.Touch(p[i], Thick[i], out var out_, out float deep) ? out_ * deep : Vector3.zero; if (move != Vector3.zero) { p[i] += move; hard = Hit(i, move.normalized); } }
            }
            Vector3 mean = Vector3.zero; for (int i = 0; i < 4; i++) { if (Free(i)) v[i] = Vector3.ClampMagnitude((p[i] - before[i]) / h, 12); mean += v[i] / 4; if (Free(i) && p[i].y < -0.3f) { p[i].y = Thick[i]; v[i] = Vector3.zero; } }
            for (int i = 0; i < 4; i++) if (Free(i))
            {
                v[i] = Vector3.Lerp(v[i], mean, h * 1.6f); // flesh is stiff
                if (touched[i]) { Vector3 up = hitWay[i] * Mathf.Max(0, Vector3.Dot(v[i], hitWay[i])), side = v[i] - hitWay[i] * Vector3.Dot(v[i], hitWay[i]); v[i] = up * 0.3f + side * Mathf.Exp(-h * 14); }
            }
        }
        float Hit(int i, Vector3 n) { touched[i] = true; hitWay[i] = n; float into = -Vector3.Dot(v[i], n); if (into > hard) { spot = p[i] - n * Thick[i]; way = n; return into; } return hard; }

        Vector3 f = (p[2] - p[1]).normalized; l.back = Square(Quaternion.FromToRotation(old, f) * l.back, f);
        if (held >= 0) { if (hard > 1.5f) Thud(l, spot, way, hard * 0.6f); return; }
        // the elbow turns the way an elbow bends
        Vector3 bow = p[1] - (p[0] + p[2]) / 2; bow -= f * Vector3.Dot(bow, f); if (bow.magnitude > 0.02f) l.back = Square(Vector3.RotateTowards(l.back, bow.normalized, dt * 30 * bow.magnitude, 0), f);
        l.late = Quaternion.Slerp(l.late, Quaternion.identity, 1 - Mathf.Exp(-dt * 5)); if (!Flat(l, dt)) l.wring = Mathf.MoveTowards(l.wring, Mathf.Clamp(l.wring, -0.9f, 0.9f), dt * 2); Twitch(l, dt);
        if (hard > 1.1f) Thud(l, spot, way, hard);
        float fast = 0; foreach (var s in v) fast = Mathf.Max(fast, s.magnitude);
        l.calm = fast < 0.12f || l.age > 7 && fast < 0.5f ? l.calm + dt : 0;
        if (l.calm > 0.5f) { l.rests = true; for (int i = 0; i < 4; i++) v[i] = Vector3.zero; if (l.own) Tell(l, false); }
    }
    // A hand on the ground turns until it lies flat, on its palm or on its back, whichever is nearer. Returns false when it touches nothing.
    static bool Flat(Limb l, float dt)
    {
        if (!World.Touch(l.at[3], Thick[3] + 0.05f, out var n, out _)) return false;
        Vector3 f = (l.at[2] - l.at[1]).normalized, y = Ape.Frame(Vector3.zero, f, Square(l.back, f)) * Straight * G.Up, up = n - f * Vector3.Dot(n, f);
        if (up.magnitude < 0.2f) return false;
        float to = Vector3.SignedAngle(y, up, f) * Mathf.Deg2Rad; to -= Mathf.Round((to - l.wring) / Mathf.PI) * Mathf.PI; if (Mathf.Abs(to) > 1.9f) to -= Mathf.Sign(to) * Mathf.PI;
        l.wring = Mathf.MoveTowards(l.wring, to, dt * 9); return true;
    }
    static Vector3 Under(Vector3 p) => new Vector3(p.x, World.FloorUnder(p + G.Up * 0.05f), p.z);

    void Thud(Limb l, Vector3 at, Vector3 n, float hard)
    {
        if (clock - thudAt < 0.12f) return;
        thudAt = clock; if (l.own && l.way == Way.Off) Buzz.Hand(1 - l.side, Mathf.Min(0.6f, hard * 0.12f), 0.05f); Say(l, "land", at, Mathf.Min(0.8f, hard * 0.13f), 1.25f); Say(l, "splat", at, Mathf.Min(0.7f, hard * 0.11f), 1.15f); if (!l.silent && l.since < 40) { blood.Spray(at + n * 0.03f, n * 0.6f, 0.7f, 5, 0.006f, 2); blood.Mark(at, n, 0.07f, 0, 0.2f, l.speed[1]); }
    }
    float thudAt = -1;

    // The fingers still move for a while, and sometimes all of it jumps.
    void Twitch(Limb l, float dt)
    {
        l.curl = Mathf.MoveTowards(l.curl, l.wantCurl, dt * 6);
        if ((l.twitchIn -= dt) > 0) return;
        if (l.since > 11) { l.wantCurl = 0.35f; l.twitchIn = 99; return; }
        l.twitchIn = Any(0.12f, 1.1f) * (0.5f + l.since * 0.1f); l.wantCurl = Any(0, 0.9f); if (l.own && l.way == Way.Off) Buzz.Hand(1 - l.side, 0.3f, 0.04f); // you feel it jerk in your hand
        if (l.way == Way.Loose && !l.silent && dice.NextDouble() < 0.55) { l.speed[3] += G.Up * Any(0.8f, 2) + Ball() * 0.8f; l.speed[1] += G.Up * Any(0.3f, 1); Say(l, "soft", l.at[3], 0.35f, 1.2f, 1); }
    }

    // ---------------------------------------------------------------- the others

    // Tells the others. fresh: it happened now.
    void Tell(Limb l, bool fresh)
    {
        l.tellIn = 2; if (net == null || !net.Ready) return;
        Vector3 speed = Vector3.zero; if (l.way == Way.Fused) speed = l.into; else if (!l.rests) foreach (var v in l.speed) speed += v / 4;
        net.SendTorn(new Net.Torn { side = (byte)l.side, way = (byte)l.way, fresh = fresh, flip = l.flip, along = l.along, a = l.at[0], b = l.at[1], c = l.at[2], d = l.at[3], speed = speed, back = l.back });
    }

    void Heard(Limb l, Net.Torn t)
    {
        l.heard = clock; var way = (Way)t.way; if (l.goo && way != Way.Whole) return; bool quiet = l.silent; l.silent = !t.fresh;
        if (way == Way.Whole && Twin(l)) Restore(l.twin);
        if (l.way != Way.Whole && l.side != t.side) { bool q = l.silent; l.silent = true; Restore(l); l.silent = q; }
        void Bare() // somebody who came later sees it as it is
        {
            bool q = l.silent; l.silent = true; if (l.way != Way.Held) { Restore(l); Grab(l, t.side, t.along, false); }
            l.along = t.along; TearOff(l, false, t.flip); l.silent = q;
        }
        switch (way)
        {
            case Way.Whole: if (l.way >= Way.Off) Clean(l); if (l.way is not (Way.Whole or Way.Back)) Restore(l); break; // without an arm until now: a new body
            case Way.Held: if (l.way != Way.Held) { Restore(l); Grab(l, t.side, t.along, t.fresh); } break;
            case Way.Back: if (l.way == Way.Held) LetGo(l); else if (l.way != Way.Back) Restore(l); break;
            case Way.Off:
                if (l.way == Way.Off) break;
                if (l.way == Way.Loose) PickUp(l, t.along, t.flip); else if (l.way == Way.Held) { l.along = t.along; TearOff(l, t.fresh, t.flip); } else Bare();
                break;
            case Way.Fused:
                if (l.way == Way.Fused) break;
                if (l.way is not (Way.Off or Way.Loose)) Bare(); if (l.way == Way.Off) Drop(l); Fuse(l, t.speed); if (!t.fresh) l.age = 99;
                break;
            case Way.Loose:
                if (l.way is not (Way.Off or Way.Loose)) Bare();
                bool rests = t.speed == Vector3.zero && !t.fresh; var to = new[] { t.a, t.b, t.c, t.d }; float off = 0; for (int i = 0; i < 4; i++) off = Mathf.Max(off, Vector3.Distance(to[i], l.at[i]));
                if (l.way != Way.Loose || t.fresh) { Drop(l); off = 9; }
                if (rests && off < 2) l.goal = to; else if (off > 0.3f) { l.goal = null; l.rests = rests; for (int i = 0; i < 4; i++) { l.at[i] = to[i]; l.speed[i] = t.speed; } l.back = Square(t.back, (to[2] - to[1]).normalized); }
                break;
        }
        l.silent = quiet;
    }

    // It has come to rest on the headset of its owner, and a little differently here.
    void Glide(Limb l, float dt)
    {
        float far = 0; Vector3 old = (l.at[2] - l.at[1]).normalized; for (int i = 0; i < 4; i++) { l.at[i] = Vector3.Lerp(l.at[i], l.goal[i], 1 - Mathf.Exp(-dt * 7)); far = Mathf.Max(far, Vector3.Distance(l.at[i], l.goal[i])); }
        Vector3 f = (l.at[2] - l.at[1]).normalized; l.back = Square(Quaternion.FromToRotation(old, f) * l.back, f); l.late = Quaternion.Slerp(l.late, Quaternion.identity, 1 - Mathf.Exp(-dt * 5)); l.rests = true; bool flat = !Flat(l, dt) || l.age > 2; if (far < 0.002f && flat) l.goal = null;
    }

    // The first pictures of the playground are still black (Loading.cs). All of this is drawn once behind that, so that nothing has to be prepared when it is needed.
    void Warm(Vector3 eye, Vector3 view)
    {
        if (warm > 3) return;
        var l = Mine; l.silent = true; Vector3 ahead = new Vector3(view.x, 0, view.z); ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : G.Forward;
        if (warm < 2)
        {
            Restore(l); Grab(l, warm, 0.45f, false); TearOff(l, false); Drop(l); Vector3 at = eye + ahead * 1.2f - G.Up * 0.3f, side = Vector3.Cross(ahead, G.Up); float x = -0.35f; for (int i = 0; i < 4; i++) { l.at[i] = at + side * x; if (i < 3) x += Long[i]; }
            l.rests = true; l.parts[warm].sinews.look.enabled = true; blood.Spray(at, G.Up, 0.5f, 6, 0.01f, 3); blood.Mist(at, Vector3.zero, 2, 0.1f); blood.Throw(at, G.Up, 0.5f, blood.bits.Length); blood.Pool(Under(at), 0.3f);
        }
        else if (warm == 3) { Restore(l); Clean(l); blood.Clear(); }
        warm++; if (warm > 3) l.silent = false;
    }
    public bool Warming => warm <= 3;
}
