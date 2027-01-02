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
    public float firstWait = 200, shortest = 180, longest = 390, shortestStay = 70, longestStay = 120;
    public double monster = 0.12;                  // how likely it is that the monster comes out
    public const float Black = 5;                  // whoever dies sees and hears nothing for so long, and then starts again

    [System.NonSerialized] public bool nested;     // the hunter is inside this body, see Nest.cs: there is no room for anything else
    public bool immune;                            // the owner can switch it off for himself
    public float untilNextForCheck { set => untilNext = value; }

    public enum State { You, Taken, Dead }
    public bool Mine { get; private set; }         // the owner wanted to be the mimic: the body and the voice stay yours, but who finds you out is in trouble
    public State Now { get; private set; }
    public float Control { get; private set; }     // how much of the body is yours right now, 0 to 1
    public float Will { get; private set; }        // how far you have shaken it off
    public readonly Vector3?[] hands = new Vector3?[2]; public readonly Quaternion[] turns = { Quaternion.identity, Quaternion.identity }; public Quaternion head = Quaternion.identity; // of the body, in your own space
    public readonly Habits habits; public readonly Parrot parrot; public readonly Ears ears;
    public Vector3 Lag { get; private set; }       // how far your eyes are behind the head, so that a jerk of the body is soft for you
    Vector3 lastHead;
    public string Goal { get; private set; } = "";

    readonly Vector3?[] held = new Vector3?[2]; readonly Vector3[] slip = new Vector3[2]; // slip: how far a hand still is from where the memory has it, after it let go of the ground
    public bool busy;                              // one hand pulls at your other arm, or carries it: nothing to learn from that
    bool rests; bool carries, learns; // where a resting hand stays; the body goes the way it went in the memory
    public bool Carries => Now == State.Taken && carries;
    readonly Net net; readonly Talk talk; readonly Locomotion loco; readonly Ape ape; readonly Others others; readonly Burst burst; readonly Grasp grasp;
    readonly System.Random dice;
    float untilNext = -1, here, left, struggle, untilStruggle, beat, sayIn, restless, retarget, avoid, stuck, detour, detourWay, way, fade; int last = -1;
    bool turnsMonster, anywhere, answered, wasTalking; Vector3 stuckAt, beside; Peer friend; readonly Vector3[] lastReal = new Vector3[2];

    public Mimic(Net net, Talk talk, Locomotion loco, Ape ape, Others others, Burst burst, Grasp grasp, int seed)
    {
        this.net = net; this.talk = talk; this.loco = loco; this.ape = ape; this.others = others; this.burst = burst; this.grasp = grasp;
        dice = new System.Random(seed); habits = new Habits(seed); parrot = new Parrot(talk); ears = new Ears(talk) { Said = Understood, Accused = Accused }; parrot.Own = ears.Own;
        net.MimicIs += who => liars[who] = 3; net.Stared += Stared;
        net.TakenOver += Take; net.Turned += Turned; net.Screamed += Screamed;
    }

    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

    // A new server: nothing from the last one is kept.
    public void Joined() { Free(); here = 0; untilNext = firstWait; parrot.Forget(); ears.Forget(); }

    // ---------------------------------------------------------------- found out

    // It leaves the body, and the player has that back where it stands. The one who found it out sees something else, and nobody but them: that same body rises with its arms stretched out, screams, and flies at them, see Haunt.
    public const float Longest = 12.4f, Rise = 0.45f, Touching = 0.75f, Fastest = 20;
    // How it flies at somebody who is this way from it: up for a moment, and then much faster than anybody can run. It never shoots past.
    public static Vector3 Rush(Vector3 now, Vector3 to, float flight, float dt)
    {
        float far = to.magnitude; Vector3 way = to / Mathf.Max(far, 0.01f);
        now = Vector3.Lerp(now, flight < Rise ? new Vector3(0, 1.6f, 0) : way * Mathf.Min(7 + (flight - Rise) * 16, Fastest), 1 - Mathf.Exp(-dt * 11));
        return flight < Rise || dt <= 0 ? now : Vector3.ClampMagnitude(now, Mathf.Max(far - Touching * 0.5f, 0.1f) / dt);
    }
    public void Attack(byte who)
    {
        foundIn = 0; if (Now != State.Taken || !net.peers.ContainsKey(who)) return;
        net.SendScream(who); Free();
    }

    // ---------------------------------------------------------------- the stare before it

    // Whoever calls a mimic out does not get it at once. First everybody stands still and looks at them (Stare.cs); nobody else sees that.
    // After a few seconds, and never the same number, the scream begins and it comes.
    public readonly Stare stare = new Stare();
    readonly Dictionary<byte, float> liars = new Dictionary<byte, float>(); // the mimics, and for how long that is still true
    float foundIn, hereIn, pulse; byte foundBy; readonly Vector3?[] still = new Vector3?[2]; readonly Quaternion[] stillTurns = { Quaternion.identity, Quaternion.identity }; Quaternion stillHead = Quaternion.identity;
    public bool Found => foundIn > 0;
    public float Wait() => Between(Stare.Shortest, Stare.Longest);

    // You have said it. This begins at once, on your own headset.
    public void Gaze()
    {
        if (stare.On || hunted) return;
        stare.Begin(); pulse = 0.9f; Sounds.Play("neck", null, 1, 0.8f); Buzz.Both(1, 0.25f);
    }

    // The mimic that you mean: the nearest one. 255: there is none here.
    byte Liar()
    {
        byte who = 255; float best = Hearing + 2;
        foreach (var l in liars) if (l.Value > 0 && net.peers.TryGetValue(l.Key, out var p) && !others.Hidden(p) && p.Read(net.Clock, out var s) && Vector3.Distance(s.neck.p, loco.Head) < best) { best = Vector3.Distance(s.neck.p, loco.Head); who = l.Key; }
        return who;
    }
    // Your own headset has heard you say it.
    void Called()
    {
        byte who = Now == State.You ? Liar() : (byte)255; if (who == 255) { Spoken?.Invoke(null); return; }
        if (stare.On || hunted) return;
        Gaze(); net.SendStare(who, Wait());
    }
    // The other headset has heard it first.
    void Stared(byte who, float seconds)
    {
        if (Now == State.Taken) { if (foundIn <= 0) { foundBy = who; foundIn = Mathf.Max(0.1f, seconds); Stops(); } }
        else if (Now == State.You && liars.TryGetValue(who, out float left) && left > 0) Gaze();
    }
    // This headset has the mimic, and has understood that somebody means it.
    void Discovered(byte who) { if (Now != State.Taken || foundIn > 0) return; foundBy = who; foundIn = Wait(); net.SendStare(who, foundIn); Stops(); }
    void Stops() { parrot.Stop(); struggle = 0; if (!Mine) Control = 0; Goal = "found"; Buzz.Both(0.8f, 0.3f); }

    void Gazing(float dt)
    {
        foreach (var k in new List<byte>(liars.Keys)) if ((liars[k] -= dt) <= 0) liars.Remove(k);
        if (Now == State.Taken && (hereIn -= dt) <= 0) { hereIn = 1; net.SendHere(); }
        if (Now != State.You) stare.End();
        stare.Step(dt, loco.Head);
        Sounds.Hold("stare", "stare", null, stare.On ? 0.95f : 0, 1, 1.5f, true);
        if (stare.On && (pulse -= dt) <= 0) { pulse = 1.1f; Buzz.Both(0.22f, 0.09f); }
    }

    // ---------------------------------------------------------------- what it understands

    const float Hearing = 12;                      // metres
    static readonly string[] nobody = new string[0]; readonly List<(float far, string id)> close = new List<(float, string)>();
    IEnumerable<string> Near()
    {
        close.Clear();
        foreach (var p in net.peers.Values) if (!string.IsNullOrEmpty(p.playerId) && !others.Hidden(p) && p.Read(net.Clock, out var s)) { float far = Vector3.Distance(s.neck.p, loco.Head); if (far < Hearing) close.Add((far, p.playerId)); }
        close.Sort((a, b) => a.far.CompareTo(b.far));
        foreach (var c in close) yield return c.id;
    }

    // The test dummies hear you through the same ears, see Dummies.cs. text is null when you have called one a mimic.
    public bool dummiesListen, dummySpeaks; public Action<string> Spoken;

    // Somebody near has said that it is a mimic.
    public void Accused(string playerId)
    {
        if (playerId is Ears.Me or Ears.Muddy) { Called(); return; }
        if (Now != State.Taken) return;
        foreach (var p in net.peers) if (p.Value.playerId == playerId) { Discovered(p.Key); return; }
    }

    // Somebody near has said this.
    Words.Kind asked; string askedText; float listens;
    public void Understood(string playerId, string text)
    {
        if (playerId is Ears.Me or Ears.Muddy) { bool caught = Words.Of(text) == Words.Kind.Accuse; if (caught) Called(); else if (playerId == Ears.Me) Spoken?.Invoke(text); return; }
        if (Now != State.Taken) return;
        foreach (var p in net.peers) if (p.Value.playerId == playerId)
        {
            var kind = Words.Of(text); listens = 0;
            if (kind == Words.Kind.Accuse) { Discovered(p.Key); return; }
            if (Mine) return; // you answer for yourself
            if (kind is Words.Kind.Question or Words.Kind.YesNo or Words.Kind.Greeting) { asked = kind; askedText = text; friend = p.Value; retarget = Between(8, 14); sayIn = Between(0.1f, 0.4f); answered = true; }
            else sayIn = Mathf.Min(sayIn, 0.4f);
            return;
        }
    }

    // The nearest one, when nobody in particular has asked.
    void Attack()
    {
        byte who = 255; float best = 1e9f;
        foreach (var p in net.peers) if (p.Value.Read(net.Clock, out var s) && s.neck.p.y > -20 && Vector3.Distance(s.neck.p, loco.Head) < best) { best = Vector3.Distance(s.neck.p, loco.Head); who = p.Key; }
        Attack(who);
    }

    // The scream comes out of the body for as long as it flies.
    Ape screamer; float screamFor;
    void Shriek(Ape from) { screamer = from; screamFor = Longest; }
    void Hear(float dt)
    {
        if (screamFor <= 0) return;
        screamFor -= dt; bool on = screamFor > 0 && screamer != null && screamer.gameObject.activeInHierarchy;
        if (!on) screamFor = 0;
        // near it is as loud as a sound can be, and it can be heard all over the playground
        Sounds.Hold("demon", "demon", on ? G.U(screamer.body.position) : loco.Head, on ? 1 : 0, 1, 9, true);
        if (on) { float far = Vector3.Distance(G.U(screamer.body.position), loco.Head); if (far < 12 && (shake -= dt) <= 0) { shake = 0.1f; Buzz.Both(0.5f * (1 - far / 12), 0.11f); } }
    }
    float shake;

    // What only you see. It is moved here on your own headset, so nothing that happens on the way to the others can make it jerk.
    readonly Locomotion air = new Locomotion { headLocal = new Vector3(0, 0.8f, 0) }; readonly Vector3?[] wide = new Vector3?[2]; readonly Quaternion[] wideTurns = { Quaternion.identity, Quaternion.identity };
    float flight; Vector3 speedNow;
    public bool Haunted => others.wraith != null; public bool HearsScream => screamFor > 0;
    void Haunt(float dt)
    {
        if (others.wraith == null) return;
        if (!hunted || screamFor <= 0 || screamer != others.wraith || Now == State.Dead) { others.wraith = null; return; }
        flight += dt; Vector3 to = loco.Head - new Vector3(0, 0.1f, 0) - air.Head;
        if (flight > Longest) { others.wraith = null; screamFor = Mathf.Min(screamFor, 0.001f); return; }
        float towards = Mathf.Atan2(-to.x, -to.z); speedNow = air.velocity = Rush(speedNow, to, flight, Mathf.Min(dt, 0.05f)); air.Glide(Mathf.Min(dt, 0.05f), speedNow, true);
        var look = Wings(air, towards, flight, wide, wideTurns); Game.PoseAvatar(others.wraith, air, look, wide, wideTurns, dt); others.wraithAt = others.wraith.Read(air.turn * look);
        if (flight > Rise && to.magnitude < Touching) { others.wraith = null; Caught(); }
    }
    // Arms straight out to the sides. Returns how the head is held. way: where it flies; flight: for how many seconds already.
    public static Quaternion Wings(Locomotion loco, float way, float flight, Vector3?[] hands, Quaternion[] turns)
    {
        var undo = Quaternion.Inverse(loco.turn) * G.Turn(G.Up, way); float up = G.Smooth(0, 0.35f, flight);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1;
            hands[i] = loco.headLocal + undo * Vector3.Lerp(new Vector3(side * 0.3f, -0.6f, -0.1f), Game.NeckFromHead + Ape.Spread(side), up);
            turns[i] = undo * G.Turn(G.Up, -side * Mathf.PI / 2) * Quaternion.Inverse(Game.Grip(i));
        }
        return undo * G.Turn(G.Forward, 0.25f * Mathf.Sin(flight * 23)); // it shakes its head
    }

    // A mimic screams. who: whose body it had; prey: you, or 255 when it is somebody else, and then there is nothing to see or to hear.
    void Screamed(byte who, byte whom)
    {
        if (liars.Remove(who)) stare.End();
        if (whom != net.MyNumber || !net.peers.TryGetValue(who, out var p) || others.Hidden(p) || others.Find(p) == null || !p.Read(net.Clock, out var s) || screamFor > 0.01f || Now == State.Dead) return;
        Shriek(others.Find(p)); Run();
        flight = 0; speedNow = Vector3.zero; air.turn = Quaternion.identity; air.Teleport(s.neck.p - Game.NeckFromHead - air.headLocal); others.wraithAt = s; others.wraith = screamer;
    }
    void Run() { stare.End(); hunted = true; marked?.Mark(0); marked = screamer; heartIn = 0.5f; Buzz.Both(1, 0.5f); Sounds.Play("bang", null, 0.7f, 0.5f); grasp.Tell("RUN", "", 1.8f); }

    // The same for a test dummy. False when something else screams already.
    public bool Howl(Ape dummy)
    {
        if (screamFor > 0.01f || Now == State.Dead) return false;
        Shriek(dummy); Run();
        return true;
    }
    // It has stopped. touched: because it has got you.
    public void Hushed(Ape dummy, bool touched) { if (screamer != dummy) return; screamFor = Mathf.Min(screamFor, 0.001f); if (touched) Caught(); }

    // You are the one it flies at: everything turns red, the edges close in, and your heart beats faster the nearer it comes.
    bool hunted; Ape marked; float heartIn, sinceBeat = 9, streaks;
    public bool Hunted => hunted;
    public float Hunt { get; private set; }        // 0 to 1, how red everything is
    public float Nearness { get; private set; }
    void Dread(float dt, bool menu)
    {
        if (screamFor <= 0) hunted = false;
        // it stands out from everybody else for as long as it comes
        if (marked != null) { marked.Mark(hunted ? 1 : Mathf.MoveTowards(marked.Marked, 0, dt * 2)); if (marked.Marked == 0) marked = null; }
        Hunt = Mathf.MoveTowards(Hunt, hunted ? 1 : 0, dt * (hunted ? 1.8f : 0.9f));
        if (hunted) Nearness = Mathf.Lerp(Nearness, Mathf.InverseLerp(14, 2, Vector3.Distance(G.U(screamer.body.position), loco.Head)), 1 - Mathf.Exp(-dt * 6));
        else if (Hunt == 0) Nearness = 0;
        streaks = Mathf.Repeat(streaks + dt * (0.9f + 1.3f * Nearness), 4000); sinceBeat += dt;
        // never more than two beats a second: what you see swells with them
        if (hunted && (heartIn -= dt) <= 0) { heartIn = Mathf.Lerp(0.95f, 0.5f, Nearness); sinceBeat = 0; Sounds.Play("heart", null, 0.8f + 0.2f * Nearness, 1.1f + 0.3f * Nearness); Buzz.Both(0.55f + 0.35f * Nearness, 0.12f); }
        if (Hunt > 0) Sounds.Hold("breath", "breath", null, 0.55f * Hunt, 1.15f + 0.25f * Nearness);
        float beat = G.Smooth(0, 0.10f, sinceBeat) * (1 - G.Smooth(0.12f, 0.48f, sinceBeat));
        grasp.Hunted(Hunt * (menu ? 0.45f : 1), Nearness, streaks, beat);
    }

    // It has touched you, and that is the end of this body.
    public event System.Action Died;
    void Caught() { Died?.Invoke(); screamFor = Mathf.Min(screamFor, 0.001f); Die(true); }

    // However you die, it is the same: everything is black and silent for a while, and then you start again with the others.
    // scare: the face jumps at you first, and the black begins when it is gone.
    float dead, blackAt;
    public bool Blind => Now == State.Dead && dead >= blackAt;
    public bool Lies => Now == State.Dead && dead > 0.5f; // the others do not see you any more
    public float Deaf { get; private set; }        // 0 to 1
    public void Die(bool scare)
    {
        if (Now == State.Dead) return;
        if (Now == State.Taken) Free();
        stare.End(); parrot.Stop(); talk.Possessed = true; Now = State.Dead; Goal = ""; dead = 0; blackAt = scare ? Grasp.Jumps : 0;
        if (scare) { grasp.Scare(); Sounds.Play("caught", null, 1); Buzz.Both(1, 1.2f); }
    }

    // There is no mimic in the tunnels: whoever goes down there with one is rid of it, and nothing flies at you there.
    void Spare()
    {
        if (Now == State.Taken) Free();
        if (stare.On) stare.End();
        if (screamFor > 0) { screamFor = Mathf.Min(screamFor, 0.001f); others.wraith = null; }
    }

    // The host chooses, among those who are in the playground. Everybody has the same chance, but nobody is taken twice in a row while there are others.
    void Fate(float dt)
    {
        if (!net.Hosting || net.peers.Count == 0) { untilNext = Mathf.Max(untilNext, 60); return; }
        if (untilNext < 0) untilNext = firstWait;
        if ((untilNext -= dt) > 0) return;
        untilNext = Between(shortest, longest);
        var who = new List<int>(); if (!Tunnels.In(loco.Head)) who.Add(0); foreach (var p in net.peers) if (!p.Value.Read(net.Clock, out var s) || !Tunnels.In(s.neck.p)) who.Add(p.Key);
        if (who.Count == 0) { untilNext = 20; return; }
        if (who.Count > 2) who.Remove(last);
        last = who[dice.Next(who.Count)];
        if (last == 0) Take(); else net.Take((byte)last);
    }

    bool able;                                     // nothing stands in the way of being taken
    public void Take() => Take(false);
    void Take(byte kind)
    {
        if (kind == 3 && Now == State.Taken) { Attack(); return; }
        if (kind == 4) { Become(); return; }
        Take(kind == 2);
        if (kind == 3 && Now == State.Taken) { turnsMonster = false; screamIn = 2.5f; }
    }
    // The owner is the mimic now, for as long as they like.
    void Become()
    {
        if (Now == State.You) Take(true);
        if (Now != State.Taken) return;
        Mine = true; turnsMonster = false; Control = 1; Will = struggle = 0; carries = false; parrot.Stop(); talk.Possessed = false; Goal = "yours";
        grasp.Tell("YOU ARE THE MIMIC", "", 3);
    }
    // For somebody who wants it now: it does not have to wait until it knows how you move.
    public void Hurry() => here = Mathf.Max(here, 25);

    float screamIn = -1;
    // soon: the owner wants the monster, so it comes after a few seconds and wherever the others are
    public void Take(bool soon)
    {
        if (Now != State.You || Tunnels.In(loco.Head) || !able || immune || nested || stare.On || hunted || here < (soon ? 3 : 25) || net.peers.Count == 0) return;
        Now = State.Taken; left = soon ? 6 : Between(shortestStay, longestStay); turnsMonster = soon || dice.NextDouble() < monster; anywhere = soon;
        Control = Will = 0; struggle = 0; untilStruggle = Between(10, 16); screamIn = -1; carries = false; held[0] = held[1] = null; beat = 0; sayIn = Between(2.5f, 5); retarget = detour = avoid = stuck = 0; answered = true; friend = null; stuckAt = loco.Head;
        way = loco.bodyYaw;
        for (int i = 0; i < 2; i++) lastReal[i] = hands[i] ?? loco.headLocal;
        var q = loco.turn;
        Vector3 Off(int i, float side) => q * ((hands[i] ?? loco.headLocal + new Vector3(side * 0.27f, -0.6f, -0.1f)) - loco.headLocal);
        habits.Begin(new Habits.Pose { left = Off(0, -1), right = Off(1, 1), leftTurn = q * turns[0], rightTurn = q * turns[1], head = q * head }, loco.Head.y - World.FloorUnder(loco.Head));
        talk.Possessed = true;
        grasp.Tell("SOMETHING HAS YOUR BODY", "Shake your hands", 4);
        Sounds.Play("neck", null, 0.9f, 0.7f); Sounds.Play("moan", null, 0.5f, 0.7f); Buzz.Both(1, 0.5f);
    }

    public void Free()
    {
        if (Now == State.You) return;
        foundIn = 0; carries = false; Mine = false;
        if (Now == State.Dead) ape.gameObject.SetActive(true);
        Now = State.You; Control = Will = 0; parrot.Stop(); talk.Possessed = false; Goal = "";
        grasp.Tell("", "", 0);
        Sounds.Play("breath", null, 0.7f, 1.2f); Sounds.Play("notice", null, 0.4f, 0.6f); Buzz.Both(0.5f, 0.2f);
    }

    // real, realTurns, headTurn: your own hands and head. can: you are in the playground and not reading the menu.
    public void Step(float dt, float t, Quaternion headTurn, Vector3?[] real, Quaternion[] realTurns, bool menu, bool can)
    {
        here += dt; Fate(dt); if (Tunnels.In(loco.Head)) Spare();
        able = can && !menu && !burst.Busy && (real[0] != null || real[1] != null);
        parrot.Step(dt, Now == State.You || Now == State.Taken && Control > 0.6f, dummySpeaks);
        ears.echo = dummySpeaks; Gazing(dt);
        bool liar = Now == State.You && Liar() != 255, calm = !stare.On && !hunted; // nothing of yours is listened to unless there is one
        ears.Step(dt, Now == State.Taken && foundIn <= 0 ? Near() : nobody, liar && !dummiesListen ? null : parrot, Now == State.You && calm && (dummiesListen || liar));
        if (Now == State.Taken && net.peers.Count == 0) Free();
        for (int i = 0; i < 2; i++) { hands[i] = real[i]; turns[i] = realTurns[i]; }
        head = headTurn;
        learns = Now == State.You && can && !menu && !busy; if (Now == State.You && !learns) habits.Tear();
        Hear(dt); Haunt(dt); Dread(dt, menu);
        if (Now == State.You) { }

        else if (Now == State.Taken) Taken(dt, t, menu);
        else Dead(dt);
        fade = Mathf.MoveTowards(fade, Now == State.Dead ? 1 : 0, dt * 2.5f); Deaf = Mathf.MoveTowards(Deaf, Blind ? 1 : 0, dt * (Blind ? 4 : 1.5f));
        grasp.Step(dt, Mine ? 0.2f : Now == State.Taken ? 1 - 0.55f * Control : 0, Now == State.Taken && !Mine ? Will : -1, struggle > 0, fade);
    }

    void Taken(float dt, float t, bool menu)
    {
        if (foundIn > 0)
        {
            if ((foundIn -= dt) <= 0) { foundIn = 0; Attack(foundBy); if (Now != State.Taken) return; }
            // it stands as it stood
            if (!Mine) { carries = false; for (int i = 0; i < 2; i++) { hands[i] = still[i]; turns[i] = stillTurns[i]; } head = stillHead; talk.Possessed = true; }
            return;
        }
        if (screamIn > 0 && (screamIn -= dt) <= 0) { Attack(); if (Now != State.Taken) return; }
        if (Mine) { habits.Tear(); return; } // you do everything yourself
        // your own strength: fast hands count
        float effort = 0;
        for (int i = 0; i < 2; i++) if (hands[i] != null) { if (dt > 0) effort = Mathf.Max(effort, (hands[i].Value - lastReal[i]).magnitude / dt); lastReal[i] = hands[i].Value; }
        effort = menu ? 0 : Mathf.Clamp01((effort - 1.2f) / 2.5f);
        Will = Mathf.Clamp01(Will + dt * (effort * (struggle > 0 ? 0.15f : 0.05f) - 0.006f));
        if (Will >= 1) { Free(); return; }
        // now and then some of the body is yours, sooner when you fight
        if (struggle > 0)
        {
            struggle -= dt; Control = Mathf.MoveTowards(Control, 0.75f + 0.2f * Mathf.Sin(t * 5), dt * 3);
            if (struggle <= 0) { untilStruggle = Between(12, 20); Sounds.Play("neck", null, 0.6f, 0.8f); Buzz.Both(0.8f, 0.15f); }
        }
        else
        {
            Control = Mathf.MoveTowards(Control, 0, dt * 3); untilStruggle -= dt * (1 + 1.5f * effort);
            if (untilStruggle <= 0) { struggle = Between(2, 3.5f); parrot.Stop(); grasp.Tell("FIGHT BACK", "", struggle); Sounds.Play("notice", null, 0.5f, 0.5f); Buzz.Both(1, 0.25f); }
        }
        talk.Possessed = Control < 0.6f;           // your friends hear you for real while you have it back
        if ((beat -= dt) <= 0) { beat = 1.15f - 0.35f * Will; Sounds.Play("heart", null, 0.6f, 1); Buzz.Both(0.28f, 0.07f); }

        left -= dt;
        if (left <= 0)
        {
            if (turnsMonster && Turn()) return;
            Free(); return;
        }
        float speed = menu ? 0 : Think(dt, out way);
        habits.talking = parrot.Speaking;
        var pose = habits.Play(dt, way, speed); carries = Control < 0.3f;
        Vector3 to = friend != null && friend.Read(net.Clock, out var s) ? s.neck.p + new Vector3(0, 0.12f, 0) - loco.Head : Vector3.zero;
        // people look at whom they talk with, and a glance now and then otherwise
        bool look = to.sqrMagnitude > 0.01f && to.magnitude < 9 && (parrot.Speaking || talk.Speaks(friend.playerId) || Mathf.PerlinNoise(t * 0.35f, 3.7f) > 0.55f);
        eyes = Mathf.MoveTowards(eyes, look ? speed > 0 ? 0.45f : 0.8f : 0, dt * 2.2f);
        if (to.sqrMagnitude > 0.01f) lookAt = Quaternion.Slerp(lookAt, Quaternion.LookRotation(-to.normalized, Vector3.up), 1 - Mathf.Exp(-dt * 7));
        // no further round than a neck goes
        pose.head = Quaternion.Slerp(pose.head, Quaternion.RotateTowards(G.Turn(G.Up, loco.bodyYaw), lookAt, 75), G.Smooth(0, 1, eyes));
        Speech(dt, to.magnitude);

        var undo = Quaternion.Inverse(loco.turn);
        for (int i = 0; i < 2; i++)
        {
            Vector3 its = loco.headLocal + undo * (i == 0 ? pose.left : pose.right); var turn = undo * (i == 0 ? pose.leftTurn : pose.rightTurn);
            if (hands[i] == null) { hands[i] = its; turns[i] = turn; continue; }
            hands[i] = Vector3.Lerp(its, hands[i].Value, Control); turns[i] = Quaternion.Slerp(turn, turns[i], Control);
        }
        head = Quaternion.Slerp(undo * pose.head, head, Control);
        for (int i = 0; i < 2; i++) { still[i] = hands[i]; stillTurns[i] = turns[i]; } stillHead = head;
    }

    readonly Vector3[] down = new Vector3[2]; static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    float eyes; Quaternion lookAt = Quaternion.identity;

    // After the body has moved. Hands that let go can jerk it further in one moment than anybody wants to see who does not do it himself.
    public void Moved(float dt)
    {
        Vector3 step = loco.Head - lastHead; lastHead = loco.Head;
        if (learns) habits.Learn(dt, loco, head, hands, turns, parrot.Voice);
        for (int i = 0; i < 2; i++)
        {
            // a hand that rests on the ground stays where it is while the body goes on
            if (!Carries || hands[i] == null) { held[i] = null; slip[i] = Vector3.zero; continue; }
            Vector3 free = loco.ToWorld(hands[i].Value); slip[i] *= Mathf.Exp(-dt * 14); bool rests = habits.Holds(i);
            if (!rests || held[i] != null && Flat(free - held[i].Value) > 0.3f)
            {
                if (held[i] != null) slip[i] = held[i].Value - free;
                held[i] = null; hands[i] = Quaternion.Inverse(loco.turn) * (free + slip[i] - loco.origin); continue;
            }
            Vector3 at = free + slip[i]; float ground = World.FloorUnder(new Vector3(at.x, loco.Head.y, at.z));
            if (held[i] == null) { down[i] = at; at.y = Mathf.Abs(at.y - ground) < 0.2f ? ground + Ape.PalmHeight : at.y; held[i] = at; loco.Tap(i, at, 1.5f); }
            down[i] = Vector3.Lerp(held[i].Value, down[i], Mathf.Exp(-dt * 25)); // it comes down, it does not jump there
            hands[i] = Quaternion.Inverse(loco.turn) * (down[i] - loco.origin);
        }
        if (Now != State.Taken || Mine || step.magnitude > 1.5f) { Lag = Now == State.Taken && !Mine ? Lag : Vector3.MoveTowards(Lag, Vector3.zero, dt * 3); return; }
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
        bool listens = friend != null && talk.Speaks(friend.playerId) || parrot.Speaking;
        if ((restless -= listens ? dt * 0.3f : dt) <= 0)
        {
            // mostly close by, and now and then a run around
            bool plays = dice.NextDouble() < 0.3; restless = plays ? Between(2, 4) : Between(2, 6);
            beside = G.Turn(G.Up, Between(0, 6.28f)) * G.Forward * (plays ? Between(3.5f, 7) : Between(1.2f, 2.4f)); if (Goal == "stay") Goal = "";
            // a place that is too near to where it stands already is no change
            if (friend != null && friend.Read(net.Clock, out var f)) for (int k = 0; k < 6 && Flat(f.neck.p + beside - me) < 1.4f; k++) beside = G.Turn(G.Up, 1) * beside;
        }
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
        return habits.Usual * Mathf.Lerp(0.7f, 1.25f, Mathf.InverseLerp(1, 8, dist)); // as fast as you go yourself
    }

    bool spoke;
    // It answers when a friend has finished, and otherwise says something after a while.
    float heard;
    void Speech(float dt, float far)
    {
        if (struggle > 0) return;
        if (parrot.Speaking) { spoke = true; return; }
        if (spoke) { spoke = false; sayIn = parrot.Pause_; } // the same pauses that you make
        bool talking = false; foreach (var p in net.peers.Values) talking |= talk.Speaks(p.playerId);
        // it does not interrupt, unless somebody goes on and on
        heard = talking ? heard + dt : 0;
        if (talking && heard < 9) { answered = false; sayIn = Mathf.Max(sayIn, 0.3f); }
        else if (wasTalking && !answered) 
        {
            answered = true; if (dice.NextDouble() < 0.95) sayIn = Between(0.25f, 0.9f);
            // it waits until it has understood that, but not for ever
            if (ears.Ready && far < Hearing) { listens = 4.5f; }
        }
        if (talking) listens = 0; else if (listens > 0) { listens -= dt; return; }
        wasTalking = talking;
        if (talking && heard < 9 || (sayIn -= dt) > 0) return;
        heard = 0;
        if (far > 28 || parrot.Speak(asked, askedText) == 0) sayIn = 1;
        asked = Words.Kind.Nothing; askedText = null;
    }

    // The monster comes out of the body, if there is a friend to see it and room for it.
    public bool Turn()
    {
        Peer near = null; float best = anywhere ? 1000 : 9; Vector3 to = Vector3.zero, me = loco.Head;
        foreach (var p in net.peers.Values) if (p.Read(net.Clock, out var s) && s.neck.p.y > -20 && Vector3.Distance(s.neck.p, me) < best) { best = Vector3.Distance(s.neck.p, me); near = p; to = s.neck.p - me; }
        Vector3 at = new Vector3(me.x, World.FloorUnder(me), me.z);
        if (near == null || burst.Busy || me.y - at.y > 1.6f || !World.Clear(at + new Vector3(0, 1.5f, 0), 0.9f)) return false;
        float yaw = Mathf.Atan2(to.x, to.z);
        Break(at, yaw); return true;
    }

    // The hunter was in you and comes out now. force: also where there is hardly room.
    public bool BreakOpen(float yaw, bool force, out Vector3 at, out float way)
    {
        Vector3 me = loco.Head; at = new Vector3(me.x, World.FloorUnder(me), me.z); way = yaw;
        if (Now != State.You || burst.Busy && burst.Now < Burst.Gone || !force && (me.y - at.y > 1.6f || !World.Clear(at + new Vector3(0, 1.5f, 0), 0.6f))) return false;
        if (burst.Busy) burst.Stop(); Break(at, yaw); return true;
    }

    // It tears its way out of you, and that is the last you know of it.
    void Break(Vector3 at, float yaw)
    {
        burst.Begin(ape, at, yaw); net.SendTurned(at, yaw);
        Sounds.Play("rip", null, 1, 0.9f); Buzz.Both(1, 0.9f);
        ape.gameObject.SetActive(false); Died?.Invoke(); Die(false); fade = 1; grasp.Tell("", "", 0);
    }

    void Dead(float dt)
    {
        loco.velocity = Vector3.zero; hands[0] = hands[1] = null;
        if ((dead += dt) < blackAt + Black) return;
        ape.gameObject.SetActive(true); Now = State.You; talk.Possessed = false; fade = 1;
        loco.Teleport(Tunnels.Again(loco.Head, net.MyNumber));
        Sounds.Play("breath", null, 0.7f, 1.2f); Buzz.Both(0.5f, 0.2f);
    }

    // It came out of somebody else.
    void Turned(byte who, Vector3 at, float yaw)
    {
        if (!net.peers.TryGetValue(who, out var p) || !p.Read(net.Clock, out var s) || Vector3.Distance(s.neck.p, at) > 5) return;
        var body = others.Find(p);
        if (body == null || Now == State.Dead) return;
        at.y = World.FloorUnder(at + new Vector3(0, 0.6f, 0));
        burst.Begin(body, at, yaw); others.Hide(p, Black);
        if (Vector3.Distance(at, loco.Head) < 12) Buzz.Both(0.8f, 0.3f);
    }
}
