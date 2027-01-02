using System.Collections.Generic;
using UnityEngine;

// The task of the game: four bells hang somewhere in the dark, at other places every round. Strike them all and the lamps burn again for a while.
// Everybody hears each bell, and so does the thing that hunts here. It knows nothing but what it sees and hears: it runs after whoever that is, or to where it was, very fast, on twelve legs and over everything solid. After a while it crawls into somebody instead of killing them (Nest.cs), and then nothing hunts until it comes out again.
// The host decides where the bells are and what the hunter does; without a server this headset does.
public class Bells : MonoBehaviour
{
    public const int Count = 4;
    public const float Calm = 45, Touch = 0.32f, Seeing = 18, Fast = 7.4f, Spared = 16; // Fast: how fast it runs, in metres a second, a little faster than a player can fling himself. Spared: seconds in which it leaves those alone it has just killed; for the first seven they are dead, see Mimic.Die
    public const int Enough = 3;                   // after so many kills it has had enough
    public float shortest = 45, longest = 80;      // or after so many seconds
    public Transform[] posts, hung;                // a post with its bell; hung turns round the place where the bell hangs
    public Renderer[] metal;
    public Vector3[] spots; public float[] ways;   // all the places where a post can stand, in map coordinates
    public Monster beast;
    public Vector3[] lamps;
    public Mood mood; public Camcorder camera_;

    public byte Seed { get; private set; }
    public byte Rung { get; private set; }         // one bit for each bell
    public float Rest { get; private set; }        // seconds of light that are left
    public bool Out { get; private set; }          // the hunter is there
    public Vector3 Where { get; private set; }     // on the surface under its hips, as this headset was told
    public Quaternion Way { get; private set; } = Quaternion.identity; // up is out of that surface, and +z the way it runs
    public Crawl crawl; [System.NonSerialized] public Nest nest; [System.NonSerialized] public Burst burst;
    public bool Still { get; private set; }        // it does not get any further
    public Vector3 Bell(int i) => G.U(hung[i].position) - new Vector3(0, 0.26f, 0);
    public int Done { get { int n = 0; for (int i = 0; i < Count; i++) n += Rung >> i & 1; return n; } }

    struct Person { public byte number; public Vector3 head, look, go; public float pace; } // go: where to, in metres a second
    readonly List<Person> people = new List<Person>();
    readonly Dictionary<byte, float> spared = new Dictionary<byte, float>(); readonly List<byte> names = new List<byte>();
    readonly Vector3?[] before = new Vector3?[2];
    readonly float[] swing = new float[Count], struck = new float[Count];
    readonly int[] places = new int[Count];
    Net net; Locomotion loco; Mimic mimic; Others others; Grasp grasp; System.Random dice;
    MaterialPropertyBlock block; static readonly int GlowId = Shader.PropertyToID("_Glow");
    bool running, known, can; float tellIn, sendIn, heard = 99, beatIn, crackIn, growlIn, level = 0.36f, safe;
    // the hunter, only on the headset that decides
    public readonly Route route = new Route(); Vector3 mid, feet, heading = G.Forward, up = Vector3.up, stuckAt, target, comesAt; byte prey; float life, wakeIn = -1, wakeFor, rest = FirstRest, speed, stuck, close, planIn, pause, comesIn = -1, comesYaw, nobody; int kills; const float FirstRest = 25, Above = 0.42f;

    bool Rules => !net.Running || net.Hosting;
    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    public void Begin(Net net, Locomotion loco, Mimic mimic, Others others, Grasp grasp, int seed)
    {
        this.net = net; this.loco = loco; this.mimic = mimic; this.others = others; this.grasp = grasp; dice = new System.Random(seed); block = new MaterialPropertyBlock();
        crawl = new Crawl(beast); beast.gameObject.SetActive(false); mood.bells = new Mood.Glow[Count];
        net.BellTouched += (who, i) => { if (Rules && net.peers.TryGetValue(who, out var p) && p.Read(net.Clock, out var s) && Vector3.Distance(s.neck.p, Bell(i)) < 4) Strike(i, who); };
        net.BellsAre += (seed_, rung, rest_) => { if (!Rules) Learn(seed_, rung, rest_); };
        net.Lurks += (at, way) => { if (!Rules && (nest == null || !nest.Shows)) Show(at, way); };
        net.Got += Gotten;
        NewRound();
    }

    // ---------------------------------------------------------------- the bells

    void NewRound() { route.Forget(); Put((byte)dice.Next(256)); Rung = 0; Rest = 0; tellIn = 0; }

    // Hangs the bells where they are in this round. Every headset works out the same places from the same number.
    void Put(byte seed)
    {
        Seed = seed; var r = new System.Random(seed * 7919 + 13); var order = new List<int>(); for (int i = 0; i < spots.Length; i++) order.Add(i);
        for (int i = 0; i < Count; i++)
        {
            int k = r.Next(order.Count); places[i] = order[k]; order.RemoveAt(k); Vector3 at = spots[places[i]];
            G.Place(posts[i], at, G.Turn(G.Up, ways[places[i]])); swing[i] = 0; struck[i] = 99;
            mood.bells[i] = new Mood.Glow { at = Bell(i), reach = 5, color = new Color(1, 0.30f, 0.08f) };
        }
        Physics.SyncTransforms();
    }

    void Learn(byte seed, byte rung, float rest_)
    {
        bool fresh = !known || seed != Seed; if (fresh) Put(seed);
        for (int i = 0; i < Count; i++) if ((rung >> i & 1) != 0 && (Rung >> i & 1) == 0 && !fresh) Toll(i);
        if (rest_ > 0 && Rest <= 0 && known) Light();
        Rung = rung; Rest = rest_; known = true;
    }

    void Toll(int i)
    {
        struck[i] = 0; heard = 0;
        Sounds.Play("bell", Bell(i), 1, 1.0f, 14); if (Up) Buzz.Both(0.35f, 0.25f);
    }
    bool Up => !Tunnels.In(loco.Head);             // you are in the playground, where the bells are
    void Light() { if (!Up) return; Sounds.Play("lampon", null, 0.9f, 0.8f); Sounds.Play("bell", null, 0.7f, 0.5f); Buzz.Both(0.5f, 0.4f); }

    // On the deciding headset: this player has struck a bell.
    void Strike(int i, byte who)
    {
        if ((Rung >> i & 1) != 0 || Rest > 0) return;
        Rung |= (byte)(1 << i); tellIn = 0; Toll(i);
        if (Done == Count) { Rest = Calm; Leave(); wakeIn = -1; Light(); }
        else if (!Out) { target = Bell(i); wakeIn = Between(3, 6); wakeFor = 6; lured = true; }
        else Noise(Bell(i), 200);
    }

    // ---------------------------------------------------------------- every frame

    // hands: in the player's own space. ready: the player is in the playground.
    public void Step(float dt, float t, Quaternion headTurn, Vector3?[] hands, bool ready, bool menu)
    {
        can = ready && mimic.Now != Mimic.State.Dead; safe -= dt; heard += dt;
        if (net.Running != running) { running = net.Running; known = false; Leave(); wakeIn = comesIn = -1; rest = FirstRest; kills = 0; life = Between(shortest, longest); spared.Clear(); if (nest != null) nest.End(); if (Rules) NewRound(); }
        if (!Rules && !net.Ready) { Look(dt, t); return; }
        for (int i = 0; i < 2; i++)
        {
            Vector3? now = ready && hands[i] != null ? loco.ToWorld(hands[i].Value) : null;
            if (now != null && before[i] != null && dt > 0)
            {
                Vector3 went = now.Value - before[i].Value; float speed = went.magnitude / dt;
                // the whole way of the hand counts, or a quick one would jump over the bell
                if (speed is > 0.35f and < 40) for (int b = 0; b < Count; b++)
                {
                    Vector3 p = before[i].Value + went * Mathf.Clamp01(Vector3.Dot(Bell(b) - before[i].Value, went) / Mathf.Max(went.sqrMagnitude, 1e-6f));
                    if (Vector3.Distance(p, Bell(b)) > Touch || struck[b] < 0.6f) continue;
                    bool fresh = (Rung >> b & 1) == 0 && Rest <= 0; swing[b] = Mathf.Min(0.7f, 0.2f + speed * 0.12f); Buzz.Hand(i, 0.9f, 0.12f);
                    if (fresh) { if (Rules) Strike(b, net.MyNumber); else { net.SendBell((byte)b); struck[b] = 0; } }
                    else { struck[b] = 0; Sounds.Play("metal", Bell(b), 0.5f, 0.8f, 2); }
                }
            }
            before[i] = now;
        }
        if (Rest > 0) { Rest = Mathf.Max(0, Rest - dt); if (Rest == 0 && Rules) { NewRound(); if (Up) { Sounds.Play("lampoff", null, 0.9f, 0.6f); Buzz.Both(0.4f, 0.2f); } } }
        if (Rules)
        {
            Gather(headTurn, dt); Hunt(dt);
            if (net.Hosting && (tellIn -= dt) <= 0) { tellIn = 2; net.SendBells(Seed, Rung, Rest); }
            if (net.Hosting && Out && (sendIn -= dt) <= 0) { sendIn = 0.05f; net.SendLurk(feet, Frame); }
            if (Out) Show(feet, Frame);
        }
        else if (Out && (sendIn += dt) > 0.8f) Out = false; // nothing heard from it: it has gone
        Look(dt, t);
    }

    // What can be seen, heard and felt of all this.
    void Look(float dt, float t)
    {
        level = Mathf.MoveTowards(level, Rest > 0 ? 1.15f : Out ? Mathf.Lerp(0.08f, 0.30f, (Vector3.Distance(Where, loco.Head) - 5) / 15) : 0.36f, dt * 0.9f); Mood.Level = level;
        for (int i = 0; i < Count; i++)
        {
            struck[i] += dt; swing[i] *= Mathf.Exp(-dt * 0.7f); bool waits = (Rung >> i & 1) == 0 && Rest <= 0;
            hung[i].localRotation = Quaternion.Euler(0, 0, (Mathf.Sin(struck[i] * 5.5f) * swing[i] + Mathf.Sin(t * 1.1f + i) * 0.05f) * Mathf.Rad2Deg);
            float shine = (waits ? 0.10f + 0.05f * Mathf.Sin(t * 1.3f + i * 2) : 0) + 0.5f * Mathf.Exp(-struck[i] * 1.5f);
            block.Clear(); block.SetFloat(GlowId, shine); metal[i].SetPropertyBlock(block); mood.bells[i].color = new Color(1, 0.30f, 0.08f) * (waits ? 0.30f : 0);
            // the ones that wait creak in the wind, so an ear can find them
            if (waits && Sounds.Every(t, dt, 9, 1 + i * 2.1f) && Vector3.Distance(Bell(i), loco.Head) < 22) Sounds.Play("creak", Bell(i), 0.8f, 1.35f, 3);
        }
        if (heard - dt < 2.2f && heard >= 2.2f && Rest <= 0 && Up) { Sounds.Play("moan", null, 0.5f, 0.55f); Buzz.Both(0.2f, 0.5f); }

        bool shows = Out || nest != null && nest.Shows; if (beast.gameObject.activeSelf != shows) beast.gameObject.SetActive(shows);
        Mood.Weak = Mathf.MoveTowards(Mood.Weak, Out ? Mathf.InverseLerp(14, 3, Vector3.Distance(Where, loco.Head)) : 0, dt);
        // its music goes with it, quietly, and is gone when you are far away; it comes and goes slowly, and other music goes first
        float around = Vector3.Distance(Where, loco.Head); song = Mathf.MoveTowards(song, Out && mimic.Hunt <= 0 && !mimic.stare.On ? 1 : 0, dt * 0.6f); Sounds.Hold("theme", "theme", Where + Vector3.up, song * Song * G.Smooth(38, 20, around), 1, 4);
        if (!Out) { told = false; if (!shows) crawl.Forget(); return; } // while it gets into somebody, Nest.cs moves it
        // where it came out of somebody it goes on with the same body
        if (burst != null && burst.Busy && burst.leaves && !burst.Left)
        {
            if (burst.Now < Burst.Stands - 1) { beast.gameObject.SetActive(false); return; }
            burst.Leave(); crawl.Forget(); crawl.Step(0, t, Where, Way * Vector3.up, Way * G.Back, 0, loco.Head, Mood.LampPower(t)); beast.legs.Copy(burst.legs); Sounds.Play("roar", Where + Vector3.up, 1, 0.8f, 12); Buzz.Both(0.6f, 0.4f);
        }
        beast.gulp = Vector4.zero; crawl.pitch = null; crawl.grip = 0; crawl.gape = -1; beast.lamp = Lamp(Where); Vector3 n = Way * Vector3.up; float far = Vector3.Distance(crawl.At + n, loco.Head);
        crawl.Step(dt, t, Where, n, Way * G.Back, Still && n.y > 0.8f ? 0 : 1, loco.Head, Mood.LampPower(t));
        // it has noticed somebody, and starts to run
        if (dt > 0) { pace = Mathf.Lerp(pace, Mathf.Min(Vector3.Distance(Where, paceAt) / dt, 20), 1 - Mathf.Exp(-dt * 6)); paceAt = Where; } bool runs = pace > (ran ? 3.4f : 4.4f); noticed -= dt;
        if (runs && !ran && noticed <= 0) { noticed = 6; Sounds.Play("growl", crawl.At + n, 1, 1.15f, 12); Sounds.Play("neck", crawl.At + n, 1, 0.6f, 6); Sounds.Play("shriek", crawl.At + n, 1, 0.72f, 12); if (far < 20) Buzz.Both(0.7f * (1 - far / 28), 0.25f); } ran = runs;
        // it lets go, or lands again
        bool flies = n.y > 0.7f && !Physics.CheckSphere(G.U(Where + n * Above), 1, 1, QueryTriggerInteraction.Ignore); if (flies && !flew) Sounds.Play("snarl", crawl.At + n, 1, 1.1f, 10); else if (!flies && flew) { Sounds.Play("land", Where, 1, 0.7f, 6); if (far < 12) Buzz.Both(0.8f * (1 - far / 12), 0.12f); } flew = flies;
        // what it does, you hear: it snarls while it runs after somebody, chatters while it looks for somebody, hisses when it stops, scratches where it climbs, and gurgles when it is close
        Vector3 mouth = crawl.At + n; climbs = n.y < 0.6f;
        if (Still && !stood) hissIn = 0.25f; stood = Still; if (hissIn > 0 && (hissIn -= dt) <= 0 && Still) { Sounds.Play("hiss", mouth, 0.9f, 0.8f, 5); if (far < 9) Buzz.Both(0.35f * (1 - far / 9), 0.25f); }
        if ((callIn -= dt) <= 0) { callIn = (runs ? 1.3f : 2.2f) + 1.6f * Mathf.PerlinNoise(t, 6.7f); if (runs) Sounds.Play("snarl", mouth, 0.9f, 0.85f, 7); else Sounds.Play("chitter", mouth, 0.8f, 0.75f, 4); }
        if (climbs && !Still && (clawIn -= dt) <= 0) { clawIn = 0.28f; Sounds.Play("claw", Where, 0.7f, 0.7f, 3.5f); if (far < 7) Buzz.Both(0.3f * (1 - far / 7), 0.04f); }
        if (far < 7 && (gurgleIn -= dt) <= 0) { gurgleIn = 2.6f + 2 * Mathf.PerlinNoise(t, 3.3f); Sounds.Play("gurgle", mouth, 0.8f, 0.7f, 2.5f); }
        // you hear it come: its breath, its many feet, and its voice
        Sounds.Hold("lurk", "breath", crawl.At + n, Still ? 0.4f : 0.7f, Still ? 0.62f : 0.85f, 3);
        if (!Still && (crackIn -= dt) <= 0) { crackIn = 0.42f; Sounds.Play("neck", crawl.At + n, 0.6f, 0.7f, 2.5f); if (far < 10) Buzz.Both(0.35f * (1 - far / 10), 0.05f); }
        if ((growlIn -= dt) <= 0) { growlIn = 3.5f + 3 * Mathf.PerlinNoise(t, 4.1f); Sounds.Play("growl", crawl.At + n, 1, 0.65f + 0.2f * Mathf.PerlinNoise(t, 9.3f), 7); }
        if (far < 16 && mimic.Hunt <= 0 && (beatIn -= dt) <= 0) { beatIn = Mathf.Lerp(0.38f, 1.0f, far / 16); Sounds.Play("heart", null, 1 - far / 24, 1); Buzz.Both(0.45f - far * 0.022f, 0.09f); }
    }

    public Vector3 Lamp(Vector3 at) { Vector3 lamp = lamps[0]; foreach (var l in lamps) if ((l - at).sqrMagnitude < (lamp - at).sqrMagnitude) lamp = l; return lamp; }

    bool told, ran, flew, stood, climbs; float song, hissIn, callIn, clawIn, gurgleIn; public const float Song = 0.42f; // Song: how loud its music is right beside it
    float pace, noticed; Vector3 paceAt;
    void Show(Vector3 at, Quaternion way)
    {
        float moved = Vector3.Distance(at, Where); bool first = !Out || !told; Out = told = true;
        // it was somewhere else a moment ago: the picture tears
        if (!first && moved > 2.5f && Vector3.Distance(at, loco.Head) < Seeing) { camera_.Tear(1); Sounds.Play("neck", at, 1, 0.5f, 4); Buzz.Both(0.6f, 0.15f); }
        if (!Rules) { sendIn = 0; Still = first || moved < 0.02f; } // its step since the last message
        Where = at; Way = way;
    }

    // ---------------------------------------------------------------- the hunter, only where it is decided

    // How fast somebody moves. A jump from one place to another does not count.
    float Pace(byte number, Vector3 at, float dt)
    {
        if (!paces.TryGetValue(number, out var was)) was = (at, 0); float now = dt > 0 ? Vector3.Distance(at, was.at) / dt : 0;
        goes.TryGetValue(number, out var go); goes[number] = now > 30 || dt <= 0 ? Vector3.zero : Vector3.Lerp(go, (at - was.at) / dt, 1 - Mathf.Exp(-dt * 8));
        float pace = now > 30 ? 0 : Mathf.Lerp(was.pace, now, 1 - Mathf.Exp(-dt * 5)); paces[number] = (at, pace); return pace;
    }

    // Whoever is in the tunnels is out of its reach.
    void Gather(Quaternion headTurn, float dt)
    {
        people.Clear();
        if (can && Up && loco.Head.y > -20) people.Add(new Person { number = net.MyNumber, head = loco.Head, look = loco.turn * headTurn * G.Forward, pace = Pace(net.MyNumber, loco.Head, dt), go = goes[net.MyNumber] });
        foreach (var p in net.peers) if (p.Value.Read(net.Clock, out var s) && s.neck.p.y > -20 && !Tunnels.In(s.neck.p) && !others.Hidden(p.Value)) people.Add(new Person { number = p.Key, head = s.neck.p + new Vector3(0, 0.22f, 0), look = s.head * G.Forward, pace = Pace(p.Key, s.neck.p, dt), go = goes[p.Key] });
    }

    bool Seen(Vector3 at)
    {
        foreach (var p in people)
        {
            Vector3 to = at + new Vector3(0, 1.6f, 0) - p.head; float far = to.magnitude;
            if (far > Seeing || far > 0.1f && Vector3.Dot(to / far, p.look) < 0.5f) continue;
            if (!World.Sweep(p.head, at + new Vector3(0, 2.1f, 0), 0.03f, out _) || !World.Sweep(p.head, at + new Vector3(0, 1.1f, 0), 0.03f, out _)) return true;
        }
        return false;
    }

    static bool Room(Vector3 at) => !Tunnels.In(at) && Tunnels.Fits(at, 1) && World.Clear(at + new Vector3(0, 1.1f, 0), 0.4f) && World.Clear(at + new Vector3(0, 1.9f, 0), 0.4f);
    static Vector3 Ground(Vector3 at, float from) { at.y = from; at.y = World.FloorUnder(at); return at; }

    // A place round somebody where it can stand and nobody sees it.
    bool Hide(Vector3 round, float near, float far, out Vector3 at)
    {
        for (int i = 0; i < 6; i++)
        {
            at = Ground(round + G.Turn(G.Up, Between(0, 6.283f)) * G.Forward * Between(near, far), 1.5f);
            if (Room(at) && !Seen(at)) { foreach (var p in people) if (Flat(p.head - at) < near * 0.8f) goto next; return true; }
            next:;
        }
        at = default; return false;
    }


    // It has heard something there and comes to look.
    public void Wake(Vector3 near) { target = near; wakeIn = 0; wakeFor = 6; lured = true; }
    void Leave() { Out = false; rest = 20; Still = true; comesIn = -1; }
    // Nothing hunts while the world ends, see Escape.cs.
    public void Hush() { Leave(); wakeIn = -1; if (nest != null && nest.Now == Nest.Stage.Enters) nest.End(); } // and nobody is held
    // It was inside somebody who is not there any more.
    public void Return(float later) { if (!Out) { rest = later; kills = 0; life = Between(shortest, longest); } }
    // It has come out of somebody here, and stands there after so many seconds. That one is left alone for a moment, like everybody it has killed.
    public void Emerge(Vector3 at, float yaw, float later, byte who) { if (Tunnels.In(at)) return; spared[who] = later + 7; comesAt = at; comesYaw = yaw; comesIn = later; kills = 0; life = Between(shortest, longest); }

    Quaternion Frame { get { Vector3 w = Vector3.ProjectOnPlane(heading, up); if (w.sqrMagnitude < 0.01f) w = Vector3.ProjectOnPlane(Way * G.Back, up); if (w.sqrMagnitude < 0.01f) w = Vector3.ProjectOnPlane(new Vector3(0.3f, 0.9f, 0.1f), up); return Quaternion.LookRotation(w, up); } }

    void Come(Vector3 at, float yaw, float stands)
    {
        wakeIn = comesIn = -1; feet = stuckAt = at; mid = at + new Vector3(0, Above, 0); up = Vector3.up; heading = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); speed = stuck = close = planIn = nobody = goalAge = looks = 0; since = 99; searches = 0; knows = roams = false; pause = stands; route.way.Clear(); Air = false; leapIn = 1; Out = true; told = false; Still = true;
        if (life <= 0) life = Between(shortest, longest);
    }

    // ---------------------------------------------------------------- its eyes and ears

    public const float Sees = 20, Roams = 2.8f;    // metres; and how fast it goes while it knows of nobody
    public System.Func<byte, float> Voice;         // how loud this player speaks right now, 0 to 1
    bool lured, knows, roams; Vector3 trace, roam; float since = 99, senseIn, looks, goalAge; int searches, drops; // trace: where the last one was that it has seen or heard; since: how long ago
    public bool Aware => Out && since < Loses; public bool Knows => knows; public byte Prey => prey; const float Loses = 1.2f; // for so long it still knows where somebody is who has gone out of its sight
    readonly Dictionary<byte, Vector3> goes = new Dictionary<byte, Vector3>();
    readonly Dictionary<byte, (Vector3 at, float pace)> paces = new Dictionary<byte, (Vector3, float)>();

    // How far it can be heard what somebody does: whoever speaks is heard far, and whoever runs; who creeps or stands still only when it is so near that it hears them breathe.
    float Loudness(Person p)
    {
        float voice = Voice?.Invoke(p.number) ?? 0, far = voice > 0 ? 12 + 18 * voice : 0;
        return Mathf.Max(2.6f, far, Mathf.Clamp((p.pace - 1.5f) * 4.5f, 0, 16));
    }

    void Sense(float dt)
    {
        since += dt; if ((senseIn -= dt) > 0) return; senseIn = 0.1f;
        float best = 0; Person found = default; Vector3 eye = mid + up * 0.55f;
        foreach (var p in people)
        {
            if (spared.ContainsKey(p.number)) continue;
            Vector3 to = p.head - eye; float far = to.magnitude, score = 0, ear = Loudness(p); bool mine = p.number == prey && since < Loses;
            if (ear > far) score = 1 - far / ear;
            // it looks where it runs, and hardly lets somebody out of its eyes whom it follows already
            if (far < Sees && Vector3.Dot(to / Mathf.Max(far, 0.01f), heading) > (mine ? -0.2f : 0.35f) && !World.Sweep(eye, p.head, 0.04f, out _)) score = Mathf.Max(score, 1.5f - far / Sees);
            if (score <= 0) continue;
            if (mine) score += 0.35f; if (score > best) { best = score; found = p; }
        }
        if (best <= 0) return;
        prey = found.number; since = 0; trace = found.head - new Vector3(0, 0.25f, 0); knows = true; searches = 3; looks = goalAge = 0;
    }

    // Something makes a noise here that can be heard this far. It goes and looks, unless it is after somebody.
    public void Noise(Vector3 at, float far)
    {
        if (!Rules || !Out || since < Loses || Vector3.Distance(at, mid) > far) return;
        trace = at; knows = true; searches = 3; looks = goalAge = planIn = 0;
    }

    // Where to look next: round the place where somebody was, and after that anywhere, mostly where there is something to do.
    Vector3 Further()
    {
        bool near = searches-- > 0;
        for (int i = 0; i < 12; i++)
        {
            Vector3 round = near ? trace : i < 8 && dice.Next(3) > 0 ? spots[dice.Next(spots.Length)] : new Vector3(Between(-50, 50), 0, Between(-50, 50));
            Vector3 at = Ground(round + G.Turn(G.Up, Between(0, 6.283f)) * G.Forward * Between(near ? 3 : 1.5f, near ? 9 : 5), 1.5f);
            if (Room(at) && Flat(at - mid) > 2.5f) return at + new Vector3(0, 0.6f, 0);
        }
        return mid + heading * 3;
    }

    void Hunt(float dt)
    {
        names.Clear(); names.AddRange(spared.Keys); foreach (byte k in names) if ((spared[k] -= dt) <= 0) spared.Remove(k);
        if (!Out)
        {
            if (comesIn > 0) { if ((comesIn -= dt) <= 0) Come(comesAt, comesYaw, 0.7f); return; }
            if (Rest > 0 || people.Count == 0 || nest != null && nest.Busy) return;
            if ((rest -= dt) <= 0 && wakeIn < 0) { Wake(people[dice.Next(people.Count)].head); lured = false; }
            if (wakeIn < 0 || (wakeIn -= dt) > 0) return;
            wakeIn = 0;
            // nobody has made a noise: then it does not know of anybody either, and comes from further away
            if (Hide(target, lured ? 12 : 20, lured ? 19 : 32, out var at))
            {
                Vector3 to = target - at; Come(at, lured ? Mathf.Atan2(to.x, to.z) : Between(0, 6.283f), 0.6f); if (lured) { trace = target; knows = true; searches = 3; }
                Sounds.Play("growl", at + Vector3.up, 1, 0.6f, 8);
            }
            else if ((wakeFor -= dt) <= 0) { wakeIn = -1; rest = 3; }
            return;
        }
        life -= dt; pause -= dt; leapIn -= dt; Still = true; if (Air) { Fall(dt); Still = false; }
        // somebody who reads a menu is not there for a moment
        if (Company()) nobody = 0; else if ((nobody += dt) > 20) { Leave(); return; }
        if (pause <= 0) Sense(dt);
        // whoever it runs into, it has
        bool sure = false; Person it = default;
        foreach (var p in people)
        {
            if (p.number == prey && since < Loses) { sure = true; it = p; }
            if (pause <= 0 && !spared.ContainsKey(p.number) && Reaches(p)) { Take(p.number); return; }
        }
        if (sure) trace = it.head - new Vector3(0, 0.25f, 0);
        if (pause > 0 || Air) return;
        // it stands and looks round
        if (!sure && looks > 0) { looks -= dt; speed = 0; Turn(G.Turn(G.Up, 0.6f) * heading, dt * 0.4f); return; }
        if (!knows && !roams) { roam = Further(); roams = true; goalAge = planIn = 0; }
        Vector3 goal = knows ? trace : roam; if (sure) { if (leapIn <= 0 && Leap(it)) return; goal += Vector3.ClampMagnitude(new Vector3(it.go.x, 0, it.go.z), 7) * Mathf.Clamp(Flat(goal - mid) / 20, 0, 0.3f); if (World.Sweep(trace, goal, 0.1f, out _)) goal = trace; }
        goal = Foothold(goal); Vector3 way = goal - mid; float far = way.magnitude; goalAge += dt; if (knows) roams = false;
        // something may stand between you, but when it is this near its arms reach round that
        close = sure && far < 1.7f ? close + dt : 0; if (close > 1.2f) { Take(it.number); return; }
        if (sure) { if (far < 0.3f) { speed = 0; Turn(trace - mid, dt); return; } }
        else if (far < 1.3f || goalAge > (knows ? 14 : 40)) { knows = roams = false; looks = 2.4f; return; }

        if ((planIn -= dt) <= 0 && !route.Seeks) { planIn = far > 15 ? 0.8f : 0.3f; route.Seek(mid, goal); }
        route.Step(120);
        Vector3 to_ = goal; if (!(far < 7 && Route.Straight(mid, goal)) && !route.Next(mid, out to_)) to_ = goal;
        Vector3 want = (to_ - mid).normalized; heading = Vector3.RotateTowards(heading, want, 11 * dt, 0).normalized;
        speed = Mathf.MoveTowards(speed, (knows ? Fast + 0.15f * Done : Roams) * Mathf.Clamp(Vector3.Dot(heading, want), 0.15f, 1), dt * 14);
        Vector3 was = mid; mid += heading * Mathf.Min(speed * dt, Vector3.Distance(mid, to_) + 0.02f);
        mid = Tunnels.Keep(mid, 0.5f);
        for (int i = 0; i < 2 && World.Touch(mid, 0.24f, out var n, out float depth); i++) mid += n * depth;
        if (World.Sweep(was, mid, 0.1f, out var hit) && Vector3.Distance(was, mid) > 0.001f && !World.Touch(was, 0.1f, out _, out _)) mid = hit.at;
        Cling(dt);
        Still = Vector3.Distance(was, mid) < 0.3f * dt;
        // it cannot get on: it is suddenly a little further on its way
        if ((stuck += dt) > 1.3f)
        {
            // on its way to nobody it rather goes somewhere else
            if (Vector3.Distance(stuckAt, mid) >= 0.7f) drops = 0;
            else if (!knows && drops++ < 4) { roams = false; heading = -heading; }
            else if (route.way.Count > 0) { int k = 0; for (int i = 1; i < route.way.Count; i++) if (Vector3.Distance(route.way[i], mid) < Vector3.Distance(route.way[k], mid)) k = i; mid = route.way[Mathf.Min(k + 3, route.way.Count - 1)]; Leaps++; if (Vector3.Distance(mid, goal) < 0.6f) mid = route.way[k]; Cling(1); }
            stuck = 0; stuckAt = mid;
        }
    }
    // Is anybody on the same level, and not very far away?
    bool Company() { foreach (var p in people) if (Flat(p.head - mid) < 170) return true; return false; }
    public int Leaps { get; private set; }         // for the checks: how often it had to jump like that
    public Vector3 Mid => mid;

    void Turn(Vector3 way, float dt) { way = Vector3.ProjectOnPlane(way, up); if (way.sqrMagnitude > 0.01f) heading = Vector3.RotateTowards(heading, way.normalized, 5 * dt, 0).normalized; }

    // ---------------------------------------------------------------- in the air it only falls

    public bool Air { get; private set; } Vector3 fall; float leapIn; const float Weight = 12; // fall: how fast it goes while nothing is near that it could hold on to
    void Fall(float dt)
    {
        fall.y -= Weight * dt; Vector3 was = mid, to = mid + fall * dt; to = Tunnels.Keep(to, 0.5f); to.y = Mathf.Max(to.y, 0.3f);
        bool hit = World.Sweep(was, to, 0.22f, out var h); mid = hit ? h.at : to; Vector3 flat = new Vector3(fall.x, 0, fall.z); if (flat.sqrMagnitude > 0.1f) heading = Vector3.RotateTowards(heading, flat.normalized, 9 * dt, 0).normalized;
        up = Vector3.Slerp(up, Vector3.up, 1 - Mathf.Exp(-dt * 7)).normalized; feet = mid - up * Above;
        if (hit || to.y <= 0.3f || fall.y <= 0 && Route.Feel(mid, heading, up, out var at, out _) && Vector3.Distance(at, mid) < 0.6f) { Air = false; speed = Mathf.Min(flat.magnitude, Fast); stuck = planIn = 0; stuckAt = mid; Cling(dt); }
    }

    // It jumps at somebody who is above it, or who is about to get away. Once it is in the air it cannot turn any more.
    bool Leap(Person p)
    {
        Vector3 g = p.head - new Vector3(0, 0.25f, 0), to = g - mid; float flat = Flat(to); if (up.y < 0.6f || to.y > 2.6f || flat > 4.5f || to.y < 1.2f && (flat < 2 || p.pace < 4)) return false;
        float takes = Mathf.Clamp(flat / 9.5f, 0.26f, 0.5f); Vector3 aim = g + new Vector3(p.go.x, 0, p.go.z) * takes; if (World.Sweep(mid, aim, 0.22f, out _)) return false;
        fall = (aim - mid) / takes; fall.y = 0; fall = Vector3.ClampMagnitude(fall, 10.5f); fall.y = Mathf.Min((aim.y - mid.y) / takes + Weight * takes / 2, 7); Air = true; leapIn = 2.2f; return true;
    }

    // Where it has to stand to get somebody who is here: whoever jumps or falls comes down again, so it waits under them and does not follow them through the air.
    static Vector3 Foothold(Vector3 at)
    {
        float floor = World.FloorUnder(at + new Vector3(0, 0.3f, 0)); if (at.y - floor > 1.5f && Physics.CheckSphere(G.U(at), 0.75f, 1, QueryTriggerInteraction.Ignore)) return at; // they hold on to something
        at.y = Mathf.Min(at.y, floor + Above + 0.05f); return at;
    }

    // Does any part of it, from its hips to its teeth, touch any part of this body?
    public const float Front = 0.65f, Grip = 0.8f;
    bool Reaches(Person p)
    {
        for (int i = 0; i < 5; i++)
        {
            float along = Mathf.Lerp(-0.4f, Front, i / 4f); Vector3 mine = mid + heading * along + up * (0.3f * Mathf.Max(0, along)), theirs = p.head; theirs.y = Mathf.Clamp(mine.y, p.head.y - 0.6f, p.head.y - 0.1f);
            if (Vector3.Distance(mine, theirs) < Grip && !World.Sweep(mid, theirs, 0.05f, out _)) return true;
        }
        return false;
    }

    // Stays at the same height above whatever it runs on.
    void Cling(float dt)
    {
        float soon = 1 - Mathf.Exp(-dt * 12);
        if (!Route.Feel(mid, heading, up, out var at, out var n)) { Air = true; fall = new Vector3(heading.x, Mathf.Min(heading.y, 0), heading.z) * speed; feet = mid - up * Above; return; }
        up = Vector3.Slerp(up, n, soon).normalized; float high = Vector3.Dot(mid - at, n); mid += n * Mathf.Clamp((Above - high) * soon * 0.7f, -5 * dt, 5 * dt); feet = at;
    }

    // It has somebody: it kills them and goes on to the next one, or it has had enough and hides in them.
    void Take(byte number)
    {
        close = 0; speed = 0;
        if (nest != null && (life <= 0 || kills >= Enough) && nest.Take(number)) { Leave(); return; }
        kills++; spared[number] = Spared; pause = 2; if (number == net.MyNumber) Gotten(); else net.SendGot(number);
    }

    // It has you. You die, and start again with the others.
    public event System.Action Died;
    void Gotten()
    {
        if (!can || safe > 0 || mimic.Now != Mimic.State.You) return;
        safe = Grasp.Jumps + Mimic.Black + 6; Died?.Invoke(); mimic.Die(true);
    }
}
