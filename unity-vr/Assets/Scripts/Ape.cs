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
        if (!remote) hand = Settle(hand, i == 0 ? cornersL : cornersR);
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
    }

    // Where the palm is, seen from the neck, when the arm points straight out to the side and the hand goes on in the same line. side: -1 is left, 1 is right, as the player sees it.
    public static Vector3 Spread(float side) => new Vector3(side * (Shoulder.x + 0.998f * (Vector3.Distance(Shoulder, Elbow) + Vector3.Distance(Elbow, HandJoint)) + Wrist.z), Shoulder.y - Wrist.y, 0);
    // How far an arm is from straight, in degrees: at the elbow and where the hand begins. For the checks.
    public Vector2 Bent(int i) { Vector3 one = fore[i].position - upper[i].position, two = G.U(shown[i].Apply(Wrist)) - fore[i].position; return new Vector2(Vector3.Angle(one, two), Vector3.Angle(two, G.U(shown[i].q * G.Forward))); }

    // Outermost corners of each hand, in hand space. SceneMaker takes them from the model.
    public Vector3[] cornersL, cornersR;

    // Keeps a hand out of the ground and the equipment by moving it, never by turning it:
    // the hand must always point the way the controller points.
    static Pose3 Settle(Pose3 h, Vector3[] corners)
    {
        const float Reach = 0.17f, Gap = 0.004f;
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
