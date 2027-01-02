using System;
using System.Collections.Generic;
using UnityEngine;

// What the black goo in the tunnels does. It comes out of the walls somewhere, creeps along on every side of the tunnels and hears whoever moves or speaks there. Whoever gets too near is grabbed by its hands from all sides and torn to pieces, see GooKill.cs.
// Blood that runs into it and arms that fall into it become a part of it: it gets bigger, red veins run through it, and one more of its hands has fur. Blood and arms also draw it away from you.
// It never gets into a hall. The host decides where it is and whom it gets; everything that is to be seen of that every headset works out by itself. How it looks is in GooLook.cs. Nothing in here tells the player anything in words.
public partial class Goo : MonoBehaviour
{
    public GooLook look; public Wreck wreck;

    public enum Stage : byte { None, Creeps, Strikes, Holds, Feeds, Drains }
    // Seconds. Its hands shoot out for so long, and until then you can still get away. What comes after that, and when, is in GooKill.cs. And so long it stays there afterwards.
    public const float Strike = 0.45f, Feeding = 7;
    public const float Reaches = 0.45f, Away = 1.5f; // so close to its edge it strikes, and so far you have to get from where you were, in metres
    public const byte Puppet = 100;                // numbers from here on are test dummies, see Dummies.cs
    public float soonest = 25, latest = 40;        // seconds until it comes, when somebody is in the tunnels

    public Stage Now { get; private set; }
    public byte Who { get; private set; }          // whom it strikes at or holds
    public float Age { get; private set; }         // seconds since this stage began
    public bool Holds { get; private set; }        // it has you
    public float Speed { get; private set; }
    public bool Hunts => Now != Stage.None && since < Loses;
    public int Limbs { get; private set; } public const int Arms_ = 8; // so many arms are in it, and no more than these are counted
    public float Near { get; private set; }        // 0 to 1: how close to you it is
    public bool There => Now is not (Stage.None or Stage.Drains);
    public event Action Died;                      // you have gone down in it
    public Func<byte, float> Voice;                // how loud this player speaks right now, 0 to 1

    Net net; Locomotion loco; Mimic mimic; Others others; Arms arms; Dummies dummies; Ape own; Grasp grasp; Camcorder film; Tunnels tunnels; System.Random dice;
    bool can; byte seed, turn; GooLook.Heart heart; float reach = -9, eaten, lived, comesIn = -1, tellIn; Quaternion view = Quaternion.identity; // its heart is where the net counts from: the cells -128 to 127
    bool Rules => !net.Running || net.Hosting;
    float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

    public void Begin(Net net, Locomotion loco, Mimic mimic, Others others, Arms arms, Dummies dummies, Ape own, Grasp grasp, Camcorder film, Tunnels tunnels, int seed)
    {
        this.net = net; this.loco = loco; this.mimic = mimic; this.others = others; this.arms = arms; this.dummies = dummies; this.own = own; this.grasp = grasp; this.film = film; this.tunnels = tunnels; dice = new System.Random(seed);
        GooLook.Prepare(); tunnels.dims = look.Dims; tunnels.Dark += at => { if (Vector3.Distance(at, loco.Head) < 25) Sounds.Play("lampoff", at, 0.8f, 0.7f, 3); };
        arms.deep = look.At; arms.Eaten += Fuse; arms.blood.drinks = Drinks; look.Slapped += Slap; look.Blinked += Blink; look.Snatched += Snatch;
        wreck.deep = look.At; wreck.Fell += (at, much) => { look.Blot(at, much); shiver = 1; Sounds.Play("splat", at, 0.9f, Between(0.75f, 1), 3); Sounds.Play("gulp", at, 0.8f, Between(0.6f, 0.8f), 3); Feel(at, 7, 0.4f, 0.08f); };
        net.OozeIs += o => { if (!Rules) Learn(o); }; net.Poured += Call;
    }

    // Everything as if it had never been here.
    public void Clear() { Let(); Now = Stage.None; reach = -9; eaten = lived = 0; Limbs = 0; comesIn = -1; since = 99; spared.Clear(); look.Hide(); foreach (var f in fetches) f.age = 9; grasp.cover = 0; known = false; }

    // ---------------------------------------------------------------- who is there

    struct Person { public byte number; public Vector3 head, go; public float pace; public Ape ape; } // go: where to, and how fast
    readonly List<Person> folk = new List<Person>(); readonly Dictionary<byte, (Vector3 at, float pace, Vector3 go)> paces = new Dictionary<byte, (Vector3, float, Vector3)>(); readonly Dictionary<byte, float> spared = new Dictionary<byte, float>(); readonly List<byte> old = new List<byte>();
    static Vector3 Low(Vector3 head) => head - new Vector3(0, 0.35f, 0);

    void Gather(float dt)
    {
        folk.Clear(); look.heads.Clear();
        if (can && Tunnels.In(loco.Head)) Add(net.MyNumber, loco.Head, own); else paces.Remove(net.MyNumber);
        foreach (var (n, p) in net.peers) if (p.Read(net.Clock, out var s) && s.neck.p.y > -20 && Tunnels.In(s.neck.p) && !others.Hidden(p)) Add(n, s.neck.p + new Vector3(0, 0.22f, 0), others.Find(p)); else paces.Remove(n);
        if (dummies != null) foreach (var (i, ape, head) in dummies.Standing) if (Tunnels.In(head)) Add((byte)(Puppet + i), head, ape);
        old.Clear(); foreach (byte k in spared.Keys) old.Add(k); foreach (byte k in old) if ((spared[k] -= dt) <= 0) spared.Remove(k);
        void Add(byte n, Vector3 head, Ape ape)
        {
            // how fast it moves; a jump from one place to another does not count
            if (!paces.TryGetValue(n, out var was)) was = (head, 0, Vector3.zero); Vector3 now = dt > 0 ? (head - was.at) / dt : Vector3.zero; now.y *= 0.5f; if (now.magnitude > 30) now = was.go = Vector3.zero; float k = 1 - Mathf.Exp(-dt * 5), pace = Mathf.Lerp(was.pace, now.magnitude, k); now.y = 0; now = Vector3.Lerp(was.go, now, k); paces[n] = (head, pace, now);
            look.heads.Add(head); folk.Add(new Person { number = n, head = Tunnels.Close(head, Tunnels.Centre(heart.at)), pace = pace, go = now, ape = ape });
        }
    }
    bool Find(byte who, out Person p) { foreach (var x in folk) if (x.number == who) { p = x; return true; } p = default; return false; }
    // Where somebody will be when its hands close. It only reckons with that when they run further into it: whoever runs away can still get away.
    Vector3 Ahead(in Person p)
    {
        Vector3 go = Vector3.ClampMagnitude(p.go * Strike, 3); if (go.magnitude < 0.2f || look.At(Low(p.head + go)) < look.At(Low(p.head)) + 0.2f) return Vector3.zero;
        return Physics.Raycast(G.U(p.head), G.U(go), out var h, go.magnitude + 0.4f, 1, QueryTriggerInteraction.Ignore) ? go.normalized * Mathf.Max(0, h.distance - 0.4f) : go;
    }
    Ape Body(byte who) => who == net.MyNumber ? own : Find(who, out var p) ? p.ape : who < Puppet && net.peers.TryGetValue(who, out var peer) ? others.Find(peer) : null;

    // ---------------------------------------------------------------- what it hears, and where it goes

    const float Loses = 6, Roams = 0.9f;           // seconds: for so long it goes on to where it has heard somebody
    byte prey; float since = 99, senseIn, chase, cool, rest, far, lonely, baitIn; GooLook.Heart goal; bool goes; Vector2Int trace; Vector3 begun; readonly GooLook.Map way = new GooLook.Map(14), round = new GooLook.Map(7); readonly List<Vector2Int> can_ = new List<Vector2Int>(), ahead = new List<Vector2Int>();

    // How far from its edge it notices somebody: whoever speaks or runs is heard far, whoever creeps much less, and it always feels who stands right in front of it.
    float Ear(in Person p) { float voice = Voice?.Invoke(p.number) ?? 0; return Mathf.Max(voice > 0 ? 10 + 16 * voice : 0, Mathf.Clamp(5 + (p.pace - 0.5f) * 7, 5, 26)); }

    // How far its edge still is from somebody. Whoever is in a hall is as far away as the nearest way in. edge: how far away its edge can be heard from there, and that never gets through the way in
    float Off(Vector3 head, bool edge = false)
    {
        var c = Tunnels.At(head); if (!Tunnels.IsHall(c)) return -look.At(Low(head)); float best = 99; int open = Tunnels.Open(c);
        for (int d = 0; d < 4; d++) { var n = c + Tunnels.Steps[d]; if ((open >> d & 1) != 0 && !Tunnels.IsHall(n)) best = Mathf.Min(best, (edge ? Mathf.Max(0, look.To(n) + 4 - reach) : look.To(n) + 4 - reach) + Vector3.Distance(Flat_(head), Flat_((Tunnels.Centre(n) + Tunnels.Centre(c)) / 2))); } return best;
        static Vector3 Flat_(Vector3 v) { v.y = 0; return v; }
    }

    void Sense(float dt)
    {
        since += dt; cool -= dt; bored -= dt; if ((senseIn -= dt) > 0) return; senseIn = 0.1f;
        float best = 0, nearest = 999; Person found = default;
        foreach (var p in folk)
        {
            float off = Off(p.head); nearest = Mathf.Min(nearest, off); if (spared.ContainsKey(p.number) || bored > 0 && Tunnels.IsHall(Tunnels.At(p.head))) continue;
            float ear = Ear(p); if (off > ear) continue; float score = 1 - off / ear + (p.number == prey && since < 2 ? 0.3f : 0); if (score > best) { best = score; found = p; }
        }
        far = nearest;
        if (best > 0) { if (since > Loses) { chase = 0; Roar(); } prey = found.number; since = 0; trace = Tunnels.At(found.head); if (Tunnels.IsHall(trace) && look.To(goal.at) < 4 && (waits += 0.1f) > 12) { waits = 0; bored = 25; since = Loses; rest = 0; goes = false; } else { if (!Tunnels.IsHall(trace)) waits = 0; Go(trace); } }
        // an arm or blood, if nobody is closer
        else if ((baitIn -= 0.1f) <= 0 && since > 1.5f) { baitIn = 0.5f; if (Smells(out var c)) { since = Mathf.Max(since, Loses); Go(c); bait = 1; } }
    }
    float bait, waits, bored; int roars;           // it waits so long where a hall begins when somebody is in there, and then it goes away for a while
    void Roar() => roars++;

    bool Smells(out Vector2Int c)
    {
        Vector2Int at = default; float best = Smell; void Try(Vector3 p) { if (!Tunnels.In(p)) return; var k = Tunnels.At(p); if (Tunnels.IsHall(k)) return; float d = look.To(k); if (d < best && look.At(p) < 0.25f) { best = d; at = k; } }
        foreach (var p in arms.Lying) Try(p); for (int i = 0; i < arms.blood.puddles.Length; i++) if (arms.blood.Tells(i, out var p, out float area, out _) && area > 0.05f) Try(p); c = at; return best < Smell;
    }
    const float Smell = 44;                        // metres along the tunnels

    void Go(Vector2Int c)
    {
        // it cannot get into a hall, but it comes to where that begins
        if (Tunnels.IsHall(c)) { int open = Tunnels.Open(c); float best = 999; var near = c; for (int d = 0; d < 4; d++) { var n = c + Tunnels.Steps[d]; if ((open >> d & 1) != 0 && !Tunnels.IsHall(n) && look.To(n) < best) { best = look.To(n); near = n; } } if (near == c) return; c = near; }
        if (goes && goal.at == c) return; goal = new GooLook.Heart { at = c, way = Any(c) }; goes = true; rest = 0;
    }
    // An open way out of a cell, if there is one that does not lead into a hall.
    static int Any(Vector2Int c) { int open = Tunnels.Open(c), any = 0; for (int d = 0; d < 4; d++) if ((open >> d & 1) != 0) { any = d; if (!Tunnels.IsHall(c + Tunnels.Steps[d])) return d; } return any; }

    // So far it wants to reach: it spreads all the time it is there, and with everything that it eats.
    float Full => Mathf.Min(GooLook.Most, 6 + 3 * G.Smooth(0, 200, lived) + 7 * eaten);

    void Think(float dt)
    {
        if (folk.Count == 0) lonely += dt; else lonely = 0;
        if (Now == Stage.None)
        {
            if (folk.Count == 0) { comesIn = -1; return; } if (comesIn < 0) comesIn = Between(soonest, latest);
            if ((comesIn -= dt) <= 0) { var p = folk[dice.Next(folk.Count)]; if (Place(p.head, 4, 6, out var c, p.go)) Rise(c); else comesIn = 1; } return;
        }
        Age += dt; lived += dt; eaten = Mathf.Max(0, eaten - dt * 0.003f); Sense(dt); float want = Full, fast = reach < want ? 1.4f : 0.9f, go = 0;
        if (Now == Stage.Creeps)
        {
            chase = since < Loses ? chase + dt : 0; bait = Mathf.Max(0, bait - dt * 0.3f);
            if (goes) { go = since < Loses ? 2.4f + 0.6f * eaten + 0.6f * G.Smooth(0, 25, chase) : bait > 0 ? 1.9f : Roams; if (!heart.Follow(goal, way, Speed * dt)) { goes = false; rest = Between(1, 4); } }
            else if ((rest -= dt) <= 0 && folk.Count > 0 && Place(folk[dice.Next(folk.Count)].head, 1, 4, out var c)) Go(c);
            if (cool <= 0) foreach (var p in folk) if (!spared.ContainsKey(p.number) && look.At(Low(p.head)) > -Reaches) { begun = p.head + Ahead(p); Set(Stage.Strikes, p.number, 0, (byte)dice.Next(256)); break; }
            // too far from everybody, or nobody there any more: it comes up somewhere else, and soon when somebody has run away from it
            if (far > 45) lonely_ += dt; else lonely_ = 0; if (lonely > 6 || lonely_ > 4) { Set(Stage.Drains, 0, 0, seed); again = lonely > 6 ? 0.7f : 0.35f; }
        }
        else if (Now is Stage.Strikes or Stage.Holds)
        {
            // it surges over whoever it has. Whoever is in the middle of it does not get away, however fast
            bool there = Find(Who, out var p); if (there) { float deep = look.At(Low(p.head)); if (deep > -20) { want = Mathf.Max(want, reach - deep + 3); fast = Now == Stage.Holds ? 6 : 3; } }
            if (Now == Stage.Strikes && Age >= Strike) { if (there && (Vector3.Distance(p.head, begun) < Away || look.At(Low(p.head)) > 0.5f) && !Tunnels.IsHall(Tunnels.At(p.head))) { begun = p.head; Hang(p); Set(Stage.Holds, Who, 0, seed); } else { cool = 1.5f; Set(Stage.Creeps, 0, 0, seed); } }
            else if (Now == Stage.Holds && Age >= Dies) { spared[Who] = 14; eaten = Mathf.Min(1, eaten + 0.3f); Set(Stage.Feeds, 0, 0, seed); }
            else if (Now == Stage.Holds && Age > 0.5f && (!there || Vector3.Distance(p.head, begun) > 6)) { cool = 1.5f; Set(Stage.Creeps, 0, 0, seed); } // it got away after all: the owner has fetched it, or it has left the server
        }
        else if (Now == Stage.Feeds)
        {
            bool back = false; foreach (var p in folk) back |= spared.ContainsKey(p.number) && look.At(Low(p.head)) > -14; // whoever starts again does not start in it
            if (back) { Set(Stage.Drains, 0, 0, seed); again = 0.7f; } else if (Age > Feeding) { goes = false; since = 99; Set(Stage.Creeps, 0, 0, seed); }
        }
        else if (Now == Stage.Drains) { want = -3; fast = 3.5f; if (reach <= -2.9f) { Now = Stage.None; lived = 0; comesIn = folk.Count == 0 ? -1 : Between(soonest, latest) * again; tellIn = 0; } }
        Speed = Mathf.MoveTowards(Speed, go, dt * 2.5f); reach = Mathf.MoveTowards(reach, want, dt * fast);
        // so far out that the tunnels repeat: it is counted from the other side
        var home = Tunnels.Wrap(heart.at); if (home != heart.at) { goal.at += home - heart.at; heart.at = home; }
    }
    float lonely_, again = 0.7f;

    // A cell so many steps away from somebody along the tunnels. When it has to come up there, it is round a corner from everybody, and ahead of whoever runs: go.
    bool Place(Vector3 by, int least, int most, out Vector2Int c, Vector3 go = default)
    {
        var from = Tunnels.At(by); round.Learn(new GooLook.Heart { at = from, way = Any(from) }); can_.Clear(); ahead.Clear(); c = default;
        foreach (var (k, d) in round.one)
        {
            if (d < least || d > most || Tunnels.IsHall(k) || k == from) continue; bool good = true;
            if (least >= 3) { good = k.x != from.x && k.y != from.y; foreach (var p in folk) good &= (Tunnels.Centre(k) - p.head).sqrMagnitude > 20 * 20; }
            if (!good) continue; can_.Add(k); if (go.magnitude > 1.5f && Vector3.Dot((Tunnels.Centre(k) - by).normalized, go.normalized) > 0.3f) ahead.Add(k);
        }
        var all = ahead.Count > 0 ? ahead : can_; if (all.Count == 0) return false; c = all[dice.Next(all.Count)]; return true;
    }

    void Rise(Vector2Int c)
    {
        heart = new GooLook.Heart { at = c, way = Any(c) }; if (Tunnels.IsHall(heart.Next)) { comesIn = 1; return; }
        reach = -2; lived = 0; since = 99; goes = false; rest = 2; Speed = 0; lonely_ = 0; Set(Stage.Creeps, 0, 0, (byte)dice.Next(256));
    }

    // The owner wants to see it, or to be rid of it.
    public void Call(Vector3 by)
    {
        if (!Rules) return; if (Now is not (Stage.None or Stage.Drains)) { if (Now != Stage.Holds) { Set(Stage.Drains, 0, 0, seed); again = 0.7f; } return; }
        if (!Tunnels.In(by) || !Place(by, 3, 4, out var c) && !Place(by, 2, 6, out c)) return; Rise(c); reach = 2; Go(Tunnels.At(by)); trace = goal.at; since = 0; chase = 0;
    }

    void Set(Stage stage, byte who, float age, byte s)
    {
        bool fresh = stage != Now || who != Who; var was = Now; if (fresh) turn++; if (stage is not (Stage.Holds or Stage.Feeds)) Let(); // once it feeds, what is to be seen of it goes on to its end
        Now = stage; Who = who; Age = age; seed = s; tellIn = 0; if (fresh && stage == Stage.Strikes) Lash(); if (fresh && stage == Stage.Holds) Catch(age);
        if (fresh && stage == Stage.Drains && look.On && Tunnels.In(loco.Head)) { float off = Off(loco.Head, true); if (off < 25) { Vector3 at = Edge(off); Sounds.Play("suck", at, 1, 0.5f, 4); Sounds.Play("gulp", at, 1, 0.45f, 4); Sounds.Play("gurgle", at, 0.9f, 0.5f, 4); Sounds.Play("digest", at, 1, 0.5f, 4); Sounds.Play("wail", at, 0.6f, 0.6f, 4); } }
        if (fresh && stage == Stage.Creeps && Tunnels.In(loco.Head)) Begins(was);
    }

    // It comes out of the walls somewhere, far away from you; or its hands have closed and got nobody.
    void Begins(Stage was)
    {
        look.heart = heart; bool comes = was is Stage.None or Stage.Drains; float off = comes ? look.To(Tunnels.At(loco.Head)) : Off(loco.Head, true); if (off > 60) return; Vector3 at = Edge(off);
        if (comes) { Sounds.Play("bellow", at, 0.8f, 0.45f, 8); Sounds.Play("digest", at, 0.9f, 0.4f, 6); Buzz.Both(0.2f, 0.5f); }
        else if (was is Stage.Strikes or Stage.Holds) { Sounds.Play("snatch", at, 1, 0.7f, 3); Sounds.Play("squeeze", at, 1, 0.6f, 3); Sounds.Play("bellow", at, 1, 0.7f, 5); Feel(at, 9, 0.7f, 0.2f); }
    }

    // ---------------------------------------------------------------- what the others are told

    void Tell(float dt)
    {
        if (!net.Hosting || (tellIn -= dt) > 0) return; tellIn = Now == Stage.None ? 2 : 0.1f;
        net.SendOoze(new Net.Ooze { stage = (byte)Now, who = Who, seed = seed, limbs = (byte)Limbs, roars = (byte)roars, turn = turn, age = Age, x = (sbyte)heart.at.x, z = (sbyte)heart.at.y, way = (byte)heart.way, off = heart.off, reach = reach, eaten = eaten, speed = Speed, hunts = since < Loses, place = place, faces = faces }, turn != told); told = turn;
    }
    byte told, theirTurn; bool known; GooLook.Heart theirs; float theirReach; readonly GooLook.Map sync = new GooLook.Map(5);

    void Learn(Net.Ooze o)
    {
        if (known && (sbyte)(o.turn - theirTurn) < 0) return; // it has done something else since then
        var at = Tunnels.Close(new Vector2Int(o.x, o.z), known ? heart.at : Vector2Int.zero); var h = new GooLook.Heart { at = at, way = o.way, off = o.off }; if (o.stage != (byte)Stage.None && ((Tunnels.Open(at) >> o.way & 1) == 0 || Tunnels.IsHall(at) || Tunnels.IsHall(h.Next))) return;
        theirTurn = o.turn; theirs = h; theirReach = o.reach; eaten = o.eaten; Speed = o.speed; Limbs = o.limbs; since = o.hunts ? 0 : 99; if (!known || Now == Stage.None) { heart = h; reach = o.reach; } if (!known) { known = true; told_ = o.roars; } roars = o.roars;
        var stage = (Stage)o.stage; if (stage == Stage.Holds && (stage != Now || o.who != Who)) { place = o.place; faces = o.faces; } if (stage != Now || o.who != Who) Set(stage, o.who, o.age, o.seed); else if (Mathf.Abs(o.age - Age) > 0.4f) { Age = o.age; if (Now == Stage.Holds) held = Age; }
    }
    int told_;
    // Goes after the one on the host: it moves on by itself, and what is missing it makes up for little by little.
    void Chase(float dt)
    {
        if (!known) return; Age += dt; sync.Learn(theirs); float off = heart.at == theirs.at && heart.way == theirs.way ? Mathf.Abs(heart.off - theirs.off) : Mathf.Min(heart.off + sync.To(heart.at), Tunnels.Cell - heart.off + sync.To(heart.Next));
        if (off > 14) { heart = theirs; reach = Mathf.Min(reach, theirReach); } else if (off > 0.02f) heart.Follow(theirs, sync, dt * (Speed * 0.6f + off * 3)); reach = Mathf.Lerp(reach, theirReach, 1 - Mathf.Exp(-dt * 6));
        var home = Tunnels.Wrap(heart.at); if (home != heart.at) { theirs.at += home - heart.at; heart.at = home; }
    }

    // ---------------------------------------------------------------- blood and arms

    float gulpIn; public float Drunk { get; private set; }
    // Blood has come down here. True when it came down on the goo, which takes it in.
    bool Drinks(Vector3 at, float much)
    {
        if (!look.On || !Tunnels.In(at) || look.At(at) < 0.12f) return false;
        look.Blot(at, 0.12f + Mathf.Min(0.5f, much * 5)); Drunk += much; if (Rules) eaten = Mathf.Min(1, eaten + much * 0.045f); shiver = Mathf.Min(1, shiver + 0.05f + much);
        if (gulpIn <= 0) { gulpIn = Between(0.5f, 0.9f); Sounds.Play(dice.Next(3) switch { 0 => "gurgle", 1 => "bubble", _ => "gulp" }, at, 0.8f, Between(0.9f, 1.25f), 2.5f); Feel(at, 6, 0.35f, 0.08f); }
        return true;
    }
    float shiver;                                  // it shudders when it has got something

    class Fetch { public float age = 9; public Vector3 root, n, to; public Arms.Limb limb; } readonly Fetch[] fetches = { new Fetch(), new Fetch() };
    // An arm goes down in it. One of its hands comes for it, unless it has torn it off itself.
    void Fuse(Arms.Limb l)
    {
        Vector3 at = l.at[1]; if (Rules) { Limbs = Mathf.Min(Arms_, Limbs + 1); eaten = Mathf.Min(1, eaten + 0.16f); } look.Blot(at, 1); shiver = 1;
        Sounds.Play("gulp", at, 1, 0.6f, 3); Sounds.Play("suck", at, 1, 0.75f, 3); Sounds.Play("gurgle", at, 1, 0.7f, 3); Sounds.Play("chew", at, 1, 0.7f, 3); chewIn = 0.35f; chews = 4; chewAt = at; Feel(at, 9, 0.6f, 0.25f); if (l.goo) return;
        foreach (var f in fetches) if (f.age > 2)
        {
            f.n = -l.into; Vector3 side = GooLook.Across(f.n, Mathf.Abs(f.n.y) < 0.9f ? G.Up : G.Right); f.age = 0; f.limb = l; f.to = at; f.root = at + G.Turn(f.n, Between(0, 6.28f)) * side * 0.55f; Sounds.Play("splat", at, 0.8f, 0.9f, 2.5f); break;
        }
    }
    void Fetches(float dt)
    {
        for (int i = 0; i < fetches.Length; i++)
        {
            var f = fetches[i]; if (f.age > 2) { if (Free_) look.grabs[i].on = false; continue; }
            f.age += dt; if (!Free_) continue; float k = G.Smooth(0, 0.28f, f.age), down = G.Smooth(0.3f, 0.45f, f.age), gone = G.Smooth(0.6f, 1.6f, f.age); if (f.limb.way == Arms.Way.Fused) f.to = f.limb.at[1];
            Vector3 go = f.to - f.root; go -= f.n * Vector3.Dot(go, f.n); go = go.sqrMagnitude > 1e-4f ? go.normalized : GooLook.Across(f.n, G.Right);
            look.grabs[i] = new GooLook.Hold { on = f.age < 1.7f, root = f.root - f.n * (0.14f + 0.35f * gone), n = (f.n + go * 0.4f).normalized, wrist = Vector3.Lerp(f.root, f.to - go * 0.11f, k) + f.n * (0.10f + 0.30f * Mathf.Sin(Mathf.PI * Mathf.Min(1, f.age / 0.3f)) - 0.05f * down), way = (go - f.n * (0.5f * down)).normalized, right = GooLook.Across(go, f.n), thick = 0.07f, size = 1.35f * k, curl = 0.05f + 0.8f * down, side = i * 2 - 1 };
        }
    }

    // ---------------------------------------------------------------- every frame

    void Feel(Vector3 at, float far, float strong, float seconds) { float d = Vector3.Distance(at, loco.Head); if (d < far) Buzz.Both(strong * (1 - d / far), seconds); }
    void Slap(Vector3 at) { float d = Vector3.Distance(at, loco.Head); if (d > 22) return; Sounds.Play(dice.Next(3) == 0 ? "splat" : "wet", at, 0.55f, Between(0.7f, 0.95f), 2.5f); Feel(at, 7, 0.3f, 0.05f); }

    int warm;                                      // the first pictures of the game are still black, and behind that everything is drawn once
    // headTurn: how you hold your head. can: you are alive and can be caught now.
    public void Step(float dt, float t, Quaternion headTurn, bool can)
    {
        this.can = can || Holds; view = loco.turn * headTurn; if (warm < 3) { if (warm == 0) wreck.Warm(loco.Head + Flat(view * G.Forward) * 1.2f, true); if (++warm == 3) wreck.Warm(default, false); } gulpIn -= dt; shiver = Mathf.Max(0, shiver - dt * 0.9f);
        if (Holds && (!Tunnels.In(loco.Head) || mimic.Now == Mimic.State.Dead)) Let(); // somebody has taken you away from there
        Gather(dt); if (Rules) { known = false; Think(dt); Tell(dt); } else Chase(dt);
        look.heart = heart; if (Tunnels.In(loco.Head)) look.heart.at = Tunnels.Close(heart.at, Tunnels.At(loco.Head)); // the one that you can see
        look.reach = reach > 0 ? reach + 0.25f * Mathf.Sin(t * 0.7f) * G.Smooth(0, 3, reach) + 0.3f * shiver * Mathf.Sin(t * 17) : reach; look.eaten = eaten; look.pace = Now == Stage.Creeps ? Speed : 0; look.furry = Limbs;
        look.rage = Mathf.MoveTowards(look.rage, shows || Now == Stage.Strikes || shiver > 0.3f ? 1 : since < Loses ? 0.55f : 0, dt * 2.5f); Fetches(dt); Hold(dt, t); look.Step(dt, t, loco.Head); Around(dt, t);
    }

    // An eye shuts right beside you; a hand snaps shut in front of you.
    void Blink(Vector3 at) { if (blinkIn > 0 || Holds || Vector3.Distance(at, loco.Head) > 3) return; blinkIn = Between(0.15f, 0.5f); Sounds.Play("blink", at, 0.45f, Between(0.8f, 1.1f), 0.8f); }
    void Snatch(Vector3 at) { if (snatchIn > 0 || Holds || Vector3.Distance(at, loco.Head) > 4) return; snatchIn = Between(0.2f, 0.5f); Sounds.Play("snatch", at, 0.7f, Between(0.75f, 1), 1.2f); Feel(at, 1.5f, 0.45f, 0.05f); }

    float blinkIn, snatchIn, bubbleIn = 1, creepIn = 1, raspIn = 2, wailIn = 6, digestIn = 1, chewIn; int chews; Vector3 chewAt;
    float squelchIn = 1, rumbleIn, pulseIn;
    // What you hear and feel of it where you are. Its voice comes from where its edge is, along the tunnels.
    void Around(float dt, float t)
    {
        bool here = look.On && Tunnels.In(loco.Head) && mimic.Now != Mimic.State.Dead; float off = here ? Off(loco.Head, true) : 99; Near = Mathf.MoveTowards(Near, here ? Mathf.Clamp01(1 - off / 10) : 0, dt * 2); if (told_ != roars) { told_ = roars; if (here && off < 40) { Sounds.Play("moan", Edge(off), 1, 0.45f, 8); Sounds.Play("gurgle", Edge(off), 0.9f, 0.6f, 6); Sounds.Play("bellow", Edge(off), 1, 0.6f, 8); Buzz.Both(0.35f, 0.4f); } }
        blinkIn -= dt; snatchIn -= dt; if (chews > 0 && (chewIn -= dt) <= 0) { chews--; chewIn = Between(0.25f, 0.45f); if (here) { Sounds.Play("chew", chewAt, 0.8f, Between(0.6f, 0.85f), 2.5f); Feel(chewAt, 6, 0.3f, 0.05f); } }
        if (!here || off > 45) return; Vector3 at = Edge(off); bool hunts = since < Loses;
        Sounds.Hold("goo", "ooze", at, (hunts ? 1 : 0.8f) * (0.85f + 0.15f * Mathf.Sin(t * 0.9f)), (hunts ? 0.74f : 0.58f) + 0.04f * Mathf.Sin(t * 0.37f), 3); // slow and low, as something thick
        if ((squelchIn -= dt) <= 0) { squelchIn = Between(0.5f, 2.2f) * (hunts ? 0.6f : 1.3f); string n = dice.Next(6) switch { 0 => "gurgle", 1 => "slime", 2 => "neck", 3 => "gulp", _ => "suck" }; Sounds.Play(n, at + new Vector3(Between(-1, 1), Between(0, 2), Between(-1, 1)), 0.5f + 0.3f * Near, Between(0.6f, 0.95f), 3); }
        // the veins that creep over the wall ahead of it, and bubbles that burst in its skin
        if (Speed > 0.4f && off < 20 && (creepIn -= dt) <= 0) { creepIn = Between(0.25f, 0.9f) / Mathf.Clamp(Speed * 0.6f, 0.6f, 1.6f); Sounds.Play("creep", at + new Vector3(Between(-1.5f, 1.5f), Between(0, 2.5f), Between(-1.5f, 1.5f)), 0.45f, Between(0.6f, 0.9f), 2); }
        if (off < 15 && (bubbleIn -= dt) <= 0) { bubbleIn = Between(0.4f, 2.4f); Sounds.Play("bubble", at + new Vector3(Between(-1.5f, 1.5f), Between(-0.5f, 1), Between(-1.5f, 1.5f)), 0.5f, Between(0.5f, 0.9f), 2); }
        // those who are in it can still be heard, the more the more often
        if (!Holds && (Limbs > 0 || eaten > 0.25f) && (wailIn -= dt) <= 0) { wailIn = Between(6, 15) / (1 + 0.15f * Limbs); Sounds.Play("wail", at, 0.45f + 0.25f * eaten, Between(0.65f, 0.95f), 3); }
        if (Now == Stage.Feeds && (digestIn -= dt) <= 0) { digestIn = Between(0.5f, 1.3f); Sounds.Play("digest", at, 0.9f, Between(0.45f, 0.7f), 3); }
        if (Holds || off > 10) return;
        // its breath, and a low tone that grows the closer it is
        Sounds.Hold("dread", "dread", null, 0.5f * Near * Near, 0.75f + 0.15f * Near);
        if ((raspIn -= dt) <= 0) { raspIn = Between(3, 6) * (hunts ? 0.8f : 1.2f); Sounds.Play("rasp", at, 0.35f + 0.45f * Near, Between(0.5f, 0.65f), 2); }
        // you feel it in the ground before you see it
        if ((rumbleIn -= dt) <= 0) { rumbleIn = 0.12f; Buzz.Both(0.03f + 0.20f * Near * Near, 0.08f); } if ((pulseIn -= dt) <= 0) { pulseIn = Mathf.Lerp(1.5f, 0.55f, Near); Sounds.Play("heart", null, 0.15f + 0.6f * Near, 0.95f + 0.2f * Near); }
    }

    // Where its edge is, as somebody hears it who is so far from it.
    Vector3 Edge(float off)
    {
        Vector3 me = loco.Head; if (off < 0.3f) return me - G.Up; var c = Tunnels.At(me); Vector3 to = look.heart.Spot; float best = look.To(c); int open = Tunnels.Open(c);
        for (int d = 0; d < 4; d++) { var n = c + Tunnels.Steps[d]; if ((open >> d & 1) != 0 && look.To(n) < best) { best = look.To(n); to = Tunnels.Centre(n) + G.Up; } } Vector3 way = to - me; return me + Vector3.ClampMagnitude(way.normalized * off, Mathf.Max(off, 0.5f));
    }
}
