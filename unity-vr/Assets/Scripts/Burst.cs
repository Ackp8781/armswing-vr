using UnityEngine;

// The shapeshifter: a monkey breaks open, and the monster climbs out of what is left of it.
// All of it was worked out beforehand (model-src/burst). This starts it, plays it where the monkey stands, and cleans up afterwards.
// The scene lies on the ground under the monkey, and its +z points to whoever it is meant for.
// It happens to a player whom a mimic has had, now and then, see Mimic.cs.
public class Burst : MonoBehaviour
{
    // Seconds: the skin tears; the monster stands; it sinks into the blood; it is gone; the remains sink too; all is over.
    public const float Tears = 3, Stands = 13, Sinks = 19, Gone = 22.5f, Clears = 62, Over = 67;
    const float Wide = 4.4f, Middle = 0.7f; // how wide the picture of the blood is, and how far in front of the monkey its middle lies

    public TextAsset move;
    public Transform[] bones, beast;               // of the torn monkey with all that is in it, and of the monster
    public Transform beastRoot; public Legs legs;
    public int[] strand;                           // bones with the same number belong to one piece, or to one string
    public string[] follows;                       // for each bone of the torn monkey: which bone of a whole one it belongs to
    public Matrix4x4[] undo;                       // takes a place on the resting monkey into that bone
    public SkinnedMeshRenderer skin; public Mesh shut, torn; // the skin moves as one until it tears
    public Renderer face, gore, drops, monster, rings;
    public MeshFilter stain;
    public Mood mood;
    public Vector3[] lamps;                        // in map coordinates

    public float Now { get; private set; } = -1;   // seconds since it began, or -1
    public bool Busy => Now >= 0;
    [System.NonSerialized] public bool leaves;     // it is the hunter that came out: it does not sink into the blood but goes on hunting, see Nest.cs and Bells.cs
    public bool Left { get; private set; }         // and it has gone
    public void Leave() { if (!Left) fellAt = Now; Left = true; } float fellAt;

    static readonly int NowId = Shader.PropertyToID("_Now"), StageId = Shader.PropertyToID("_Stage"), VeinId = Shader.PropertyToID("_Vein"), PressId = Shader.PropertyToID("_Press"), ColorId = Shader.PropertyToID("_Color"),
        BloodId = Shader.PropertyToID("_Blood"), OverId = Shader.PropertyToID("_Over"), GlowId = Shader.PropertyToID("_Glow"), DryId = Shader.PropertyToID("_Dry"), FadeId = Shader.PropertyToID("_Fade"), AcrossId = Shader.PropertyToID("_Across"), AlongId = Shader.PropertyToID("_Along");
    // What is heard, and when, in seconds; how loud and how high. The moments are those of the movement.
    static readonly (float when, string name, float loud, float pitch)[] Noise =
    {
        (0.28f, "neck", 0.7f, 1), (0.62f, "neck", 0.7f, 0.9f), (1.12f, "snap", 0.9f, 1), (1.38f, "snap", 0.9f, 1.1f), (1.60f, "snap", 0.9f, 0.95f), (2.05f, "land", 0.9f, 1.1f), (2.45f, "wet", 0.6f, 0.8f),
        (3.02f, "rip", 1, 0.9f), (3.06f, "splat", 1, 1), (3.20f, "splat", 1, 0.9f), (3.55f, "wet", 1, 0.8f), (4.32f, "snap", 1, 0.8f), (4.50f, "wet", 1, 0.9f), (4.85f, "splat", 0.9f, 0.85f),
        (5.90f, "splat", 1, 0.8f), (5.90f, "land", 1, 1), (6.14f, "rip", 0.8f, 1.1f), (6.32f, "land", 1, 0.95f), (6.62f, "wet", 1, 1), (7.52f, "splat", 0.9f, 0.9f), (7.52f, "land", 0.9f, 1), (8.05f, "land", 0.9f, 0.9f),
        (8.25f, "snap", 1, 0.9f), (8.38f, "slime", 0.9f, 0.9f), (8.62f, "rip", 0.9f, 0.9f), (8.74f, "splat", 0.8f, 1), (8.95f, "snap", 1, 1.05f), (9.36f, "snap", 1, 0.75f), (9.55f, "rip", 0.8f, 1), (9.95f, "snap", 1, 0.95f), (10.2f, "land", 0.9f, 0.8f), (9.7f, "growl", 0.8f, 0.7f), (10.50f, "splat", 0.9f, 1.1f), (11.18f, "scream", 1, 0.8f), (15.2f, "growl", 0.8f, 0.7f),
        (19.1f, "slime", 1, 0.7f), (19.9f, "slime", 1, 0.65f), (20.7f, "slime", 0.9f, 0.6f), (21.5f, "slime", 0.8f, 0.6f), (22.2f, "slime", 0.7f, 0.55f), (62.2f, "slime", 0.4f, 0.6f), (64.5f, "slime", 0.3f, 0.6f),
    };
    Pack.Table at, turn, size, beastAt, beastTurn, beastSize, track, pivot;
    MaterialPropertyBlock block;
    readonly Vector4[] press = new Vector4[3];
    Vector3[] from; Quaternion[] fromTurn;         // where the bones of the live monkey were when it began
    const int Cells = 8;
    readonly float[] ground = new float[(Cells + 1) * (Cells + 1)]; int gx, gz; float level; // heights of the ground round it, one for each metre
    Color fur = Color.white; Vector3 lamp;
    bool[] rides;                                  // what hangs on the monster and goes where it goes
    Vector3[] lies;                                // where the pieces are once they have come to rest
    float[] high;                                  // how high each bone of the torn monkey is at the end
    Vector2 look;                                  // how far the monster turns its head after you
    float buzz;
    int warm; bool still;                          // still: everything that fell lies where it stays

    void Load()
    {
        if (at != null) return;
        var p = new Pack(move.bytes); at = p["at"]; turn = p["turn"]; size = p["size"]; beastAt = p["monster_at"]; beastTurn = p["monster_turn"]; beastSize = p["monster_size"]; track = p["track"]; pivot = p["pivot"];
        block = new MaterialPropertyBlock(); from = new Vector3[bones.Length]; high = new float[bones.Length]; lies = new Vector3[bones.Length]; rides = new bool[bones.Length]; fromTurn = new Quaternion[bones.Length];
    }

    // Call every frame.
    public void Step(float dt, float t, Vector3 eye, Vector3 view)
    {
        // The first pictures of the playground are still black (Loading.cs). Everything is drawn once behind that, so that nothing has to be prepared when it is needed.
        if (warm < 3)
        {
            if (warm == 0) { Vector3 ahead = new Vector3(view.x, 0, view.z).normalized; Set(eye + ahead * 3 - new Vector3(0, 0.9f, 0), Mathf.Atan2(-ahead.x, -ahead.z)); Show(5); }
            if (++warm == 3) Stop();
            return;
        }
        if (Busy) Play(dt, t, eye);
    }

    void Set(Vector3 pos, float yaw)
    {
        Load();
        look = Vector2.zero; buzz = 0; level = pos.y; still = false;
        G.Place(transform, pos, G.Turn(G.Up, yaw));
        Ground();
        frame = at.Rows - 2; part = 1; Place(bones, at, turn, size, 0); for (int i = 0; i < bones.Length; i++) high[i] = bones[i].localScale.x > 0 ? bones[i].localPosition.y : 0;
        for (int i = 0; i < bones.Length; i++)
        {
            rides[i] = false;
            for (int k = 0; k < bones.Length; k++) if (strand[k] == strand[i] && high[k] > 0.9f) { Vector3 p = bones[k].localPosition; rides[i] |= p.x * p.x + p.z * p.z < 0.5f; }
        }
        lamp = lamps[0]; foreach (var l in lamps) if ((l - pos).sqrMagnitude < (lamp - pos).sqrMagnitude) lamp = l;
        gameObject.SetActive(true);
    }

    // pos: on the ground under the monkey, in map coordinates. yaw: which way it looks.
    public void Begin(Ape ape, Vector3 pos, float yaw)
    {
        warm = 3; Sounds.Cut("burst"); leaves = Left = false;
        Set(pos, yaw);
        for (int i = 0; i < bones.Length; i++)
        {
            // where this part of the resting monkey is now
            var m = transform.worldToLocalMatrix * ape.transform.Find(follows[i]).localToWorldMatrix * undo[i]; int k = i * 3;
            from[i] = m.MultiplyPoint3x4(new Vector3(pivot.f[k], pivot.f[k + 1], -pivot.f[k + 2])); fromTurn[i] = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
        }
        var paint = ape.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial; fur = paint.color;
        Show(0);
    }

    public void Stop()
    {
        Now = -1; mood.guestPower = 0; Sounds.Cut("burst");
        gameObject.SetActive(false);
    }

    void Play(float dt, float t, Vector3 eye)
    {
        float before = Now;
        Now += dt;
        Vector3 here = G.U(transform.position) + new Vector3(0, 0.8f, 0);
        if (leaves && Now > Stands + 3) Leave(); // nobody has told of it
        foreach (var n in Noise) if (n.when > before && n.when <= Now && !(leaves && n.when > Stands && n.when < Clears)) Sounds.Play(n.name, here, n.loud, n.pitch, 2.2f, "burst");
        if (Now > 12.4f && Now < Gone - 1 && !Left) Sounds.Hold("burst", "breath", here + new Vector3(0, 1, 0), 0.9f, 0.8f, 2);
        if (Now >= Over) { Stop(); return; }
        Show(Now, dt, t, eye);
        // it shakes your hands when you are near
        float shake = Now < Stands ? Track(16) * Mathf.Clamp01(1.3f - Vector3.Distance(eye, G.U(transform.position)) / 5) : 0;
        if (shake < 0.05f || (buzz += dt) < 0.05f) return;
        buzz = 0; Buzz.Both(shake * 0.7f, 0.06f);
    }

    int frame; float part;                         // between which two of the stored moments we are
    float Track(int column) => Mathf.Lerp(track.f[frame * track.Wide + column], track.f[(frame + 1) * track.Wide + column], part);

    // Everything as it is this many seconds after the beginning.
    public void Show(float now, float dt = 0, float t = 0, Vector3 eye = default)
    {
        Now = now;
        float f = Mathf.Clamp(now * 30, 0, at.Rows - 1.001f); frame = (int)f; part = f - frame;
        bool open = now >= Tears; float sink = 0.45f * G.Smooth(Clears, Over, now), down = Mathf.Clamp01((now - Sinks) / (Gone - Sinks)); down = leaves ? 0 : -3.1f * down * down * (3 - 2 * down);
        Vector3 gone = Stroll(now); beastRoot.localPosition = gone + new Vector3(now > Sinks ? Mathf.Sin(now * 31) * 0.006f : 0, down, 0);
        var shape = open ? torn : shut; if (skin.sharedMesh != shape) skin.sharedMesh = shape;
        gore.enabled = open; monster.enabled = rings.enabled = legs.skin.enabled = open && now < Gone && !Left; drops.enabled = now < Stands + 2;
        if (!still || now < Stands || sink > 0) { Place(bones, at, turn, size, sink); still = now >= Stands; for (int i = 0; i < bones.Length; i++) lies[i] = bones[i].localPosition; }
        for (int i = 0; now < 0.45f && i < bones.Length; i++)
        {
            // at first it is the live monkey, wherever it had its hands and head
            float k = G.Smooth(0, 0.45f, now); bones[i].SetLocalPositionAndRotation(Vector3.Lerp(from[i], bones[i].localPosition, k), Quaternion.Slerp(fromTurn[i], bones[i].localRotation, k));
        }
        if (monster.enabled) Beast(now, dt, t, eye);
        // what still hangs on it goes where it goes
        for (int i = 0; now > Stands && sink == 0 && i < bones.Length; i++) if (rides[i] || high[i] > 0.12f) { Vector3 p = lies[i]; if (rides[i]) p += gone; p.y += down; if (Left) { float fell = Mathf.Max(0, now - fellAt), least = 0.03f + 0.02f * (i % 3); p.y = Mathf.Max(Mathf.Min(p.y, least), p.y - 4.9f * fell * fell); } bones[i].localPosition = p; }

        for (int i = 0; i < 3; i++) press[i] = new Vector4(Track(2 + i * 4), Track(3 + i * 4), -Track(4 + i * 4), Track(5 + i * 4));
        Vector3 u = G.U(lamp); var over = new Vector4(u.x, u.y, u.z, Mood.LampPower(t));
        block.Clear(); block.SetVector(OverId, over); block.SetFloat(NowId, now); block.SetFloat(StageId, Track(0)); block.SetFloat(VeinId, Track(1)); block.SetVectorArray(PressId, press); block.SetColor(ColorId, fur);
        skin.SetPropertyBlock(block); face.SetPropertyBlock(block); drops.SetPropertyBlock(block); gore.SetPropertyBlock(block);
        block.Clear(); block.SetVector(OverId, over); block.SetFloat(NowId, now); block.SetFloat(DryId, G.Smooth(20, 55, now)); block.SetFloat(FadeId, 1 - G.Smooth(Clears, Over - 0.5f, now)); block.SetVector(AcrossId, transform.right); block.SetVector(AlongId, -transform.forward);
        stain.GetComponent<Renderer>().SetPropertyBlock(block);
        // a red light from inside it
        mood.guest = new Mood.Glow { at = G.U(transform.TransformPoint(0, 0.62f, -0.45f)), color = new Color(1, 0.06f, 0.04f), reach = 3.8f };
        mood.guestPower = (leaves ? 1 - G.Smooth(Stands, Stands + 2, now) : 1) * G.Smooth(2.4f, 3.3f, now) * (1 - 0.55f * G.Smooth(7, 11, now)) * (1 - G.Smooth(Sinks, Gone, now)) * (0.50f + 0.08f * Mathf.Sin(now * 9));
    }

    // Once it stands it tries its legs: a round over the blood and back to where it came out. Everybody sees the same one, because the ground is the same for all. wide is 0 where there is no room.
    float wide = -1, hand = 1;
    Vector3 Stroll(float now)
    {
        if (now <= Stands || leaves) { wide = -1; return Vector3.zero; }
        if (wide < 0)
        {
            foreach (float r in new[] { 0.95f, 0.75f, 0.5f }) foreach (float side in new[] { 1f, -1f })
            {
                bool free = true;
                for (int i = 1; i < 12 && free; i++)
                {
                    Vector3 p = G.U(transform.TransformPoint(Round(i / 12f, r, side) + new Vector3(0, 0, -0.1f))); p.y = level + 1;
                    free = World.Clear(p + new Vector3(0, 0.3f, 0), 0.45f) && Mathf.Abs(World.FloorUnder(p) - level) < 0.35f;
                }
                if (free) { wide = r; hand = side; goto found; }
            }
            wide = 0;
            found:;
        }
        return Round(G.Smooth(Stands + 0.3f, Sinks - 0.2f, now), wide, hand);
    }
    static Vector3 Round(float part, float r, float side) { float a = part * 2 * Mathf.PI; return new Vector3((1 - Mathf.Cos(a)) * side, 0, -Mathf.Sin(a)) * r; }

    void Place(Transform[] to, Pack.Table p, Pack.Table q, Pack.Table s, float sink)
    {
        const float P = 1 / 4096f, S = 1 / 8192f; int n = to.Length; short[] a = p.h, b = q.h, c = s.h; float k = part, l = 1 - part;
        for (int i = 0; i < n; i++)
        {
            int x = (frame * n + i) * 3, y = x + n * 3, u = (frame * n + i) * 4, v = u + n * 4;
            var big = new Vector3(c[x] * l + c[y] * k, c[x + 1] * l + c[y + 1] * k, c[x + 2] * l + c[y + 2] * k) * S;
            to[i].localScale = big;
            if (big.x == 0) continue;
            var o = new Vector3(a[x] * l + a[y] * k, a[x + 1] * l + a[y + 1] * k, -(a[x + 2] * l + a[y + 2] * k)) * P;
            o.y += High(o) - sink;
            // from the map's way of turning to Unity's, see G.U
            to[i].SetLocalPositionAndRotation(o, new Quaternion(-(b[u] * l + b[v] * k), -(b[u + 1] * l + b[v + 1] * k), b[u + 2] * l + b[v + 2] * k, b[u + 3] * l + b[v + 3] * k).normalized);
        }
    }

    const int Neck = 3, Head = 4, Jaw = 5;         // among the bones of the monster

    void Beast(float now, float dt, float t, Vector3 eye)
    {
        Place(beast, beastAt, beastTurn, beastSize, 0);
        float free = G.Smooth(12.3f, 13.2f, now);
        if (free > 0)
        {
            // once it has screamed it breathes and turns its head after you, in small jerks
            Vector3 to = beastRoot.InverseTransformPoint(G.U(eye)) - beast[Head].localPosition, ahead = beast[Head].localRotation * Vector3.back;
            var want = new Vector2(Mathf.Clamp(G.Wrap(Mathf.Atan2(to.x, -to.z) - Mathf.Atan2(ahead.x, -ahead.z)), -1.2f, 1.2f), Mathf.Clamp(Mathf.Atan2(-to.y, new Vector2(to.x, to.z).magnitude) - Mathf.Asin(-ahead.y), -0.6f, 0.9f)) * free;
            if (dt <= 0 || Vector2.Distance(want, look) > 0.09f || Mathf.Repeat(now, 1.3f) < 0.3f) look = dt <= 0 ? want : Vector2.Lerp(look, want, 1 - Mathf.Exp(-dt * 13));
            Quaternion all = Quaternion.Euler(0, -look.x * Mathf.Rad2Deg, 0), half = Quaternion.Euler(0, -look.x * 0.5f * Mathf.Rad2Deg, 0); Vector3 at = beast[Head].localPosition; float breath = Mathf.Sin((now - Stands) * 1.7f) * 0.012f * free;
            var nod = Quaternion.AngleAxis(look.y * Mathf.Rad2Deg, all * beast[Head].localRotation * Vector3.left);
            beast[Neck].localRotation = half * beast[Neck].localRotation;
            beast[Head].localRotation = nod * all * beast[Head].localRotation;
            beast[Jaw].localPosition = at + nod * all * (beast[Jaw].localPosition - at) + Vector3.up * breath * 2; beast[Jaw].localRotation = nod * all * beast[Jaw].localRotation;
        }
        // its long body and its legs push out of it while it still lies on its hands; in the end the blood pulls it in, from the front to the back
        legs.grown = G.Smooth(8.1f, 10.5f, now); legs.hold = now > Sinks; legs.sink = Mathf.Clamp01((now - Sinks) / (Gone - 0.1f - Sinks));
        legs.Step(dt, transform.rotation, transform.position.y, now > Stands && now < Sinks ? G.U(eye) : null);
        Vector3 u = G.U(lamp); block.Clear(); block.SetVector(OverId, new Vector4(u.x, u.y, u.z, Mood.LampPower(t))); block.SetFloat(BloodId, Track(14)); monster.SetPropertyBlock(block); legs.skin.SetPropertyBlock(block);
        block.Clear(); block.SetFloat(GlowId, 0); block.SetColor("_Color", Monster.Dim); rings.SetPropertyBlock(block);
    }

    // Measures the ground, and lays the blood on it: the same flat triangles of one metre as the ground itself (Bumps.cs), so it fits without gaps.
    void Ground()
    {
        Vector3 mid = transform.TransformPoint(0, 0, -Middle); const int n = Cells + 1; gx = Mathf.RoundToInt(mid.x) - Cells / 2; gz = Mathf.RoundToInt(mid.z) - Cells / 2;
        var corners = new Vector3[n * n]; var uv = new Vector2[n * n]; var tris = new int[Cells * Cells * 6]; int c = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = gx + i, z = gz + j, high = World.FloorUnder(new Vector3(x, level + 0.5f, -z)); if (Mathf.Abs(high - level) > 0.3f) high = level;
                int k = j * n + i; ground[k] = high; corners[k] = new Vector3(x, high + 0.012f, z); var p = transform.InverseTransformPoint(corners[k]); uv[k] = new Vector2(p.x / Wide + 0.5f, (-p.z - Middle) / Wide + 0.5f);
                if (i < Cells && j < Cells) foreach (int q in new[] { k, k + n, k + n + 1, k, k + n + 1, k + 1 }) tris[c++] = q;
            }
        var mesh = stain.sharedMesh; if (mesh == null || mesh.name != "blood") { mesh = new Mesh { name = "blood" }; mesh.MarkDynamic(); stain.sharedMesh = mesh; }
        mesh.Clear(); mesh.vertices = corners; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        stain.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    // How much higher the ground is under a place of the scene than under the monkey.
    float High(Vector3 local)
    {
        Vector3 p = transform.TransformPoint(local); const int n = Cells + 1; float x = Mathf.Clamp(p.x - gx, 0, Cells - 0.001f), z = Mathf.Clamp(p.z - gz, 0, Cells - 0.001f); int i = (int)x, j = (int)z, k = j * n + i; float u = x - i, v = z - j;
        float a = ground[k], c = ground[k + n + 1], h = u > v ? a + (ground[k + 1] - a) * u + (c - ground[k + 1]) * v : a + (c - ground[k + n]) * u + (ground[k + n] - a) * v;
        return h - level;
    }
}
