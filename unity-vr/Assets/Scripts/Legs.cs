using UnityEngine;

// The lower half of the monster: a long body in segments like that of a centipede, which trails behind it and goes where it went, and twelve legs, a pair on each segment.
// The legs step one after the other, so that waves run along the body. A foot stays where it was put down until it is lifted, and is put down further ahead, on the ground or against a wall.
// For the hunter, which climbs, every segment has its own up: it goes exactly where the front went, round corners and up walls, see Climb.
// Everything in here is in Unity's coordinates; only the sounds are told the place on the map.
public class Legs : MonoBehaviour
{
    public const int Count = 12, Rows = 6, Nodes = 8;      // the first node is in the hips, the next six carry legs, the last is the tail
    public const float Link = 0.40f;                       // from node to node
    const float Ankle = 0.075f, Wave = 0.17f, Air = 0.4f;  // how high the ankle is above the ground; how much later a leg steps than the one in front of it; the part of a step that the foot is in the air
    static readonly float[] high = { 1.34f, 1.03f, 0.75f, 0.59f, 0.53f, 0.50f, 0.47f, 0.40f }; // of each node above the ground
    static readonly float[] flat = { 0.87f, 0.70f, 0.61f, 0.55f, 0.52f, 0.50f, 0.47f, 0.40f }; // and when it runs low
    static readonly float[] aside = { 0.74f, 0.72f, 0.68f, 0.66f, 0.64f, 0.60f }, ahead = { 0.30f, 0.16f, 0.06f, 0, -0.08f, -0.22f }; // where the feet of each pair like to be, seen from their segment
    public Transform hips;
    public Transform[] nodes, thigh, shin, foot;           // legs: six on one side, from the front to the back, then six on the other
    public float[] sides;                                  // of each leg: 1 or -1 along x, with the body looking along -z
    public Vector3[] thighRest, shinRest;                  // from joint to joint in the resting model
    public Renderer skin;

    [System.NonSerialized] public float grown = 1;         // how far it has come out of the body, 0 to 1, from the front to the back
    [System.NonSerialized] public float sink;              // how far it is pulled into the ground, 0 to 1, from the front to the back
    [System.NonSerialized] public bool hold;               // no foot is lifted
    public int Steps { get; private set; }                 // for the checks
    public float Slid { get; private set; }                // how far standing feet have slipped, which must stay 0
    public Vector3 Foot(int i) => foot[i].position;
    public bool Lifted(int i) => lift[i] < 1;

    readonly Vector3[] down = new Vector3[Count], from = new Vector3[Count], to = new Vector3[Count], face = new Vector3[Count], fromFace = new Vector3[Count], toFace = new Vector3[Count], was = new Vector3[Count];
    readonly float[] lift = new float[Count], beat = new float[Count], took = new float[Count]; readonly bool[] stands = new bool[Count];
    readonly Vector3[] place = new Vector3[Nodes], before = new Vector3[Nodes], speed = new Vector3[Nodes], seen = new Vector3[Nodes], back = new Vector3[Nodes]; // place: on the ground. seen: where the node is. back: which way the tail is from there
    readonly float[] floor = new float[Nodes];
    readonly System.Random dice = new System.Random(12);
    readonly Vector3[] ups = new Vector3[Nodes]; float low;   // which way is up for each node, and how far it crouches, 0 to 1
    readonly System.Collections.Generic.List<(Vector3 at, Vector3 up)> trail = new System.Collections.Generic.List<(Vector3, Vector3)>(); // where the front has been, the newest last
    bool begun; float phase, fidget = 1, quiet, buzz;
    float High(int k) => Mathf.Lerp(high[k], flat[k], low);

    public void Forget() { begun = false; trail.Clear(); }

    float Out(int node) => Mathf.Clamp01(grown * (Nodes + 2) - node);              // how long the link before this node is
    float Grown(int i) => Mathf.Clamp01((grown * (Nodes + 2) - 1.4f - i % Rows) / 1.6f);

    // The hips have to be where they belong already. way: which way the body looks (its -z). ground: how high the ground is under it. ear: where the player's head is, or null when nothing may be heard.
    public void Step(float dt, Quaternion way, float ground, Vector3? ear)
    {
        Vector3 head = hips.position; head.y = ground; bool fresh = !begun || dt <= 0 || (head - place[0]).sqrMagnitude > 0.8f;
        low = 0; for (int k = 0; k < Nodes; k++) ups[k] = Vector3.up;
        place[0] = head; floor[0] = ground; if (fresh) Lay(way); else Follow(dt, way);
        Move(dt, way, fresh, ear);
    }

    // The same for a body that climbs. point: on the surface under the hips, up: out of that surface, behind: where the tail is, crouch: 0 to 1.
    public void Climb(float dt, Vector3 point, Vector3 up, Vector3 behind, float crouch, Vector3? ear)
    {
        bool fresh = !begun || dt <= 0 || (point - place[0]).sqrMagnitude > 6; low = crouch; var way = Quaternion.LookRotation(behind, up);
        if (fresh)
        {
            place[0] = point; ups[0] = up; for (int k = 1; k < Nodes; k++) { ups[k] = ups[k - 1]; place[k] = Ground(place[k - 1] + behind * Link, ref ups[k]); }
            trail.Clear();
        }
        if (trail.Count == 0) for (int k = Nodes - 1; k >= 0; k--) trail.Add((place[k], ups[k])); // also when it has just taken over the body of another one
        if ((point - trail[trail.Count - 1].at).sqrMagnitude > 0.0016f) { trail.Add((point, up)); if (trail.Count > 400) trail.RemoveRange(0, 150); }
        // each node is one link away from the one before it, on the way that the front has come
        place[0] = point; ups[0] = up; Vector3 last = point + up * High(0), a = point, n = up; int i = trail.Count - 1;
        for (int k = 1; k < Nodes; k++)
        {
            for (bool found = false; !found;)
            {
                bool end = i < 0; Vector3 b = end ? a + behind * Link : trail[i].at, m = end ? n : trail[i].up; int parts = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.04f)); Vector3 a0 = a, n0 = n;
                for (int s = 1; s <= parts; s++)
                {
                    a = Vector3.Lerp(a0, b, (float)s / parts); n = Vector3.Slerp(n0, m, (float)s / parts);
                    if ((a + n * High(k) - last).sqrMagnitude >= Link * Link) { found = true; break; }
                }
                if (!found) i--;
            }
            place[k] = a; ups[k] = n; last = a + n * High(k);
        }
        Move(dt, way, fresh, ear);
    }

    static Vector3 Ground(Vector3 p, ref Vector3 up)
    {
        if (!Physics.Raycast(p + up * 0.7f, -up, out var h, 1.7f, 1, QueryTriggerInteraction.Ignore)) return p;
        up = Vector3.Slerp(up, h.normal, 0.5f); return h.point;
    }

    // Takes over where the body and the feet of another one are, so that one can go on where the other stops.
    public void Copy(Legs o)
    {
        void All<T>(T[] from, T[] to) => System.Array.Copy(from, to, from.Length);
        All(o.down, down); All(o.from, from); All(o.to, to); All(o.face, face); All(o.fromFace, fromFace); All(o.toFace, toFace); All(o.lift, lift); All(o.beat, beat); All(o.took, took);
        All(o.place, place); All(o.before, before); All(o.speed, speed); All(o.floor, floor); All(o.ups, ups); for (int i = 0; i < Count; i++) stands[i] = false;
        phase = o.phase; begun = o.begun; trail.Clear();
    }

    void Move(float dt, Quaternion way, bool fresh, Vector3? ear)
    {
        float fast = 0; for (int k = 0; k < Nodes; k++)
        {
            if (fresh) speed[k] = Vector3.zero; else { Vector3 went = Vector3.ProjectOnPlane((place[k] - before[k]) / dt, ups[k]); speed[k] = Vector3.Lerp(speed[k], went, 1 - Mathf.Exp(-dt * 12)); }
            before[k] = place[k]; fast = Mathf.Max(fast, speed[k].magnitude);
        }
        begun = true; quiet -= dt; buzz -= dt;
        float often = fast / (0.55f + 0.1f * fast); phase += often * dt; // steps a second of each leg
        Shape(way);

        // standing still it cannot keep its feet still
        int restless = -1; if (!hold && fast < 0.1f && (fidget -= dt) <= 0) { fidget = 0.2f + 0.8f * (float)dice.NextDouble(); restless = dice.Next(Count); }
        for (int i = 0; i < Count; i++)
        {
            int row = i % Rows, n = row + 1; Vector3 u = ups[n], b = Vector3.ProjectOnPlane(back[n], u).normalized, right = Vector3.Cross(b, u) * -sides[i], home = right * aside[row] - b * ahead[row];
            float now = Mathf.Repeat(phase + row * Wave + (i < Rows ? 0 : 0.5f), 1); bool turn = now < beat[i] - 0.5f; beat[i] = now;
            if (fresh || Grown(i) < 1) { Find(place[n], home, u, out down[i], out face[i]); lift[i] = 1; stands[i] = false; }
            else if (lift[i] >= 1 && !hold)
            {
                Vector3 off = Vector3.ProjectOnPlane(down[i] - place[n] - home, u); float far = off.magnitude;
                // beside it and before and behind it nobody may be in the air when it moves without a rhythm
                bool alone = lift[(i + Rows) % Count] >= 1 && (row == 0 || lift[i - 1] >= 1) && (row == Rows - 1 || lift[i + 1] >= 1);
                if (turn && often > 0.25f || far > 0.62f && alone || far > 1.05f || alone && (i == restless || often <= 0.25f && far > 0.12f))
                {
                    took[i] = Mathf.Clamp(Air / Mathf.Max(often, 0.1f), 0.06f, 0.26f); Vector3 want = home + speed[n] * (took[i] + (often > 0.25f ? 0.5f * (1 - Air) / often : 0));
                    if (i == restless) want += Vector3.ProjectOnPlane(new Vector3((float)dice.NextDouble() - 0.5f, 0, (float)dice.NextDouble() - 0.5f) * 0.25f, u);
                    from[i] = down[i]; fromFace[i] = face[i]; Find(place[n], want, u, out to[i], out toFace[i]); lift[i] = 0;
                }
            }
            if (lift[i] < 1)
            {
                lift[i] += dt / took[i];
                if (lift[i] >= 1) { lift[i] = 1; down[i] = to[i]; face[i] = toFace[i]; Steps++; stands[i] = false; if (ear != null) Tread(down[i], face[i], ear.Value, fast); }
                else
                {
                    float k = lift[i], s = k * k * (3 - 2 * k); face[i] = Vector3.Slerp(fromFace[i], toFace[i], s).normalized;
                    down[i] = Vector3.Lerp(from[i], to[i], s) + (u * 0.7f + face[i] * 0.3f) * (Mathf.Sin(k * Mathf.PI) * (0.13f + 0.03f * Mathf.Min(fast, 3)));
                }
            }
            Bend(i, right, b, Grown(i));
        }
    }

    float Drop(float line) => 3.1f * G.Smooth(0.06f * line, 0.06f * line + 0.5f, sink);
    // how far the next node is along the ground; the rest of the link goes up or down
    float Flat(int k) { float up = high[k - 1] - high[k]; return Mathf.Sqrt(Link * Link - up * up) * Out(k); }

    // Lays the whole body down behind the hips, curled to the side if something is in the way there.
    void Lay(Quaternion way)
    {
        float best = 1e9f, curl = 0;
        foreach (float c in new[] { 0, 0.25f, -0.25f, 0.5f, -0.5f })
        {
            float bad = Mathf.Abs(c) * 0.1f; Vector3 p = place[0];
            for (int k = 1; k < Nodes; k++) { p += way * Quaternion.Euler(0, c * k * Mathf.Rad2Deg, 0) * Vector3.forward * Flat(k); if (Physics.CheckSphere(p + Vector3.up * high[k], 0.16f, 1, QueryTriggerInteraction.Ignore)) bad++; }
            if (bad < best - 0.001f) { best = bad; curl = c; }
        }
        for (int k = 1; k < Nodes; k++) { place[k] = place[k - 1] + way * Quaternion.Euler(0, curl * k * Mathf.Rad2Deg, 0) * Vector3.forward * Flat(k); floor[k] = Under(k); place[k].y = floor[k]; }
    }

    // Each node is pulled along by the one before it.
    void Follow(float dt, Quaternion way)
    {
        Vector3 last = way * Vector3.forward;
        for (int k = 1; k < Nodes; k++)
        {
            Vector3 d = place[k] - place[k - 1]; d.y = 0; d = Out(k) < 1 ? way * Vector3.forward : d.normalized; // it comes out straight
            // it bends, but it does not fold
            float most = k == 1 ? 100 : 38, angle = Vector3.SignedAngle(last, d, Vector3.up); if (Mathf.Abs(angle) > most) d = Quaternion.Euler(0, Mathf.Clamp(angle, -most, most), 0) * last;
            Vector3 p = place[k - 1] + d * Flat(k); p.y = floor[k] + high[k];
            if (World.Touch(G.U(p), 0.15f, out var n, out float depth)) { n = G.U(n); n.y = 0; p += n * Mathf.Min(depth, 2 * dt); }
            d = p - place[k - 1]; d.y = 0; d.Normalize(); place[k] = place[k - 1] + d * Flat(k); last = d;
            floor[k] = Mathf.Lerp(floor[k], Under(k), 1 - Mathf.Exp(-dt * 9)); place[k].y = floor[k];
        }
    }

    // How high the ground is under a node: no more than a step away from that of the node before it.
    float Under(int k)
    {
        Vector3 p = place[k]; p.y = floor[k - 1] + 0.75f;
        return Physics.Raycast(p, Vector3.down, out var h, 1.6f, 1, QueryTriggerInteraction.Ignore) ? h.point.y : floor[k - 1];
    }

    // Puts the bones of the body where they are seen. It winds a little from side to side and up and down while it runs.
    void Shape(Quaternion way)
    {
        float big = hips.localScale.y;
        for (int k = 0; k < Nodes; k++)
        {
            if (k == 0) { seen[0] = hips.TransformPoint(new Vector3(0, -0.05f, 0.03f)); continue; }
            Vector3 u = ups[k], along = Vector3.ProjectOnPlane(place[k] - place[k - 1], u).normalized; float a = (phase + k * Wave) * 2 * Mathf.PI, much = Mathf.Min(1, speed[k].magnitude) * Mathf.Min(1, k * 0.4f);
            seen[k] = place[k] + u * (High(k) + 0.018f * much * Mathf.Sin(a * 2)) + Vector3.Cross(u, along) * (0.045f * much * Mathf.Sin(a));
            // while it comes out it is as high as the hips are, and it is pulled under piece by piece
            if (grown < 1 || sink > 0) seen[k].y = Mathf.Lerp(seen[k - 1].y + Drop(k - 1), seen[k].y, Out(k)) - Drop(k);
        }
        for (int k = 0; k < Nodes; k++)
        {
            Vector3 b = seen[Mathf.Min(k + 1, Nodes - 1)] - seen[Mathf.Max(k - 1, 0)]; back[k] = b.sqrMagnitude < 1e-4f ? way * Vector3.forward : b.normalized; if (k == 0) back[k] = (back[k] - ups[0] * (0.9f * (1 - low))).normalized;
            float wide = big * Mathf.Lerp(0.3f, 1, Out(k)); nodes[k].SetPositionAndRotation(seen[k], Quaternion.LookRotation(back[k], ups[k])); nodes[k].localScale = Vector3.one * wide;
        }
    }

    // Where a foot can be put down. A wall in the way carries it too.
    static void Find(Vector3 mid, Vector3 want, Vector3 n, out Vector3 at, out Vector3 up)
    {
        Vector3 start = mid + n * 0.6f; float far = want.magnitude;
        if (Physics.Raycast(start, want / far, out var wall, far + 0.05f, 1, QueryTriggerInteraction.Ignore) && Mathf.Abs(Vector3.Dot(wall.normal, n)) < 0.6f) { at = wall.point + n * Mathf.Clamp(0.5f * (far - wall.distance) - 0.3f, -0.3f, 0.2f); up = wall.normal; return; }
        if (Physics.Raycast(start + want, -n, out var h, 1.4f, 1, QueryTriggerInteraction.Ignore)) { at = h.point; up = h.normal; return; }
        // round the edge of what it is on
        if (Physics.Raycast(mid + want - n * 0.25f, -want / far, out h, far, 1, QueryTriggerInteraction.Ignore)) { at = h.point; up = h.normal; return; }
        at = mid + want; up = n;
    }

    // What a foot sounds like depends on what it is put on. There are many of them, so not each is heard.
    void Tread(Vector3 at, Vector3 up, Vector3 ear, float fast)
    {
        float far = Vector3.Distance(at, ear);
        if (quiet > 0 || far > 22) return;
        quiet = 0.085f; Vector3 p = G.U(at);
        Sounds.Play(World.Surface(p, G.U(up)), p, 0.30f + 0.10f * Mathf.Min(fast, 4), 0.85f, 2.2f);
        if (far < 6 && buzz <= 0) { buzz = 0.12f; Buzz.Both(0.06f + 0.22f * (1 - far / 6), 0.03f); }
    }

    void Bend(int i, Vector3 outward, Vector3 b, float k)
    {
        int row = i % Rows, n = row + 1; Vector3 u = ups[n], a = nodes[n].TransformPoint(new Vector3(sides[i] * 0.10f, -0.01f, 0));
        if (k <= 0) { thigh[i].localScale = shin[i].localScale = foot[i].localScale = Vector3.zero; thigh[i].position = shin[i].position = foot[i].position = a; return; }
        float thin = 0.72f - 0.02f * row, reach = Mathf.Sqrt(High(n) * High(n) + aside[row] * aside[row]) * 1.36f * k, one = reach * 0.42f, two = reach * 0.58f;
        Vector3 sole = down[i] + face[i] * (Ankle * thin) + Vector3.down * Drop(n + 1.5f), c = Vector3.Lerp(a + outward * 0.15f + u * 0.25f, sole, k * k), line = c - a;
        float far = Mathf.Max(line.magnitude, 0.05f), pull = Mathf.Max(1, far / ((one + two) * 0.985f)); one *= pull; two *= pull; line /= far;
        float along = Mathf.Clamp((one * one + far * far - two * two) / (2 * far), -one, one);
        // the knees stand out above the body
        Vector3 pole = Vector3.ProjectOnPlane(u + outward * 0.35f, line).normalized, knee = a + line * along + pole * Mathf.Sqrt(Mathf.Max(0, one * one - along * along));
        float w = thin * Mathf.Min(1, 0.4f + k);
        Put(thigh[i], a, knee - a, thighRest[i], pole, w); Put(shin[i], knee, c - knee, shinRest[i], pole, w);
        Vector3 point = outward - b * (ahead[row] * 1.5f), toes = Vector3.ProjectOnPlane(point + u * (1 - Vector3.Dot(face[i], u)), face[i]); if (toes.sqrMagnitude < 0.01f) toes = Vector3.ProjectOnPlane(u, face[i]);
        bool up = lift[i] < 1; float tip = up ? Mathf.Sin(lift[i] * Mathf.PI) * 35 : 0;
        foot[i].SetPositionAndRotation(c, Quaternion.LookRotation(-toes.normalized, face[i]) * Quaternion.Euler(-tip, 0, 0)); foot[i].localScale = Vector3.one * w;
        if (!up && k >= 1 && sink <= 0) { if (stands[i]) Slid = Mathf.Max(Slid, Vector3.Distance(c, was[i])); stands[i] = true; was[i] = c; } else stands[i] = false;
    }

    // Lays a bone from its joint along a line, as long as the line is. The knees of the resting model bend towards -z.
    static void Put(Transform bone, Vector3 at, Vector3 line, Vector3 rest, Vector3 pole, float wide)
    {
        bone.SetPositionAndRotation(at, Quaternion.LookRotation(line, pole) * Quaternion.Inverse(Quaternion.LookRotation(rest, Vector3.back)));
        bone.localScale = new Vector3(wide, line.magnitude / rest.magnitude, wide);
    }
}
