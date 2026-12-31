using UnityEngine;

// Legless low-poly monkey used for both the player and the buddy. Chest and arms are one skin that
// bends with bones, so the arms never come away from the body. Head and hands are separate.
// Give it a neck and two hands in map coordinates, and the arms bend to fit.
public class Ape : MonoBehaviour
{
    // left joints from the neck in the resting model, which faces +Z
    public static readonly Vector3 Shoulder = new Vector3(0.15f, -0.07f, 0), Elbow = new Vector3(0.29f, -0.311f, -0.034f), HandJoint = new Vector3(0.36f, -0.658f, -0.01f);
    static readonly Vector3 Wrist = new Vector3(0, 0.047f, 0.09f);   // wrist from the palm, in hand space
    public const float BodyLength = 0.52f;                          // neck to the bottom of the torso
    public const float PalmHeight = 0.025f;                         // palm centre above the surface it rests on

    public Transform head, body, neckBone;
    public Transform[] hands, upper, fore;                          // left, right
    Pose3 neck = new Pose3(Vector3.zero, Quaternion.identity);
    bool tucked;

    // For the player: hides the head and tucks the neck into the chest, so neither blocks the view.
    public void HideHead() { head.gameObject.SetActive(false); tucked = true; }

    // neck: where the neck is, with +Z out of the chest.
    public void PoseBody(Pose3 at)
    {
        neck = at;
        G.Place(body, at.p, at.q);
        G.Place(neckBone, tucked ? at.Apply(new Vector3(0, -0.055f, 0)) : at.p, at.q);
    }

    public void PoseHead(Pose3 at) => G.Place(head, at.p, at.q);

    // Lets an arm hang when its controller is not tracked.
    public void HangArm(int i)
    {
        float side = i == 0 ? 1 : -1;
        PoseArm(i, new Pose3(neck.Apply(new Vector3(side * 0.27f, -0.55f, 0.12f)), neck.q * G.Turn(G.Up, Mathf.PI) * G.Turn(G.Right, -1.2f)));
    }

    // hand: palm centre, fingers along -Z, back of the hand along +Y. i is 0 for left, 1 for right.
    public void PoseArm(int i, Pose3 hand)
    {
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
        Vector3 elbow = from + dir * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
        Limb(upper[i], from, elbow, bend, upperLength);
        Limb(fore[i], elbow, wrist, bend, foreLength);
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
