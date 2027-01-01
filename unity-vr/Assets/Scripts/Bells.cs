using System.Collections.Generic;
using UnityEngine;

// The task of the game: four bells hang somewhere in the dark, at other places every round. Strike them all and the lamps burn again for a while.
// Everybody hears each bell, and so does the thing that hunts here. It only moves while nobody looks at it, and it likes those who are alone.
// The host decides where the bells are and what the hunter does; without a server this headset does.
public class Bells : MonoBehaviour
{
    public const int Count = 4;
    public const float Calm = 45, Touch = 0.32f, Seeing = 18, Hunting = 45;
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
    public Vector3 Where { get; private set; }     // its feet, as this headset shows them
    public bool Still { get; private set; }        // somebody looks at it
    public Vector3 Bell(int i) => G.U(hung[i].position) - new Vector3(0, 0.26f, 0);
    public int Done { get { int n = 0; for (int i = 0; i < Count; i++) n += Rung >> i & 1; return n; } }

    struct Person { public byte number; public Vector3 head, look; }
    readonly List<Person> people = new List<Person>();
    readonly Dictionary<byte, float> alone = new Dictionary<byte, float>();
    readonly Vector3?[] before = new Vector3?[2];
    readonly float[] swing = new float[Count], struck = new float[Count];
    readonly int[] places = new int[Count];
    Net net; Locomotion loco; Mimic mimic; Others others; Grasp grasp; System.Random dice;
    MaterialPropertyBlock block; static readonly int GlowId = Shader.PropertyToID("_Glow");
    bool running, known, can; float tellIn, sendIn, heard = 99, yaw, beatIn, crackIn, level = 0.36f, safe;
    // the hunter, only on the headset that decides
    Vector3 feet; byte prey; float life, wakeIn = -1, wakeFor, glitchIn, retarget, stuck, close, rest = 60, steer, steerIn; Vector3 stuckAt, target;

    bool Rules => !net.Running || net.Hosting;
    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    public void Begin(Net net, Locomotion loco, Mimic mimic, Others others, Grasp grasp, int seed)
    {
        this.net = net; this.loco = loco; this.mimic = mimic; this.others = others; this.grasp = grasp; dice = new System.Random(seed); block = new MaterialPropertyBlock();
        beast.strings = new Monster.Strings { stands = true, bend = 0 }; beast.gameObject.SetActive(false); mood.bells = new Mood.Glow[Count];
        net.BellTouched += (who, i) => { if (Rules && net.peers.TryGetValue(who, out var p) && p.Read(net.Clock, out var s) && Vector3.Distance(s.neck.p, Bell(i)) < 4) Strike(i, who); };
        net.BellsAre += (seed_, rung, rest_) => { if (!Rules) Learn(seed_, rung, rest_); };
        net.Lurks += (at, way) => { if (!Rules) Show(at, way); };
        net.Got += Gotten;
        NewRound();
    }

    // ---------------------------------------------------------------- the bells

    void NewRound() { Put((byte)dice.Next(256)); Rung = 0; Rest = 0; tellIn = 0; }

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
        Sounds.Play("bell", Bell(i), 1, 1.0f, 14); Buzz.Both(0.35f, 0.25f);
    }
    void Light() { Sounds.Play("lampon", null, 0.9f, 0.8f); Sounds.Play("bell", null, 0.7f, 0.5f); Buzz.Both(0.5f, 0.4f); }

    // On the deciding headset: this player has struck a bell.
    void Strike(int i, byte who)
    {
        if ((Rung >> i & 1) != 0 || Rest > 0) return;
        Rung |= (byte)(1 << i); tellIn = 0; Toll(i);
        if (Done == Count) { Rest = Calm; Leave(); wakeIn = -1; Light(); }
        else { target = Bell(i); wakeIn = Out ? -1 : Between(3, 6); wakeFor = 6; if (Out) { life = Hunting; prey = who; retarget = 6; } }
    }

    // ---------------------------------------------------------------- every frame

    // hands: in the player's own space. ready: the player is in the playground.
    public void Step(float dt, float t, Quaternion headTurn, Vector3?[] hands, bool ready, bool menu)
    {
        can = ready && mimic.Now != Mimic.State.Dead; safe -= dt; heard += dt;
        if (net.Running != running) { running = net.Running; known = false; Leave(); wakeIn = -1; rest = 60; alone.Clear(); if (Rules) NewRound(); }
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
        if (Rest > 0) { Rest = Mathf.Max(0, Rest - dt); if (Rest == 0 && Rules) { NewRound(); Sounds.Play("lampoff", null, 0.9f, 0.6f); Buzz.Both(0.4f, 0.2f); } }
        if (Rules)
        {
            Gather(headTurn); Hunt(dt);
            if (net.Hosting && (tellIn -= dt) <= 0) { tellIn = 2; net.SendBells(Seed, Rung, Rest); }
            if (net.Hosting && Out && (sendIn -= dt) <= 0) { sendIn = 0.1f; net.SendLurk(feet, yaw); }
            if (Out) Show(feet, yaw);
        }
        else if (Out && (sendIn += dt) > 0.8f) Out = false; // nothing heard from it: it has gone
        Look(dt, t);
    }

    // What can be seen, heard and felt of all this.
    void Look(float dt, float t)
    {
        level = Mathf.MoveTowards(level, Rest > 0 ? 1.15f : Out ? 0.06f : 0.36f, dt * 0.9f); Mood.Level = level;
        for (int i = 0; i < Count; i++)
        {
            struck[i] += dt; swing[i] *= Mathf.Exp(-dt * 0.7f); bool waits = (Rung >> i & 1) == 0 && Rest <= 0;
            hung[i].localRotation = Quaternion.Euler(0, 0, (Mathf.Sin(struck[i] * 5.5f) * swing[i] + Mathf.Sin(t * 1.1f + i) * 0.05f) * Mathf.Rad2Deg);
            float shine = (waits ? 0.10f + 0.05f * Mathf.Sin(t * 1.3f + i * 2) : 0) + 0.5f * Mathf.Exp(-struck[i] * 1.5f);
            block.Clear(); block.SetFloat(GlowId, shine); metal[i].SetPropertyBlock(block); mood.bells[i].color = new Color(1, 0.30f, 0.08f) * (waits ? 0.30f : 0);
            // the ones that wait creak in the wind, so an ear can find them
            if (waits && Sounds.Every(t, dt, 9, 1 + i * 2.1f) && Vector3.Distance(Bell(i), loco.Head) < 22) Sounds.Play("creak", Bell(i), 0.8f, 1.35f, 3);
        }
        if (heard - dt < 2.2f && heard >= 2.2f && Rest <= 0) { Sounds.Play("moan", null, 0.5f, 0.55f); Buzz.Both(0.2f, 0.5f); }

        if (beast.gameObject.activeSelf != Out) beast.gameObject.SetActive(Out);
        Mood.Weak = Mathf.MoveTowards(Mood.Weak, Out ? Mathf.InverseLerp(14, 3, Vector3.Distance(Where, loco.Head)) : 0, dt);
        if (!Out) { shown = null; return; }
        float far = Vector3.Distance(Where + Vector3.up, loco.Head);
        Vector3 lamp = lamps[0]; foreach (var l in lamps) if ((l - Where).sqrMagnitude < (lamp - Where).sqrMagnitude) lamp = l;
        beast.lamp = lamp; beast.yaw = shownYaw; var s = beast.strings; s.bend = G.Smooth(5, 1.2f, far) * 0.75f; s.gape = G.Smooth(4, 1.2f, far); s.nod = 0.15f;
        G.Place(beast.transform, Where, G.Turn(G.Up, shownYaw)); beast.Step(Still ? dt * 0.3f : dt, t, loco.Head, Mood.LampPower(t));
        // you hear it come, and it falls silent when somebody looks at it
        Sounds.Hold("lurk", "breath", Where + new Vector3(0, 2, 0), Still ? 0 : 0.9f, 0.62f, 2.5f);
        if (!Still && (crackIn -= dt) <= 0) { crackIn = 0.55f; Sounds.Play("neck", Where, 0.7f, 0.7f, 2.5f); if (far < 8) Buzz.Both(0.25f * (1 - far / 8), 0.05f); }
        if (far < 14 && mimic.Hunt <= 0 && (beatIn -= dt) <= 0) { beatIn = Mathf.Lerp(0.55f, 1.2f, far / 14); Sounds.Play("heart", null, 0.9f - far / 22, 1); Buzz.Both(0.45f - far * 0.025f, 0.09f); }
    }

    Vector3? shown; float shownYaw;
    void Show(Vector3 at, float way)
    {
        if (!Out || shown == null) { Out = true; Where = at; shownYaw = way; shown = at; sendIn = Rules ? sendIn : 0; Still = true; return; }
        float moved = Vector3.Distance(at, shown.Value);
        // it was somewhere else a moment ago: the picture tears
        if (moved > 0.9f && Vector3.Distance(at, loco.Head) < Seeing) { camera_.Tear(1); Sounds.Play("neck", at, 1, 0.5f, 4); Buzz.Both(0.6f, 0.15f); }
        if (!Rules) { sendIn = 0; Still = moved < 0.02f; } // its step since the last message
        Where = at; shown = at; shownYaw = way;
    }

    // ---------------------------------------------------------------- the hunter, only where it is decided

    void Gather(Quaternion headTurn)
    {
        people.Clear();
        if (can && loco.Head.y > -20) people.Add(new Person { number = net.MyNumber, head = loco.Head, look = loco.turn * headTurn * G.Forward });
        foreach (var p in net.peers) if (p.Value.Read(net.Clock, out var s) && s.neck.p.y > -20 && !others.Hidden(p.Value)) people.Add(new Person { number = p.Key, head = s.neck.p + new Vector3(0, 0.22f, 0), look = s.head * G.Forward });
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

    static bool Room(Vector3 at) => Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)) < Locomotion.Edge - 1 && World.Clear(at + new Vector3(0, 1.1f, 0), 0.4f) && World.Clear(at + new Vector3(0, 1.9f, 0), 0.4f);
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

    float Distance(byte number, out Person who) { foreach (var p in people) if (p.number == number) { who = p; return Flat(p.head - feet); } who = default; return 1e9f; }
    // How far the nearest friend is.
    float Lonely(Person who) { float best = 30; foreach (var p in people) if (p.number != who.number) best = Mathf.Min(best, Vector3.Distance(p.head, who.head)); return best; }

    void Choose() { float best = 1e9f; foreach (var p in people) { float d = Flat(p.head - feet) - Lonely(p); if (d < best) { best = d; prey = p.number; } } retarget = Between(5, 8); }

    public void Wake(Vector3 near) { target = near; wakeIn = 0; wakeFor = 6; }
    void Leave() { Out = false; rest = 75; }
    // Nothing hunts while the world ends, see Escape.cs.
    public void Hush() { Leave(); wakeIn = -1; }

    void Hunt(float dt)
    {
        rest -= dt;
        if (!Out)
        {
            if (Rest > 0 || people.Count == 0) return;
            // it comes for whoever stays away from the others
            foreach (var p in people)
            {
                alone.TryGetValue(p.number, out float since); since = people.Count > 1 && Lonely(p) > 22 ? since + dt : 0; alone[p.number] = since;
                if (since > 40 && rest <= 0 && wakeIn < 0) { alone[p.number] = 0; Wake(p.head); }
            }
            if (wakeIn < 0 || (wakeIn -= dt) > 0) return;
            wakeIn = 0;
            if (Hide(target, 11, 17, out var at))
            {
                wakeIn = -1; feet = stuckAt = at; life = Hunting; stuck = close = 0; glitchIn = 5; steerIn = 0; Out = true; shown = null; Choose();
                Sounds.Play("growl", at + Vector3.up, 1, 0.6f, 6);
            }
            else if ((wakeFor -= dt) <= 0) wakeIn = -1;
            return;
        }
        life -= dt;
        if ((retarget -= dt) <= 0 || Distance(prey, out _) > 1e8f) Choose();
        float far = Distance(prey, out var it); Still = Seen(feet);
        if (far > 1e8f) { Leave(); return; }
        if (life <= 0 && (!Still || life < -8)) { Leave(); return; }
        Vector3 way = it.head - feet; way.y = 0; Vector3 flat = way.normalized; if (!Still) yaw = Mathf.Atan2(way.x, way.z);
        bool level_ = it.head.y - feet.y < 2.8f;
        // looking at it for ever does not help when it is this near
        close = far < 1.7f && level_ ? close + dt : 0;
        if (level_ && (far < 1.0f && !Still || close > 2.5f)) { Take(it.number); return; }
        if (Still)
        {
            stuck = 0; stuckAt = feet;
            // now and then the picture tears, and it is nearer
            if ((glitchIn -= dt) > 0 || far < 1.9f) return;
            glitchIn = Between(5, 8); Vector3 next = Ground(feet + flat * Mathf.Min(1.8f, far - 1.4f), feet.y + 1.2f);
            if (Room(next)) { feet = next; yaw = Mathf.Atan2(way.x, way.z); }
            return;
        }
        if (far < 0.9f) { Climb(it); return; }
        float step = (2.7f + 0.35f * Done) * dt;
        if ((steerIn -= dt) <= 0)
        {
            steerIn = 0.15f; steer = 0;
            for (int i = 0; i < 11; i++) { float a = (i + 1) / 2 * 0.35f * (i % 2 == 1 ? 1 : -1); if (!World.Sweep(feet + new Vector3(0, 1.1f, 0), feet + new Vector3(0, 1.1f, 0) + G.Turn(G.Up, a) * flat * Mathf.Min(1.5f, far), 0.35f, out _)) { steer = a; break; } }
        }
        Vector3 to = Ground(feet + G.Turn(G.Up, steer) * flat * step, feet.y + 0.9f);
        if (!World.Touch(to + new Vector3(0, 1.1f, 0), 0.3f, out _, out _)) feet = to;
        // no way through: it is suddenly somewhere else, where nobody looks
        if ((stuck += dt) > 2.5f) { if (Vector3.Distance(stuckAt, feet) < 2) Climb(it); stuck = 0; stuckAt = feet; }
    }

    // You are not safe up there either.
    void Climb(Person it)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 at = Ground(it.head - Vector3.ProjectOnPlane(it.look, Vector3.up).normalized * Between(1.2f, 2.2f) + new Vector3(Between(-0.5f, 0.5f), 0, Between(-0.5f, 0.5f)), it.head.y);
            if (it.head.y - at.y < 2.6f && Room(at) && !Seen(at)) { feet = at; return; }
        }
        if (Hide(it.head, 4, 8, out var other)) feet = other;
    }

    void Take(byte number) { Leave(); if (number == net.MyNumber) Gotten(); else net.SendGot(number); }

    // It has you. You start again with the others.
    public event System.Action Died;
    void Gotten()
    {
        if (!can || safe > 0 || mimic.Now != Mimic.State.You) return;
        safe = 6; Died?.Invoke(); grasp.Scare(); Sounds.Play("caught", null, 1); Buzz.Both(1, 1.2f);
        loco.Teleport(Game.StartSpot(net.MyNumber)); loco.velocity = Vector3.zero;
    }
}
