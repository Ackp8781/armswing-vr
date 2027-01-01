using System;
using UnityEngine;

// Remembers how you move: where your hands and head were, 36 times a second, for the last two minutes.
// The mimic plays pieces of this back (Mimic.cs), body and hands together, so it walks, jumps and gestures the way you do.
// Nothing of this is stored on the headset or sent anywhere. All places here are seen from the head, with the directions of the world.
public class Habits
{
    public struct Pose
    {
        public Vector3 left, right;            // hands, from the head
        public Quaternion leftTurn, rightTurn, head;
        public static Pose Mix(Pose a, Pose b, float k) => new Pose
        {
            left = Vector3.Lerp(a.left, b.left, k), right = Vector3.Lerp(a.right, b.right, k),
            leftTurn = Quaternion.Slerp(a.leftTurn, b.leftTurn, k), rightTurn = Quaternion.Slerp(a.rightTurn, b.rightTurn, k), head = Quaternion.Slerp(a.head, b.head, k)
        };
        public Pose Turned(float yaw) { var q = G.Turn(G.Up, yaw); return new Pose { left = q * left, right = q * right, leftTurn = q * leftTurn, rightTurn = q * rightTurn, head = q * head }; }
    }
    struct Moment { public Pose pose; public float yaw, high; public Vector3 at; public int tick; public byte holds; public bool talks; } // high: the head above the ground; holds: which hands rest on something

    public const int Rate = 36;
    const int Basic = Rate * 12, Room = Rate * 120, Look = Rate * 5 / 4; // how many moments are built in, how many are yours, how far the choice looks ahead
    readonly Moment[] all; readonly Habits of; // of: whose memory this is. The test dummies play yours, see Dummies.cs
    readonly System.Random dice;
    int next = Basic, kept, tick = 1000000; float wait, lastFloor; Quaternion lastTurn = Quaternion.identity; Vector3 lastAt; readonly float[] used = new float[Basic + Room]; float clock;

    public int Kept => of.kept;                // moments of yours
    public bool Yours => now >= Basic;         // what it plays now comes from you

    public Habits(Habits memory, int seed) { dice = new System.Random(seed); of = memory; all = memory.all; }

    public Habits(int seed = 0)
    {
        dice = new System.Random(seed); of = this; all = new Moment[Basic + Room];
        // Until it knows you: six seconds of standing on the hands and six of a plain run.
        for (int i = 0; i < Basic; i++)
        {
            float t = (float)i / Rate; bool run = i >= Basic / 2; var p = new Pose { head = Quaternion.identity };
            for (int h = 0; h < 2; h++)
            {
                float side = h == 0 ? -1 : 1, a = 2 * Mathf.PI * (t * 1.6f + h * 0.5f);
                Vector3 at = run ? new Vector3(side * 0.25f, -0.65f + 0.15f * Mathf.Sin(a), -0.25f + 0.3f * Mathf.Cos(a)) : new Vector3(side * 0.27f, -0.75f + 0.01f * Mathf.Sin(t * 1.7f + h), -0.22f + 0.02f * Mathf.Sin(t * 0.9f + h * 2));
                // held with the palm down, see Game.Grip
                if (h == 0) { p.left = at; p.leftTurn = Quaternion.Inverse(Game.Grip(0)); } else { p.right = at; p.rightTurn = Quaternion.Inverse(Game.Grip(1)); }
            }
            all[i] = new Moment { pose = p, at = run ? new Vector3(0, 0, -2.4f * t) : Vector3.zero, high = 0.8f, holds = (byte)(run ? (Mathf.Sin(2 * Mathf.PI * t * 1.6f) < -0.5f ? 1 : 0) | (Mathf.Sin(2 * Mathf.PI * (t * 1.6f + 0.5f)) < -0.5f ? 2 : 0) : 3), tick = run ? 10000 + i : i };
        }
    }

    public void Forget() { next = Basic; kept = 0; for (int i = Basic; i < all.Length; i++) all[i].tick = 0; }

    // Something came between: what follows does not belong to what was before.
    public void Tear() => tick++;

    // Call every frame while you are yourself. hands: in your own space.
    public void Learn(float dt, Locomotion loco, Quaternion headTurn, Vector3?[] hands, Quaternion[] turns, bool talks = false)
    {
        if ((wait -= dt) > 0) return;
        wait = Mathf.Max(0, wait + 1f / Rate); tick++;
        Vector3 at = loco.Head; float floor = World.FloorUnder(at);
        // a turn with the stick or a jump to another place tears the memory in two, and so does everything it could not repeat
        if (Quaternion.Angle(loco.turn, lastTurn) > 1 || Vector3.Distance(at, lastAt) > 1 || Mathf.Abs(floor - lastFloor) > 0.25f) tick++;
        lastTurn = loco.turn; lastAt = at; lastFloor = floor;
        if (hands[0] == null || hands[1] == null || at.y - floor > 2.2f) return;
        var q = loco.turn;
        all[next] = new Moment
        {
            tick = tick, yaw = loco.bodyYaw, at = new Vector3(at.x, 0, at.z), high = at.y - floor, talks = talks, holds = (byte)((loco.anchors[0] != null ? 1 : 0) | (loco.anchors[1] != null ? 2 : 0)),
            pose = new Pose { left = q * (hands[0].Value - loco.headLocal), right = q * (hands[1].Value - loco.headLocal), leftTurn = q * turns[0], rightTurn = q * turns[1], head = q * headTurn }
        };
        if (++next == all.Length) next = Basic;
        kept = Mathf.Min(kept + 1, Room);
    }

    // ---- playing it back
    int now, stay; float part, turnBy, blend = 1; Pose shown, before; bool moving;

    int After(int i, int n) { i += n; if (i >= all.Length) i -= Room; return i; }
    bool Whole(int i, int n) { int j = After(i, n); return !(i < Basic && j >= Basic) && all[i].tick > 0 | i == 0 && all[j].tick == all[i].tick + n; }
    static float Way(Vector3 v) => Mathf.Atan2(-v.x, -v.z);

    // Besides the hands: how far the body went since the last frame, how high the head is above the ground, and which hands rest on something.
    public Vector3 Went { get; private set; }
    public float High { get; private set; }
    public bool Holds(int hand) => blend > 0.4f && (all[now].holds >> hand & 1) == 1;
    public float Usual { get; private set; } = 2.4f; // how fast you go when you go somewhere
    public bool talking;                       // the mimic is saying something: it moves the way you do while you talk

    // Starts from how you hold yourself at this moment. high: your head above the ground.
    public void Begin(Pose at, float high = 0.8f)
    {
        shown = before = at; High = wasHigh = high; blend = 1; stay = 0; now = 0;
        var fast = new System.Collections.Generic.List<float>();
        for (int i = Basic; i < Basic + of.kept; i += 9) if (Whole(i, Look)) { float v = Fast(i); if (v > 0.8f) fast.Add(v); }
        fast.Sort(); Usual = fast.Count < 8 ? 2.4f : Mathf.Clamp(fast[fast.Count * 2 / 3], 1.2f, 6);
    }

    float wasHigh;
    float Fast(int i) => (all[After(i, Look)].at - all[i].at).magnitude * Rate / Look;
    Vector3 Spot => Vector3.Lerp(all[now].at, all[After(now, 1)].at, part);

    // way: where to go, or where to look when speed is 0. Angles as in G.Heading.
    public Pose Play(float dt, float way, float speed)
    {
        bool go = speed > 0.1f; clock += dt; Went = Vector3.zero;
        if (stay <= 0 || go != moving || !Whole(now, 2)) Choose(way, speed);
        moving = go;
        // the memory goes on, but you stopped there, or ran off: another piece fits better from here
        if (blend >= 1 && Whole(now, Rate / 2)) { float goes = (all[After(now, Rate / 2)].at - all[now].at).magnitude; if (go ? goes < 0.4f : goes > 0.5f) Choose(way, speed); }
        Vector3 from = Spot; float turned = turnBy; int was = now;
        part += dt * Rate; bool other = false;
        while (part >= 1) { part--; stay--; if (!Whole(now, 2)) { Choose(way, speed); other = true; break; } now = After(now, 1); used[now] = clock; }
        // keeps the remembered path pointing to where it should go
        int ahead = Whole(now, Rate / 2) ? After(now, Rate / 2) : now; Vector3 path = all[ahead].at - all[now].at;
        float is_ = go && path.magnitude > 0.3f ? Way(path) : all[now].yaw;
        turnBy += Mathf.Clamp(G.Wrap(way - is_ - turnBy), -1.8f * dt, 1.8f * dt);
        if (!other) Went = G.Turn(G.Up, turned) * (Spot - from);
        var pose = Pose.Mix(all[now].pose, all[After(now, 1)].pose, part).Turned(turnBy);
        blend = Mathf.Min(1, blend + dt / 0.3f);
        float k = G.Smooth(0, 1, blend);
        shown = Pose.Mix(before, pose, k); High = Mathf.Lerp(wasHigh, Mathf.Lerp(all[now].high, all[After(now, 1)].high, part), k);
        return shown;
    }

    // Looks for the piece of memory that goes at the right speed and begins the way the hands are held now.
    void Choose(float way, float speed)
    {
        float best = 1e9f; int found = 0; float foundTurn = 0;
        for (int i = 0; i < all.Length; i += 5)
        {
            if (i >= Basic && of.kept == 0) break;
            if (!Whole(i, Look)) continue;
            Vector3 path = all[After(i, Look)].at - all[i].at; float v = path.magnitude * Rate / Look, off = Mathf.Abs(v - speed);
            // your own way of moving is taken whenever there is any that fits
            float cost = off * (speed > 0.1f ? 0.9f : 2.5f) + (i < Basic ? 1.6f : 0) + 0.5f * (float)dice.NextDouble();
            if (speed > 0.1f && v < 0.5f) cost += 5;
            if (i >= Basic && used[i] > 0 && clock - used[i] < 25) cost += 0.9f; // nobody does the same thing twice in a row
            if (talking && !all[i].talks && speed <= 0.1f) cost += 0.7f;
            if (cost > best) continue;
            float turn = G.Wrap(way - (speed > 0.1f && v > 0.3f ? Way(path) : all[i].yaw)); var p = all[i].pose; var q = G.Turn(G.Up, turn);
            cost += 1.5f * (Vector3.Distance(q * p.left, shown.left) + Vector3.Distance(q * p.right, shown.right)) + 1.2f * Mathf.Abs(all[i].high - High);
            if (Mathf.Abs(i - now) < Rate) cost += 1;
            if (cost < best) { best = cost; found = i; foundTurn = turn; }
        }
        before = shown; wasHigh = High; blend = 0; now = found; turnBy = foundTurn; part = 0;
        stay = Mathf.RoundToInt(Rate * ((speed > 0.1f ? 2 : 3) + 4 * (float)dice.NextDouble()));
    }
}
