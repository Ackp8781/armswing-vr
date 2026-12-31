using System;
using System.Collections.Generic;
using UnityEngine;

// Once in a while a mimic takes over a player. It moves the body with that player's own habits (Habits.cs), says what they said before
// with their voice (Parrot.cs), and stays with their friends, who are not told. The player still sees everything and can look round freely,
// gets some control back for moments, and can shake it off. There is a small chance that it ends by turning into the monster (Burst.cs).
// The host's headset decides who is next; everything else happens on the headset of the one who is taken.
public class Mimic
{
    // Seconds. The first one comes a little later, so everybody has shown how they move and talk.
    public float firstWait = 200, shortest = 180, longest = 390, shortestStay = 50, longestStay = 80;
    public double monster = 0.12;                  // how likely it is that the monster comes out
    const float Back = Burst.Gone + 1;             // when the player gets a new body after that

    public bool immune;                            // the owner can switch it off for himself
    public float untilNextForCheck { set => untilNext = value; }

    public enum State { You, Taken, Dead }
    public State Now { get; private set; }
    public float Control { get; private set; }     // how much of the body is yours right now, 0 to 1
    public float Will { get; private set; }        // how far you have shaken it off
    public readonly Vector3?[] hands = new Vector3?[2]; public readonly Quaternion[] turns = { Quaternion.identity, Quaternion.identity }; public Quaternion head = Quaternion.identity; // of the body, in your own space
    public readonly Habits habits; public readonly Parrot parrot;
    public Vector3 Lag { get; private set; }       // how far your eyes are behind the head, so that a jerk of the body is soft for you
    Vector3 lastHead;
    public string Goal { get; private set; } = "";

    readonly Net net; readonly Talk talk; readonly Locomotion loco; readonly Ape ape; readonly Others others; readonly Burst burst; readonly Grasp grasp;
    readonly System.Random dice;
    float untilNext = -1, here, left, struggle, untilStruggle, beat, sayIn, restless, retarget, avoid, stuck, detour, detourWay, way, fade; int last = -1;
    bool turnsMonster, anywhere, answered, wasTalking; Vector3 stuckAt, ghost, beside; Peer friend; readonly Vector3[] lastReal = new Vector3[2];

    public Mimic(Net net, Talk talk, Locomotion loco, Ape ape, Others others, Burst burst, Grasp grasp, int seed)
    {
        this.net = net; this.talk = talk; this.loco = loco; this.ape = ape; this.others = others; this.burst = burst; this.grasp = grasp;
        dice = new System.Random(seed); habits = new Habits(seed); parrot = new Parrot(talk);
        net.TakenOver += Take; net.Turned += Turned;
    }

    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

    // A new server: nothing from the last one is kept.
    public void Joined() { Free(false); here = 0; untilNext = firstWait; parrot.Forget(); }

    // The host chooses. Everybody has the same chance, but nobody is taken twice in a row while there are others.
    void Fate(float dt)
    {
        if (!net.Hosting || net.peers.Count == 0) { untilNext = Mathf.Max(untilNext, 60); return; }
        if (untilNext < 0) untilNext = firstWait;
        if ((untilNext -= dt) > 0) return;
        untilNext = Between(shortest, longest);
        var who = new List<int> { 0 }; foreach (var k in net.peers.Keys) who.Add(k);
        if (who.Count > 2) who.Remove(last);
        last = who[dice.Next(who.Count)];
        if (last == 0) Take(); else net.Take((byte)last);
    }

    bool able;                                     // nothing stands in the way of being taken
    public void Take() => Take(false);
    // soon: the owner wants the monster, so it comes after a few seconds and wherever the others are
    public void Take(bool soon)
    {
        if (Now != State.You || !able || immune || here < (soon ? 3 : 25) || net.peers.Count == 0) return;
        Now = State.Taken; left = soon ? 6 : Between(shortestStay, longestStay); turnsMonster = soon || dice.NextDouble() < monster; anywhere = soon;
        Control = Will = 0; struggle = 0; untilStruggle = Between(8, 12); beat = 0; sayIn = Between(2.5f, 5); retarget = detour = avoid = stuck = 0; answered = true; friend = null; stuckAt = loco.Head;
        way = loco.bodyYaw;
        for (int i = 0; i < 2; i++) lastReal[i] = hands[i] ?? loco.headLocal;
        var q = loco.turn;
        Vector3 Off(int i, float side) => q * ((hands[i] ?? loco.headLocal + new Vector3(side * 0.27f, -0.6f, -0.1f)) - loco.headLocal);
        habits.Begin(new Habits.Pose { left = Off(0, -1), right = Off(1, 1), leftTurn = q * turns[0], rightTurn = q * turns[1], head = q * head });
        talk.Possessed = true;
        grasp.Tell("SOMETHING TOOK YOUR BODY", "Shake your hands to fight back", 6);
        Sounds.Play("neck", null, 0.9f, 0.7f); Sounds.Play("moan", null, 0.5f, 0.7f); Buzz.Both(1, 0.5f);
    }

    public void Free(bool won)
    {
        if (Now == State.You) return;
        if (Now == State.Dead) ape.gameObject.SetActive(true);
        Now = State.You; Control = Will = 0; parrot.Stop(); talk.Possessed = false; Goal = "";
        grasp.Tell(won ? "YOU SHOOK IT OFF" : "IT LET YOU GO", "", 3.5f);
        Sounds.Play("breath", null, 0.7f, 1.2f); Sounds.Play("notice", null, 0.4f, 0.6f); Buzz.Both(0.5f, 0.2f);
    }

    // real, realTurns, headTurn: your own hands and head. can: you are in the playground and not reading the menu.
    public void Step(float dt, float t, Quaternion headTurn, Vector3?[] real, Quaternion[] realTurns, bool menu, bool can)
    {
        here += dt; Fate(dt);
        able = can && !menu && !burst.Busy && (real[0] != null || real[1] != null);
        parrot.Step(dt, Now == State.You || Now == State.Taken && Control > 0.6f);
        if (Now != State.You && net.peers.Count == 0) Free(false);
        for (int i = 0; i < 2; i++) { hands[i] = real[i]; turns[i] = realTurns[i]; }
        head = headTurn;
        if (Now == State.You) { if (can && !menu) habits.Learn(dt, loco, headTurn, real, realTurns); else habits.Tear(); }

        else if (Now == State.Taken) Taken(dt, t, menu);
        else Dead();
        fade = Mathf.MoveTowards(fade, Now == State.Dead && burst.Now < 0.7f ? 1 : 0, dt * 2.5f);
        grasp.Step(dt, Now == State.Taken ? 1 - 0.55f * Control : Now == State.Dead ? 0.55f : 0, Now == State.Taken ? Will : -1, struggle > 0, fade);
    }

    void Taken(float dt, float t, bool menu)
    {
        // your own strength: fast hands count
        float effort = 0;
        for (int i = 0; i < 2; i++) if (hands[i] != null) { if (dt > 0) effort = Mathf.Max(effort, (hands[i].Value - lastReal[i]).magnitude / dt); lastReal[i] = hands[i].Value; }
        effort = menu ? 0 : Mathf.Clamp01((effort - 1.2f) / 2.5f);
        Will = Mathf.Clamp01(Will + dt * (effort * (struggle > 0 ? 0.15f : 0.05f) - 0.006f));
        if (Will >= 1) { Free(true); return; }
        // now and then some of the body is yours, sooner when you fight
        if (struggle > 0)
        {
            struggle -= dt; Control = Mathf.MoveTowards(Control, 0.75f + 0.2f * Mathf.Sin(t * 5), dt * 3);
            if (struggle <= 0) { untilStruggle = Between(8, 14); Sounds.Play("neck", null, 0.6f, 0.8f); Buzz.Both(0.8f, 0.15f); }
        }
        else
        {
            Control = Mathf.MoveTowards(Control, 0, dt * 3); untilStruggle -= dt * (1 + 1.5f * effort);
            if (untilStruggle <= 0) { struggle = Between(2, 3.5f); parrot.Stop(); grasp.Tell("FIGHT BACK", "Your hands listen to you again", struggle); Sounds.Play("notice", null, 0.5f, 0.5f); Buzz.Both(1, 0.25f); }
        }
        talk.Possessed = Control < 0.6f;           // your friends hear you for real while you have it back
        if ((beat -= dt) <= 0) { beat = 1.15f - 0.35f * Will; Sounds.Play("heart", null, 0.6f, 1); Buzz.Both(0.28f, 0.07f); }

        left -= dt;
        if (left <= 0)
        {
            if (turnsMonster && Turn()) return;
            Free(false); return;
        }
        float speed = menu ? 0 : Think(dt, out way);
        var pose = habits.Play(dt, way, speed);
        Vector3 to = friend != null && friend.Read(net.Clock, out var s) ? s.neck.p + new Vector3(0, 0.12f, 0) - loco.Head : Vector3.zero;
        if (to.sqrMagnitude > 0.01f && to.magnitude < 7) pose.head = Quaternion.Slerp(pose.head, Quaternion.LookRotation(-to.normalized, Vector3.up), 0.65f); // people look at whom they are with
        Speech(dt, to.magnitude);

        var undo = Quaternion.Inverse(loco.turn);
        for (int i = 0; i < 2; i++)
        {
            Vector3 its = loco.headLocal + undo * (i == 0 ? pose.left : pose.right); var turn = undo * (i == 0 ? pose.leftTurn : pose.rightTurn);
            if (hands[i] == null) { hands[i] = its; turns[i] = turn; continue; }
            hands[i] = Vector3.Lerp(its, hands[i].Value, Control); turns[i] = Quaternion.Slerp(turn, turns[i], Control);
        }
        head = Quaternion.Slerp(undo * pose.head, head, Control);
    }

    // After the body has moved. Hands that let go can jerk it further in one moment than anybody wants to see who does not do it himself.
    public void Moved(float dt)
    {
        Vector3 step = loco.Head - lastHead; lastHead = loco.Head;
        if (Now != State.Taken || step.magnitude > 1.5f) { Lag = Now == State.Taken ? Lag : Vector3.MoveTowards(Lag, Vector3.zero, dt * 3); return; }
        float most = 6 * dt;
        if (step.magnitude > most) Lag -= step - step.normalized * most;
        Lag *= Mathf.Exp(-dt * 7);
    }

    // Whom to be with, and how to get there. Returns how fast to go.
    float Think(float dt, out float to)
    {
        to = way;
        Vector3 me = loco.Head; retarget -= dt; avoid -= dt; detour -= dt;
        if (friend == null || !net.peers.ContainsValue(friend) || others.Hidden(friend) || retarget <= 0)
        {
            retarget = Between(10, 24); friend = null; float best = 1e9f;
            foreach (var p in net.peers.Values)
                if (p.Read(net.Clock, out var at) && !others.Hidden(p)) { float far = Vector3.Distance(at.neck.p, me) * Between(0.5f, 1.5f); if (far < best) { best = far; friend = p; } }
            restless = 0;
        }
        // it does not stand still for long: another place next to the friend
        if ((restless -= dt) <= 0) { restless = Between(6, 14); beside = G.Turn(G.Up, Between(0, 6.28f)) * G.Forward * Between(1.3f, 2.3f); }
        if (friend == null || !friend.Read(net.Clock, out var s)) { Goal = "wait"; return 0; }
        Vector3 look = s.neck.p - me, line = look + beside; line.y = 0; float dist = line.magnitude; to = Mathf.Atan2(-look.x, -look.z);
        if (dist < 0.6f || Goal != "go" && dist < 1.2f || stuck < 0) { if (stuck < 0) stuck += dt; Goal = "stay"; stuck = Mathf.Min(stuck, 0); stuckAt = me; return 0; }
        Goal = "go"; to = Mathf.Atan2(-line.x, -line.z);
        // no way through here: go round for a moment
        if ((stuck += dt) > 2.5f) { if (Vector3.Distance(stuckAt, me) < 0.8f && look.magnitude < 3.5f) { stuck = -Between(2, 5); return 0; } // near enough
            if (Vector3.Distance(stuckAt, me) < 0.8f) { detour = Between(1.2f, 2.2f); detourWay = to + Between(0.9f, 2) * (dice.Next(2) * 2 - 1); } stuck = 0; stuckAt = me; }
        if (detour > 0) to = detourWay;
        else if (avoid <= 0)
        {
            avoid = 0.2f; detourWay = to;
            for (int i = 0; i < 9; i++)
            {
                float a = to + (i + 1) / 2 * 0.4f * (i % 2 == 1 ? 1 : -1); Vector3 d = G.Turn(G.Up, a) * G.Forward;
                if (!World.Sweep(me, me + d * Mathf.Min(1.6f, dist), 0.22f, out _)) { detourWay = a; break; }
            }
            to = detourWay;
        }
        else to = detourWay;
        return Mathf.Clamp(0.8f + (dist - 0.5f) * 0.7f, 1, 4.5f);
    }

    // It answers when a friend has finished, and otherwise says something after a while.
    void Speech(float dt, float far)
    {
        if (struggle > 0 || parrot.Speaking) return;
        bool talking = false; foreach (var p in net.peers.Values) talking |= talk.Speaks(p.playerId);
        if (talking) { answered = false; sayIn = Mathf.Max(sayIn, 0.6f); } // it does not interrupt
        else if (wasTalking && !answered) { answered = true; if (dice.NextDouble() < 0.75) sayIn = Between(0.5f, 1.3f); }
        wasTalking = talking;
        if (talking || (sayIn -= dt) > 0) return;
        if (far < 14) parrot.Speak();
        sayIn = Between(5, 12);
    }

    // The monster comes out of the body, if there is a friend to see it and room for it.
    public bool Turn()
    {
        Peer near = null; float best = anywhere ? 1000 : 9; Vector3 to = Vector3.zero, me = loco.Head;
        foreach (var p in net.peers.Values) if (p.Read(net.Clock, out var s) && s.neck.p.y > -20 && Vector3.Distance(s.neck.p, me) < best) { best = Vector3.Distance(s.neck.p, me); near = p; to = s.neck.p - me; }
        Vector3 at = new Vector3(me.x, World.FloorUnder(me), me.z);
        if (near == null || burst.Busy || me.y - at.y > 1.6f || !World.Clear(at + new Vector3(0, 1.5f, 0), 0.9f)) return false;
        parrot.Stop(); talk.Possessed = true; Now = State.Dead; Goal = "";
        float yaw = Mathf.Atan2(to.x, to.z);
        burst.Begin(ape, at, yaw); net.SendTurned(at, yaw);
        ape.gameObject.SetActive(false);
        // from now on you watch from behind it
        ghost = at + new Vector3(0, 1.3f, 0) - to.normalized * 0.5f;
        for (int i = 0; i < 12; i++)
        {
            Vector3 d = G.Turn(G.Up, (i + 1) / 2 * 0.5f * (i % 2 == 1 ? 1 : -1)) * new Vector3(-to.x, 0, -to.z).normalized, spot = at + new Vector3(0, 1.3f, 0) + d * 3.4f;
            if (Mathf.Max(Mathf.Abs(spot.x), Mathf.Abs(spot.z)) > Locomotion.Edge || World.Sweep(at + new Vector3(0, 1.3f, 0), spot, 0.2f, out _) || !World.Clear(spot, 0.25f)) continue;
            ghost = spot; break;
        }
        fade = 1; loco.Teleport(ghost - loco.turn * loco.headLocal);
        grasp.Tell("IT DOES NOT NEED YOU ANY MORE", "", 7); Buzz.Both(1, 0.6f);
        return true;
    }

    void Dead()
    {
        loco.velocity = Vector3.zero; hands[0] = hands[1] = null;
        if (burst.Busy && burst.Now < Back) return;
        ape.gameObject.SetActive(true); Now = State.You; talk.Possessed = false; fade = 1;
        loco.Teleport(Game.StartSpot(net.MyNumber));
        grasp.Tell("YOU HAVE A NEW BODY", "", 3.5f); Sounds.Play("breath", null, 0.7f, 1.2f); Buzz.Both(0.5f, 0.2f);
    }

    // It came out of somebody else.
    void Turned(byte who, Vector3 at, float yaw)
    {
        if (!net.peers.TryGetValue(who, out var p) || !p.Read(net.Clock, out var s) || Vector3.Distance(s.neck.p, at) > 5) return;
        var body = others.Find(p);
        if (body == null || Now == State.Dead) return;
        at.y = World.FloorUnder(at + new Vector3(0, 0.6f, 0));
        burst.Begin(body, at, yaw); others.Hide(p, Back);
        if (Vector3.Distance(at, loco.Head) < 12) Buzz.Both(0.8f, 0.3f);
    }
}
