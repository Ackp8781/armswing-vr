using System;
using System.Collections.Generic;
using UnityEngine;

// The way out. Some cubes of the playground stand turned the wrong way, others every round. Take hold of one with the grip and turn it until it fits; the watch on your wrist shows how many do. There is no hurry.
// When all of them fit, the world falls apart, and the mouth of the clown at the entrance is open for ten seconds. Everybody stays where they are when it begins, and whoever is not out by then is lost.
// The host decides; without a server this headset does.
public class Escape : MonoBehaviour
{
    public const int Count = 8;
    public const float Runs = 10, Gap = 4; // seconds: to get out, and until it begins again
    const float Reach = 0.42f, Gain = 2.4f, Twist = 1.4f, Apart = 14;
    public const float Near = 40; const int Close = 2; // so many cubes of each round are no farther from the mouth than this, so somebody can end near it
    public enum Phase : byte { Mend, Run, Over }

    [Serializable] public class Cube
    {
        public string name, sound; public Vector3 at; public float half;
        public Transform turn, look; public MeshCollider solid; public Renderer frame; public GameObject[] raw; // raw: what is to be seen of the inside, of the cube and of the hole
        [NonSerialized] public byte pose; [NonSerialized] public bool wrong, rests = true; [NonSerialized] public float jerk = 9, mine; [NonSerialized] public int hinge; [NonSerialized] public Vector3 way;
    }
    public Cube[] cubes;
    public Transform watch; public MeshFilter digits; public Renderer gate, mark; public Vector3 mouth; // mouth: the middle of the dark behind the teeth, in map coordinates
    public float thick;                            // how far the face of the watch is from the middle of the arm
    public Mood mood; public Camcorder film;

    // ---- the 24 ways a cube can lie. The first one is right.
    public static readonly Quaternion[] Poses = All();
    static Quaternion[] All()
    {
        var all = new List<Quaternion> { Quaternion.identity };
        for (int i = 0; i < all.Count; i++) foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward }) { var q = Quaternion.AngleAxis(90, axis) * all[i]; if (!all.Exists(o => Mathf.Abs(Quaternion.Dot(o, q)) > 0.99f)) all.Add(q); }
        return all.ToArray();
    }
    public static byte Nearest(Quaternion q) { int best = 0; for (int i = 1; i < Poses.Length; i++) if (Mathf.Abs(Quaternion.Dot(Poses[i], q)) > Mathf.Abs(Quaternion.Dot(Poses[best], q))) best = i; return (byte)best; }

    public Phase Now { get; private set; }
    public byte Seed { get; private set; }
    public float Left { get; private set; }        // seconds, while the world ends and until the next round
    public bool Out { get; private set; }          // you are through the mouth
    public float Broken { get; private set; }      // 0 to 1: how far the world has fallen apart
    public bool Ending => Now == Phase.Run;
    public bool Here => !Tunnels.In(loco.Head);     // you are in the playground. Nothing of this matters to those in the tunnels
    public bool Ends => Ending && Here;
    public event Action<byte> Below;               // you go down into the tunnels; the number of the round you come from
    public int Held { get; private set; } = -1;    // which cube you hold
    public readonly int[] chosen = new int[Count];
    public int Done { get { int n = 0; foreach (int i in chosen) if (cubes[i].pose == 0) n++; return n; } }
    public event Action Died;

    Net net; Locomotion loco; Mimic mimic; Arms arms; Bells bells; Grasp grasp; Ape ape; System.Random dice; MaterialPropertyBlock block;
    readonly HashSet<byte> gone = new HashSet<byte>(); readonly bool[] was = new bool[2]; readonly byte[] poses = new byte[Count];
    bool running, known, can; float tellIn, crashIn, beatIn; int hand, clicked, good, shownSecond = -1, shownDone = -1; float angle; Vector3 from, grabbed, arm; Quaternion fromTurn, start; Mesh face;
    static readonly int GlowId = Shader.PropertyToID("_Glow"), ColorId = Shader.PropertyToID("_Color"), BreakId = Shader.PropertyToID("_Break"), TickId = Shader.PropertyToID("_BreakTick"), MouthId = Shader.PropertyToID("_Mouth");

    bool Rules => !net.Running || net.Hosting;

    public void Begin(Net net, Locomotion loco, Mimic mimic, Arms arms, Bells bells, Grasp grasp, Ape ape, int seed)
    {
        this.net = net; this.loco = loco; this.mimic = mimic; this.arms = arms; this.bells = bells; this.grasp = grasp; this.ape = ape; dice = new System.Random(seed); block = new MaterialPropertyBlock();
        mood.cubes = new Mood.Glow[Count + 1];
        net.CubeTurned += (who, i, pose) =>
        {
            if (!Rules) return;
            if (i == 255) { if (Ending) gone.Add(who); return; }
            if (Now == Phase.Mend && i < Count && cubes[chosen[i]].pose != 0 && net.peers.TryGetValue(who, out var p) && p.Read(net.Clock, out var s) && Vector3.Distance(s.neck.p, cubes[chosen[i]].at) < 5) Lay(i, pose);
        };
        net.RoundIs += (phase, seed_, left, all) => { if (!Rules) Learn((Phase)phase, seed_, left, all); };
        NewRound();
    }

    // ---------------------------------------------------------------- the round

    void NewRound() { Put((byte)dice.Next(256)); Now = Phase.Mend; Left = 0; tellIn = 0; gone.Clear(); }

    // Turns the cubes of this round. Every headset works out the same ones from the same number.
    void Put(byte seed)
    {
        Seed = seed; Held = -1; var r = new System.Random(seed * 6151 + 29); var order = new List<int>(); for (int i = 0; i < cubes.Length; i++) order.Insert(r.Next(order.Count + 1), i);
        int n = 0;
        foreach (int i in order) if (n < Close && Vector3.Distance(cubes[i].at, mouth) < Near) chosen[n++] = i;
        for (float apart = Apart; n < Count && apart > -5; apart -= 5)
            foreach (int i in order) { if (n == Count) break; bool near = false; for (int k = 0; k < n; k++) near |= chosen[k] == i || Vector3.Distance(cubes[chosen[k]].at, cubes[i].at) < apart; if (!near) chosen[n++] = i; }
        // all of them, also those of the round before: whatever still shows that it was wrong has to go
        foreach (var c in cubes) { c.pose = 0; c.wrong = false; c.turn.localRotation = c.look.localRotation = Quaternion.identity; c.rests = true; c.solid.enabled = true; c.frame.enabled = false; foreach (var g in c.raw) g.SetActive(false); }
        for (int k = 0; k < Count; k++)
        {
            // it always lies on its side, one quarter turn away from the right way, and only turns about the one axis that leads back
            var c = cubes[chosen[k]]; c.hinge = r.Next(2) * 2; c.pose = Nearest(Way(c, r.Next(2) * 180 - 90)); c.wrong = true; c.jerk = 9; c.mine = 0; c.turn.localRotation = Poses[c.pose];
        }
        Physics.SyncTransforms();
    }

    void Learn(Phase phase, byte seed, float left, byte[] all)
    {
        bool fresh = !known || seed != Seed; if (fresh) Put(seed);
        for (int k = 0; k < Count; k++) { var c = cubes[chosen[k]]; if (all[k] == c.pose || !fresh && c.mine > 0) continue; if (fresh) { c.pose = all[k]; c.turn.localRotation = Poses[c.pose]; } else Lay(k, all[k]); }
        Left = left; if (!known) { known = true; Now = phase; Out = false; return; }
        if (phase != Now) Enter(phase);
    }

    void Enter(Phase next)
    {
        Now = next; tellIn = 0; Held = -1;
        if (next == Phase.Run)
        {
            Left = Runs; Out = false; crashIn = 0.6f; gone.Clear(); if (Rules) bells.Hush();
            if (Rules) foreach (var p in net.peers) if (p.Value.Read(net.Clock, out var s) && Tunnels.In(s.neck.p)) gone.Add(p.Key);
            shownSecond = -1; if (!Here) return; film.Tear(1); Sounds.Play("smash", null, 1, 0.6f); Sounds.Play("roar", mouth, 1, 0.7f, 25); Buzz.Both(1, 0.8f);
        }
        else if (next == Phase.Over) { Left = Gap; if (!Out && Here) Lose(); }
        else
        {
            if (Out) { Below?.Invoke(Seed); Sounds.Play("lampon", null, 0.8f, 0.7f); Buzz.Both(0.4f, 0.2f); }
            Out = false; if (Rules) NewRound(); else Left = 0;
        }
    }

    void Lose()
    {
        if (!can || mimic.Now != Mimic.State.You) return;
        Died?.Invoke(); mimic.Die(true);
    }

    void Leave_()
    {
        Out = true; gone.Add(net.MyNumber); if (!Rules) net.SendCube(255, 0);
        grasp.Tell("YOU GOT OUT", "", 4); Sounds.Play("close", null, 1, 0.6f); Sounds.Play("breath", null, 0.9f); Buzz.Both(0.8f, 0.5f);
    }

    // ---------------------------------------------------------------- turning

    // Lays a cube down in this way, after its turn on any headset.
    void Lay(int k, byte pose)
    {
        var c = cubes[chosen[k]]; if (c.pose == pose) return; c.pose = pose; tellIn = 0; if (Held == chosen[k]) Held = -1;
        Sounds.Play(c.sound, c.at, 1, 0.55f, 4); bells.Noise(c.at, 20);
        if (pose != 0) return;
        Sounds.Play("point", c.at, 1, 0.7f, 8); Sounds.Play("bang", c.at, 0.7f, 1.2f, 6); float far = Vector3.Distance(c.at, loco.Head); Buzz.Both(far < 6 ? 0.9f : 0.25f, 0.25f);
    }

    // Your grips, before the body moves: a hand that holds a cube does not push you. Only what your arm does turns it, not how your body sinks or slides meanwhile. hands: in your own space. free: these grips hold nothing else.
    public void Grab(Vector3?[] hands, Quaternion[] turns, bool[] free, bool may)
    {
        may &= Now == Phase.Mend && (!net.Running || Rules || known);
        for (int i = 0; i < 2; i++)
        {
            bool now = free[i] && hands[i] != null;
            if (now && !was[i] && may && Held < 0)
            {
                Vector3 at = G.U(loco.ToWorld(hands[i].Value)); int best = -1; float near = 1e9f;
                foreach (int c in chosen)
                {
                    var cube = cubes[c]; Vector3 p = cube.turn.parent.InverseTransformPoint(at); float most = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - cube.half;
                    if (cube.pose != 0 && most < Reach && most < near) { near = most; best = c; }
                }
                if (best >= 0)
                {
                    good = 1; foreach (int a in new[] { 90, 180, -90 }) if (Nearest(Way(cubes[best], a)) == cubes[best].pose) good = a > 0 ? -1 : 1;
                    Held = best; hand = i; angle = 0; grabbed = loco.ToWorld(hands[i].Value); arm = hands[i].Value; clicked = 0; var holder = cubes[best].turn.parent; from = holder.InverseTransformPoint(at); fromTurn = Quaternion.Inverse(holder.rotation) * G.U(loco.turn * turns[i]); start = Poses[cubes[best].pose];
                    Sounds.Play("soft", loco.ToWorld(hands[i].Value), 0.9f); Buzz.Hand(i, 0.6f, 0.05f);
                }
            }
            was[i] = now;
        }
        if (Held >= 0)
        {
            if (!may || !was[hand]) { if (may) Release(); else Held = -1; }
            else Turn(G.U(grabbed + loco.turn * (hands[hand].Value - arm)), G.U(loco.turn * turns[hand]));
        }
        if (arms != null) arms.clasp = Held >= 0 ? hand : -1;
        loco.busy[0] = Held >= 0 && hand == 0; loco.busy[1] = Held >= 0 && hand == 1;
    }

    static Vector3 Spin(Quaternion q) { q.ToAngleAxis(out float a, out var v); if (a > 180) a -= 360; return float.IsInfinity(v.x) ? Vector3.zero : v * a; }

    // The way of your hand round the middle of the cube counts, and how you twist it. It hangs on a hinge: along that it goes with your hand, and whatever you pull in another direction turns it the right way.
    void Turn(Vector3 at, Quaternion turned)
    {
        var c = cubes[Held]; var holder = c.turn.parent; Vector3 now = holder.InverseTransformPoint(at);
        Vector3 v = Spin(Quaternion.FromToRotation(from, now)) * Gain + Spin(Quaternion.Inverse(holder.rotation) * turned * Quaternion.Inverse(fromTurn)) * Twist;
        float along = v[c.hinge], across = Mathf.Sqrt(Mathf.Max(0, v.sqrMagnitude - along * along)); angle = Mathf.Clamp(along + good * Mathf.Max(0, across - 6) * 0.8f, -185, 185);
        int click = Mathf.RoundToInt(angle / 15); if (click != clicked) { clicked = click; Buzz.Hand(hand, 0.45f, 0.025f); Sounds.Play(c.sound, c.at, 0.45f, 0.75f, 2); }
        // it falls into place by itself
        float quarter = Quarter(angle); if (quarter != 0 && Mathf.Abs(angle - quarter) < 32 && Nearest(Way(c, quarter) * start) == 0) Release();
    }
    static Quaternion Way(Cube c, float a) { var v = Vector3.zero; v[c.hinge] = 1; return Quaternion.AngleAxis(a, v); }
    // A third of the way is enough: then it goes on by itself.
    static float Quarter(float a) => Mathf.Sign(a) * Mathf.Floor((Mathf.Abs(a) + 60) / 90) * 90;

    void Release()
    {
        var c = cubes[Held]; int k = Array.IndexOf(chosen, Held); c.turn.localRotation = Way(c, angle) * start; byte pose = Nearest(Way(c, Quarter(angle)) * start); Held = -1; Buzz.Hand(hand, 0.8f, 0.08f);
        if (pose == c.pose) return;
        if (!Rules) { net.SendCube((byte)k, pose); c.mine = 1; } // the host may need a moment to hear of it
        Lay(k, pose);
    }

    // ---------------------------------------------------------------- every frame

    // ready: you are in the playground. menu: you look at a menu; while you are alone the last seconds wait for you.
    public void Step(float dt, float t, Quaternion headTurn, bool ready, bool menu)
    {
        can = ready && mimic.Now != Mimic.State.Dead;
        if (net.Running != running) { running = net.Running; known = false; Out = false; Held = -1; Now = Phase.Mend; if (Rules) NewRound(); }
        bool on = Rules || net.Ready && known;
        if (on && (net.Running || ready && !menu))
        {
            float before = Left; Left = Mathf.Max(0, Left - dt);
            if (ready && Ends && !Out && Mathf.Ceil(Left) != Mathf.Ceil(before)) { Sounds.Play("heart", null, 1, 1); Buzz.Both(0.5f, 0.1f); }
            if (Ends && ready && !Out)
            {
                Vector3 h = loco.Head - mouth; if (Mathf.Abs(h.x) < 1.9f && h.z > -0.55f && h.y < 2) Leave_();
            }
            if (Rules)
            {
                if (Now == Phase.Mend && Done == Count) Enter(Phase.Run);
                else if (Ending)
                {
                    bool all = gone.Contains(net.MyNumber) || !Here; foreach (byte p in net.peers.Keys) all &= gone.Contains(p);
                    if (all) Left = Mathf.Min(Left, 1.5f); if (Left <= 0) Enter(Phase.Over);
                }
                else if (Now == Phase.Over && Left <= 0) Enter(Phase.Mend);
            }
        }
        if (net.Hosting && (tellIn -= dt) <= 0) { tellIn = 1; for (int k = 0; k < Count; k++) poses[k] = cubes[chosen[k]].pose; net.SendRound((byte)Now, Seed, Left, poses); }
        Look(dt, t, on);
    }

    void Look(float dt, float t, bool on)
    {
        for (int k = 0; k < Count; k++)
        {
            int i = chosen[k]; var c = cubes[i]; c.mine -= dt; bool held = Held == i; var want = held ? Way(c, angle) * start : Poses[c.pose];
            c.turn.localRotation = held ? want : Quaternion.RotateTowards(c.turn.localRotation, want, dt * 420);
            bool rests = !held && Quaternion.Angle(c.turn.localRotation, want) < 0.1f;
            if (rests != c.rests) { c.rests = rests; c.solid.enabled = rests; if (rests) { c.turn.localRotation = want; Physics.SyncTransforms(); } }
            // the wrong ones jerk now and then, so an ear can find them
            bool wrong = c.pose != 0 && on && Now == Phase.Mend;
            c.jerk += dt; if (wrong && !held && Sounds.Every(t, dt, 6.5f, 0.7f + k * 1.3f)) { c.jerk = 0; c.way = new Vector3((float)dice.NextDouble() - 0.5f, (float)dice.NextDouble() - 0.5f, (float)dice.NextDouble() - 0.5f).normalized; if (Vector3.Distance(c.at, loco.Head) < 30) { Sounds.Play("glitch", c.at, 0.9f, 0.7f, 4); Sounds.Play(c.sound, c.at, 0.9f, 0.5f, 4); } }
            c.look.localRotation = c.jerk < 0.6f ? Quaternion.AngleAxis(7 * Mathf.Sin(c.jerk * 34) * (1 - c.jerk / 0.6f), c.way) : Quaternion.identity;
            bool raw = c.pose != 0 || !rests; if (c.raw[0].activeSelf != raw) foreach (var g in c.raw) g.SetActive(raw);
            if (c.frame.enabled != wrong) c.frame.enabled = wrong;
            float shine = held ? 1.6f : 0.75f + 0.25f * Mathf.Sin(t * 1.7f + k); if (wrong) { block.Clear(); block.SetFloat(GlowId, shine); c.frame.SetPropertyBlock(block); }
            mood.cubes[k] = new Mood.Glow { at = c.at + new Vector3(0, c.half + 0.3f, 0), reach = 5, color = new Color(1, 0.06f, 0.04f) * (wrong ? 0.55f : 0) };
        }
        // the end of the world
        float much = Ends ? Mathf.Pow(1 - Left / Runs, 0.45f) : 0; Broken = Mathf.MoveTowards(Broken, much, dt * (much > Broken ? 2 : 0.8f));
        Shader.SetGlobalFloat(BreakId, Broken); Shader.SetGlobalFloat(TickId, Mathf.Floor(t * 2.5f)); bool open = Ends && !Out; Vector4 way = G.U(mouth); way.w = open ? 1 : 0; Shader.SetGlobalVector(MouthId, way); // w: show the way to it on the ground
        Sounds.Hold("escape", "escape", null, Ending && (Here || Out) ? Out ? 0.25f : Mathf.Lerp(0.35f, 1, (1 - Left / Runs) * 1.15f) : 0, 1, 1, true); // louder and louder
        if (Ends && !Out)
        {
            if ((crashIn -= dt) <= 0)
            {
                crashIn = Mathf.Lerp(0.8f, 0.34f, much); Vector3 at = loco.Head + G.Turn(G.Up, (float)dice.NextDouble() * 6.283f) * G.Forward * (4 + 9 * (float)dice.NextDouble());
                Sounds.Play(dice.Next(3) switch { 0 => "smash", 1 => "bang", _ => "thunder" }, at, 0.5f + 0.4f * much, 0.5f + 0.2f * (float)dice.NextDouble(), 5); Buzz.Both(0.3f + 0.5f * much, 0.15f);
            }
            if ((beatIn -= dt) <= 0) { beatIn = 0.5f; film.Tear(0.6f); }
        }
        grasp.Shut = Mathf.MoveTowards(grasp.Shut, Out ? 1 : 0, dt * (Out ? 5 : 1.5f));
        if (gate.enabled != open) gate.enabled = mark.enabled = open;
        if (open) { block.Clear(); block.SetColor(ColorId, new Color(1, 0.97f, 0.9f, G.Smooth(0, 0.8f, Runs - Left) * (0.85f + 0.15f * Mathf.Sin(t * 5)))); gate.SetPropertyBlock(block); block.Clear(); block.SetColor(ColorId, new Color(1, 0.16f, 0.08f, G.Smooth(0, 0.5f, Runs - Left) * (0.8f + 0.2f * Mathf.Sin(t * 8)))); mark.SetPropertyBlock(block); }
        mood.cubes[Count] = new Mood.Glow { at = mouth + new Vector3(0, 0.2f, -1.2f), reach = 20, color = open ? new Color(1, 0.95f, 0.85f) * 2.4f : Color.clear };
        Watch(on);
    }

    // ---------------------------------------------------------------- the watch

    int Arm => arms != null && arms.Mine != null && arms.Mine.way >= Arms.Way.Off && arms.Mine.side == 0 ? 1 : 0; // it changes over to the arm you have left

    void Watch(bool on)
    {
        bool shows = on && Here && ape.gameObject.activeInHierarchy; if (watch.gameObject.activeSelf != shows) watch.gameObject.SetActive(shows); if (!shows) return;
        int i = Arm; var palm = ape.Palm(i); Vector3 wrist = G.U(Ape.WristOf(palm)), along = (wrist - ape.fore[i].position).normalized, back = Vector3.ProjectOnPlane(G.U(palm.q * G.Up), along).normalized;
        // as on any watch, three o'clock points to the hand when it is on the left arm
        Vector3 right = i == 0 ? along : -along; watch.SetPositionAndRotation(wrist - along * 0.045f, Quaternion.LookRotation(-back, Vector3.Cross(-back, right)));
        int second = Now == Phase.Run ? Mathf.CeilToInt(Left) : -2, done = Done; if (second == shownSecond && done == shownDone) return;
        shownSecond = second; shownDone = done; Draw(second, done);
    }

    // Which of the seven strokes each digit has: top, upper right, lower right, bottom, lower left, upper left, middle.
    static readonly byte[] Strokes = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
    readonly List<Vector3> spots = new List<Vector3>(), sides = new List<Vector3>(); readonly List<int> tris = new List<int>();

    void Box(float x, float y, float w, float h)
    {
        int k = spots.Count; float z = -thick; spots.Add(new Vector3(x - w / 2, y - h / 2, z)); spots.Add(new Vector3(x + w / 2, y - h / 2, z)); spots.Add(new Vector3(x + w / 2, y + h / 2, z)); spots.Add(new Vector3(x - w / 2, y + h / 2, z));
        for (int i = 0; i < 4; i++) sides.Add(Vector3.back); foreach (int i in new[] { 0, 2, 1, 0, 3, 2 }) tris.Add(k + i);
    }
    void Digit(int n, float x, float y)
    {
        const float W = 0.0095f, H = 0.0095f, S = 0.0026f; int s = Strokes[n];
        if ((s & 1) != 0) Box(x, y + H, W - S, S); if ((s & 64) != 0) Box(x, y, W - S, S); if ((s & 8) != 0) Box(x, y - H, W - S, S);
        if ((s & 2) != 0) Box(x + W / 2, y + H / 2, S, H - S * 0.4f); if ((s & 4) != 0) Box(x + W / 2, y - H / 2, S, H - S * 0.4f); if ((s & 16) != 0) Box(x - W / 2, y - H / 2, S, H - S * 0.4f); if ((s & 32) != 0) Box(x - W / 2, y + H / 2, S, H - S * 0.4f);
    }
    void Draw(int second, int done)
    {
        spots.Clear(); sides.Clear(); tris.Clear(); const int Row = Count / 2;
        if (second >= 0) { Digit(second / 10 % 10, -0.0085f, 0); Digit(second % 10, 0.0085f, 0); } // the seconds that are left
        // one square for each cube in two rows, filled when it fits
        else for (int k = 0; k < Count; k++) { float x = (k % Row - (Row - 1) / 2f) * 0.0135f, y = k < Row ? 0.0068f : -0.0068f; const float A = 0.0092f, B = 0.0013f; if (k < done) Box(x, y, A, A); else { Box(x, y + A / 2, A, B); Box(x, y - A / 2, A, B); Box(x - A / 2, y, B, A); Box(x + A / 2, y, B, A); } }
        if (face == null) { face = new Mesh { name = "watch digits" }; face.MarkDynamic(); digits.sharedMesh = face; }
        face.Clear(); face.SetVertices(spots); face.SetNormals(sides); face.SetUVs(0, new Vector2[spots.Count]); face.SetTriangles(tris, 0); face.bounds = new Bounds(Vector3.zero, Vector3.one * 0.3f);
    }
}
