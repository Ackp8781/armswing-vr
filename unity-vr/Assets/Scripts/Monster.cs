using UnityEngine;

// The thing on the loading screen. It breathes, its jaw dangles and its head jerks after you.
// In the playground it is the hunter, see Bells.cs.
public class Monster : MonoBehaviour
{
    public Transform hips, spine, chest, neck, head, jaw;
    public Transform[] upper, fore, hand, fingers; // left, right
    public Renderer skin;
    public Legs legs;                              // only the hunter has them; the loading screen shows nothing that far down
    public Transform[] halos;                      // the shine of its eyes, only seen from far away, and only on the loading screen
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
        public bool stands;                        // it stays where it was put, and eyes does not count
        public bool free;                          // its root was already turned the way it should be; frame then says how it stands, which a climbing body does not do upright
        public Quaternion frame = Quaternion.identity;
        public static readonly Vector3 Hang = new Vector3(1, -0.45f, -0.25f); public Vector3 elbows = Hang; // where the elbows go: to the side, up, forward
    }
    [System.NonSerialized] public Vector4 gulp, throat; // it is drawn into a hole, see Nest.cs: where that is in Unity's coordinates and how much of it happens; which way in, and how narrow it gets
    [System.NonSerialized] public Strings strings; // has to be there before the first step

    static readonly int Over = Shader.PropertyToID("_Over"), Sink = Shader.PropertyToID("_Sink"), Sky = Shader.PropertyToID("_Sky");
    static readonly int GulpId = Shader.PropertyToID("_Gulp"), ThroatId = Shader.PropertyToID("_Throat");
    MaterialPropertyBlock block;
    Vector3 jawRest, chestRest;
    Vector2 aim, look;                             // left-right and down, in radians
    float near, nextLook, tilt, swing, swingSpeed;
    bool begun; Transform rings;

    // The eyes of the hunter do not shine by themselves: only the light of the playground and your torch fall on them.
    MaterialPropertyBlock dull; public static readonly Color Dim = new Color(0.30f, 0.28f, 0.25f); static MaterialPropertyBlock Dull() { var b = new MaterialPropertyBlock(); b.SetFloat("_Glow", 0); b.SetColor("_Color", Dim); return b; }

    // A slow random value from -1 to 1. Every line has its own rhythm.
    static float Drift(float t, float line) => Mathf.Clamp(Mathf.PerlinNoise(t, line * 7.31f) * 2 - 1, -1, 1);

    // light: how bright its lamp is now, 0 to 1.
    public void Step(float dt, float t, Vector3 player, float light)
    {
        if (!begun) { begun = true; block = new MaterialPropertyBlock(); jawRest = jaw.localPosition; chestRest = chest.localPosition; }
        Vector3 to = player - G.U(head.position); if (strings.free) { to = Quaternion.Inverse(strings.frame) * to; yaw = 0; }
        float flat = new Vector2(to.x, to.z).magnitude, way = Mathf.Atan2(to.x, to.z);
        var s = strings;
        if (!s.free) G.Place(transform, G.U(transform.position), G.Turn(G.Up, yaw));
        Vector3 feet = player - G.U(transform.position);
        float away = new Vector2(feet.x, feet.z).magnitude;
        near = s.bend;
        bool eaten = gulp.w > 0 && Vector3.Dot(head.position - (Vector3)gulp, throat) > -0.3f; if (s.free) { if (rings == null) rings = head.Find("Rings"); if (rings != null) { rings.localScale = eaten ? Vector3.zero : Vector3.one; dull ??= Dull(); rings.GetComponent<Renderer>().SetPropertyBlock(dull); } }
        foreach (var h in halos) h.localScale = new Vector3(1, 1, 0) * (s.free ? 0 : 0.03f + 0.17f * G.Smooth(5, 16, away)) + Vector3.forward;

        // the head stays still, then jumps to where you are now
        var want = new Vector2(Mathf.Clamp(G.Wrap(way - yaw), -1.25f, 1.25f), Mathf.Clamp(Mathf.Atan2(-to.y, Mathf.Max(flat, 0.3f)), -0.6f, 0.95f));
        if (t > nextLook || t < nextLook - 5 || Vector2.Distance(want, aim) > 0.14f)
        {
            aim = want; nextLook = t + 1.4f + Drift(t, 1);
            tilt = Drift(t * 0.9f, 2) * 0.75f; tilt = Mathf.Abs(tilt) > 0.25f ? tilt : 0;
        }
        if (s.still) tilt = 0;
        float nod = s.nod, gape = s.gape;
        Vector2 before = look;
        look = Vector2.Lerp(look, aim, 1 - Mathf.Exp(-dt * 14));

        // breathing, and bending down to somebody who is close
        float breath = Mathf.Sin(t * 1.25f), lean = near * 1.05f, shake = near * Mathf.Sin(t * 23) * 0.010f;
        var body = s.free ? s.frame : G.Turn(G.Up, yaw);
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
        if (!s.stands) transform.position += G.U(s.eyes) - (halos[0].position + halos[1].position) / 2;
        for (int i = 0; i < 2 && s.reach > 0; i++) Reach(i, i == 0 ? 1 : -1, body);
        block.SetFloat(Sky, s.sky * light); block.SetVector(Sink, new Vector4(s.dark, s.dark + s.gloom, 0, 0));
        light *= s.power;
        Vector3 u = G.U(lamp);
        block.SetVector(Over, new Vector4(u.x, u.y, u.z, light));
        block.SetVector(GulpId, gulp); block.SetVector(ThroatId, throat);
        skin.SetPropertyBlock(block); if (legs != null) legs.skin.SetPropertyBlock(block);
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
        Vector3 aside = Vector3.ProjectOnPlane(body * new Vector3(side * s.elbows.x, s.elbows.y, s.elbows.z), way).normalized;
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
