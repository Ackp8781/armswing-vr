using System;
using UnityEngine;

// Somebody whom the goo tears to pieces, see GooKill.cs: the head that comes off with a piece of the spine, what is left of the neck, the two halves of the body, and everything that hangs and falls out of them. The arms are in Arms.cs.
// Until something is torn nothing of this is to be seen. All shapes come from model-src/arms/wreck.py. There is only one of these, because the goo never has more than one at a time.
// Everything is in map coordinates. Places on the body are metres from the neck of the resting monkey.
public class Wreck : MonoBehaviour
{
    public Mesh head, headRaw, neckRaw, top, topRaw, low, lowRaw, ears, face; public Mesh[] organs; // heart, left lung, right lung, liver, stomach
    public Vector3[] bends, topStrips, lowStrips, middles; // where the spine under the head bends; where the loose strips of skin hang and where they point, one after the other; where the organs are
    public Vector3 neckTop, waist;                 // the middle of either tear
    public Material fur, clean, skin, flesh;       // fur: with blood on it, clean: without, skin: the face
    [NonSerialized] public Func<Vector3, float> deep; // how deep in the goo a place is, see GooLook.At
    public event Action<Vector3, float> Fell;      // something has come down here, and how big it was

    const float Spill = 0.03f;                     // seconds after the body is in two until the first organ falls out

    class Half { public SkinnedMeshRenderer fur, raw; public Transform bone, edge; public readonly Transform[] strips = new Transform[4]; public readonly Vector3[] tips = new Vector3[4], speeds = new Vector3[4]; public Vector3[] places; }
    Half upper, lower; Transform headAt, neckAt; readonly Transform[] tails = new Transform[2]; readonly Vector3[] tailTip = new Vector3[2], tailSpeed = new Vector3[2]; bool tailHangs;
    SkinnedMeshRenderer spine; Renderer scalp, earsLook, faceLook, stump; Sinews neckHolds, waistHolds; MaterialPropertyBlock block; static readonly int SoakId = Shader.PropertyToID("_Soak"), TouchedId = Shader.PropertyToID("_Touched");
    Arms arms; Ape ape; Arms.Limb limb; bool own; float pumpIn, dripIn, floor; readonly System.Random dice = new System.Random(19);
    public bool Headless { get; private set; } public bool Stretched { get; private set; } public bool Halved { get; private set; } // the skin of the neck has split; the two halves are shown; they are apart
    public bool Beheaded { get; private set; }     // the head is off

    float Any(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    Vector3 Ball() => new Vector3(Any(-1, 1), Any(-1, 1), Any(-1, 1));

    // ---------------------------------------------------------------- what there is

    void Make()
    {
        if (upper != null) return; block = new MaterialPropertyBlock();
        Transform Bone(string name) { var t = new GameObject(name).transform; t.SetParent(transform, false); return t; }
        Renderer Show(string name, Mesh mesh, Material look, Transform on)
        {
            var g = new GameObject(name); g.transform.SetParent(on, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = look; r.enabled = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; return r;
        }
        Half Part(string name, Mesh skin_, Mesh raw, Vector3[] places)
        {
            var h = new Half { bone = Bone(name), edge = Bone(name + " edge"), places = places }; for (int i = 0; i < 4; i++) h.strips[i] = Bone(name + " strip " + i); var s = h.strips;
            h.raw = Arms.Skin(name + " raw", raw, transform, new[] { h.bone, h.edge, s[0], s[1], s[2], s[3] }, h.bone, flesh); h.fur = Arms.Skin(name + " skin", skin_, transform, new[] { h.bone, h.edge }, h.bone, fur); return h;
        }
        headAt = Bone("Head"); neckAt = Bone("Neck"); for (int i = 0; i < 2; i++) tails[i] = Bone("Spine " + i);
        scalp = Show("Torn head", head, fur, headAt); earsLook = Show("Ears", ears, clean, headAt); faceLook = Show("Face", face, skin, headAt); stump = Show("Torn neck", neckRaw, flesh, neckAt);
        spine = Arms.Skin("Raw head", headRaw, transform, new[] { headAt, tails[0], tails[1] }, headAt, flesh); upper = Part("Upper half", top, topRaw, topStrips); lower = Part("Lower half", low, lowRaw, lowStrips);
        neckHolds = new Sinews(transform, flesh, 21); waistHolds = new Sinews(transform, flesh, 22, 2.5f, 1.9f); Knit();
        loose = new Organ[organs.Length]; for (int i = 0; i < loose.Length; i++) { var t = Bone("Organ " + i); loose[i] = new Organ { it = t, look = Show("Organ", organs[i], flesh, t) }; }
    }

    // The goo has somebody. own: that is you, so your head is where you see from, and is not shown.
    public void Begin(Arms arms, Ape ape, bool own)
    {
        Make(); Hide(); this.arms = arms; this.ape = ape; this.own = own; limb = arms.Of(ape); pumpIn = dripIn = 0; floor = World.FloorUnder(ape.Chest.p);
    }

    // It is over, and nothing of this is there any more. What is shown instead of it is up to Arms.Anew.
    public void Hide()
    {
        if (upper == null) return; Headless = Beheaded = Stretched = Halved = tailHangs = false; ape = null; limb = null;
        scalp.enabled = earsLook.enabled = faceLook.enabled = stump.enabled = spine.enabled = upper.fur.enabled = upper.raw.enabled = lower.fur.enabled = lower.raw.enabled = guts.enabled = false; neckHolds.Hide(); waistHolds.Hide(); foreach (var o in loose) { o.look.enabled = false; o.state = 0; }
    }

    // ---------------------------------------------------------------- every frame

    // Call it when the body hangs as it does now. age: seconds since the goo has them. at, half: the head, and the lower half, each seen from its own neck. The upper half is where the body is. bare: both arms are off.
    public void Step(float dt, float t, float age, Pose3 at, Pose3 half, bool bare)
    {
        if (ape == null) return; var body = ape.Chest; var nape = new Pose3(G.U(ape.neckBone.position), G.U(ape.neckBone.rotation)); Vector3 up = nape.q * G.Up, neck = nape.Apply(neckTop), jaw = at.Apply(neckTop);
        if (age >= Goo.Rips)
        {
            G.Place(neckAt, nape.p, nape.q); G.Place(headAt, at.p, at.q); if (!Headless) Open(age < Goo.Rips + 0.5f, neck, up); if (!Beheaded && age >= Goo.Beheads) Off(age < Goo.Beheads + 0.5f, neck, jaw, up, at.q * G.Up);
            float since = age - Goo.Rips; limb.neckRed = Mathf.Min(0.15f, 0.045f + 0.035f * since); Tail(at, dt); Vector3 apart = jaw - neck; int snapped = neckHolds.Step(dt, t, new Pose3(neck, nape.q), new Pose3(jaw, at.q), apart.magnitude, Beheaded);
            if (snapped > 0 && !Beheaded) { arms.blood.Spray((neck + jaw) / 2, Vector3.zero, 1.1f, 6 * snapped, 0.0055f, 1); Sounds.Play("wet", neck, 0.6f, 1.3f, 1.5f); if (own) Buzz.Both(0.8f, 0.05f); }
            if (!own) { scalp.GetPropertyBlock(block); block.SetVector(SoakId, new Vector4(Mathf.Min(7, 1.2f + since * 2.2f), -12, 0, 0)); block.SetFloat(TouchedId, 0); scalp.SetPropertyBlock(block); }
            if (Beheaded) Pump(dt, age - Goo.Beheads, neck, up);
        }
        if (bare && age >= Goo.Stretches)
        {
            // until it gives way both halves end in the same edge: there the body gets longer and thinner
            Vector3 hangs = half.Apply(waist) - body.Apply(waist); if (!Stretched) Stretch(); if (!Halved && age >= Goo.Splits) Tear(age < Goo.Splits + 0.5f, body, half); float since = age - Goo.Splits; limb.waistRed = Halved ? Mathf.Min(0.15f, 0.055f + 0.05f * since) : 0;
            G.Place(upper.bone, body.p, body.q); G.Place(lower.bone, half.p, half.q);
            if (!Halved) { float thin = 1 - 0.30f * G.Smooth(0, 0.09f, hangs.magnitude); Edge(upper.edge, body, hangs * 0.5f, thin); Edge(lower.edge, half, hangs * -0.5f, thin); }
            else
            {
                // it jumps back, and trembles
                float back = Mathf.Exp(-since * 6) * Mathf.Cos(since * 27); Vector3 a = body.q * G.Up * (-0.035f * back), b = half.q * G.Up * (0.035f * back); Edge(upper.edge, body, a, 1 - 0.22f * back); Edge(lower.edge, half, b, 1 - 0.22f * back);
                Strips(upper, body, a, dt); Strips(lower, half, b, dt); var turn = G.Turn(G.Right, Mathf.PI); waistHolds.Step(dt, t, new Pose3(body.Apply(waist) + a, body.q * turn), new Pose3(half.Apply(waist) + b, half.q * turn), (half.Apply(waist) - body.Apply(waist)).magnitude, since > 0.55f);
                Swing(dt, since, body, half); Falls(dt, since, body); Leak(dt, since, body, half);
            }
            // the same blood as on the whole of them
            limb.skins[0].GetPropertyBlock(block); upper.fur.SetPropertyBlock(block); lower.fur.SetPropertyBlock(block);
        }
    }

    // The skin of the neck gives way, but flesh and spine still hold.
    void Open(bool fresh, Vector3 neck, Vector3 up)
    {
        Headless = true; arms.Behead(ape); stump.enabled = true; if (!own) scalp.enabled = earsLook.enabled = faceLook.enabled = spine.enabled = true; if (!fresh) return;
        arms.blood.Spray(neck, up * 0.4f, 1.5f, 60, 0.0065f, 10, 0.15f); arms.blood.Mist(neck, Vector3.zero, 4, 0.07f);
    }

    void Off(bool fresh, Vector3 neck, Vector3 jaw, Vector3 up, Vector3 on)
    {
        Beheaded = true; if (!fresh) return; var blood = arms.blood;
        blood.Spray(neck, up * 3.1f, 1.3f, 110, 0.0085f, 16, 0.22f); blood.Spray(jaw, on * -1.2f, 1.2f, 40, 0.0070f, 8, 0.3f); blood.Mist(neck, up * 1.6f, 8, 0.12f); blood.Throw(neck, up * 2.2f, 1.4f, 4);
    }

    // The two halves take the place of the body. Nobody sees that.
    void Stretch()
    {
        Stretched = true; var bones = limb.skins[0].bones; Array.Resize(ref bones, bones.Length + 1); bones[^1] = upper.edge; upper.fur.bones = bones; arms.Halve(ape); upper.fur.enabled = lower.fur.enabled = true;
    }

    void Tear(bool fresh, Pose3 body, Pose3 half)
    {
        Halved = true; upper.raw.enabled = lower.raw.enabled = true; for (int i = 0; i < 4; i++) { upper.tips[i] = body.Apply(upper.places[i * 2] + upper.places[i * 2 + 1] * Strip); lower.tips[i] = half.Apply(lower.places[i * 2] + lower.places[i * 2 + 1] * Strip); upper.speeds[i] = lower.speeds[i] = Vector3.zero; }
        Lay(body, half); for (int i = 0; i < loose.Length; i++) { var o = loose[i]; o.state = 1; o.when = Spill + (i == 0 ? 0 : 0.10f * i + Any(0, 0.08f)); o.sinks = 0; o.look.enabled = false; }
        if (!fresh) return; var blood = arms.blood; Vector3 mid = (body.Apply(waist) + half.Apply(waist)) / 2, front = body.q * G.Back, side = body.q * G.Right;
        blood.Spray(mid, front * 1.6f, 2.0f, 130, 0.0085f, 18, 0.15f); blood.Spray(mid, side * 1.8f, 1.3f, 50, 0.0080f, 8, 0.1f); blood.Spray(mid, side * -1.8f, 1.3f, 50, 0.0080f, 8, 0.1f); blood.Mist(mid, front * 0.6f, 12, 0.16f); blood.Throw(mid, front * 1.4f, 1.7f, 6);
    }

    // ---------------------------------------------------------------- what the skin does where it is torn

    // The edge of a half, moved by this, and so thin.
    void Edge(Transform edge, Pose3 half, Vector3 by, float thin) { var s = new Vector3(thin, 1, thin); G.Place(edge, half.p + by + half.q * (waist - Vector3.Scale(waist, s)), half.q); edge.localScale = s; }

    const float Strip = 0.06f;
    // Wet strips of skin that swing after everything that moves them, as in Arms.cs.
    static void Strips(Half h, Pose3 half, Vector3 by, float dt)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 root = half.Apply(h.places[i * 2]) + by, way = half.q * h.places[i * 2 + 1], want = root + way * Strip; if ((h.tips[i] - want).sqrMagnitude > 0.09f) { h.tips[i] = want; h.speeds[i] = Vector3.zero; }
            for (float left = Mathf.Min(dt, 0.05f); left > 1e-4f; left -= 0.008f) { float s = Mathf.Min(left, 0.008f); h.speeds[i] += ((want - h.tips[i]) * 170 - h.speeds[i] * 9 - G.Up * 9.8f) * s; h.tips[i] += h.speeds[i] * s; }
            Vector3 to = h.tips[i] - root; if (to.magnitude < 0.01f || Vector3.Angle(to, way) > 75) to = Vector3.RotateTowards(way, to, 75 * Mathf.Deg2Rad, 0); G.Place(h.strips[i], root, Quaternion.FromToRotation(way, to) * half.q);
        }
    }

    // The piece of the spine that has come out with the head: it dangles in two joints.
    void Tail(Pose3 at, float dt)
    {
        var q = at.q; Vector3 root = at.Apply(bends[0]); var on = new Pose3(at.p, at.q);
        for (int i = 0; i < 2; i++)
        {
            Vector3 rest = i == 0 ? bends[1] - bends[0] : new Vector3(0, -0.11f, -0.01f), way = q * rest, want = root + way; if (!tailHangs || (tailTip[i] - want).sqrMagnitude > 0.16f) { tailTip[i] = want; tailSpeed[i] = Vector3.zero; }
            for (float left = Mathf.Min(dt, 0.05f); left > 1e-4f; left -= 0.008f) { float s = Mathf.Min(left, 0.008f); tailSpeed[i] += ((want - tailTip[i]) * 110 - tailSpeed[i] * 6 - G.Up * 9.8f) * s; tailTip[i] += tailSpeed[i] * s; }
            Vector3 to = tailTip[i] - root; if (to.magnitude < 0.01f || Vector3.Angle(to, way) > 38) to = Vector3.RotateTowards(way, to, 38 * Mathf.Deg2Rad, 0);
            q = Quaternion.FromToRotation(way, to) * q; G.Place(tails[i], root, q); if (i == 0) root += q * rest;
        }
        tailHangs = true;
    }

    // ---------------------------------------------------------------- blood

    // It shoots out of the neck with every beat of the heart, and weaker every time.
    void Pump(float dt, float since, Vector3 neck, Vector3 up)
    {
        if (since > 4) return; var blood = arms.blood;
        if ((pumpIn -= dt) <= 0)
        {
            pumpIn = 0.33f + 0.06f * since; float strong = Mathf.Exp(-since / 2.4f); blood.Spray(neck + up * 0.02f, up * (1.0f + 2.5f * strong), 0.22f + 0.30f * strong, 14 + (int)(46 * strong), 0.0080f, 5, 0.18f);
            if (strong > 0.25f) { blood.Mist(neck, up * 1.3f, 2, 0.07f); Sounds.Play("wet", neck, 0.55f * strong, 1.35f, 1.5f); }
        }
        if ((dripIn -= dt) <= 0) { dripIn = 0.045f; blood.Spray(neck + Flat() * 0.05f, Flat() * 0.25f, 0.15f, 2, 0.0070f, 1); }
    }
    Vector3 Flat() { float a = Any(0, 6.283f); return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); }

    float leakIn;
    void Leak(float dt, float since, Pose3 body, Pose3 half)
    {
        if (since > 1.9f || (leakIn -= dt) > 0) return; leakIn = 0.035f; var blood = arms.blood; int many = since < 0.7f ? 5 : 2;
        blood.Spray(body.Apply(waist) + Flat() * Any(0.02f, 0.09f), Vector3.zero, 0.28f, many, 0.0080f, 1); blood.Spray(half.Apply(waist) + Flat() * Any(0.02f, 0.09f), half.q * G.Up * (0.6f * Mathf.Exp(-since * 2)), 0.30f, many - 1, 0.0075f, 1);
    }

    // ---------------------------------------------------------------- guts: strings of balls, two and two of them tied together, one from each half, until they tear. On the last one hangs the heart

    const int Balls = 9, Pairs = 5, Ropes = Pairs * 2 + 1, Rings = (Balls - 1) * 2 + 1, Round = 6;
    class Gut { public readonly Vector3[] at = new Vector3[Balls], old = new Vector3[Balls]; public Vector3 from; public bool up; public float thick, part, any; } readonly Gut[] gut = new Gut[Ropes]; readonly bool[] tied = new bool[Pairs]; readonly float[] tears = new float[Pairs];
    Mesh knit; Renderer guts; readonly Vector3[] skinAt = new Vector3[Ropes * Rings * Round], skinN = new Vector3[Ropes * Rings * Round];

    void Knit()
    {
        var colors = new Color32[skinAt.Length]; var uv = new Vector2[skinAt.Length]; var along = new Vector4[skinAt.Length]; var tris = new int[Ropes * (Rings - 1) * Round * 6]; int n = 0; Color blood = new Color(0.34f, 0.02f, 0.02f);
        Color[] own = { new Color(0.70f, 0.40f, 0.34f), new Color(0.62f, 0.28f, 0.25f), new Color(0.74f, 0.50f, 0.42f) };
        for (int k = 0; k < Ropes; k++)
        {
            bool vein = k == Ropes - 1; gut[k] = new Gut { up = k % 2 == 0 || vein, thick = vein ? 0.006f : 0.0125f - 0.0012f * (k / 2 % 3), part = (vein ? 0.15f : 0.34f + 0.05f * (k / 2 % 3)) / (Balls - 1), any = k * 1.7f };
            for (int i = 0; i < Rings; i++) for (int s = 0; s < Round; s++)
            {
                int c = (k * Rings + i) * Round + s; float z = i / (Rings - 1f), dirty = Mathf.Clamp01(-0.1f + 1.2f * Mathf.PerlinNoise(k * 2.7f + z * 7, s * 0.45f) + 0.9f * Mathf.Pow(z, 6)); var x = Color.Lerp(vein ? new Color(0.45f, 0.07f, 0.08f) : own[k / 2 % 3], blood, dirty); x.a = 1;
                colors[c] = x; uv[c] = new Vector2(s * 0.10f + k * 0.37f, z * 1.9f); along[c] = new Vector4(0, 1, 0, 1); if (i < Rings - 1) { int d = (k * Rings + i) * Round + (s + 1) % Round; foreach (int j in new[] { c, c + Round, d + Round, c, d + Round, d }) tris[n++] = j; }
            }
        }
        knit = new Mesh { name = "guts", hideFlags = HideFlags.DontSave }; knit.MarkDynamic(); knit.vertices = skinAt; knit.normals = skinN; knit.tangents = along; knit.uv = uv; knit.colors32 = colors; knit.triangles = tris; knit.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
        var g = new GameObject("Guts"); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = knit; guts = g.AddComponent<MeshRenderer>(); guts.sharedMaterial = flesh; guts.enabled = false;
        guts.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; guts.receiveShadows = false; guts.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; guts.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    // Rolled up in the belly.
    void Lay(Pose3 body, Pose3 half)
    {
        for (int k = 0; k < Ropes; k++)
        {
            var g = gut[k]; float a = (k / 2) * Mathf.PI * 2 / Pairs + 0.6f; g.from = waist + new Vector3(Mathf.Cos(a) * 0.055f, g.up ? 0.035f : -0.035f, Mathf.Sin(a) * 0.035f + 0.01f); if (k == Ropes - 1) g.from = waist + new Vector3(0.02f, 0.05f, 0.03f);
            Vector3 root = (g.up ? body : half).Apply(g.from), mid = (body.Apply(waist) + half.Apply(waist)) / 2 + body.q * new Vector3(Mathf.Cos(a) * 0.04f, 0, Mathf.Sin(a) * 0.03f + 0.01f);
            for (int i = 0; i < Balls; i++) { float z = i / (Balls - 1f), b = i * 2.2f + k; g.at[i] = g.old[i] = Vector3.Lerp(root, mid, z) + body.q * new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b) * 0.7f) * (0.045f * Mathf.Sin(Mathf.PI * z)); }
        }
        for (int i = 0; i < Pairs; i++) { tied[i] = true; tears[i] = 0.34f + 0.085f * i + Any(0, 0.05f); } guts.enabled = true;
    }

    void Swing(float dt, float since, Pose3 body, Pose3 half)
    {
        for (int i = 0; i < Pairs; i++)
        {
            Gut a = gut[i * 2], b = gut[i * 2 + 1]; if (!tied[i] || since < tears[i] && Vector3.Distance(a.at[0], b.at[0]) < (a.part + b.part) * (Balls - 1) * 1.04f) continue;
            tied[i] = false; Vector3 at = a.at[Balls - 1]; for (int k = Balls / 2; k < Balls; k++) { a.old[k] -= (a.at[0] - at).normalized * 0.016f; b.old[k] -= (b.at[0] - at).normalized * 0.016f; } // they jump back
            arms.blood.Spray(at, Vector3.zero, 1.2f, 14, 0.0065f, 2); Sounds.Play("splat", at, 0.55f, Any(1.15f, 1.4f), 1.5f); if (own) Buzz.Both(0.5f, 0.05f);
        }
        for (float left = Mathf.Min(dt, 0.05f); left > 1e-4f; left -= 0.011f)
        {
            float h = Mathf.Min(left, 0.011f), keep = 1 - 1.3f * h;
            foreach (var g in gut) { for (int i = 1; i < Balls; i++) { Vector3 was = g.at[i]; g.at[i] += (g.at[i] - g.old[i]) * keep - new Vector3(0, 9.8f * h * h, 0); g.old[i] = was; } g.at[0] = g.old[0] = (g.up ? body : half).Apply(g.from); }
            for (int n = 0; n < 7; n++)
            {
                for (int i = 0; i < Pairs; i++) if (tied[i]) { ref var a = ref gut[i * 2].at[Balls - 1]; ref var b = ref gut[i * 2 + 1].at[Balls - 1]; a = b = (a + b) / 2; }
                foreach (var g in gut) for (int i = 0; i + 1 < Balls; i++) { Vector3 d = g.at[i + 1] - g.at[i]; float far = d.magnitude; if (far <= g.part) continue; d *= (far - g.part) / far; if (i == 0) g.at[1] -= d; else { g.at[i] += d * 0.5f; g.at[i + 1] -= d * 0.5f; } }
            }
            // they do not fall through what is left below them, but over its edge, and come to lie on the ground
            foreach (var g in gut) for (int i = 1; i < Balls; i++)
            {
                Vector3 q = half.Undo(g.at[i]); float y = waist.y + 0.012f - q.y, r = new Vector2(q.x / 0.125f, (q.z - 0.01f) / 0.095f).magnitude;
                if (y > 0 && y < 0.22f && r < 1) { if (y < 0.06f) q.y += y; else { float o = 1 / Mathf.Max(0.05f, r); q.x *= o; q.z = (q.z - 0.01f) * o + 0.01f; } g.at[i] = half.Apply(q); }
                if (g.at[i].y < floor + g.thick) { g.at[i].y = floor + g.thick; g.old[i] = Vector3.Lerp(g.old[i], g.at[i], 0.4f); }
            }
        }
        Skin();
    }

    void Skin()
    {
        for (int k = 0; k < Ropes; k++)
        {
            var g = gut[k]; var p = g.at; bool open = k >= Pairs * 2 || !tied[k / 2]; Vector3 u = Vector3.zero;
            Vector3 P(int i) { if (i % 2 == 0) return p[i / 2]; int a = i / 2; Vector3 b = p[a], c = p[a + 1], x = a > 0 ? p[a - 1] : b, y = a + 2 < Balls ? p[a + 2] : c; return ((b + c) * 9 - x - y) / 16; }
            for (int i = 0; i < Rings; i++)
            {
                Vector3 at = P(i), way = P(Mathf.Min(Rings - 1, i + 1)) - P(Mathf.Max(0, i - 1)); way = way.sqrMagnitude > 1e-8f ? way.normalized : G.Up; u -= way * Vector3.Dot(u, way); u = u.sqrMagnitude > 1e-4f ? u.normalized : Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? G.Up : G.Right).normalized; Vector3 v = Vector3.Cross(way, u);
                // it bulges between the folds, and is thin where it has torn
                float wide = g.thick * (1 + (k == Ropes - 1 ? 0 : 0.17f * Mathf.Sin(i * 2.3f + g.any))) * (open ? i == Rings - 1 ? 0.15f : i == Rings - 2 ? 0.7f : 1 : 1);
                for (int s = 0; s < Round; s++) { float a = s * Mathf.PI * 2 / Round; Vector3 o = u * Mathf.Cos(a) + v * Mathf.Sin(a); int c = (k * Rings + i) * Round + s; skinAt[c] = G.U(at + o * wide); skinN[c] = G.U(o); }
            }
        }
        knit.SetVertices(skinAt); knit.SetNormals(skinN);
    }

    // ---------------------------------------------------------------- organs: they fall out one after the other, and the goo takes them in

    class Organ { public Transform it; public Renderer look; public Vector3 p, v, spin; public Quaternion q; public float when, sinks, dripIn; public int state; } Organ[] loose; // state: 0 nothing, 1 still inside, 2 falls, 3 sinks

    void Falls(float dt, float since, Pose3 body)
    {
        for (int i = 0; i < loose.Length; i++)
        {
            var o = loose[i]; if (o.state == 0 || since < o.when) continue;
            if (i == 0)
            {
                // the heart still hangs on its vein, and still beats
                var g = gut[Ropes - 1]; Vector3 a = g.at[Balls - 2], b = g.at[Balls - 1], way = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : -G.Up; if (!o.look.enabled) { o.look.enabled = true; o.q = body.q; }
                o.q = Quaternion.FromToRotation(o.q * -G.Up, way) * o.q; float beat = Mathf.Repeat(since * 2.6f, 1), pump = Mathf.Exp(-beat * 7) * Mathf.Exp(-since * 0.5f); G.Place(o.it, b + way * 0.065f, o.q); o.it.localScale = new Vector3(1 + 0.16f * pump, 1 - 0.10f * pump, 1 + 0.16f * pump); continue;
            }
            if (o.state == 1)
            {
                o.state = 2; o.look.enabled = true; o.p = body.Apply(Vector3.Lerp(middles[i], waist, 0.55f)); o.q = body.q; o.v = body.q * new Vector3(middles[i].x * 9, 0, 0.9f + Any(-0.2f, 0.3f)) - G.Up * 0.5f; o.spin = Ball() * 5; o.it.localScale = Vector3.one; Sounds.Play("slime", o.p, 0.7f, Any(0.8f, 1.1f), 1.5f);
            }
            if (o.state == 2)
            {
                o.v.y -= 9.8f * dt; Vector3 to = o.p + o.v * dt; if (World.Sweep(o.p, to, 0.04f, out var hit)) { to = hit.at; o.v -= hit.n * (Vector3.Dot(o.v, hit.n) * 1.15f); o.v *= 0.7f; } o.p = to; o.q = Quaternion.AngleAxis(o.spin.magnitude * dt * Mathf.Rad2Deg, o.spin.normalized) * o.q;
                if ((o.dripIn -= dt) <= 0) { o.dripIn = 0.04f; arms.blood.Spray(o.p, o.v * 0.5f, 0.25f, 2, 0.0065f, 1); }
                // what the goo covers stands out a little above the ground
                float ground = World.FloorUnder(o.p + G.Up * 0.05f), skin_ = deep != null && deep(o.p) > 0.4f ? 0.30f : 0.05f;
                if (o.p.y < ground + skin_) { o.state = 3; o.v *= 0.15f; Fell?.Invoke(o.p, 0.7f); arms.blood.Spray(o.p, G.Up * 1.2f, 0.9f, 18, 0.0070f, 4); }
            }
            else if (o.state == 3) { o.sinks += dt; o.p += (o.v * Mathf.Exp(-o.sinks * 4) - G.Up * (0.10f + 0.5f * o.sinks)) * dt; if (o.sinks > 1.1f) { o.state = 0; o.look.enabled = false; } }
            G.Place(o.it, o.p, o.q);
        }
    }

    // The first pictures of the game are still black: everything is drawn once behind that, so that nothing has to be prepared when it is needed. at: a place in front of your eyes.
    public void Warm(Vector3 at, bool on)
    {
        if (on) { Make(); foreach (var t in new[] { headAt, tails[0], tails[1], neckAt, upper.bone, upper.edge, lower.bone, lower.edge }) G.Place(t, at, Quaternion.identity); foreach (var r in new Renderer[] { scalp, earsLook, faceLook, spine, stump, upper.raw, lower.raw, lower.fur }) r.enabled = true; foreach (var o in loose) { G.Place(o.it, at, Quaternion.identity); o.look.enabled = true; } }
        else Hide();
    }
}
