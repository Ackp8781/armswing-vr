using UnityEngine;

// How the hunter moves its whole body: upright when it stands, and low and stretched forward when it runs or climbs, pulling itself along with its hands.
// Bells.cs says where it is and what it stands on, and Nest.cs how it gets into somebody. Here all of that becomes a pose. Everything is in map coordinates.
public class Crawl
{
    public const float HipsLow = 0.92f;            // how high its hips are above the ground when it runs
    readonly Monster beast; readonly Transform root; readonly Vector3 hips; // hips: seen from the root, in Unity's coordinates
    Vector3 at, up = Vector3.up, way = G.Forward, going; float low, walked; bool begun;
    readonly Vector3[] palm = new Vector3[2], from = new Vector3[2], to = new Vector3[2]; readonly float[] lift = { 1, 1 };

    public Vector3 At => at;
    public Quaternion Frame => Quaternion.LookRotation(way, up);
    public float Low => low;
    public float Fast => going.magnitude;

    // ---- what Nest.cs wants, or nothing
    public float? pitch;                           // how far the body is tilted forward, in radians
    public float grip;                             // how much its palms are where they should be, 0 to 1
    public readonly Vector3[] palms = new Vector3[2]; public Vector3 facing, fingers; public float claw = 0.5f, gape = -1;

    public Crawl(Monster beast)
    {
        this.beast = beast; root = beast.transform; hips = beast.hips.localPosition; beast.strings ??= new Monster.Strings(); beast.strings.stands = true; beast.strings.bend = 0; beast.strings.free = true;
    }

    public void Forget() { begun = false; pitch = null; grip = 0; gape = -1; }

    // place: on the surface under its hips, n points out of that, ahead: which way it looks. wantLow: 1 when it runs. sharp: exactly there, without gliding.
    public void Step(float dt, float t, Vector3 place, Vector3 n, Vector3 ahead, float wantLow, Vector3 eye, float light, bool sharp = false)
    {
        bool fresh = !begun || (place - at).sqrMagnitude > 9; Vector3 was = at;
        if (fresh) { begun = true; at = was = place; up = n; way = ahead; low = wantLow; going = Vector3.zero; beast.legs.Forget(); lift[0] = lift[1] = 1; }
        else { at = sharp ? place : Vector3.Lerp(at, place, 1 - Mathf.Exp(-dt * 16)); up = Vector3.Slerp(up, n, 1 - Mathf.Exp(-dt * 11)).normalized; way = Vector3.Slerp(way, ahead, 1 - Mathf.Exp(-dt * 11)); }
        way = Vector3.ProjectOnPlane(way, up); if (way.sqrMagnitude < 1e-4f) way = Vector3.ProjectOnPlane(ahead + new Vector3(0.01f, 0.02f, 0.03f), up); way.Normalize();
        low = Mathf.MoveTowards(low, wantLow, dt * 3.2f); if (dt > 0) going = Vector3.Lerp(going, (at - was) / dt, 1 - Mathf.Exp(-dt * 10)); walked += (at - was).magnitude;
        float soft = low * low * (3 - 2 * low), lean = pitch ?? 1.18f * soft, tall = Mathf.Lerp(1.4f, HipsLow, soft) + 0.03f * Mathf.Sin(walked * 5.2f) * Mathf.Min(1, going.magnitude);
        Quaternion frame = Frame, turn = frame * G.Turn(G.Right, lean) * G.Turn(G.Up, 0.10f * soft * Mathf.Sin(walked * 2.6f)); Quaternion u = G.U(turn);
        root.SetPositionAndRotation(G.U(at + up * tall) - u * hips, u);

        var s = beast.strings; s.frame = frame; float far = Vector3.Distance(at + up, eye); s.bend = G.Smooth(5, 1.2f, far) * 0.75f * (1 - soft); s.gape = gape >= 0 ? gape : G.Smooth(6, 1.5f, far); s.nod = 0.15f;
        Hands(dt, frame, soft); beast.Step(Mathf.Min(dt, 0.05f), t, eye, light);
        beast.legs.Climb(dt, G.U(at), G.U(up), G.U(-way), soft, G.U(eye));
    }

    // Its hands take hold of the surface ahead one after the other, and it pulls itself past them.
    void Hands(float dt, Quaternion frame, float soft)
    {
        var s = beast.strings; float fast = going.magnitude;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1; Vector3 under = at + way * 0.85f + frame * new Vector3(side * 0.34f, 0, 0);
            if (soft < 0.15f) { lift[i] = 1; palm[i] = Hold(under + way * 0.25f); continue; }
            Vector3 off = palm[i] - under; float behind = -Vector3.Dot(off, way);
            if (lift[i] >= 1 && (behind > 0.22f && lift[1 - i] > 0.45f || off.sqrMagnitude > 0.75f)) { from[i] = palm[i]; lift[i] = 0; }
            if (lift[i] < 1)
            {
                lift[i] = Mathf.Min(1, lift[i] + dt / Mathf.Clamp(0.55f / Mathf.Max(fast, 1), 0.07f, 0.22f)); to[i] = Hold(under + way * (0.30f + 0.05f * Mathf.Min(fast, 7)));
                float k = lift[i]; palm[i] = Vector3.Lerp(from[i], to[i], k * k * (3 - 2 * k)) + up * (0.22f * Mathf.Sin(k * Mathf.PI));
            }
            s.palms[i] = Vector3.Lerp(palm[i] + up * 0.04f, palms[i], grip); s.fingers[i] = Vector3.Slerp(way, fingers, grip);
        }
        s.reach = Mathf.Max(grip, soft); s.facing = Vector3.Slerp(-up, facing == Vector3.zero ? -up : facing, grip).normalized; s.claw = Mathf.Lerp(0.25f, claw, grip); s.elbows = Vector3.Lerp(Monster.Strings.Hang, new Vector3(1, 0.75f, -0.1f), soft);
    }

    Vector3 Hold(Vector3 want) => Physics.Raycast(G.U(want + up * 0.8f), G.U(-up), out var h, 1.9f, 1, QueryTriggerInteraction.Ignore) ? G.U(h.point) : want;
}
