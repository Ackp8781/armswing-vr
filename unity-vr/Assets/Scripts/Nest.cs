using System.Collections.Generic;
using UnityEngine;

// Where the hunter goes when it has had enough: it catches somebody, tears the face open and crawls through the mouth into the body, all twelve legs of it.
// There it stays for a minute or more and can be seen moving under the skin. Then it breaks out again, and that is the shapeshifter scene (Burst.cs).
// The host decides who and when; every headset shows it on the body it knows. Nothing in here tells the player anything in words.
public class Nest : MonoBehaviour
{
    public enum Stage : byte { None, Enters, Inside, Stirs }
    // Seconds of the way in: its hands are on the face; the face tears; it is open; the head goes in; the tail is in; the face has fallen shut.
    public const float Grips = 0.8f, Tears = 1.4f, Open = 2.7f, Dives = 2.9f, Gone = 6.4f, Long = 7.2f;
    public const float Stirring = 2.5f, GivesUp = 25; // it gets wild before it comes out; the host waits no longer than this for that
    public float shortest = 60, longest = 150;     // seconds it stays inside
    static readonly Vector3 Mouth = new Vector3(0, 0.125f, 0.134f); // on the face, seen from the neck

    public Transform maw; public Transform[] flaps; // the hole in the face, and the pieces of the face round it; they lie at the neck like the head itself

    public Stage Now { get; private set; }
    public byte Who { get; private set; }
    public float Age { get; private set; }         // seconds since this stage began
    public bool Busy => Now != Stage.None;
    public bool Mine => Busy && Who == net.MyNumber;
    public bool Holds => Now == Stage.Enters && Who == net.MyNumber; // you cannot get away
    public bool Shows => Now == Stage.Enters && Age < Gone; // it is still to be seen outside
    public float Opened { get; private set; }      // how far the face is open, for the checks
    public int Lumps { get; private set; } public Vector4 Lump(int i) => lumps[i];

    Net net; Locomotion loco; Mimic mimic; Others others; Ape own; Bells bells; Burst burst; Grasp grasp; Blood blood; Camcorder film; System.Random dice;
    byte seed; float leaveAt, tellIn, deaf, ran, soundIn, buzzIn, beatIn, dripIn; bool begun; Vector3 side, mouth; Quaternion view = Quaternion.identity; Ape worn; int cue;
    readonly Vector4[] lumps = new Vector4[4]; MaterialPropertyBlock block;
    static readonly int LumpId = Shader.PropertyToID("_Lump"), LumpsId = Shader.PropertyToID("_Lumps");

    bool Rules => !net.Running || net.Hosting;
    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

    public void Begin(Net net, Locomotion loco, Mimic mimic, Others others, Ape own, Bells bells, Burst burst, Grasp grasp, Blood blood, Camcorder film, int seed)
    {
        this.net = net; this.loco = loco; this.mimic = mimic; this.others = others; this.own = own; this.bells = bells; this.burst = burst; this.grasp = grasp; this.blood = blood; this.film = film; dice = new System.Random(seed);
        block = new MaterialPropertyBlock(); maw.gameObject.SetActive(false);
        net.NestIs += (stage, who, age, s) => { if (!Rules && deaf <= 0) Learn((Stage)stage, who, age, s); };
        net.Turned += (who, at, yaw) => { if (Busy && who == Who) Out(at, yaw); };
    }

    // ---------------------------------------------------------------- who and when

    // On the deciding headset: it goes into this player now. False when it cannot.
    public bool Take(byte number)
    {
        if (!Rules || Busy || burst.Busy && burst.Now < Burst.Gone || (number == net.MyNumber ? mimic.Now != Mimic.State.You : net.Marked(number))) return false;
        Set(Stage.Enters, number, 0, (byte)dice.Next(256)); tellIn = 0; net.Mark(number); return true;
    }

    void Set(Stage stage, byte who, float age, byte s)
    {
        if (who != Who || stage == Stage.Enters) { Clean(); ran = 0; }
        if (stage == Stage.Enters) { begun = false; cue = 0; }
        if (stage == Stage.Inside) { ran = Mathf.Max(ran, Long - Dives + age); if (Now == Stage.None) cue = 99; }
        Now = stage; Who = who; Age = age; seed = s; mimic.nested = Mine; Plan();
    }

    void Learn(Stage stage, byte who, float age, byte s)
    {
        if (stage == Stage.None) { if (Busy) End(); return; }
        if (stage != Now || who != Who) Set(stage, who, age, s); else if (Mathf.Abs(age - Age) > 0.5f) Age = age;
    }

    // It is not in anybody any more.
    public void End() { if (Rules && Busy && Who != net.MyNumber) net.Unmark(Who); Clean(); Now = Stage.None; mimic.nested = false; begun = false; tellIn = 0; grasp.Hurt(0, 0); }

    void Clean()
    {
        maw.gameObject.SetActive(false); Lumps = 0; if (worn != null) Skin(worn); worn = null; Opened = 0;
    }

    // It has broken out of the body, which lies here now.
    void Out(Vector3 at, float yaw)
    {
        byte who = Who; End(); deaf = 4; at.y = World.FloorUnder(at + new Vector3(0, 0.6f, 0)); burst.leaves = true;
        if (who != net.MyNumber && net.peers.TryGetValue(who, out var p)) others.Hide(p, Mimic.Black);
        if (Rules) bells.Emerge(at, yaw, Burst.Stands, who);
    }

    bool Below => Tunnels.In(Who == net.MyNumber ? loco.Head : net.peers.TryGetValue(Who, out var p) && p.Read(net.Clock, out var s) ? s.neck.p : Vector3.zero);
    Ape Body => Who == net.MyNumber ? own : net.peers.TryGetValue(Who, out var p) ? others.Find(p) : null;

    // headTurn: how you hold your head. ready: nothing else is going on that it would have to wait for.
    public void Step(float dt, float t, Quaternion headTurn, bool ready)
    {
        deaf -= dt; view = loco.turn * headTurn; if (!Busy) { Tell(dt); return; }
        Age += dt; var body = Body;
        if (Rules)
        {
            if (Who != net.MyNumber && !net.peers.ContainsKey(Who) || Below) { // or they went down into the tunnels, where it does not follow
                End(); bells.Return(6); return; }
            if (Now == Stage.Enters && Age >= Long) { Set(Stage.Inside, Who, 0, seed); leaveAt = Between(shortest, longest); tellIn = 0; }
            else if (Now == Stage.Inside && Age >= leaveAt && ready && bells.Rest <= 0) { Set(Stage.Stirs, Who, 0, seed); tellIn = 0; }
            else if (Now == Stage.Stirs && Age > GivesUp) { End(); bells.Return(3); return; }
        }
        else if (Now == Stage.Enters && Age >= Long) Set(Stage.Inside, Who, Age - Long, seed);
        Tell(dt);
        if (Now == Stage.Stirs && Mine && Age >= Stirring && ready && !Below)
        {
            Vector3 to = view * G.Forward; float near = 12; foreach (var p in net.peers.Values) if (p.Read(net.Clock, out var s) && Vector3.Distance(s.neck.p, loco.Head) < near) { near = Vector3.Distance(s.neck.p, loco.Head); to = s.neck.p - loco.Head; }
            if (mimic.BreakOpen(Mathf.Atan2(to.x, to.z), Age > 12, out var at, out float yaw)) { Out(at, yaw); return; }
        }
        if (body == null || !body.gameObject.activeInHierarchy) return;
        if (Now == Stage.Enters) Enter(dt, t, body);
        ran += Now == Stage.Enters ? Age > Dives ? dt : 0 : Now == Stage.Stirs ? dt * 3.2f : dt;
        Face(body); Under(dt, t, body);
    }

    void Tell(float dt)
    {
        if (!net.Hosting || (tellIn -= dt) > 0) return;
        tellIn = 2; net.SendNest((byte)Now, Who, Age, seed);
    }

    // ---------------------------------------------------------------- the way in

    Vector3 MouthOf(Ape body) => body == own ? loco.Head + new Vector3(0, -0.115f, 0) + side * 0.06f : G.U(body.head.TransformPoint(G.U(Mouth)));
    static float Once(float from, float to, float x) => G.Smooth(from, to, x);

    void Enter(float dt, float t, Ape body)
    {
        Vector3 head = body == own ? loco.Head : G.U(body.head.position);
        if (!begun)
        {
            // it goes where the face is, if there is room
            begun = true; Vector3 look = body == own ? view * G.Forward : G.U(body.head.forward * -1); look.y = 0; if (look.sqrMagnitude < 0.01f) look = bells.Where - head; look.y = 0; look.Normalize(); side = look;
            for (int i = 0; i < 12; i++) { Vector3 d = G.Turn(G.Up, (i + 1) / 2 * 0.52f * (i % 2 == 1 ? 1 : -1)) * look; Vector3 p = head + d * 1.3f; p.y = Mathf.Max(head.y, World.FloorUnder(head) + 0.9f); if (World.Clear(p, 0.35f) && !World.Sweep(head + d * 0.3f, p, 0.1f, out _)) { side = d; break; } }
            mouth = MouthOf(body);
        }
        mouth = Vector3.Lerp(mouth, MouthOf(body), 1 - Mathf.Exp(-dt * 16));
        Vector3 hips = mouth + side * 1.42f; float ground = World.FloorUnder(new Vector3(hips.x, mouth.y + 0.5f, hips.z)); hips.y = Mathf.Max(ground, mouth.y - 1.2f) + Crawl.HipsLow;
        Vector3 line = mouth - hips; float far = line.magnitude; line /= far;
        float k = Mathf.Clamp01((Age - Dives) / (Gone - Dives)), gone = (far + Legs.Link * (Legs.Nodes - 1) + 0.4f) * (0.3f * k + 0.7f * k * k);
        float jerk = Age > Tears && Age < Open ? Mathf.Pow(Mathf.Abs(Mathf.Sin((Age - Tears) * 7.25f)), 3) * 0.07f : 0; // three pulls
        hips += line * gone + side * jerk;
        // the face opens with each pull, and falls shut behind it
        float open = Mathf.Max(0.34f * Once(Tears, Tears + 0.3f, Age) + 0.33f * Once(Tears + 0.45f, Tears + 0.75f, Age) + 0.33f * Once(Tears + 0.9f, Open, Age), 0); Opened = Mathf.Lerp(open * (1 + 0.25f * Once(Dives, Dives + 0.8f, Age)), 0.13f, Once(Gone - 0.15f, Long - 0.25f, Age));
        if (Shows)
        {
            var c = bells.crawl; c.pitch = Mathf.Acos(Mathf.Clamp(line.y, -1, 1)) - 0.10f * (1 - Once(Dives, Dives + 0.4f, Age)); c.gape = Once(0.2f, 1, Age); c.grip = Once(0.25f, Grips, Age) * (1 - Once(Dives + 0.5f, Dives + 1.2f, Age)); c.facing = -side; c.fingers = Vector3.up; c.claw = 0.55f;
            Vector3 right = Vector3.Cross(Vector3.up, side); float wide = 0.10f + 0.13f * open + jerk * 0.5f;
            for (int i = 0; i < 2; i++) c.palms[i] = mouth + right * (i == 0 ? -wide : wide) + side * (0.055f + 0.05f * open);
            var beast = bells.beast; Vector3 m = G.U(mouth), d = G.U(line); beast.gulp = new Vector4(m.x, m.y, m.z, Once(Dives - 0.1f, Dives + 0.35f, Age)); beast.throat = new Vector4(d.x, d.y, d.z, 0.15f);
            beast.lamp = bells.Lamp(hips); c.Step(dt, t, hips - new Vector3(0, Crawl.HipsLow, 0), Vector3.up, -side, 1, mouth, Mood.LampPower(t), Age > Grips);
        }
        Feelings(dt, body == own, Vector3.Distance(mouth, loco.Head));
    }

    static readonly (float when, string name, float loud, float pitch)[] Noise =
    {
        (0.02f, "growl", 1, 0.8f), (0.55f, "breath", 1, 0.6f), (0.8f, "soft", 1, 0.8f), (Tears + 0.05f, "rip", 1, 1), (Tears + 0.12f, "scream", 0.9f, 1.15f), (Tears + 0.5f, "rip", 1, 0.9f), (Tears + 0.55f, "splat", 1, 1), (Tears + 0.95f, "rip", 1, 0.8f), (Tears + 1, "snap", 1, 0.85f), (Open, "splat", 1, 0.8f),
        (Dives + 0.15f, "wet", 1, 0.8f), (Dives + 0.55f, "slime", 1, 0.8f), (Dives + 0.95f, "neck", 1, 0.7f), (Dives + 1.25f, "slime", 1, 0.7f), (Dives + 1.6f, "snap", 0.9f, 0.9f), (Dives + 1.95f, "wet", 1, 0.9f), (Dives + 2.3f, "slime", 1, 0.9f), (Dives + 2.65f, "neck", 0.9f, 0.9f), (Dives + 2.95f, "wet", 1, 1.1f), (Gone - 0.1f, "splat", 1, 1.1f), (Gone + 0.35f, "slime", 0.8f, 0.6f),
    };

    void Feelings(float dt, bool mine, float far)
    {
        for (; cue < Noise.Length && Noise[cue].when <= Age; cue++)
        {
            var n = Noise[cue]; if (Age - n.when > 0.5f) continue; Sounds.Play(n.name, mine ? null : mouth, n.loud, n.pitch, 2.5f);
            if (n.name is "rip" or "splat") { Vector3 up = new Vector3(0, 1.2f, 0); blood.Spray(mouth, side * 1.6f + up, 1.1f, 46, 0.009f, 9, 0.15f); blood.Mist(mouth, side * 0.8f + up * 0.4f, 12, 0.05f); if (mine) { film.Tear(1); Buzz.Both(1, 0.3f); } }
            else if (mine) Buzz.Both(0.7f, 0.12f); else if (far < 8) Buzz.Both(0.35f * (1 - far / 8), 0.08f);
        }
        if (Age > Tears && Age < Long && (dripIn -= dt) <= 0) { dripIn = 0.13f; blood.Spray(mouth - new Vector3(0, 0.05f, 0), side * 0.35f, 0.35f, 5, 0.007f, 2, 0.1f); Vector3 g = mouth + side * 0.12f; g.y = World.FloorUnder(g); if (!blood.Feed(g, 0.012f)) blood.Pool(g, 0.05f); }
        if (!mine) return;
        float pain = Once(Grips, Tears + 0.2f, Age) * (1 - 0.5f * Once(Gone, Long, Age)); beatIn -= dt; if (beatIn <= 0) { beatIn = 0.42f; Sounds.Play("heart", null, 1, 1.15f); } grasp.Hurt(pain, Mathf.Clamp01(beatIn / 0.42f));
        if (Age > Dives && Age < Gone && (buzzIn -= dt) <= 0) { buzzIn = 0.07f; Buzz.Both(0.55f + 0.35f * Mathf.Sin(Age * 11), 0.06f); }
    }

    // The pieces of the face round the hole. You do not see those on your own head.
    void Face(Ape body)
    {
        if (Now != Stage.Enters) Opened = Mathf.MoveTowards(Opened, Now == Stage.Stirs ? 0.45f + 0.2f * Mathf.Sin(Age * 19) : 0.13f + 0.05f * Mathf.Sin(ran * 1.3f), Time.deltaTime * 2);
        bool shows = body != own && Opened > 0.005f; if (maw.gameObject.activeSelf != shows) maw.gameObject.SetActive(shows); if (!shows) return;
        maw.SetPositionAndRotation(body.head.position, body.head.rotation);
        for (int i = 0; i < flaps.Length; i++) { float a = Opened * (1 + 0.16f * Mathf.Sin(i * 2.4f + 1)) + 0.02f * Mathf.Sin(ran * 9 + i * 1.7f) * Opened; flaps[i].localRotation = hinge[i] * Quaternion.AngleAxis(152 * Mathf.Min(1.1f, a), Vector3.right); }
    }
    Quaternion[] hinge; void Awake() => Learned(); public void Learned() { hinge = new Quaternion[flaps.Length]; for (int i = 0; i < flaps.Length; i++) hinge[i] = flaps[i].localRotation; }

    // ---------------------------------------------------------------- under the skin

    // It wanders from the chest into an arm, the belly, the back or the head, and back again. All headsets work out the same way from the same number.
    enum Part { Left, Right, Belly, Back, Head } readonly List<(Part part, float from)> trips = new List<(Part, float)>(); static readonly float[] Lengths = { 0.80f, 0.80f, 0.32f, 0.52f, 0.34f }; const float Throat = 0.28f;
    void Plan()
    {
        if (trips.Count > 0 && planned == seed) return; planned = seed; trips.Clear(); var r = new System.Random(seed * 31 + 5); float d = Throat; int last = -1;
        while (d < 160) { int p = r.Next(5); if (p == last) continue; if (last < 0) p = 2; last = p; trips.Add(((Part)p, d)); d += Lengths[p] * 2; }
    }
    int planned = -1;

    // How far it has come, in metres: it hurries, waits, and turns round.
    static float Way(float s) => s <= 0 ? 0 : 0.27f * s + 0.20f * Mathf.Sin(s * 0.9f) + 0.06f * Mathf.Sin(s * 2.7f);

    static Vector3 Line(Vector3[] p, int n, float x) { for (int i = 0; i + 1 < n; i++) { float l = Vector3.Distance(p[i], p[i + 1]); if (x <= l || i == n - 2) return Vector3.Lerp(p[i], p[i + 1], x / Mathf.Max(l, 1e-4f)); x -= l; } return p[0]; }
    readonly Vector3[] line = new Vector3[5]; static readonly Vector3 Middle = new Vector3(0, -0.17f, 0.10f);

    Vector3 Place(Ape a, float d, out Part part)
    {
        var c = a.Chest; part = Part.Belly; line[0] = c.Apply(Middle);
        if (d < Throat) { line[0] = c.Apply(new Vector3(0, 0.10f, 0.08f)); line[1] = c.Apply(Middle); return Line(line, 2, d); }
        int i = 0; while (i + 1 < trips.Count && trips[i + 1].from <= d) i++; part = trips[i].part; float x = d - trips[i].from, most = Lengths[(int)part]; if (x > most) x = 2 * most - x;
        switch (part)
        {
            case Part.Left: case Part.Right:
                int s = (int)part; var arm = a.Posed(s); if (a.gone[s]) { line[1] = c.Apply(Ape.Mirror(Ape.Shoulder, s == 0 ? 1 : -1)); return Line(line, 2, x); }
                line[1] = arm.from; line[2] = arm.elbow; line[3] = arm.wrist; return Line(line, 4, x);
            case Part.Belly: line[1] = c.Apply(new Vector3(0.05f, -0.36f, 0.11f)); line[2] = c.Apply(new Vector3(-0.04f, -0.46f, 0.06f)); return Line(line, 3, x);
            case Part.Back: line[1] = c.Apply(new Vector3(0.11f, -0.10f, 0.02f)); line[2] = c.Apply(new Vector3(0.04f, -0.12f, -0.10f)); line[3] = c.Apply(new Vector3(-0.03f, -0.36f, -0.10f)); return Line(line, 4, x);
            default: line[1] = c.Apply(new Vector3(0, 0.02f, 0.05f)); line[2] = G.U(a.head.TransformPoint(G.U(new Vector3(0.05f, 0.17f, 0.03f)))); return Line(line, 3, x);
        }
    }

    void Under(float dt, float t, Ape body)
    {
        float way = Way(ran - 0.9f), big = Once(0.9f, 2.5f, ran) * (Now == Stage.Stirs ? 1.35f : 1); Lumps = big > 0 && body.gameObject.activeInHierarchy ? 4 : 0; Part at = Part.Belly;
        for (int i = 0; i < Lumps; i++)
        {
            Vector3 p = Place(body, Mathf.Max(0, way - i * 0.085f), out var part); if (i == 0) at = part; bool thin = part <= Part.Right;
            p += body.Chest.q * new Vector3(Mathf.Sin(ran * 7 + i * 1.9f), Mathf.Cos(ran * 6.1f + i * 1.9f), 0) * (thin ? 0.008f : 0.022f);
            Vector3 u = G.U(p); lumps[i] = new Vector4(u.x, u.y, u.z, (0.150f - 0.016f * i) * Mathf.Max(0.05f, big));
        }
        worn = body; Skin(body);
        if (Now == Stage.Enters) return;
        // wet and near for the one it is in, and to be heard by those who stand close
        bool mine = body == own; Vector3 where = G.U(new Vector3(lumps[0].x, lumps[0].y, lumps[0].z)); float wild = Now == Stage.Stirs ? 1 : 0;
        if ((soundIn -= dt) <= 0) { soundIn = wild > 0 ? 0.35f : 2.2f + 4 * Mathf.PerlinNoise(ran, 2.3f); string n = ((int)(ran * 10) % 4) switch { 0 => "wet", 1 => "slime", 2 => "neck", _ => "wet" }; if (Vector3.Distance(where, loco.Head) < 12) Sounds.Play(n, mine ? null : where, mine ? 0.55f + 0.4f * wild : 0.8f, 0.75f + 0.3f * Mathf.PerlinNoise(ran * 3, 7), 1.6f); if (wild > 0) Sounds.Play("moan", mine ? null : where, 0.5f, 0.8f, 2); }
        if (!mine) return;
        if ((buzzIn -= dt) <= 0) { buzzIn = 0.11f; if (wild > 0) Buzz.Both(0.5f + 0.5f * Age / Stirring, 0.08f); else if (at <= Part.Right) { int hand = (int)at; float close = Vector3.Distance(where, body.Palm(hand).p); Buzz.Hand(hand, Mathf.Lerp(0.6f, 0.12f, close / 0.7f), 0.05f); } }
        if ((beatIn -= dt) <= 0) { beatIn = wild > 0 ? 0.4f : 1.5f; Sounds.Play("heart", null, 0.4f + 0.5f * wild, 0.9f); } grasp.Hurt(0.16f + 0.6f * wild, Mathf.Clamp01(beatIn));
    }

    Ape skinned; SkinnedMeshRenderer[] skins;
    void Skin(Ape body)
    {
        if (skinned != body || skins == null) { skinned = body; skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true); }
        foreach (var r in skins) if (r != null) { r.GetPropertyBlock(block); block.SetFloat(LumpsId, Lumps); block.SetVectorArray(LumpId, lumps); r.SetPropertyBlock(block); }
    }
}
