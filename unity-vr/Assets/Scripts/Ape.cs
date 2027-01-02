using UnityEngine;

// Legless low-poly monkey used for the player and the other players. Head, neck, chest, arms and hands are
// one skin that bends with bones, so nothing comes away from the body. The player's own skin has no head.
// Give it a neck and two hands in map coordinates, and the arms bend to fit.
public class Ape : MonoBehaviour
{
    // left joints from the neck in the resting model, which faces +Z
    public static readonly Vector3 Shoulder = new Vector3(0.15f, -0.07f, 0), Elbow = new Vector3(0.29f, -0.311f, -0.034f), HandJoint = new Vector3(0.36f, -0.658f, -0.01f);
    static readonly Vector3 Wrist = new Vector3(0, 0.047f, 0.09f);   // wrist from the palm, in hand space
    public const float BodyLength = 0.52f;                          // neck to the bottom of the torso
    public const float PalmHeight = 0.025f;                         // palm centre above the surface it rests on

    public Transform head, body, neckBone;
    public Transform[] hands, upper, fore, twist;                   // left, right
    Pose3 neck = new Pose3(Vector3.zero, Quaternion.identity);
    bool tucked;
    [System.NonSerialized] public bool remote;                      // another player: its owner already kept it out of the ground
    readonly Pose3[] shown = new Pose3[2];                          // where the hands ended up
    readonly float[] swing = new float[2], turned = new float[2];   // elbow swung clear of a surface, forearm turned with the hand
    [System.NonSerialized] public readonly bool[] gone = new bool[2];   // this arm is not on the body, see Arms.cs
    [System.NonSerialized] public readonly float[] holds = new float[2]; // half the thickness of what this hand carries, or 0
    [System.NonSerialized] public readonly Vector3[] lift = new Vector3[2]; // and how far that keeps the hand off the ground

    // For the player: tucks the neck into the chest, so it does not block the view.
    public void TuckNeck() => tucked = true;

    // neck: where the neck is, with +Z out of the chest.
    public void PoseBody(Pose3 at)
    {
        neck = at;
        G.Place(body, at.p, at.q);
        if (tucked) G.Place(neckBone, at.Apply(new Vector3(0, -0.055f, 0)), at.q);
        else G.Place(neckBone, at.p, at.q);
    }

    public void PoseHead(Pose3 at) => G.Place(head, at.p, at.q);

    // The head turns by itself, further than a neck goes; half of it is in the neck, so the skin wrings.
    public void Wring(Quaternion way) { G.Place(head, neck.p, way); G.Place(neckBone, neck.p, Quaternion.Slerp(neck.q, way, 0.5f)); }
    // The same when something pulls the head away as well. half: how the neck is turned in between.
    public void Wring(Pose3 at, Pose3 half) { G.Place(head, at.p, at.q); G.Place(neckBone, half.p, half.q); }

    // Makes this one glow red through everything, 0 to 1: it is the one.
    static readonly int MarkId = Shader.PropertyToID("_Mark"); MaterialPropertyBlock block; float mark;
    public void Mark(float much)
    {
        if (much == mark) return;
        mark = much; block ??= new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) { r.GetPropertyBlock(block); block.SetFloat(MarkId, much); r.SetPropertyBlock(block); }
    }
    public float Marked => mark;

    // What other players need to see this monkey just as it is. view: where the player looks.
    public Stance Read(Quaternion view) => new Stance { neck = neck, left = shown[0], right = shown[1], head = view * G.Turn(G.Up, Mathf.PI) };

    public void Show(Stance s)
    {
        PoseBody(s.neck); PoseHead(new Pose3(s.neck.p, s.head));
        PoseArm(0, s.left); PoseArm(1, s.right);
    }

    // Lets an arm hang when its controller is not tracked.
    public void HangArm(int i)
    {
        float side = i == 0 ? 1 : -1;
        PoseArm(i, new Pose3(neck.Apply(new Vector3(side * 0.27f, -0.55f, 0.12f)), neck.q * G.Turn(G.Up, Mathf.PI) * G.Turn(G.Right, -1.2f)));
    }

    // hand: palm centre, fingers along -Z, back of the hand along +Y. i is 0 for left, 1 for right.
    public void PoseArm(int i, Pose3 hand)
    {
        if (!remote) hand = Settle(holds[i] > 0 ? new Pose3(hand.p + lift[i], hand.q) : hand, i == 0 ? cornersL : cornersR, holds[i]);
        shown[i] = hand;
        G.Place(hands[i], hand.p, hand.q);
        float side = i == 0 ? 1 : -1;
        // all arm maths is in the space of the body
        float upperLength = Vector3.Distance(Shoulder, Elbow), foreLength = Vector3.Distance(Elbow, HandJoint);
        Vector3 from = Mirror(Shoulder, side), wrist = neck.Undo(hand.Apply(Wrist)), line = wrist - from;
        float dist = Mathf.Max(line.magnitude, 0.02f);
        Vector3 dir = line / dist;
        // a long reach stretches the arm a little instead of letting go of the hand
        float stretch = Mathf.Max(1, dist / (upperLength + foreLength)), a = upperLength * stretch, b = foreLength * stretch;
        float along = Mathf.Clamp((a * a - b * b + dist * dist) / (2 * dist), -a, a);
        Vector3 bend = new Vector3(side * 0.45f, -0.35f, -0.8f);
        bend -= dir * Vector3.Dot(bend, dir);
        if (bend.magnitude < 0.01f) bend = Vector3.Cross(dir, G.Right);
        bend = bend.normalized;
        // keep the elbow out of the ground and the equipment: swing it round the line from shoulder to wrist
        float bow = Mathf.Sqrt(Mathf.Max(0, a * a - along * along)), want = 0;
        Vector3 At(float angle) => from + dir * along + G.Turn(dir, angle) * bend * bow;
        for (int k = 0; k < 18 && !remote && !World.Clear(neck.Apply(At(want)), 0.055f); k++) want = (k / 2 + 1) * 0.3f * (k % 2 == 0 ? side : -side);
        swing[i] = Mathf.Lerp(swing[i], want, 0.4f);
        bend = G.Turn(dir, swing[i]) * bend;
        Vector3 elbow = from + dir * along + bend * bow;
        Limb(upper[i], from, elbow, bend, upperLength);
        Limb(fore[i], elbow, wrist, bend, foreLength);
        // The lower forearm turns with the hand, so the wrist does not wring. The hinge of the wrist is the hand's X.
        Vector3 axis = (wrist - elbow).normalized, hinge = Quaternion.Inverse(neck.q) * hand.q * -G.Right, rest = Frame(elbow, wrist, bend) * G.Right;
        hinge -= axis * Vector3.Dot(hinge, axis);
        float roll = Mathf.Atan2(Vector3.Dot(Vector3.Cross(rest, hinge), axis), Vector3.Dot(rest, hinge));
        turned[i] += G.Wrap(roll - turned[i]) * Mathf.Clamp01(hinge.magnitude * 1.5f - 0.2f) * 0.6f;
        turned[i] = Mathf.Clamp(turned[i], -3, 3);
        Limb(twist[i], elbow, wrist, G.Turn(axis, turned[i] * 0.85f) * bend, foreLength);
        arms[i] = new Arm { from = neck.Apply(from), elbow = neck.Apply(elbow), wrist = neck.Apply(wrist), back = neck.q * bend, low = neck.q * bend, roll = neck.q * (G.Turn(axis, turned[i] * 0.85f) * bend), hand = hand };
    }

    // ---- an arm that something else moves, see Arms.cs
    // In map coordinates: its joints, the way its elbow points, seen from the upper arm and from the forearm, and the same for the lower forearm, which turns with the hand.
    public struct Arm
    {
        public Vector3 from, elbow, wrist, back, low, roll; public Pose3 hand;
        public static Arm Mix(Arm a, Arm b, float k) => new Arm { from = Vector3.Lerp(a.from, b.from, k), elbow = Vector3.Lerp(a.elbow, b.elbow, k), wrist = Vector3.Lerp(a.wrist, b.wrist, k), back = Vector3.Slerp(a.back, b.back, k), low = Vector3.Slerp(a.low, b.low, k), roll = Vector3.Slerp(a.roll, b.roll, k), hand = new Pose3(Vector3.Lerp(a.hand.p, b.hand.p, k), Quaternion.Slerp(a.hand.q, b.hand.q, k)) };
    }
    public static readonly float UpperLength = Vector3.Distance(Shoulder, Elbow), ForeLength = Vector3.Distance(Elbow, HandJoint);
    readonly Arm[] arms = new Arm[2];
    public Arm Posed(int i) => arms[i];            // where its own controller wants it
    public Pose3 Palm(int i) => shown[i];
    public Pose3 Chest => neck;
    public static Vector3 WristOf(Pose3 hand) => hand.Apply(Wrist);
    public static Pose3 HandAt(Vector3 wrist, Quaternion q) => new Pose3(wrist - q * Wrist, q);
    public void Lay(int i, Arm a, float thick = 1) => Lay(a, upper[i], fore[i], twist[i], hands[i], thick);
    public static void Lay(Arm a, Transform upper, Transform fore, Transform twist, Transform hand, float thick = 1)
    {
        void Bone(Transform t, Vector3 from, Vector3 to, Vector3 back, float length) { G.Place(t, from, Frame(from, to, back)); t.localScale = new Vector3(thick, Vector3.Distance(from, to) / length, thick); }
        Bone(upper, a.from, a.elbow, a.back, UpperLength); Bone(fore, a.elbow, a.wrist, a.low, ForeLength); Bone(twist, a.elbow, a.wrist, a.roll, ForeLength);
        G.Place(hand, a.wrist + (a.hand.p - a.wrist) * thick, a.hand.q); hand.localScale = Vector3.one * thick;
    }

    // Closes a hand round something, 0 to 1.
    readonly float[] shut = new float[2];
    public void Close(int i, float much)
    {
        if (shut[i] == much) return;
        shut[i] = much;
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) Close(r, i, much);
    }
    public static void Close(SkinnedMeshRenderer r, int i, float much) { int k = r.sharedMesh != null ? r.sharedMesh.GetBlendShapeIndex(i == 0 ? "GripL" : "GripR") : -1; if (k >= 0) r.SetBlendShapeWeight(k, much * 100); }
    public float Closed(int i) => shut[i];

    // Where the palm is, seen from the neck, when the arm points straight out to the side and the hand goes on in the same line. side: -1 is left, 1 is right, as the player sees it.
    public static Vector3 Spread(float side) => new Vector3(side * (Shoulder.x + 0.998f * (Vector3.Distance(Shoulder, Elbow) + Vector3.Distance(Elbow, HandJoint)) + Wrist.z), Shoulder.y - Wrist.y, 0);
    // How far an arm is from straight, in degrees: at the elbow and where the hand begins. For the checks.
    public Vector2 Bent(int i) { Vector3 one = fore[i].position - upper[i].position, two = G.U(shown[i].Apply(Wrist)) - fore[i].position; return new Vector2(Vector3.Angle(one, two), Vector3.Angle(two, G.U(shown[i].q * G.Forward))); }

    // Outermost corners of each hand, in hand space. SceneMaker takes them from the model.
    public Vector3[] cornersL, cornersR;

    // Keeps a hand out of the ground and the equipment by moving it, never by turning it:
    // the hand must always point the way the controller points.
    static Pose3 Settle(Pose3 h, Vector3[] corners, float carries)
    {
        const float Reach = 0.17f, Gap = 0.004f;
        // what it carries lies between the hand and the ground
        for (int k = 0; k < 2 && carries > 0; k++) h.p += World.Out(h.Apply(Held(carries)), carries);
        if (World.Touch(h.p, PalmHeight, out var up, out float depth)) h.p += up * depth;
        for (int pass = 0; pass < 3 && World.Touch(h.p, Reach, out _, out _); pass++)
        {
            // which corner went furthest through a surface, seen from the palm
            float worst = 0; Vector3 push = Vector3.zero, from = G.U(h.p);
            foreach (var c in corners)
            {
                Vector3 to = G.U(h.Apply(c)), way = to - from;
                float length = way.magnitude;
                if (!Physics.Raycast(from, way / length, out var hit, length + Gap, 1, QueryTriggerInteraction.Ignore)) continue;
                float deep = Vector3.Dot(hit.point - to, hit.normal) + Gap;
                if (deep > worst) { worst = deep; push = G.U(hit.normal) * deep; }
            }
            if (worst == 0) break;
            h.p += push;
        }
        float low = Gap;
        foreach (var c in corners) low = Mathf.Min(low, h.Apply(c).y);
        h.p.y += Gap - low;
        return h;
    }

    // Where the middle of something lies that a closed hand holds, in hand space. thick: half of its thickness.
    public static Vector3 Held(float thick) => new Vector3(0, -0.02f - thick, -0.02f);

    void Limb(Transform bone, Vector3 from, Vector3 to, Vector3 back, float length)
    {
        G.Place(bone, neck.Apply(from), neck.q * Frame(from, to, back));
        bone.localScale = new Vector3(1, Vector3.Distance(from, to) / length, 1);
    }

    public static Vector3 Mirror(Vector3 v, float side) => new Vector3(v.x * side, v.y, v.z);

    // Direction of a limb: it runs along +Y with the elbow side on +Z.
    public static Quaternion Frame(Vector3 from, Vector3 to, Vector3 back)
    {
        Vector3 y = (to - from).normalized;
        return Quaternion.LookRotation((back - y * Vector3.Dot(back, y)).normalized, y);
    }
}
