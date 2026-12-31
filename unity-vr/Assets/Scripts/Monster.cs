using UnityEngine;

// The thing under the dying lamp. It never leaves its place. It breathes, its jaw dangles and its head jerks after you.
// It only turns round while its lamp is out, so each time the light comes back it faces you. Come close and it bends down to you.
// By day its lamp is off, and it stands still and only looks.
// Nothing is sent to other players: everybody sees it look at them.
public class Monster : MonoBehaviour
{
    public Transform hips, spine, chest, neck, head, jaw;
    public Transform[] upper, fore, hand, fingers; // left, right
    public Renderer skin;
    public Transform[] halos;                      // the shine of its eyes, only seen from far away
    public Vector3 lamp;                           // the lamp above it, in map coordinates
    public float yaw;                              // which way the body faces; 0 is +z on the map

    // The loading screen holds it like a puppet. All places and directions are in map coordinates.
    public class Strings
    {
        public Vector3 eyes;                       // the middle between its eyes is exactly here
        public float bend = 1, nod, gape;          // how far it bends down, how far its head is thrown forward (radians), how far its mouth is torn open
        public float power = 1, sky = 1, dark = -1000, gloom = 0.4f; // how strong its lamp is; how much light there is besides, which fails together with the lamp; everything below this height is black, and this far above it all is to be seen
        public float reach;                        // how much its palms lie where they should, 0 to 1
        public readonly Vector3[] palms = new Vector3[2], fingers = new Vector3[2]; // left, right: where the palms are, and which way the fingers point
        public Vector3 facing;                     // which way the palms face
        public float claw;                         // how far the fingers are bent, in radians
        public bool still;                         // the head is not tilted
    }
    [System.NonSerialized] public Strings strings;

    static readonly int Over = Shader.PropertyToID("_Over"), Sink = Shader.PropertyToID("_Sink"), Sky = Shader.PropertyToID("_Sky");
    MaterialPropertyBlock block;
    Vector3 jawRest, chestRest;
    Vector2 aim, look;                             // left-right and down, in radians
    float near, nextLook, tilt, swing, swingSpeed;
    float crack = 9, beat; bool lamplit = true, roused; // sound: seconds since its neck cracked and since the last heartbeat
    bool begun;

    // A slow random value from -1 to 1. Every line has its own rhythm.
    static float Drift(float t, float line) => Mathf.Clamp(Mathf.PerlinNoise(t, line * 7.31f) * 2 - 1, -1, 1);

    // light: how bright its lamp is now, 0 to 1.
    public void Step(float dt, float t, Vector3 player, float light, float day = 0)
    {
        if (!begun) { begun = true; block = new MaterialPropertyBlock(); jawRest = jaw.localPosition; chestRest = chest.localPosition; }
        Vector3 to = player - G.U(head.position);
        float flat = new Vector2(to.x, to.z).magnitude, way = Mathf.Atan2(to.x, to.z);
        var s = strings;
        if (light < 0.05f && day < 0.5f && s == null) yaw = G.LerpAngle(yaw, way, Mathf.Min(1, dt * 9));
        G.Place(transform, G.U(transform.position), G.Turn(G.Up, yaw));
        Vector3 feet = player - G.U(transform.position);
        float away = new Vector2(feet.x, feet.z).magnitude;
        near = s != null ? s.bend : Mathf.MoveTowards(near, G.Smooth(5.5f, 2.6f, away), dt * 0.7f);
        foreach (var h in halos) h.localScale = new Vector3(1, 1, 0) * (0.03f + 0.17f * G.Smooth(5, 16, away)) + Vector3.forward;

        // the head stays still, then jumps to where you are now
        var want = new Vector2(Mathf.Clamp(G.Wrap(way - yaw), -1.25f, 1.25f), Mathf.Clamp(Mathf.Atan2(-to.y, Mathf.Max(flat, 0.3f)), -0.6f, 0.95f));
        if (t > nextLook || t < nextLook - 5 || Vector2.Distance(want, aim) > 0.14f)
        {
            if (s == null && Vector2.Distance(want, aim) > 0.1f && crack > 1.1f && away < 14) { crack = 0; Sounds.Play("neck", G.U(head.position), 0.45f, 1.1f, 1.2f); }
            aim = want; nextLook = t + 1.4f + Drift(t, 1);
            tilt = Drift(t * 0.9f, 2) * 0.75f; tilt = Mathf.Abs(tilt) > 0.25f ? tilt : 0;
        }
        if (s != null && s.still) tilt = 0;
        if (s == null) Voice(dt, away, Mathf.Max(light, day));
        float nod = s != null ? s.nod : 0, gape = s != null ? s.gape : 0;
        Vector2 before = look;
        look = Vector2.Lerp(look, aim, 1 - Mathf.Exp(-dt * 14));

        // breathing, and bending down to somebody who is close
        float breath = Mathf.Sin(t * 1.25f), lean = near * 1.05f, shake = near * Mathf.Sin(t * 23) * 0.010f;
        var body = G.Turn(G.Up, yaw);
        hips.localRotation = G.U(G.Turn(G.Back, Drift(t * 0.2f, 3) * 0.03f));
        spine.localRotation = G.U(G.Turn(G.Right, lean * 0.45f - breath * 0.012f));
        chest.localRotation = G.U(G.Turn(G.Right, lean * 0.55f + breath * 0.028f) * G.Turn(G.Up, look.x * 0.22f));
        chest.localPosition = chestRest + new Vector3(0, breath * 0.008f, 0);
        var face = body * G.Turn(G.Up, look.x) * G.Turn(G.Right, look.y + shake + nod) * G.Turn(G.Back, G.Smooth(0, 1, Mathf.Abs(tilt)) * Mathf.Sign(tilt) + shake);
        neck.rotation = G.U(Quaternion.Slerp(G.U(chest.rotation), face, 0.45f));
        head.rotation = G.U(face);

        // the jaw hangs straight down on its strings of skin and swings after every jerk
        swingSpeed += (-swing * 60 - swingSpeed * 3.2f) * Mathf.Min(dt, 0.03f) - (look.x - before.x) * 3.5f;
        swing = Mathf.Clamp(swing + swingSpeed * Mathf.Min(dt, 0.03f), -0.35f, 0.35f);
        jaw.rotation = G.U(body * G.Turn(G.Up, look.x) * G.Turn(G.Right, look.y * 0.35f - 0.05f - 0.04f * breath + shake + nod * 0.6f + gape * 0.10f) * G.Turn(G.Back, swing + tilt * 0.35f));
        jaw.localPosition = jawRest + new Vector3(0, Mathf.Lerp(0.085f + 0.05f * Mathf.Sin(t * 0.83f), -0.03f + shake, near) - gape * 0.07f, 0);

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1, sway = Drift(t * 0.33f, 5 + i), twitch = Mathf.Pow(Mathf.Abs(Drift(t * 1.9f, 8 + i)), 4) * 2.2f;
            upper[i].localRotation = G.U(G.Turn(G.Right, -near * 1.45f - 0.05f * sway) * G.Turn(G.Back, side * (0.03f + 0.02f * breath + near * 0.34f)));
            fore[i].localRotation = G.U(G.Turn(G.Right, -near * 0.66f - 0.10f - 0.06f * sway - 0.12f * twitch) * G.Turn(G.Back, -side * near * 0.42f));
            hand[i].localRotation = G.U(G.Turn(G.Right, near * 0.85f + 0.08f + 0.10f * sway) * G.Turn(G.Back, side * near * 0.12f));
            fingers[i].localRotation = G.U(G.Turn(G.Right, -0.10f - 0.5f * twitch - near * (0.12f + 0.10f * Mathf.Sin(t * 2.1f + i))));
        }
        if (s != null)
        {
            transform.position += G.U(s.eyes) - (halos[0].position + halos[1].position) / 2;
            for (int i = 0; i < 2 && s.reach > 0; i++) Reach(i, i == 0 ? 1 : -1, body);
            block.SetFloat(Sky, s.sky * light); block.SetVector(Sink, new Vector4(s.dark, s.dark + s.gloom, 0, 0));
            light *= s.power;
        }
        Vector3 u = G.U(lamp);
        block.SetVector(Over, new Vector4(u.x, u.y, u.z, light));
        skin.SetPropertyBlock(block);
    }

    // It breathes, growls when its lamp goes out, and close to it you feel your own heart.
    void Voice(float dt, float away, float light)
    {
        Vector3 mouth = G.U(head.position);
        crack += dt;
        Sounds.Hold("monster", "breath", mouth, away > 25 ? 0 : 0.55f + 0.45f * near, 0.85f, 1.4f);
        if (lamplit && light < 0.05f && away < 25) { Sounds.Play("growl", mouth, 0.8f, 0.75f, 2); if (away < 9) Buzz.Both(0.35f, 0.25f); }
        lamplit = light >= 0.05f;
        if (!roused && near > 0.45f) { roused = true; Sounds.Play("snarl", mouth, 0.9f, 0.8f, 2); Buzz.Both(0.7f, 0.35f); }
        if (near < 0.05f) roused = false;
        float fright = G.Smooth(8, 2.5f, away);
        if (fright <= 0 || (beat += dt) < Mathf.Lerp(1.25f, 0.72f, fright)) return;
        beat = 0; Sounds.Play("heart", null, 0.25f + 0.65f * fright); Buzz.Both(0.10f + 0.35f * fright, 0.07f);
    }

    // Bends an arm so that the palm lies where it should. The elbow goes out to the side.
    void Reach(int i, float side, Quaternion body)
    {
        var s = strings;
        // at rest the palm faces the leg and the fingers point down; the palm is not where the wrist is
        var turn = Quaternion.LookRotation(s.facing, s.fingers[i]) * Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-side, 0, 0), Vector3.down));
        Vector3 wrist = s.palms[i] - turn * new Vector3(-0.035f * side, -0.15f, 0.065f), from = G.U(upper[i].position), way = wrist - from;
        float a = fore[i].localPosition.magnitude, b = hand[i].localPosition.magnitude, far = Mathf.Clamp(way.magnitude, 0.2f, a + b - 0.01f), along = (a * a + far * far - b * b) / (2 * far);
        way.Normalize();
        Vector3 aside = Vector3.ProjectOnPlane(body * new Vector3(side, -0.45f, -0.25f), way).normalized;
        Aim(upper[i], fore[i], from + way * along + aside * Mathf.Sqrt(Mathf.Max(0, a * a - along * along)), s.reach);
        Aim(fore[i], hand[i], wrist, s.reach);
        hand[i].rotation = Quaternion.Slerp(hand[i].rotation, G.U(turn), s.reach);
        fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, G.U(G.Turn(G.Back, -side * s.claw)), s.reach);
    }

    // Turns a bone so that the next joint points at a place.
    static void Aim(Transform bone, Transform next, Vector3 at, float k)
    {
        var turn = Quaternion.FromToRotation(next.position - bone.position, G.U(at) - bone.position);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, k) * bone.rotation;
    }
}
