using System.Collections.Generic;
using UnityEngine;

// Hand-push movement. Your body has no legs. Press a hand onto the ground or any equipment and push:
// the planted hand stays put in the world, so the body moves the other way.
// Let go mid-push and you keep the momentum, so you can run, jump and climb.
public class Locomotion
{
    public const float HeadRadius = 0.25f;     // size of the body ball in metres
    public const float Gravity = 9.8f;         // m/s2
    public const float FlingBoost = 1.6f;      // take-off speed compared with arm speed
    public const float MaxFling = 7f;          // top speed in m/s
    public const float GroundFriction = 6f;    // slows you on the ground
    public const float ReleaseDist = 0.015f;   // how far a hand lifts off a surface before it lets go
    public const float JumpMinSpeed = 0.9f;    // upward push in m/s that counts as a jump
    public const int HistoryFrames = 8;        // recent push speeds kept for the take-off
    public const float HandRadius = 0.05f;     // a hand touches things this far from its centre
    public const float GrabReach = 0.012f;     // and grabs a wall that is this much further away
    public const float SlideFriction = 0.25f;  // slides and roofs are slippery
    public const float Fence = 60f;            // the fence stands this far from the middle on all four sides
    public const float FenceTop = 5.3f;
    public const float Edge = Fence - 0.6f;    // your head can never get closer to the fence line than this, at any height

    public Vector3 origin;                     // the player's own space in the world
    public Quaternion turn = Quaternion.identity;
    public Vector3 headLocal = new Vector3(0, 1.6f, 0);
    public Vector3 velocity;
    public readonly Vector3?[] anchors = new Vector3?[2];
    public readonly Vector3[] normals = { Vector3.up, Vector3.up };
    public readonly float[] skins = new float[2];   // how far a planted hand's centre is from the surface
    public readonly Vector3?[] stopped = new Vector3?[2]; // where a hand that holds nothing is kept out of a surface
    public float bodyYaw;
    public readonly bool[] busy = new bool[2];      // this hand holds something and does not push, see Escape.cs
    public float power = 1, weight = 1;             // the owner can be faster and lighter, see Owner.cs
    // What there is to hear and feel, see Feel.cs. Speeds are in m/s.
    public event System.Action<int, Vector3, Vector3, float> Planted; // hand, place, which way the surface faces, how fast the hand hit it
    public event System.Action<float> TookOff, Landed;
    public event System.Action Turned;
    public bool Sliding { get; private set; }

    readonly float[] deepest = new float[2];
    readonly Vector3?[] lastArm = new Vector3?[2];
    readonly Vector3?[] freeSpots = new Vector3?[2]; // last place where each hand was clear of everything
    readonly List<Vector3> history = new List<Vector3>();
    Vector3? lastHead;

    public Vector3 Head => origin + turn * headLocal;
    public Vector3 ToWorld(Vector3 local) => origin + turn * local;

    // Puts the player somewhere else at once.
    public void Teleport(Vector3 p)
    {
        Tunnels.Under(p); origin = p; velocity = Vector3.zero; lastHead = null;
        Forget();
    }

    // To the same place somewhere else, without anybody noticing, see Tunnels.cs.
    public void Shift(Vector3 by)
    {
        origin += by; if (lastHead != null) lastHead += by;
        for (int i = 0; i < 2; i++) { anchors[i] += by; freeSpots[i] += by; stopped[i] += by; }
    }

    void Forget()
    {
        history.Clear();
        for (int i = 0; i < 2; i++) { anchors[i] = null; lastArm[i] = null; freeSpots[i] = null; }
    }

    // Turns around the head, not the origin, so the player does not slide.
    public void SnapTurn(float angle)
    {
        Vector3 head = Head;
        var r = G.Turn(G.Up, angle);
        origin = head + r * (origin - head);
        turn = r * turn;
        Forget(); // the turn moves the hands too; do not read that as an arm push
        bodyYaw += angle;
        Turned?.Invoke();
    }

    // What a hand meets on its way from the last clear spot: a surface of the playground or the ground.
    bool Touch(int i, Vector3 hand, out World.Hit hit)
    {
        hit = default;
        if (freeSpots[i] == null) freeSpots[i] = Head;
        // Nothing beyond the fence can be held, so nobody can pull themselves over the top.
        if (!Tunnels.In(hand) && hand.y > FenceTop - 0.15f && Mathf.Max(Mathf.Abs(hand.x), Mathf.Abs(hand.z)) > Fence - 0.15f) return false;
        if (World.Sweep(freeSpots[i].Value, hand, HandRadius, out hit) && hit.at.y > 0) { hit.skin = HandRadius; return true; }
        if (hand.y < 0)
        {
            hit = new World.Hit { at = new Vector3(hand.x, 0, hand.z), n = Vector3.up, skin = 0 };
            return true;
        }
        freeSpots[i] = hand;
        if (!World.Touch(hand, HandRadius + GrabReach, out var n, out _)) return false;
        hit = new World.Hit { at = hand, n = n, skin = HandRadius };
        return true;
    }

    bool Meets(int i, Vector3 hand, out World.Hit hit) { hit = default; return anchors[i] == null && Touch(i, hand, out hit); }

    // hands: positions in the player's own space, or null while a controller is not tracked.
    public void Step(float dt, Vector3?[] hands)
    {
        if (dt <= 0) return;
        carried = false;
        Vector3 shift = Vector3.zero, armPush = Vector3.zero;
        int planted = 0;
        bool launch = false;
        // In the air: fall first, so a take-off moves the body before hands are checked.
        if (anchors[0] == null && anchors[1] == null)
        {
            velocity.y -= Gravity * weight * dt;
            origin += velocity * dt;
            if (sits) Sit(dt);
        }
        for (int i = 0; i < 2; i++)
        {
            if (hands[i] == null || busy[i]) { anchors[i] = null; lastArm[i] = null; freeSpots[i] = null; stopped[i] = null; continue; }
            Vector3 handWorld = ToWorld(hands[i].Value), arm = turn * hands[i].Value;
            // Speed of the arm itself. Body speed is left out, so a landing is not a push.
            Vector3 armSpeed = lastArm[i] != null ? (arm - lastArm[i].Value) / dt : Vector3.zero;
            lastArm[i] = arm;
            stopped[i] = null;
            // A hand that is already leaving the surface must not grab it again.
            bool touches = Meets(i, handWorld, out var hit);
            if (touches) stopped[i] = hit.at;
            if (touches && Vector3.Dot(armSpeed + velocity, hit.n) <= 0.05f)
            {
                anchors[i] = hit.at; normals[i] = hit.n; skins[i] = hit.skin;
                deepest[i] = Vector3.Dot(arm, hit.n);
                freeSpots[i] = hit.at + hit.n * 0.01f;
                Planted?.Invoke(i, hit.at, hit.n, -Vector3.Dot(armSpeed + velocity, hit.n));
            }
            if (anchors[i] == null) continue;
            float depth = Vector3.Dot(arm, normals[i]);
            deepest[i] = Mathf.Min(deepest[i], depth);
            if (depth - deepest[i] > ReleaseDist) { anchors[i] = null; launch = true; continue; }
            Vector3 push = anchors[i].Value - handWorld;
            // A hand can push you off a surface but never pull you back onto it.
            float along = Vector3.Dot(push, normals[i]);
            if (along < 0) push -= normals[i] * along;
            shift += push; armPush -= armSpeed; planted++;
        }
        if (planted > 0)
        {
            origin += shift / planted;
            history.Add(armPush / planted);
            if (history.Count > HistoryFrames) history.RemoveAt(0);
            velocity = Vector3.zero;
            // The push is ending: arms slow down while the body still has speed. Take off now,
            // with the speed from the strong part of the push.
            Vector3 best = BestPush();
            float now = Vector3.Dot(history[history.Count - 1], best.normalized);
            if (best.y > JumpMinSpeed && now < best.magnitude * 0.5f) { TakeOff(best); anchors[0] = anchors[1] = null; }
        }
        else
        {
            if (launch) TakeOff(BestPush());
            history.Clear();
        }
        BodyCollide(dt);
    }

    // The mimic moves the body: step is how far it goes, high how far the head is above the ground. The hands hold nothing here, see Mimic.Moved.
    bool carried; float floor, drop;
    public void Carry(float dt, Vector3 step, float high)
    {
        if (dt <= 0) return;
        Vector3 was = Head, head = was + step;
        if (!carried) { carried = true; floor = was.y - high; drop = 0; }
        Forget(); stopped[0] = stopped[1] = null;
        // up a hill or a step at once, down like something that falls
        float ground = World.FloorUnder(head + new Vector3(0, 0.1f, 0));
        if (ground >= floor) { floor = Mathf.MoveTowards(floor, ground, dt * 3); drop = 0; }
        else { drop += Gravity * dt; floor = Mathf.Max(ground, floor - drop * dt); }
        head.y = floor + high; origin += head - was;
        Vector3 before = velocity; velocity = Vector3.zero;
        BodyCollide(dt);
        velocity = Vector3.Lerp(before, Vector3.ClampMagnitude((Head - was) / dt, MaxFling), 1 - Mathf.Exp(-dt * 12));
    }
    // A hand of the mimic comes down on something.
    public void Tap(int hand, Vector3 at, float speed) => Planted?.Invoke(hand, at, Vector3.up, speed);

    // Flying, for the owner: nothing pulls you down and the hands hold nothing. ghost: straight through everything, but never through the ground or out of the fence.
    public void Glide(float dt, Vector3 want, bool ghost)
    {
        if (dt <= 0) return;
        carried = false;
        Forget(); stopped[0] = stopped[1] = null;
        velocity = Vector3.Lerp(velocity, want, 1 - Mathf.Exp(-dt * 6));
        origin += velocity * dt;
        if (ghost) lastHead = null;
        else BodyCollide(dt);
        Vector3 head = Head, kept = Tunnels.Keep(new Vector3(head.x, Mathf.Clamp(head.y, HeadRadius, Owner.Ceiling), head.z));
        origin += kept - head;
        if (!ghost) lastHead = kept; else Sliding = false;
    }

    // Average of the fastest half of the recent pushes, so one late slow frame cannot kill a jump.
    Vector3 BestPush()
    {
        if (history.Count == 0) return Vector3.zero;
        var sorted = new List<Vector3>(history);
        sorted.Sort((a, b) => b.sqrMagnitude.CompareTo(a.sqrMagnitude));
        int count = Mathf.Max(1, sorted.Count / 2);
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < count; i++) sum += sorted[i];
        return sum / count;
    }

    void TakeOff(Vector3 push)
    {
        velocity = Vector3.ClampMagnitude(push * FlingBoost * power, MaxFling * power);
        history.Clear();
        TookOff?.Invoke(velocity.magnitude);
    }

    // The body is only a head, like a ball with arms. Gravity pulls it down until a
    // hand or the head touches something, so you rest on your hands, not your legs.
    // Both hands are busy with something else, see Arms.cs: you do not lie down on your face, but sit, with your head this high above the ground.
    public const float Sitting = 0.68f; [System.NonSerialized] public bool sits;
    void Sit(float dt)
    {
        float low = Sitting - (Head.y - World.FloorUnder(Head));
        if (low <= 0 || velocity.y > 0.5f) return;
        velocity.y = Mathf.Max(velocity.y, 0); origin.y += Mathf.Min(low, Mathf.Min(0.9f, low * 4 + 0.05f) * dt);
        float drag = Mathf.Exp(-GroundFriction * dt); velocity.x *= drag; velocity.z *= drag;
    }

    void BodyCollide(float dt)
    {
        Vector3 start = Head, head = start;
        // never pass through a wall, however fast
        if (lastHead != null && Vector3.Distance(lastHead.Value, head) < 3 && World.Sweep(lastHead.Value, head, HeadRadius * 0.6f, out var hit)) head = hit.at;
        float up = 0, blow = 0;
        bool touched = false;
        for (int k = 0; k < 4; k++)
        {
            Vector3 n = Vector3.up;
            float depth = HeadRadius - head.y;
            if (depth <= 0 && (!World.Touch(head, HeadRadius, out n, out depth) || depth <= 0.0005f)) break;
            // on gentle bumps you are only lifted, so you neither creep downhill nor lose speed going up
            bool gentle = n.y > 0.97f;
            head += gentle ? Vector3.up * (depth / n.y) : n * depth;
            touched = true;
            up = Mathf.Max(up, n.y);
            float into = Vector3.Dot(velocity, n);
            blow = Mathf.Max(blow, -into);
            if (gentle) velocity.y = Mathf.Max(0, velocity.y); else if (into < 0) velocity -= n * into;
        }
        // The barrier goes on above the fence: it stops you and takes away your outward speed.
        if (!Tunnels.In(head)) for (int axis = 0; axis < 3; axis += 2)
            if (Mathf.Abs(head[axis]) > Edge)
            {
                head[axis] = Mathf.Sign(head[axis]) * Edge;
                if (velocity[axis] * head[axis] > 0) velocity[axis] = 0;
            }
        origin += head - start;
        lastHead = head;
        Sliding = touched && up > 0.3f && up < 0.97f && velocity.magnitude > 0.8f;
        if (blow > 1.2f) Landed?.Invoke(blow);
        if (!touched) return;
        // slopes are slides; flat floors stop you
        float grip = up > 0.3f && up < 0.97f ? SlideFriction : GroundFriction;
        float f = 1 - Mathf.Min(1, grip * dt);
        velocity.x *= f; velocity.z *= f;
    }
}
