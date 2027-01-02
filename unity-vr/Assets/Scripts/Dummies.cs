using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Test dummies: monkeys without a player. Only the owner can make them, with his menu (Owner.cs), and do anything to them. They also work when nobody else is there.
// They move with the movement memory of the owner (Habits.cs) and talk with recorded voices. A dummy that is a mimic says what the owner has said before, and
// the owner can talk to all of them (Ears.cs): they answer, and whoever is called a mimic and is one screams and flies at the owner.
// They live on the headset of the owner. The others in the server only see and hear them (Net.cs); the owner's own phrases are not sent to them.
public class Dummies
{
    public const int Most = Net.MaxPuppets;
    public static readonly string[] Voices = { "ann", "bea", "cal" }, Lines = { "hello", "okay", "ask", "talk", "gasp" }; // names of sounds: a voice and a line together
    static readonly string[] Names = { "Dummy 1", "Dummy 2", "Dummy 3", "Dummy 4" };
    public enum Mode { Stay, Follow, Walk }
    public enum Line : byte { Hello, Okay, Ask, Talk, Gasp }
    const byte Bursts = 12;    // what else one of them does; below that it is the line that it says
    const float Hearing = 12, Back = Burst.Gone + 1;

    public class Dummy
    {
        public byte index; public string name; public Mode mode = Mode.Follow; public bool frozen, mimic, screams;
        public Vector3 Head => loco.Head; public bool Gone => gone > 0;
        public bool Talks => talks > 0;
        public string Doing => gone > 0 ? "gone" : screams ? "screams" : frozen ? "frozen" : mimic ? "mimic" : "";
        public Ape ape; internal string voice; internal TextMesh label; internal readonly Locomotion loco = new Locomotion { headLocal = new Vector3(0, 0.8f, 0) }; internal Habits habits;
        internal readonly Vector3?[] hands = new Vector3?[2]; internal readonly Quaternion[] turns = { Quaternion.identity, Quaternion.identity }; internal Quaternion head = Quaternion.identity;
        internal readonly Vector3?[] held = new Vector3?[2]; internal readonly Vector3[] slip = new Vector3[2], down = new Vector3[2];
        internal float found, gone, talks, sayIn, way, flight, avoid, stuck, detour, aside, rest, eyes; internal bool going; internal Stance stood; internal Vector3 home, speed, stuckAt, beside, goal; internal Quaternion lookAt = Quaternion.identity;
        internal bool caught, eaten; // the goo has it, see Goo.cs
        internal AudioSource mouth; internal AudioClip clip; internal Line? answer; internal Words.Kind asked; internal string question;
    }
    public readonly List<Dummy> all = new List<Dummy>();
    public Dummy driven;                       // the left thumbstick moves this one
    readonly Net net; readonly Locomotion me; readonly Mimic mimic; readonly Ape model; readonly Burst burst; readonly System.Random dice;

    public Dummies(Net net, Locomotion me, Mimic mimic, Ape model, Burst burst, int seed)
    {
        this.net = net; this.me = me; this.mimic = mimic; this.model = model; this.burst = burst; dice = new System.Random(seed);
        mimic.Spoken += Heard; net.PuppetsMoved += Moved; net.PuppetActed += Acted;
    }

    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    static float Way(Vector3 v) => Mathf.Atan2(-v.x, -v.z);
    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    static void Remove(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

    // ---------------------------------------------------------------- what the owner can do

    // head: where its head comes to be. null when there are enough of them.
    public Dummy Spawn(Vector3 head)
    {
        if (all.Count >= Most) return null;
        byte index = 0; while (all.Exists(x => x.index == index)) index++;
        var d = new Dummy { index = index, name = Names[index], voice = Voices[index % Voices.Length], habits = new Habits(mimic.habits, dice.Next()) };
        d.ape = Body(d.name, out d.label); d.loco.Planted += (hand, at, n, v) => { if (Vector3.Distance(at, me.Head) < 20) Sounds.Play(World.Surface(at, n), at, 0.5f, 1, 1); };
        all.Add(d); Put(d, head); Answer(d, Line.Hello, 0.7f); Sounds.Play("join", head, 0.7f, 0.6f, 6);
        return d;
    }

    Ape Body(string name, out TextMesh label)
    {
        var ape = UnityEngine.Object.Instantiate(model); ape.name = name; ape.gameObject.SetActive(true); label = Others.Label(ape, name); return ape;
    }

    // Puts it somewhere else at once, with its face to you.
    public void Put(Dummy d, Vector3 head)
    {
        if (d.screams) Calm(d, false);
        d.loco.Teleport(head - d.loco.headLocal); d.way = d.loco.bodyYaw = Way(me.Head - head); d.goal = d.stuckAt = head; d.rest = 4; d.beside = head - me.Head; d.beside.y = 0; d.beside = Flat(d.beside) < 0.1f ? G.Back * 1.6f : d.beside.normalized * Mathf.Clamp(Flat(d.beside), 1.4f, 2.6f); d.stuck = d.detour = 0; d.going = false; d.held[0] = d.held[1] = null;
        var face = G.Turn(G.Up, d.way);
        d.habits.Begin(new Habits.Pose { left = face * new Vector3(-0.27f, -0.75f, -0.22f), right = face * new Vector3(0.27f, -0.75f, -0.22f), leftTurn = face * Quaternion.Inverse(Game.Grip(0)), rightTurn = face * Quaternion.Inverse(Game.Grip(1)), head = face }, Mathf.Clamp(head.y - World.FloorUnder(head), 0.5f, 2));
    }

    public void Remove(Dummy d)
    {
        if (d.screams) Calm(d, false);
        if (driven == d) driven = null;
        if (!d.Gone) Sounds.Play("leave", d.Head, 0.7f, 0.8f, 6);
        Hush(d); if (d.mouth != null) Remove(d.mouth.gameObject); Remove(d.ape.gameObject); all.Remove(d);
    }
    public void Clear() { foreach (var d in all.ToList()) Remove(d); foreach (var s in seen.Values) Remove(s.ape.gameObject); seen.Clear(); }

    // The mimic gets into it, or leaves it.
    public void Take(Dummy d, bool on)
    {
        if (d.Gone || d.mimic == on || on && Tunnels.In(d.Head)) return;
        if (d.screams) Calm(d, false);
        d.mimic = on; Hush(d); d.sayIn = Between(1.5f, 3); Sounds.Play(on ? "neck" : "breath", d.Head, 0.9f, on ? 0.7f : 1.2f, 3); if (on) Sounds.Play("moan", d.Head, 0.5f, 0.7f, 3);
    }

    // It rises, screams and flies at you. Nobody else sees or hears that: for them it goes on standing where it stood. False when it cannot right now.
    public bool Scream(Dummy d)
    {
        d.found = 0;
        if (d.Gone || d.screams || Tunnels.In(d.Head) || Tunnels.In(me.Head) || !mimic.Howl(d.ape)) return false;
        d.stood = d.ape.Read(d.loco.turn * d.head); d.home = d.Head;
        Hush(d); d.mimic = d.screams = true; d.frozen = false; d.flight = 0; d.speed = Vector3.zero; if (driven == d) driven = null;
        return true;
    }
    // You have found it out: everybody looks at you, and after a while it comes.
    public void Discover(Dummy d)
    {
        if (mimic.stare.On || mimic.Hunted) return;
        foreach (var x in all) { Hush(x); x.found = 0; }
        d.found = mimic.Wait(); if (driven == d) driven = null; mimic.Gaze();
    }
    void Calm(Dummy d, bool touched) { d.screams = d.mimic = false; d.sayIn = Between(4, 8); d.loco.velocity = Vector3.zero; mimic.Hushed(d.ape, touched); d.loco.Teleport(d.home - d.loco.headLocal); d.stuckAt = d.home; d.held[0] = d.held[1] = null; }

    // The monster comes out of it. null, or why not.
    public string Monster(Dummy d)
    {
        Vector3 head = d.Head, at = new Vector3(head.x, World.FloorUnder(head), head.z);
        if (d.Gone) return d.name + " has no body right now";
        if (Tunnels.In(head)) return "Only in level 1";
        if (burst.Busy && burst.Now < Burst.Gone) return "One monster at a time";
        if (d.screams) Calm(d, false);
        if (head.y - at.y > 1.6f || !World.Clear(at + new Vector3(0, 1.5f, 0), 0.9f)) return "No room for the monster there";
        Hush(d); Vector3 to = me.Head - head; float yaw = Mathf.Atan2(to.x, to.z);
        if (burst.Busy) burst.Stop();
        burst.Begin(d.ape, at, yaw); net.SendPuppetDid(d.index, Bursts, at, yaw);
        d.gone = Back; d.mimic = d.frozen = false; d.ape.gameObject.SetActive(false); if (driven == d) driven = null;
        if (Vector3.Distance(head, me.Head) < 12) Buzz.Both(0.8f, 0.3f);
        return null;
    }

    // ---- what the goo in the tunnels does to them, see Goo.cs
    public IEnumerable<(byte index, Ape ape, Vector3 head)> Standing { get { foreach (var d in all) if (!d.Gone) yield return (d.index, d.ape, d.Head); foreach (var (k, s) in seen) if (s.ape.gameObject.activeSelf) yield return (k, s.ape, s.ape.Chest.p + new Vector3(0, 0.22f, 0)); } }
    public void Hold(byte index, bool on) { var d = all.Find(x => x.index == index); if (d == null || d.caught == on) return; d.caught = on; if (on) { Hush(d); d.going = false; if (driven == d) driven = null; } }
    // It went down in it, and comes back somewhere near you.
    public void Swallow(byte index)
    {
        if (seen.TryGetValue(index, out var s)) { s.hidden = 1; s.ape.gameObject.SetActive(false); }
        var d = all.Find(x => x.index == index); if (d == null || d.Gone) return; Hush(d); d.caught = d.frozen = d.mimic = false; d.eaten = true; d.gone = Mimic.Black; d.ape.gameObject.SetActive(false);
    }
    Vector3 Again(Dummy d)
    {
        if (!d.eaten) return d.Head + new Vector3(0, 0.3f, 0);
        d.eaten = false; if (!Tunnels.In(me.Head)) return d.Head; for (int i = 0; i < 12; i++) { Vector3 at = me.Head + G.Turn(G.Up, i * 2.4f) * G.Forward * 1.4f; if (Tunnels.Inside(at, 0.4f) && !World.Sweep(me.Head, at, 0.2f, out _)) return at; } return me.Head;
    }

    public void Speak(Dummy d) { d.answer = Line.Talk; d.asked = Words.Kind.Nothing; d.question = null; d.sayIn = 0; }

    // ---------------------------------------------------------------- every frame

    readonly List<Net.Puppet> sending = new List<Net.Puppet>(); float sendIn, more;

    // stick: the left thumbstick; view: where you look.
    public void Step(float dt, float t, Quaternion view, Vector2 stick)
    {
        look = view * G.Forward; bool speaks = false;
        foreach (var d in all) { One(d, dt, t, d == driven ? stick : Vector2.zero); speaks |= d.Talks && Vector3.Distance(d.Head, me.Head) < 20; }
        // what comes out of the speakers can come back through the microphone
        echo = speaks ? 0.4f : echo - dt; mimic.dummySpeaks = echo > 0; mimic.dummiesListen = all.Count > 0;
        Watch(dt);
        if (all.Count > 0) more = 1; else if ((more -= dt) <= 0) return;
        if (!net.Running || (sendIn -= dt) > 0) return;
        sendIn = Mathf.Max(0, sendIn + 0.05f); sending.Clear();
        foreach (var d in all)
        {
            var s = d.screams ? d.stood : d.ape.Read(d.loco.turn * d.head); if (d.Gone) s.neck.p = s.left.p = s.right.p = Owner.Nowhere;
            sending.Add(new Net.Puppet { index = d.index, voice = (byte)Array.IndexOf(Voices, d.voice), s = s });
        }
        net.SendPuppets(sending);
    }
    float echo; Vector3 look = G.Forward;

    void One(Dummy d, float dt, float t, Vector2 stick)
    {
        if (d.gone > 0)
        {
            if ((d.gone -= dt) > 0) return;
            d.ape.gameObject.SetActive(true); d.gone = 0; Put(d, Again(d)); Sounds.Play("join", d.Head, 0.7f, 0.6f, 6); Answer(d, Line.Gasp, 0.5f);
        }
        if (d.talks > 0) { d.talks -= dt; if (d.mouth != null) d.mouth.transform.position = G.U(d.Head); }
        if (d.screams && Tunnels.In(me.Head)) Calm(d, false); if (d.mimic && Tunnels.In(d.Head)) Take(d, false); // there are no monsters in the tunnels
        if (d.found > 0 && !mimic.stare.On) d.found = 0;
        if (d.found > 0 && (d.found -= dt) <= 0 && !Scream(d)) mimic.stare.End();
        if (mimic.stare.On) { mimic.stare.Turn(d.ape, d.ape.Read(d.loco.turn * d.head)); Name(d.label, d.Head + new Vector3(0, 0.3f, 0)); return; }
        if (d.screams) Fly(d, dt);
        else if (d.caught) { for (int i = 0; i < 2; i++) if (d.hands[i] is Vector3 h) d.hands[i] = h + new Vector3(Mathf.Sin(t * 23 + i * 2), Mathf.Sin(t * 19 + i), Mathf.Sin(t * 29 + i * 3)) * (dt * 0.25f); }
        else if (!d.frozen)
        {
            float speed = d == driven ? Drive(d, stick) : Think(d, dt);
            d.habits.talking = d.Talks; var pose = d.habits.Play(dt, d.way, speed);
            d.loco.Carry(Mathf.Min(dt, 0.05f), d.habits.Went, d.habits.High);
            // it looks at you when you are near
            Vector3 to = me.Head - d.Head; bool sees = to.magnitude is > 0.1f and < 9 && (d.Talks || mimic.ears.SelfSpeaks || Mathf.PerlinNoise(t * 0.35f, 3.7f + d.index * 5) > 0.45f);
            d.eyes = Mathf.MoveTowards(d.eyes, sees ? speed > 0 ? 0.45f : 0.8f : 0, dt * 2.2f);
            if (to.sqrMagnitude > 0.01f) d.lookAt = Quaternion.Slerp(d.lookAt, Quaternion.LookRotation(-to.normalized, Vector3.up), 1 - Mathf.Exp(-dt * 7));
            d.head = Quaternion.Slerp(pose.head, Quaternion.RotateTowards(G.Turn(G.Up, d.loco.bodyYaw), d.lookAt, 75), G.Smooth(0, 1, d.eyes));
            Hands(d, pose, dt); Speech(d, dt);
        }
        Game.PoseAvatar(d.ape, d.loco, d.head, d.hands, d.turns, dt); var s = d.ape.Read(d.loco.turn * d.head); d.ape.PoseHead(new Pose3(s.neck.p, s.head)); mimic.stare.Turn(d.ape, s);
        Name(d.label, d.Head + new Vector3(0, 0.3f, 0));
    }

    void Name(TextMesh label, Vector3 over)
    {
        Vector3 at = G.U(over), away = at - G.U(me.Head);
        label.transform.position = at; if (away.sqrMagnitude > 0.01f) label.transform.rotation = Quaternion.LookRotation(away);
        label.gameObject.SetActive(away.magnitude < 15);
    }

    // A hand that rests on the ground stays there while the body goes on, as in Mimic.Moved.
    void Hands(Dummy d, Habits.Pose pose, float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 free = d.Head + (i == 0 ? pose.left : pose.right); d.turns[i] = i == 0 ? pose.leftTurn : pose.rightTurn; d.slip[i] *= Mathf.Exp(-dt * 14);
            if (!d.habits.Holds(i) || d.held[i] != null && Flat(free - d.held[i].Value) > 0.3f)
            {
                if (d.held[i] != null) d.slip[i] = d.held[i].Value - free;
                d.held[i] = null; d.hands[i] = free + d.slip[i] - d.loco.origin; continue;
            }
            Vector3 at = free + d.slip[i]; float ground = World.FloorUnder(new Vector3(at.x, d.Head.y, at.z));
            if (d.held[i] == null) { d.down[i] = at; at.y = Mathf.Abs(at.y - ground) < 0.2f ? ground + Ape.PalmHeight : at.y; d.held[i] = at; d.loco.Tap(i, at, 1.5f); }
            d.down[i] = Vector3.Lerp(d.held[i].Value, d.down[i], Mathf.Exp(-dt * 25)); d.hands[i] = d.down[i] - d.loco.origin;
        }
    }

    float Drive(Dummy d, Vector2 stick)
    {
        if (stick.magnitude < 0.2f) return 0;
        Vector3 ahead = new Vector3(look.x, 0, look.z).normalized, right = Vector3.Cross(ahead, Vector3.up);
        d.way = Way(ahead * stick.y + right * stick.x); return d.habits.Usual * Mathf.Lerp(0.5f, 1.4f, stick.magnitude);
    }

    // Where to go. Returns how fast.
    float Think(Dummy d, float dt)
    {
        Vector3 my = d.Head, to = me.Head - my; d.avoid -= dt; d.detour -= dt;
        if (d.mode == Mode.Stay) { d.going = false; if (Flat(to) is > 0.3f and < 9) d.way = Way(to); return 0; }
        if ((d.rest -= dt) <= 0 && !d.going)
        {
            // another place: next to you, or somewhere round here
            bool follow = d.mode == Mode.Follow; d.rest = follow ? Between(4, 9) : Between(1, 4);
            d.beside = G.Turn(G.Up, Between(0, 6.28f)) * G.Forward * (follow ? Between(1.3f, 2.6f) : Between(3, 9));
            if (!follow) d.goal = Tunnels.Keep(new Vector3(my.x + d.beside.x, my.y, my.z + d.beside.z), 1);
        }
        if (d.mode == Mode.Follow) d.goal = me.Head + d.beside;
        Vector3 line = d.goal - my; line.y = 0; float dist = line.magnitude;
        if (dist < 0.6f || !d.going && dist < 1.3f) { d.going = false; d.stuck = 0; d.stuckAt = my; if (Flat(to) is > 0.3f and < 9) d.way = Way(to); return 0; }
        d.going = true; float way = Way(line);
        if ((d.stuck += dt) > 2)
        {
            // no way through here: go round for a moment. Somebody who only walks about goes somewhere else
            if (Vector3.Distance(d.stuckAt, my) < 0.8f) { d.detour = Between(1.2f, 2.2f); d.aside = way + Between(0.9f, 2) * (dice.Next(2) * 2 - 1); if (d.mode == Mode.Walk) { d.going = false; d.rest = 0; } }
            d.stuck = 0; d.stuckAt = my;
        }
        if (d.detour <= 0 && d.avoid <= 0)
        {
            d.avoid = 0.2f; d.aside = way;
            for (int i = 0; i < 9; i++)
            {
                float a = way + (i + 1) / 2 * 0.4f * (i % 2 == 1 ? 1 : -1); Vector3 go = G.Turn(G.Up, a) * G.Forward;
                if (!World.Sweep(my, my + go * Mathf.Min(1.6f, dist), 0.22f, out _)) { d.aside = a; break; }
            }
        }
        d.way = d.aside; return d.habits.Usual * Mathf.Lerp(0.7f, 1.25f, Mathf.InverseLerp(1, 8, dist));
    }

    // Like the mimic of a player, see Mimic.Haunt.
    void Fly(Dummy d, float dt)
    {
        d.flight += dt; Vector3 to = me.Head + new Vector3(0, -0.1f, 0) - d.Head;
        if (d.flight > Mimic.Longest || mimic.Now == Mimic.State.Dead) { Calm(d, false); return; }
        d.way = Way(to); d.speed = d.loco.velocity = Mimic.Rush(d.speed, to, d.flight, Mathf.Min(dt, 0.05f)); d.loco.Glide(Mathf.Min(dt, 0.05f), d.speed, true);
        d.held[0] = d.held[1] = null; d.head = Mimic.Wings(d.loco, d.way, d.flight, d.hands, d.turns);
        if (d.flight > Mimic.Rise && to.magnitude < Mimic.Touching) Calm(d, true);
    }

    // ---------------------------------------------------------------- talking

    void Answer(Dummy d, Line what, float soon) { d.answer = what; d.asked = Words.Kind.Nothing; d.question = null; d.sayIn = soon; }

    void Speech(Dummy d, float dt)
    {
        if (d.Talks || (d.sayIn -= dt) > 0) return;
        // without being asked it only talks to somebody who is near and not speaking, and never two at once
        bool asked = d.answer != null;
        if (!asked && (mimic.ears.SelfSpeaks || mimic.parrot.Voice || Vector3.Distance(d.Head, me.Head) > 15)) { d.sayIn = 1; return; }
        if (all.Exists(x => x.Talks)) { d.sayIn = 0.4f; return; }
        var what = d.answer ?? (dice.NextDouble() < 0.25 ? Line.Ask : Line.Talk); d.answer = null; d.sayIn = d.mimic ? Between(4, 10) : Between(9, 20);
        if (d.mimic && mimic.parrot.Phrase(d.asked, d.question, mimic.ears.Ready) is float[] mine) Yours(d, mine); else Say(d, what);
    }

    void Say(Dummy d, Line what) { d.talks = 1.3f; Voice(d.voice, what, d.Head, d.index); net.SendPuppetDid(d.index, (byte)what, d.Head, 0); }
    static void Voice(string voice, Line what, Vector3 at, byte index) { string name = voice + Lines[(int)what]; Sounds.Play(name, at, 1, 1, 2.5f, Names[index]); }

    // With your own voice, and only on this headset.
    void Yours(Dummy d, float[] sound)
    {
        d.talks = sound.Length / 48000f + 0.2f;
        if (!Application.isPlaying) return;
        if (d.mouth == null) { d.mouth = new GameObject("Mouth").AddComponent<AudioSource>(); d.mouth.playOnAwake = false; d.mouth.spatialBlend = 1; d.mouth.dopplerLevel = 0; d.mouth.minDistance = 2.5f; d.mouth.maxDistance = 90; }
        Remove(d.clip); d.clip = AudioClip.Create("Yours", sound.Length, 1, 48000, false); d.clip.SetData(sound, 0);
        d.mouth.transform.position = G.U(d.Head); d.mouth.clip = d.clip; d.mouth.Play();
    }
    void Hush(Dummy d) { d.talks = 0; d.answer = null; Sounds.Cut(Names[d.index]); if (d.mouth != null) d.mouth.Stop(); Remove(d.clip); d.clip = null; }

    // You have said this. null: you have called somebody a mimic.
    public void Heard(string text)
    {
        Dummy who = null, liar = null; float best = 1e9f, worst = 1e9f;
        foreach (var d in all)
        {
            Vector3 to = d.Head - me.Head; if (d.Gone || d.screams || to.magnitude > Hearing) continue;
            // the one you look at, or else the nearest
            float fit = to.magnitude / 4 + Vector3.Angle(to, look) / 30;
            if (fit < best) { best = fit; who = d; }
            if (d.mimic && fit < worst) { worst = fit; liar = d; }
        }
        if (who == null) return;
        // a mimic feels found out, unless you clearly speak to another one
        if (text == null) { if (liar != null && worst < best + 2) { Discover(liar); return; } if (!who.frozen) Answer(who, Line.Gasp, 0.2f); return; }
        if (who.frozen) return;
        var kind = Words.Of(text); if (kind == Words.Kind.Nothing) return;
        Answer(who, kind == Words.Kind.Greeting ? Line.Hello : kind is Words.Kind.Question or Words.Kind.YesNo ? Line.Okay : Line.Ask, Between(0.1f, 0.4f)); who.asked = kind; who.question = text;
    }

    // ---------------------------------------------------------------- the dummies of the owner, for everybody else

    class Seen { public Ape ape; public TextMesh label; public string voice; public Peer where = new Peer(); public float silent, hidden; }
    readonly Dictionary<byte, Seen> seen = new Dictionary<byte, Seen>();
    public IEnumerable<Ape> Bodies { get { foreach (var d in all) yield return d.ape; foreach (var s in seen.Values) yield return s.ape; } }
    public int Visible => seen.Values.Count(s => s.ape.gameObject.activeSelf);

    void Moved(float sent, List<Net.Puppet> puppets)
    {
        foreach (var p in puppets)
        {
            if (p.index >= Most || p.voice >= Voices.Length) continue;
            if (!seen.TryGetValue(p.index, out var s)) { seen[p.index] = s = new Seen { voice = Voices[p.voice] }; s.ape = Body(Names[p.index], out s.label); s.ape.remote = true; Sounds.Play("join", p.s.neck.p, 0.5f, 0.6f, 6); }
            s.silent = 0; s.where.Add(net.Clock, sent, p.s);
        }
        foreach (var k in seen.Keys.Where(k => !puppets.Exists(p => p.index == k)).ToList()) seen[k].silent = 99;
    }

    void Watch(float dt)
    {
        foreach (var k in seen.Keys.ToList())
        {
            var s = seen[k];
            if ((s.silent += dt) > 2) { Sounds.Play("leave", G.U(s.ape.body.position), 0.7f, 0.8f, 6); Remove(s.ape.gameObject); seen.Remove(k); continue; }
            s.hidden -= dt; if (!s.where.Read(net.Clock, out var at)) continue;
            bool on = at.neck.p.y > -20 && s.hidden <= 0; if (s.ape.gameObject.activeSelf != on) s.ape.gameObject.SetActive(on);
            if (!on) continue;
            at = mimic.stare.Show(s.ape, at); Name(s.label, at.neck.p + new Vector3(0, 0.5f, 0));
        }
    }

    void Acted(byte index, byte what, Vector3 at, float yaw)
    {
        if (!seen.TryGetValue(index, out var s)) return;
        if (what < Lines.Length) Voice(s.voice, (Line)what, at, index);
        else if (what == Bursts && !(burst.Busy && burst.Now < Burst.Gone) && mimic.Now != Mimic.State.Dead && s.where.Read(net.Clock, out var was) && Vector3.Distance(was.neck.p, at) < 5)
        {
            if (burst.Busy) burst.Stop();
            at.y = World.FloorUnder(at + new Vector3(0, 0.6f, 0)); burst.Begin(s.ape, at, yaw); s.hidden = 1; s.ape.gameObject.SetActive(false);
            if (Vector3.Distance(at, me.Head) < 12) Buzz.Both(0.8f, 0.3f);
        }
    }
}
