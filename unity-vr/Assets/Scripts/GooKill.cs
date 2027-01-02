using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// What the goo does to whoever it has caught. Its hands and many taut strands pull them up to the middle of the tunnel, tilted, with the arms spread, while the body is turned round under the head.
// Then it tears them to pieces: the skin of the neck splits and the head comes off, then one arm and the other, and then the body gets longer until it is in two. What is left is drawn into the walls, and a hand comes over the face.
// Whoever it happens to sees it from their own head: once that is off it floats back, and they see their own body in front of them. The game never turns their view.
// Every headset works all of this out by itself from the same numbers: when it began, the seed, and the place that the host has chosen. Only where a player's head is comes from that player.
// The pieces themselves are in Wreck.cs, the arms in Arms.cs, the hands and the strands in GooLook.cs.
public partial class Goo
{
    // Seconds since it has somebody: they hang in the middle; the skin of the neck splits; the head is off; one arm is off; the other one; the body gets longer; it is in two; the halves are drawn into the walls; a hand lies over the face; and that is the end.
    public const float Lifted = 1.0f, Rips = 1.9f, Beheads = 2.3f, First = 3.3f, Second = 4.0f, Stretches = 4.2f, Splits = 5.2f, Drawn = 5.9f, Face = 6.2f, Dies = 7.0f;
    const float Flight = 1.05f;                    // so far in front of the body the head floats, once it is off
    const float Nape = 0.22f;                      // from the neck up to the eyes, as in Game.FitBody

    bool shows; byte last; float held, gone = 99;  // somebody is being held, or was until just now; this goes by its own clock, so that everybody sees all of it
    bool Free_ => !shows && Now != Stage.Strikes && gone > 1;
    class Hand { public Vector3 root, n, first, aim, off; public float late; public bool hit, out_; } readonly Hand[] hands = { new Hand(), new Hand(), new Hand(), new Hand(), new Hand(), new Hand(), new Hand(), new Hand() }; // first, aim: which way its root is from the chest, when it begins and once they hang
    readonly Vector3[] kept = new Vector3[2], ends = new Vector3[2]; readonly bool[] torn = new bool[2], had = new bool[2]; int cue; float beatIn, buzzIn; bool lashed; Vector3 struck;

    Vector3 place; float faces;                    // where the neck of whoever it has comes to hang, and which way the chest looks there. The host decides that
    Ape victim; TextMesh label; Pose3 was, hung, lower; Quaternion tilt; float yaw, spin, aside; Vector3 eye, moved, back; bool away; // how they stood; how both halves of the body are now; how far the body is turned under the head, and to where the head has gone; where you saw from, and how far that has moved
    public Pose3 Hung => hung; public Pose3 Lower => lower; public Vector3 Place_ => place; public float Faces => faces; public float Since => held; // for the checks

    static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-4f ? v.normalized : G.Forward; }
    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z); static Vector3 Way(float yaw) => new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
    static Vector3 Spread(int side) => new Vector3(side == 0 ? 0.766f : -0.766f, 0.643f, 0); // where the arms point, seen from the body
    float Roll => (seed & 4) != 0 ? 0.38f : -0.38f; // so far they hang tilted
    float When(int side) => (seed & 1) == side ? First : Second;
    // How somebody holds the head. The face looks along its Z.
    Quaternion Turned(Ape a) => a == own ? view * G.Turn(G.Up, Mathf.PI) : G.U(a.head.rotation);
    static bool Wall(Vector3 from, Vector3 d, out Vector3 at, out Vector3 n, float far = 3.6f) { bool hit = Physics.Raycast(G.U(from), G.U(d), out var h, far, 1, QueryTriggerInteraction.Ignore); at = G.U(h.point); n = G.U(h.normal); return hit; }
    static Vector3 Shake(int i, float t) => new Vector3(Mathf.Sin(t * 31 + i * 2), Mathf.Sin(t * 27 + i * 3), Mathf.Sin(t * 35 + i * 5));
    // How something swings after it has been let go: to one side and the other, less and less.
    static float After(float a, float from) { a -= from; return a <= 0 ? 0 : Mathf.Exp(-a * 5) * Mathf.Sin(a * 22); }

    // ---------------------------------------------------------------- it strikes

    // Its hands come out of the walls, the floor and the ceiling all round.
    void Lash()
    {
        var body = Body(Who); foreach (var h in hands) { h.hit = h.out_ = false; h.off = Vector3.zero; } cue = 0; torn[0] = torn[1] = false; last = Who; lashed = false; gone = 0; if (body == null || !body.isActiveAndEnabled) return;
        var chest = body.Chest; Vector3 left = Flat(chest.q * G.Right), front = Flat(chest.q * G.Back), head = body == own ? loco.Head : chest.p + G.Up * 0.16f, up = G.Up, go = Find(Who, out var p) ? Ahead(p) : Vector3.zero, mid = chest.p - up * 0.15f + go; var r = new System.Random(seed * 7 + 1); float Some(float much) => ((float)r.NextDouble() * 2 - 1) * much;
        var ways = new[] { left * 0.8f + up * 0.1f + front * 0.9f, -left * 0.8f + up * 0.1f + front * 0.9f, left * 0.6f + up + front * 0.5f, -left * 0.6f + up + front * 0.5f, front * 0.8f - up + left * 0.5f, -front * 0.8f - up - left * 0.5f };
        for (int i = 0; i < ways.Length; i++)
        {
            var h = hands[i]; Vector3 d = (ways[i] + new Vector3(Some(0.15f), Some(0.15f), Some(0.15f))).normalized; h.late = 0.02f * i; if (!Wall(mid, d, out h.root, out h.n) && !Wall(mid, (d + (i is 2 or 3 ? up : -up) * 1.3f).normalized, out h.root, out h.n)) { h.root = mid + d * 1.9f; h.n = -d; }
        }
        lashed = true; struck = head + go; Vector3 at = chest.p; Sounds.Play("suck", at, 1, 0.7f, 4); Sounds.Play("hiss", at, 1, 0.7f, 4); Sounds.Play("wet", at, 1, 0.7f, 4); if (Who == net.MyNumber) { Buzz.Both(1, 0.35f); film.Tear(0.7f); } else Feel(at, 10, 0.6f, 0.2f);
    }

    // The host: where they will hang. In the middle of the tunnel, and turned so that the arms point from wall to wall and the chest looks to where the head will float.
    void Hang(in Person p)
    {
        var c = Tunnels.At(p.head); Vector3 mid = Tunnels.Centre(c); int open = Tunnels.Open(c); float near = 99, s = 0, high = 1.65f; Vector3 along = G.Back; bool door = false;
        for (int d = 0; d < 4; d++)
        {
            if ((open >> d & 1) == 0) continue; Vector3 axis = new Vector3(Tunnels.Steps[d].x, 0, Tunnels.Steps[d].y), by = p.head - mid; by.y = 0; bool hall = Tunnels.IsHall(c + Tunnels.Steps[d]); float k = Mathf.Clamp(Vector3.Dot(by, axis), 0, hall ? 2.4f : 4), far = (by - axis * k).magnitude;
            if (far < near) { near = far; s = k; along = axis; door = hall; }
        }
        // where the ceiling is low they hang lower, but never where it just begins to be
        if (Tunnels.IsLow(c)) { if (s < 2.4f || door) { s = Mathf.Min(s, 1.4f); high = 1.0f; } else { s = 4; high = 1.4f; } }
        place = mid + along * s + G.Up * high; var body = Body(p.number); float a = Yaw(-Flat(Turned(body) * G.Back)); faces = G.Wrap(a + Mathf.Clamp(G.Wrap((Yaw(along) - a) * 2) / 2, -0.7f, 0.7f));
    }

    void Catch(float age)
    {
        if (last != Who || !lashed) Lash(); last = Who; var body = Body(Who); cue = 0; held = age; if (body == null || !lashed || Who == net.MyNumber && !can) return; shows = true; Holds = Who == net.MyNumber; victim = body; if (Who >= Puppet) dummies?.Hold((byte)(Who - Puppet), true);
        if (Holds) { arms.Open(); loco.velocity = Vector3.zero; }
        label = body.GetComponentInChildren<TextMesh>(true); was = hung = lower = body.Chest; eye = Holds ? loco.Head : was.p + G.Up * Nape; yaw = Yaw(Flat(was.q * G.Back)); tilt = Quaternion.Inverse(G.Turn(G.Up, yaw)) * was.q; spin = G.Wrap(faces - yaw); if (Mathf.Abs(spin) > 2.4f && (spin > 0) != ((seed & 2) != 0)) spin -= Mathf.Sign(spin) * 2 * Mathf.PI; // half round: everybody has to see it turn the same way
        aside = 0; moved = back = Vector3.zero; away = false; place = Tunnels.Close(place, was.p); var undo = Quaternion.Inverse(was.q);
        for (int s = 0; s < 2; s++) { had[s] = arms.Has(body, s); torn[s] = !had[s]; var a = body.Posed(s); kept[s] = undo * (a.wrist - a.from); ends[s] = a.wrist; }
        Aim(); Weave(); wreck.Begin(arms, body, Holds);
    }

    // Where its hands have to come from to pull: both arms to the sides and up, the lower half down, the upper half up.
    void Aim()
    {
        Vector3 up = G.Up, front = Way(faces), side = G.Turn(G.Up, faces) * G.Right; float deep = -Mathf.Sign(Roll); var q = G.Turn(G.Up, faces) * G.Turn(G.Back, Roll); // deep: 1 when the left shoulder hangs lower
        for (int i = 0; i < 6; i++) { hands[i].first = (hands[i].root - was.p).normalized; hands[i].aim = (i switch { 0 or 1 => q * Spread(i), 2 => side * 0.8f - up, 3 => side * -0.8f - up, 4 => side * (deep * 0.9f) + up * 0.75f + front * 0.1f, _ => side * (deep * -0.9f) + up * 0.2f - front * 0.45f }).normalized; }
        if (held > 0.5f) Flow(held, 9);
    }
    // They flow along the walls until they are there.
    void Flow(float age, float dt)
    {
        if (age > Lifted + 0.35f && dt < 1) return; float k = G.Smooth(0.05f, Lifted, age); Vector3 mid = Vector3.Lerp(was.p, place, G.Smooth(0, Lifted, age)) - G.Up * 0.1f;
        for (int i = 0; i < 6; i++)
        {
            var h = hands[i]; Vector3 d = Vector3.Slerp(h.first, h.aim, k).normalized; if (!Wall(mid, d, out var at, out var n) && !Wall(mid, (d + (h.aim.y > 0 ? G.Up : -G.Up)).normalized, out at, out n)) continue;
            h.root = Vector3.Lerp(h.root, at, 1 - Mathf.Exp(-dt * 25)); h.n = Vector3.Slerp(h.n, n, 1 - Mathf.Exp(-dt * 12)).normalized;
        }
    }

    // ---------------------------------------------------------------- how they hang, and where the head goes

    Pose3 Hanging(float a, float t)
    {
        float lift = G.Smooth(0, Lifted, a), lean = 0.02f * Mathf.Sin(t * 1.7f); Vector3 by = G.Up * (0.045f * G.Smooth(Rips, Beheads, a) * (1 - G.Smooth(Beheads, Beheads + 0.08f, a)) - 0.06f * After(a, Beheads) + 0.06f * After(a, Splits));
        for (int s = 0; s < 2; s++)
        {
            // it is drawn to the side where it is being torn, and jumps back
            if (!had[s]) continue; float at = When(s), k = G.Smooth(at - 0.5f, at - 0.06f, a) * (1 - G.Smooth(at - 0.06f, at + 0.04f, a)), j = After(a, at - 0.06f); by += Spread(s) * (0.05f * k - 0.08f * j); lean += (s == 0 ? 1 : -1) * (0.05f * k - 0.13f * j);
        }
        var q = G.Turn(G.Up, yaw + spin * G.Smooth(0.15f, Lifted + 0.1f, a) + aside * G.Smooth(Beheads, Beheads + 0.8f, a)) * Quaternion.Slerp(tilt, G.Turn(G.Back, Roll + lean) * G.Turn(G.Right, 0.02f * Mathf.Sin(t * 2.3f) - 0.14f * After(a, Beheads)), lift);
        return new Pose3(Vector3.Lerp(was.p, place + (q * G.Up - G.Up) * 0.22f, lift) + q * by + Shake(9, t) * (0.0035f * G.Smooth(Lifted, Rips, a)), q);
    }

    // The lower half, seen from the same neck. First it only gets pulled down, then it opens on one side, and then it is off.
    Pose3 Lowered(Pose3 upper, float a)
    {
        float side = (seed & 8) != 0 ? 1 : -1, open = G.Smooth(Splits, Splits + 0.42f, a), longer = 0.095f * G.Smooth(Stretches, Splits - 0.05f, a) + 0.035f * G.Smooth(Splits, Splits + 0.2f, a), down = G.Smooth(Splits + 0.25f, Splits + 0.8f, a); Vector3 hinge = new Vector3(side * 0.11f, wreck.waist.y, 0);
        var q = upper.q * G.Turn(G.Back, side * (0.70f * open - 0.5f * down + 0.12f * After(a, Splits + 0.3f))); return new Pose3(upper.Apply(hinge - new Vector3(0, longer, 0)) - G.Up * (Mathf.Clamp(place.y - 0.9f, 0.05f, 0.25f) * down) - q * hinge, q);
    }

    // A half goes into the wall, where this hand comes from.
    static Pose3 Into(Pose3 half, Vector3 middle, Hand h, float k) { Vector3 to = h.root - h.n * 0.7f; var q = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(half.q * G.Up, -h.n), 0.5f * k) * half.q; return new Pose3(Vector3.Lerp(half.Apply(middle), to, k) - q * middle, q); }

    // How far your eyes have gone from where they were.
    Vector3 Path(float a) => (place + G.Up * Nape - eye) * G.Smooth(0, Lifted, a) + G.Up * (0.04f * G.Smooth(Lifted, Rips, a) + 0.10f * G.Smooth(Rips, Beheads, a)) + back * G.Smooth(Beheads, Beheads + 0.85f, a);

    // Back from where the face looks, or a little to one side of that when there is a wall.
    static Vector3 Out(Vector3 from, Vector3 looks)
    {
        Vector3 best = -looks; float top = -9, so = 0.3f; looks = Flat(looks);
        for (int i = 0; i < 7; i++)
        {
            float a = (i + 1) / 2 * (i % 2 == 0 ? 25 : -25) * Mathf.Deg2Rad; Vector3 d = G.Turn(G.Up, a) * -looks; float room = Physics.SphereCast(G.U(from), 0.2f, G.U(d), out var h, Flight + 0.4f, 1, QueryTriggerInteraction.Ignore) ? Mathf.Clamp(h.distance - 0.35f, 0.3f, Flight) : Flight;
            if (room - Mathf.Abs(a) * 0.25f > top) { top = room - Mathf.Abs(a) * 0.25f; best = d; so = room; }
        }
        return best * so - G.Up * 0.41f;
    }

    // Moves the whole body, and your eyes. Returns where the head is, seen from its own neck.
    Pose3 Rack(Ape body, bool mine, float a, float dt, float t)
    {
        var real = body.Chest; var turned = Turned(body); Vector3 looks = turned * G.Back, here = mine ? loco.Head : real.p, jump = Tunnels.Close(was.p, here) - was.p;
        if (jump.sqrMagnitude > 100) { was.p += jump; eye += jump; place += jump; foreach (var h in hands) { h.root += jump; h.off += jump; } foreach (var x in threads) { x.root += jump; x.to += jump; } } // the tunnels repeat, and you have been put to the other side
        if (a >= Beheads && !away) { away = true; back = Out(mine ? here : place + G.Up * 0.3f, last >= Puppet ? -Way(faces) : looks); aside = Mathf.Clamp(G.Wrap(Yaw(back) - faces), -1.1f, 1.1f); }
        if (mine) { Vector3 to = Vector3.MoveTowards(moved, Path(a), 4 * dt); loco.Shift(to - moved); moved = to; }

        hung = Hanging(a, t); lower = Lowered(hung, a); float gone_ = G.Smooth(Drawn, Drawn + 1, a); gone_ *= gone_; if (gone_ > 0) { lower = Into(lower, new Vector3(0, -0.42f, 0), hands[(seed & 8) != 0 ? 2 : 3], gone_); hung = Into(hung, new Vector3(0, -0.15f, 0), hands[4], gone_); }
        bool r = body.remote; body.remote = true; body.PoseBody(hung);
        for (int s = 0; s < 2; s++)
        {
            // what is left of an arm drops and jerks
            Vector3 to = Vector3.Slerp(kept[s], Spread(s) * 0.615f, G.Smooth(0.05f, 0.9f, a)); float off = a - When(s); if (off > 0) to = Vector3.Slerp(to, new Vector3(s == 0 ? 0.55f : -0.55f, -0.10f, 0.25f), G.Smooth(0, 0.5f, off) * (0.75f + 0.25f * Mathf.Sin(a * 13 + s * 2) * Mathf.Exp(-off)));
            Vector3 from = Ape.Mirror(Ape.Shoulder, s == 0 ? 1 : -1), dir = hung.q * to.normalized; body.PoseArm(s, Ape.HandAt(hung.Apply(from + to), Quaternion.Slerp(body.Palm(s).q, Quaternion.LookRotation(-dir, hung.q * G.Forward), G.Smooth(0.05f, 0.7f, a))));
        }
        body.remote = r;

        // the head stays as it was while the body turns under it, so the neck wrings; when its skin has split, it springs back
        if (mine) { var mineAt = new Pose3(loco.Head - G.Up * Nape, turned); body.Wring(mineAt, new Pose3(hung.Apply(new Vector3(0, -0.055f * (1 - G.Smooth(Rips, Beheads, a)), 0)), hung.q)); return mineAt; }
        float so = yaw + spin * G.Smooth(0.15f, Lifted + 0.1f, a), wrung = G.Wrap(Yaw(Flat(looks)) - so), pull = 0.03f * G.Smooth(Lifted, Rips, a) + 0.085f * G.Smooth(Rips, Beheads, a), flies = G.Smooth(Beheads, Beheads + 0.2f, a); wrung += 2 * Mathf.PI * Mathf.Round((yaw - so - wrung) / (2 * Mathf.PI)); wrung *= 1 - G.Smooth(Rips, Rips + 0.2f, a);
        var at = new Pose3(Vector3.Lerp(hung.Apply(new Vector3(0, pull, 0)), last >= Puppet ? was.p + Path(a) : real.p, flies), G.Turn(Way(so), Roll * 0.6f * G.Smooth(0, Lifted, a) * (1 - flies)) * turned);
        if (last >= Puppet) at.q = G.Turn(G.Right, 0.10f * Mathf.Sin(t * 1.3f) * flies) * at.q; body.Wring(at, new Pose3(hung.Apply(new Vector3(0, a < Rips ? pull * 0.5f : 0, 0)), hung.q * G.Turn(G.Up, Mathf.Clamp(wrung, -3.3f, 3.3f) / 2))); return at;
    }

    // One of its hands has this arm: first it holds it, then it pulls until it is off, and then it goes back into the wall with it. Returns where the hand is.
    Vector3 Tear(Ape body, int side, float age, float t, Hand h)
    {
        float at = When(side); var arm = body.Posed(side); Vector3 place_, along = (arm.wrist - arm.from).normalized;
        if (!torn[side]) { float pull = G.Smooth(at - 0.55f, at + 0.25f, age); h.off = place_ = Vector3.Lerp(arm.elbow, arm.wrist, (Arms.GooHolds - Ape.UpperLength) / Ape.ForeLength) + along * (0.025f * G.Smooth(Lifted, Rips, age) + 0.19f * pull) + Shake(side, t) * (0.010f * pull); }
        else place_ = Vector3.Lerp(h.off, h.root - h.n * 0.35f, G.Smooth(at - 0.05f, at + 1.0f, age));
        if ((!torn[side] || !arms.Has(body, side)) && arms.Tug(body, side, place_, -h.n)) torn[side] = true; ends[side] = torn[side] ? place_ : place_ + along * 0.05f; return place_;
    }

    // ---------------------------------------------------------------- the strands

    // on: what it holds: 0 and 1 an arm, 2 the lower half, 3 the upper half, 4 the head, 5 nothing, it goes from wall to wall. at: the place on that.
    class Thread { public int on; public Vector3 root, at, to; public float late, thick, sag, red, any; } readonly List<Thread> threads = new List<Thread>();

    void Weave()
    {
        threads.Clear(); var r = new System.Random(seed * 31 + 5); float Some(float a, float b) => a + (b - a) * (float)r.NextDouble(); Vector3 up = G.Up, front = Way(faces), side = G.Turn(G.Up, faces) * G.Right; var q = G.Turn(G.Up, faces) * G.Turn(G.Back, Roll); var rest = new Pose3(place + (q * up - up) * 0.22f, q);
        void Tie(int on, Vector3 at, Vector3 from, Vector3 d, float wide, float late)
        {
            for (int tries = 0; tries < 5; tries++)
            {
                Vector3 w = (d.normalized + new Vector3(Some(-wide, wide), Some(-wide, wide), Some(-wide, wide))).normalized; if (threads.Count >= GooLook.Strands || !Wall(from, w, out var root, out _, 4.5f)) continue;
                threads.Add(new Thread { on = on, at = at, root = root, late = late + Some(0, 0.3f), thick = Some(0.0035f, 0.0065f), sag = Some(0, 0.02f), red = Some(0.1f, 1), any = Some(0, 1) }); return;
            }
        }
        for (int s = 0; s < 2; s++)
        {
            float x = s == 0 ? 1 : -1; Vector3 wrist = Ape.Mirror(Ape.Shoulder, x) + Spread(s) * 0.615f, arm = new Vector3(x * 0.14f, -0.09f, 0);
            for (int i = 0; i < 4; i++) Tie(had[s] ? s : 3, had[s] ? Vector3.zero : arm, rest.Apply(had[s] ? wrist : arm), q * Spread(s), 0.30f, 0.12f);
            for (int i = 0; i < 3; i++) { Vector3 at = new Vector3(x * Some(0.05f, 0.10f), Some(-0.50f, -0.46f), Some(-0.05f, 0.05f)); Tie(2, at, rest.Apply(at), side * (x * 0.75f) - up, 0.30f, 0.25f); }
            for (int i = 0; i < 2; i++) { Vector3 at = new Vector3(x * 0.115f, Some(-0.40f, -0.35f), Some(-0.03f, 0.05f)); Tie(2, at, rest.Apply(at), side * x - up * 0.3f, 0.25f, 0.35f); }
            for (int i = 0; i < 2; i++) { Vector3 at = new Vector3(x * 0.125f, Some(-0.22f, -0.13f), Some(-0.06f, 0.02f)); Tie(3, at, rest.Apply(at), side * x + up * 0.3f, 0.25f, 0.35f); }
        }
        if (!Holds) for (int i = 0; i < 3; i++) { Vector3 at = new Vector3(0.07f * (i - 1), i == 1 ? 0.27f : 0.22f, -0.02f); Tie(4, at, rest.Apply(at), up + side * (0.6f * (i - 1)) + front * 0.3f, 0.25f, 0.45f); }
        // and from wall to wall, along as far as one can see, but not through the body or through your eyes
        for (int tries = 0; tries < 160 && threads.Count < GooLook.Strands; tries++)
        {
            float a = Some(0, Mathf.PI), far = Some(-4.5f, 4.5f); Vector3 from = place - up * 0.1f + front * far + side * Some(-0.9f, 0.9f) + up * Some(-0.7f, 0.9f), d = (side * Mathf.Cos(a) + up * Mathf.Sin(a) + front * Some(-0.55f, 0.55f)).normalized;
            if (Physics.Linecast(G.U(place), G.U(from), 1, QueryTriggerInteraction.Ignore) || !Wall(from, d, out var one, out _, 5) || !Wall(from, -d, out var two, out _, 5) || Vector3.Distance(one, two) < 1.2f) continue;
            bool clear = true; for (int i = 0; i <= 12 && clear; i++) { Vector3 at = Vector3.Lerp(one, two, i / 12f); clear = Off_(at, place - up * 0.65f, place + up * 0.75f) > 0.5f && Off_(at, place + up * 0.3f, place + front * (Flight + 0.25f) - up * 0.05f) > 0.42f; }
            if (clear) threads.Add(new Thread { on = 5, root = one, to = two, late = Some(0.15f, 1.0f), thick = Some(0.0025f, 0.0055f), sag = Some(0, 0.05f), red = Mathf.Max(0, Some(-1.2f, 0.8f)), any = Some(0, 1) });
        }
        // how far a place is from a line
        static float Off_(Vector3 p, Vector3 a, Vector3 b) { Vector3 d = b - a; return Vector3.Distance(p, a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude)); }
    }

    void Strands(float age, Pose3 skull)
    {
        float rings = 0.0010f; foreach (float x in Breaks) if (age > x) rings += 0.016f * Mathf.Exp((x - age) * 5); float blood = G.Smooth(Rips, First, age), taut = G.Smooth(Lifted - 0.3f, Rips, age); int n = 0;
        foreach (var x in threads)
        {
            ref var s = ref look.strands[n++]; float k = G.Smooth(x.late, x.late + 0.25f, age); s.on = k > 0; if (!s.on) continue; Vector3 to = x.on switch { 0 or 1 => ends[x.on], 2 => lower.Apply(x.at), 3 => hung.Apply(x.at), 4 => skull.Apply(x.at), _ => x.to };
            s.from = x.root; s.to = Vector3.Lerp(x.root, to, k); s.wall = x.on == 5 && k > 0.95f; s.thick = x.thick; s.sag = x.sag * (1 - 0.8f * taut) + 0.12f * (1 - k); s.shiver = rings; s.red = x.red * blood; s.any = x.any;
        }
        for (; n < GooLook.Strands; n++) look.strands[n].on = false;
    }
    static readonly float[] Breaks = { Rips, Beheads, First - 0.06f, Second - 0.06f, Splits };

    // ---------------------------------------------------------------- every frame, and the end

    void Hold(float dt, float t)
    {
        bool holds = shows, on = holds || Now == Stage.Strikes && lashed; var body = on ? Body(last) : null; if (holds) held += dt;
        if (body == null || !body.isActiveAndEnabled || holds && body != victim)
        {
            if (shows) Let(); if (gone < 1) { gone += dt; for (int i = 0; i < hands.Length; i++) if (gone > 0.5f) look.grabs[i].on = false; else Pull(i, dt); for (int i = 0; i < GooLook.Strands; i++) { ref var s = ref look.strands[i]; s.to = Vector3.Lerp(s.to, s.from, 1 - Mathf.Exp(-dt * 14)); s.sag = 0.05f; s.wall = false; s.on &= gone < 0.45f; } if (gone > 0.5f) gone = 99; }
            look.close = Mathf.MoveTowards(look.close, 0, dt * 0.7f); look.clear = 0; return;
        }
        gone = 0; bool mine = body == own; float age = holds ? held : 0; Pose3 skull = holds ? Rack(body, mine, age, dt, t) : body.Chest, chest = body.Chest; var turned = Turned(body); Vector3 head = mine ? loco.Head : holds ? skull.Apply(new Vector3(0, 0.15f, 0.02f)) : chest.p + G.Up * 0.16f, looks = turned * G.Back, struck_ = holds ? Vector3.zero : (struck - head) * (1 - G.Smooth(0, Strike, Age));
        look.clear = holds ? 0.95f : 0; look.clearFrom = hung.Apply(new Vector3(0, -0.35f, 0)); look.clearTo = head; if (holds && label != null) label.gameObject.SetActive(false); // nobody reads the name of what hangs there
        if (holds) { Flow(age, dt); wreck.Step(dt, t, age, skull, lower, torn[0] && torn[1]); }
        // it bulges towards them out of every wall, and at the end it closes round the head
        look.prey = Vector3.Lerp(chest.p - G.Up * 0.12f, head, G.Smooth(Face - 0.5f, Dies - 0.3f, age)); look.close = Mathf.MoveTowards(look.close, holds ? 0.16f + 0.60f * G.Smooth(Face - 0.2f, Dies, age) : 0.15f, dt * 1.2f);

        for (int i = 0; i < hands.Length; i++)
        {
            var h = hands[i]; float start = i < 6 ? h.late : i == 6 ? 0.55f : Face - 0.55f, k = i < 6 && !holds ? G.Smooth(h.late, Strike, Age) : i < 6 ? 1 : G.Smooth(start, start + 0.45f, age), grip = i < 6 ? holds ? G.Smooth(0, 0.14f, age) : 0 : G.Smooth(start + 0.4f, start + 0.55f, age); if (i >= 6 && (!holds || age < start)) { look.grabs[i].on = false; continue; }
            if (i >= 6 && !h.out_)
            {
                // the last two come only now: one for the top of the head, one for the face
                h.out_ = true; Vector3 from = i == 6 ? place + G.Up * 0.3f : head, d = (i == 6 ? Way(faces) * 0.9f + G.Up : Flat(looks) * 0.5f + G.Up * 0.8f + Vector3.Cross(Flat(looks), G.Up) * ((seed & 16) != 0 ? 0.8f : -0.8f)).normalized; if (!Wall(from, d, out h.root, out h.n) && !Wall(from, (d + G.Up * 1.3f).normalized, out h.root, out h.n)) { h.root = from + d * 1.9f; h.n = -d; }
            }
            // where it takes hold: the place, which way out of the body is there, and where its fingers point
            Vector3 at, n, go; float size = 1.45f, thick = 0.09f, s = i % 2 == 0 ? 1 : -1, deep = -Mathf.Sign(Roll); var on_ = i is 2 or 3 && holds ? lower : chest; Vector3 C(float x, float y, float z) => on_.Apply(new Vector3(x, y, z)); Vector3 W(float x, float y, float z) => on_.q * new Vector3(x, y, z); Vector3 H(float x, float y, float z) => skull.q * new Vector3(x, y, z);
            if (i < 2 && holds && had[i])
            {
                at = Tear(body, i, age, t, h); var arm = body.Posed(i); Vector3 axis = torn[i] ? h.n : (at - arm.from).normalized; n = W(0, 0, -1) + G.Up * 0.3f; n -= axis * Vector3.Dot(n, axis); n = n.sqrMagnitude > 1e-3f ? n.normalized : GooLook.Across(axis, G.Up); go = Vector3.Cross(n, axis).normalized; size = 1.3f;
            }
            else (at, n, go) = i switch
            {
                0 or 1 when !holds => (body.Posed(i).wrist, (h.root - body.Posed(i).wrist).normalized, Vector3.Cross((h.root - body.Posed(i).wrist).normalized, (body.Posed(i).wrist - body.Posed(i).elbow).normalized).normalized),
                0 or 1 => (C(s * 0.13f, -0.08f, 0.03f), W(s, 0.3f, 0.3f), W(-s * 0.3f, -0.2f, 1)),
                2 or 3 when !holds => (C(s * 0.13f, 0.0f, -0.01f), W(s * 0.45f, 1, -0.1f), W(-s * 0.2f, -0.2f, 1)),
                2 or 3 => (C(s * 0.105f, -0.44f, 0.01f), W(s, -0.25f, 0.1f), W(-s * 0.15f, 0.25f, 1)),
                4 when !holds => (C(0.05f, -0.34f, 0.12f), W(0.2f, -0.1f, 1), W(-1, 0.35f, 0.2f)),
                4 => (C(deep * 0.125f, -0.17f, 0.01f), W(deep, 0.2f, 0.1f), W(-deep * 0.15f, -0.1f, 1)),
                5 => (C(-0.04f, -0.20f, -0.12f), W(-0.2f, 0, -1), W(1, 0.3f, 0)),
                6 => mine ? (head + G.Up * 0.135f + looks * 0.02f + GooLook.Across(Flat(looks), G.Up) * 0.035f, G.Up, Flat(looks) - G.Up * 0.25f) /* between its fingers you see what it does */ : (skull.Apply(new Vector3(0, 0.27f, -0.02f)), H(0, 1, 0), H(0, -0.25f, 1)),
                _ => mine ? (head + looks * 0.13f - G.Up * 0.04f, looks, G.Up) : (skull.Apply(new Vector3(0, 0.13f, 0.17f)), H(0, 0, 1), H(0, 1, 0)),
            };
            n.Normalize(); go = (go - n * Vector3.Dot(go, n)).normalized; if (i == 7) size = 1.7f;
            if (!holds) at = struck + Vector3.ClampMagnitude(at + struck_ - struck, Away); // it gets no further than that, and goes to where you will be
            Vector3 wrist = at + n * 0.055f * size - go * 0.085f * size, start_ = h.root + h.n * 0.1f; Vector3 bow = (n + h.n) * (0.25f * Mathf.Sin(Mathf.PI * k)); wrist = Vector3.Lerp(start_, wrist, k) + bow * (1 - k) + Shake(i, t) * (0.008f * grip); if (i < 6 && holds && age < 0.4f && look.grabs[i].on) wrist = Vector3.Lerp(look.grabs[i].wrist, wrist, Mathf.Max(G.Smooth(0, 0.4f, age), 1 - Mathf.Exp(-dt * 30))); // some of them take hold somewhere else now
            if (holds && !h.hit && grip > 0.5f) { h.hit = true; if (mine) { Buzz.Hand(i % 2 == 0 ? 0 : 1, 1, 0.15f); film.Tear(0.5f); } }
            look.grabs[i] = new GooLook.Hold { on = true, root = h.root - h.n * 0.14f, n = h.n, wrist = wrist, way = Vector3.Slerp(((at - h.root).normalized + h.n).normalized, go, k * k).normalized, right = GooLook.Across(go, n), thick = thick, size = size * Mathf.Lerp(0.6f, 1, k), curl = Mathf.Lerp(0.04f, i < 2 ? 0.95f : i == 7 ? 0.35f : 0.55f, grip), tone = i < Limbs ? 1 : 0, side = i % 2 == 0 ? 1 : -1 };
        }
        if (!holds) return; Strands(age, skull); Feelings(dt, mine, chest.p, head, age); if (age >= Dies) End(mine);
    }

    // They snap shut and go back where they came from.
    void Pull(int i, float dt) { ref var g = ref look.grabs[i]; if (!g.on) return; float k = 1 - Mathf.Exp(-dt * 9); g.curl = Mathf.Lerp(g.curl, 1, k * 1.5f); g.wrist = Vector3.Lerp(g.wrist, g.root, k); g.size = Mathf.MoveTowards(g.size, 0.3f, dt * 2); }

    // It has lost whom it had, before the end. What it has torn off somebody is back.
    void Let()
    {
        if (!shows) return; shows = lashed = false; gone = 0; wreck.Hide(); bool apart = held >= Rips; if (victim != null) { if (victim == own) { arms.Free(own); if (apart) arms.Died(); } else if (apart) arms.Anew(victim); else arms.Free(victim); } victim = null; if (last >= Puppet) dummies?.Hold((byte)(last - Puppet), false);
        if (Holds) { Holds = false; grasp.cover = 0; }
    }

    void End(bool mine)
    {
        shows = lashed = false; gone = 0.3f; wreck.Hide(); var body = victim; victim = null; if (!mine) { arms.Anew(body); if (last >= Puppet) dummies?.Swallow((byte)(last - Puppet)); else if (net.peers.TryGetValue(last, out var p)) others.Hide(p, Mimic.Black); return; }
        Holds = false; grasp.cover = 0; for (int i = 0; i < hands.Length; i++) look.grabs[i].on = false; for (int i = 0; i < GooLook.Strands; i++) look.strands[i].on = false; Died?.Invoke(); mimic.Die(false);
    }

    // ---------------------------------------------------------------- what is to be heard and felt of it

    // near: you hear it in your own head when it happens to you. Everything else comes from where the body is.
    static readonly (float when, string name, float loud, float pitch, bool near)[] Noise = new (float when, string name, float loud, float pitch, bool near)[]
    {
        (0.02f, "splat", 1, 0.9f, true), (0.05f, "soft", 1, 0.8f, true), (0.10f, "squeeze", 1, 0.8f, true), (0.14f, "wet", 1, 0.8f, true), (0.22f, "splat", 1, 0.8f, true), (0.28f, "snatch", 0.8f, 0.8f, true), (0.35f, "suck", 1, 0.8f, true), (0.45f, "neck", 0.8f, 0.9f, true), (0.52f, "creep", 0.9f, 0.9f, true), (0.66f, "neck", 1, 0.75f, true), (0.78f, "squeeze", 1, 0.65f, true), (0.90f, "neck", 1, 0.6f, true),
        (1.10f, "creak", 0.9f, 0.9f, true), (1.25f, "squeeze", 1, 0.6f, true), (1.45f, "creak", 1, 1.1f, true), (1.55f, "wet", 0.9f, 0.7f, true), (1.72f, "neck", 1, 0.55f, true), (1.78f, "creak", 1, 1.3f, true),
        (Rips, "rip", 1, 0.95f, true), (Rips + 0.04f, "wet", 1, 0.9f, true), (Rips + 0.12f, "gurgle", 1, 1.1f, true), (Rips + 0.22f, "neck", 1, 0.6f, true), (Beheads - 0.06f, "rip", 1, 0.75f, true), (Beheads, "snap", 1, 0.65f, true), (Beheads + 0.02f, "splat", 1, 0.75f, true), (Beheads + 0.14f, "gurgle", 1, 0.7f, false), (Beheads + 0.35f, "gurgle", 0.9f, 0.55f, false),
        (First - 0.55f, "creak", 1, 0.8f, false), (First - 0.3f, "squeeze", 1, 0.6f, false), (First + 0.25f, "gurgle", 1, 0.7f, false), (First + 0.45f, "chew", 1, 0.7f, false), (Second - 0.35f, "creak", 1, 0.9f, false), (Second + 0.25f, "chew", 1, 0.6f, false),
        (Stretches + 0.05f, "squeeze", 1, 0.55f, false), (Stretches + 0.3f, "creak", 1, 0.65f, false), (Stretches + 0.5f, "neck", 1, 0.6f, false), (Stretches + 0.66f, "wet", 1, 0.7f, false), (Stretches + 0.8f, "neck", 1, 0.5f, false), (Stretches + 0.9f, "creak", 1, 0.8f, false),
        (Splits - 0.03f, "rip", 1, 0.62f, false), (Splits, "snap", 1, 0.5f, false), (Splits + 0.03f, "splat", 1, 0.65f, false), (Splits + 0.12f, "wet", 1, 0.65f, false), (Splits + 0.22f, "slime", 1, 0.7f, false), (Splits + 0.3f, "rip", 0.9f, 0.9f, false), (Splits + 0.48f, "slime", 1, 0.55f, false),
        (Drawn, "suck", 1, 0.55f, false), (Drawn + 0.25f, "digest", 1, 0.6f, false), (Drawn + 0.5f, "gulp", 1, 0.5f, false), (Drawn + 0.6f, "splat", 1, 0.6f, false), (Drawn + 0.8f, "chew", 1, 0.6f, false),
        (Face - 0.35f, "suck", 1, 0.6f, true), (Face - 0.2f, "rasp", 1, 0.55f, true), (Face, "splat", 1, 0.8f, true), (Face + 0.15f, "squeeze", 1, 0.55f, true), (Face + 0.3f, "neck", 1, 0.7f, true), (Face + 0.42f, "gurgle", 1, 0.55f, true), (Dies - 0.2f, "snap", 0.9f, 0.7f, true), (Dies - 0.1f, "gulp", 1, 0.45f, true),
    }.OrderBy(n => n.when).ToArray();

    void Feelings(float dt, bool mine, Vector3 at, Vector3 head, float age)
    {
        for (; cue < Noise.Length && Noise[cue].when <= age; cue++) { var n = Noise[cue]; if (age - n.when > 0.5f) continue; Sounds.Play(n.name, mine && n.near ? null : n.when >= Face - 0.5f && n.near ? head : at, n.loud, n.pitch, 3); if (mine) Buzz.Both(n.near ? 0.8f : 0.4f, 0.12f); else Feel(at, 9, 0.4f, 0.08f); }
        foreach (float x in Breaks) if (age >= x && age - dt < x) { if (mine) { Buzz.Both(1, x == Splits || x == Beheads ? 0.5f : 0.25f); film.Tear(x == Beheads || x == Splits ? 1 : 0.6f); if (x == Beheads) arms.Mine.pain = 1; } else Feel(at, 10, 0.9f, 0.25f); }
        if (age < Beheads) Sounds.Hold("breath", "breath", mine ? null : head, 0.8f, 1.35f + 0.25f * G.Smooth(0.5f, Rips, age)); // and then there is none any more
        if (!mine) return;
        bool off = age >= Beheads; if ((beatIn -= dt) <= 0) { beatIn = off ? 0.44f + 0.09f * (age - Beheads) : 0.38f; Sounds.Play("heart", null, off ? 1 - 0.12f * (age - Beheads) : 1, off ? 1 : 1.2f); if (off) Buzz.Both(0.5f, 0.08f); }
        if (!off && (buzzIn -= dt) <= 0) { buzzIn = 0.07f; Buzz.Both(0.30f + 0.35f * G.Smooth(Lifted, Beheads, age) * Mathf.Abs(Mathf.Sin(age * 9)), 0.06f); } grasp.cover = G.Smooth(Face - 0.15f, Face + 0.55f, age);
        if (age > Face - 0.4f) Sounds.Hold("drown", "drown", null, G.Smooth(Face - 0.4f, Dies - 0.2f, age), 0.7f); // you go under
    }
}
