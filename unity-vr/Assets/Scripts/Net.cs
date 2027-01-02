using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using UnityEngine;

// Where one monkey is: neck, head turn and both hands, in map coordinates, exactly as its owner sees them.
public struct Stance
{
    public Pose3 neck, left, right;
    public Quaternion head;

    public static Stance Mix(Stance a, Stance b, float k) => new Stance
    {
        neck = Mix(a.neck, b.neck, k), left = Mix(a.left, b.left, k), right = Mix(a.right, b.right, k), head = Quaternion.Slerp(a.head, b.head, k)
    };
    static Pose3 Mix(Pose3 a, Pose3 b, float k) => new Pose3(Vector3.Lerp(a.p, b.p, k), Quaternion.Slerp(a.q, b.q, k));
}

// Another player in the same server.
public class Peer
{
    public string name = "", playerId = "";
    readonly List<(float at, Stance s)> known = new List<(float, Stance)>();
    float delay; bool started;

    // sent: the sender's clock. Its difference from ours is learned from the fastest messages.
    public void Add(float now, float sent, Stance s)
    {
        float d = now - sent;
        if (!started || Mathf.Abs(d - delay) > 2) { delay = d; started = true; known.Clear(); }
        delay = d < delay ? d : delay + (d - delay) * 0.01f;
        if (known.Count > 0 && sent <= known[^1].at) return;
        if (known.Count > 0 && Vector3.Distance(known[^1].s.neck.p, s.neck.p) > 3) known.Clear(); // a jump to another place is not a slide
        known.Add((sent, s));
        if (known.Count > 30) known.RemoveAt(0);
    }

    // The stance a tenth of a second ago, so there is nearly always a newer one to move towards.
    public bool Read(float now, out Stance s)
    {
        s = default;
        if (known.Count == 0) return false;
        float at = now - delay - 0.1f;
        while (known.Count > 2 && known[1].at <= at) known.RemoveAt(0);
        s = known.Count == 1 ? known[0].s : Stance.Mix(known[0].s, known[1].s, Mathf.InverseLerp(known[0].at, known[1].at, at));
        return true;
    }
}

// Carries poses and names between headsets. One player's headset is the host: the others connect to it
// through Unity Relay, and it passes everything on. Nothing that arrives is trusted without a check.
public class Net : INetworkHandler
{
    public const int MaxPlayers = 8;
    const float SendEvery = 0.05f, Fine = 500, Block = 64; // positions travel in steps of 2 mm, and as the number of a block of 64 m: the tunnels are far away
    const byte Hello = 1, Welcome = 2, Named = 3, Moved = 4, Left = 5, Taken = 6, Changed = 7, Claim = 8, Challenge = 9, Proof = 10, Obeys = 11, Order = 12, Ordering = 13, Scream = 14, Puppets = 16, PuppetDid = 17, Bell = 18, AllBells = 19, Lurk = 20, Grabbed = 21, Here = 22, Found = 23, Limb = 24, Lake = 25, Cube = 26, Round = 27, Crown = 28, Inside = 29, Flood = 30;
    public const byte Bring = 1, Freeze = 2, Mimic = 3, Monster = 4, Kick = 5, Hour = 6, Yell = 7, Be = 8, Ban = 9, Rerank = 10, Pour = 11, All = 255; // what the owner can order, see Owner.cs; who else may do what is in Ranks.cs

    public readonly Dictionary<byte, Peer> peers = new Dictionary<byte, Peer>();
    public bool Running { get; private set; }
    public bool Ready { get; private set; }     // the host is listening, or this client has its number
    public byte MyNumber { get; private set; }
    public string myName = "", myPlayerId = "";
    public event Action<byte> TakenOver;        // the host says: a mimic has your body now. 2: and the monster comes out of it soon, 3: and it screams soon, 4: the owner wants to be it, and keeps the body
    public event Action<byte, byte> Screamed;   // whose mimic flies at whom. Only the one it flies at is told; for everybody else it is 255: nothing to see
    public event Action<byte> MimicIs;          // this player is a mimic right now: only for the ears of your headset, you are never told
    public event Action<byte, float> Stared;    // somebody has found a mimic out. To the mimic: who did, to the one who did: which mimic; and in how many seconds it comes
    // Who has which rank, see Ranks.cs: only those the host has the proof of, and the host itself. Everybody in the server knows it, for the titles above the names.
    readonly Dictionary<byte, byte> ranks = new Dictionary<byte, byte>();
    public byte RankOf(byte number) => Hosting && number == 0 ? myRank : ranks.TryGetValue(number, out byte r) ? r : Ranks.None;
    public byte myRank;                         // of the player of this headset, see Online.cs
    public byte Given { get; private set; }     // the rank that the host has the proof of
    public bool Obeyed => Given > 0;            // the host knows that you are the owner, or have another rank
    public event Action<byte> Claimed, Proven;  // host: this player says to be the owner; says that the proof is there
    public event Action<string> Challenged;     // the word to prove it with
    public event Action<byte, Vector3> Ordered; // the host passes on what the owner wants from you
    public event Action<string> Kicked;         // host: the id of a player who has to go
    public event Action<byte, Vector3, float> Turned; // whose body became the monster, where on the ground, and which way it looks
    public bool Hosting => host && Ready;
    // The owner's test dummies, see Dummies.cs: where all of them are, and what one of them does.
    public struct Puppet { public byte index, voice; public Stance s; }
    public const int MaxPuppets = 4;
    public event Action<float, List<Puppet>> PuppetsMoved; public event Action<byte, byte, Vector3, float> PuppetActed; // number, what, where, which way
    readonly List<Puppet> got = new List<Puppet>();
    // The bells and the hunter, see Bells.cs. The host decides; the others only say which bell they have struck.
    public event Action<byte, byte> BellTouched; public event Action<byte, byte, float> BellsAre; public event Action<Vector3, Quaternion> Lurks; public event Action Got;
    // The way out, see Escape.cs. Somebody has laid a cube down in another way, or has got out (255); and the host says how the round stands.
    public event Action<byte, byte, byte> CubeTurned; public event Action<byte, byte, float, byte[]> RoundIs; readonly byte[] lies = new byte[Escape.Count];
    // An arm that is being torn off, see Arms.cs. way: what happens to it, one of Arms.Way. fresh: it happened just now; the same is sent again and again for those who come later.
    // along: where the other hand holds it. Then the places of its torn end, elbow, wrist and fingers, how fast it flies, and where its elbow points.
    public struct Torn { public byte side, way; public bool fresh, flip; public float along; public Vector3 a, b, c, d, speed, back; }
    public event Action<byte, Torn> TornIs;
    // For somebody who has just come: a pool of blood that was there before, how big it is in square metres, and for how many seconds no blood has come to it.
    public event Action<Vector3, float, float> PoolIs;
    // Who has the hunter inside, see Nest.cs: what it does there, in whom, for how long, and the number that its ways come from.
    public event Action<byte, byte, float, byte> NestIs;
    // The goo in the tunnels, see Goo.cs: what it does, with whom (a test dummy has Goo.Puppet more than its number), for how long, where its heart is, and how big it is.
    // turn: counts what it has done, so what arrives late does not take it back. roars: how often it has noticed somebody. seed: what its ways come from. place, faces: where whoever it has got hangs, and which way their chest looks.
    public struct Ooze { public byte stage, who, seed, limbs, roars, turn, way; public sbyte x, z; public float age, off, reach, eaten, speed, faces; public bool hunts; public Vector3 place; }
    public event Action<Ooze> OozeIs; public event Action<Vector3> Poured; // the owner calls it to this place, or sends it away
    public event Action Lost;                   // the connection to the host broke

    NetworkDriver driver;
    NetworkPipeline sure, fast;
    bool host;
    NetworkConnection toHost;
    readonly List<(NetworkConnection link, byte number)> links = new List<(NetworkConnection, byte)>(); // host only; number 0 until it says hello
    float sendIn, clock;
    readonly HashSet<byte> marked = new HashSet<byte>(); // host only: taken players, the only ones who may become the monster, once each

    // host only
    int owner = -1; float hour = -1;            // who has proved to be the owner; the time that was set, or -1
    readonly Dictionary<byte, byte> iced = new Dictionary<byte, byte>(); // who is frozen, and by whom
    readonly Dictionary<byte, int> asked = new Dictionary<byte, int>(); // how often each player said to be the owner
    readonly HashSet<string> banned = new HashSet<string>(); // ids of players who were thrown out
    readonly List<(NetworkConnection link, float at)> going = new List<(NetworkConnection, float)>(); // when to close their connections

    // ---- called by the session when a server is created or joined
    public async Task StartAsync(NetworkConfiguration c)
    {
        bool hosting = c.Role != NetworkRole.Client;
        if (c.Type == NetworkType.Relay)
        {
            var data = c.RelayServerData;
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref data);
            Open(settings, hosting, NetworkEndpoint.AnyIpv4, data.Endpoint);
        }
        else throw new NotSupportedException("only relay servers are used");
        for (float until = Time.realtimeSinceStartup + 15; ; await Task.Yield())
        {
            if (!Running) throw new Exception("connection closed");
            if (hosting ? driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established : Ready) return;
            if (Time.realtimeSinceStartup > until) { Close(); throw new TimeoutException("no answer from the server"); }
        }
    }

    public Task StopAsync() { Close(); return Task.CompletedTask; }

    // server: where a client connects to
    public void Open(NetworkSettings settings, bool hosting, NetworkEndpoint bind, NetworkEndpoint server)
    {
        Close();
        driver = NetworkDriver.Create(settings);
        sure = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
        fast = driver.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
        Running = true; host = hosting;
        if (driver.Bind(bind) != 0) { Close(); throw new Exception("could not open a connection"); }
        if (host) { if (driver.Listen() != 0) { Close(); throw new Exception("could not listen"); } Ready = true; }
        else toHost = driver.Connect(server);
    }

    public ushort Port => driver.GetLocalEndpoint().Port;

    public void Close()
    {
        if (Running)
        {
            if (host) foreach (var l in links) driver.Disconnect(l.link); else driver.Disconnect(toHost);
            driver.ScheduleUpdate().Complete(); // lets the goodbye leave
            driver.Dispose();
        }
        Running = Ready = host = false; MyNumber = 0; toHost = default;
        links.Clear(); peers.Clear(); marked.Clear();
        owner = -1; titleIn = 0; hour = -1; Given = 0; ranks.Clear(); iced.Clear(); asked.Clear(); banned.Clear(); going.Clear();
    }

    // Call once per frame. mine: my own stance now.
    public void Step(float dt, Stance mine)
    {
        clock += dt;
        if (!Running) return;
        driver.ScheduleUpdate().Complete();
        if (host)
            for (NetworkConnection c; (c = driver.Accept()) != default;)
                if (links.Count >= MaxPlayers - 1) driver.Disconnect(c); else links.Add((c, 0));
        for (NetworkEvent.Type e; Running && (e = driver.PopEvent(out var from, out var data)) != NetworkEvent.Type.Empty;)
        {
            if (e == NetworkEvent.Type.Connect) SayHello();
            else if (e == NetworkEvent.Type.Data) Take(from, ref data);
            else if (e == NetworkEvent.Type.Disconnect)
            {
                if (host) Drop(from); else { Close(); Lost?.Invoke(); return; }
            }
        }
        if (!Running) return;
        for (int i = going.Count - 1; i >= 0; i--) if (clock >= going[i].at) { var link = going[i].link; going.RemoveAt(i); if (links.Exists(l => l.link == link)) { driver.Disconnect(link); Drop(link); } }
        if (Hosting) Title(dt);
        sendIn -= dt;
        if (sendIn <= 0 && Ready)
        {
            sendIn = Mathf.Max(0, sendIn + SendEvery);
            if (host) foreach (var l in links) { if (l.number != 0) SendMoved(l.link, 0, clock, mine); }
            else SendMoved(toHost, MyNumber, clock, mine);
        }
        driver.ScheduleFlushSend().Complete();
    }

    public float Clock => clock;

    // Host only: says who has which rank, at once when that changes, and again and again for those who come later.
    float titleIn; byte toldMine;
    void Title(float dt)
    {
        if (myRank != toldMine) { toldMine = myRank; titleIn = 0; }
        if ((titleIn -= dt) > 0) return;
        titleIn = 5;
        foreach (var l in links)
        {
            if (l.number == 0 || driver.BeginSend(sure, l.link, out var w) != 0) continue;
            w.WriteByte(Crown); w.WriteByte(0); w.WriteByte((byte)(ranks.Count + 1)); w.WriteByte(0); w.WriteByte(myRank);
            foreach (var r in ranks) { w.WriteByte(r.Key); w.WriteByte(r.Value); }
            driver.EndSend(w);
        }
    }

    // Host only: gives a mimic the body of this player. Nobody else hears about it.
    public void Take(byte number, byte how = 0)
    {
        int i = links.FindIndex(l => l.number == number);
        if (!Hosting || number == 0 || i < 0 || driver.BeginSend(sure, links[i].link, out var w) != 0) return;
        w.WriteByte(Taken); w.WriteByte(number); w.WriteByte(how); driver.EndSend(w);
        marked.Add(number);
    }

    // Your mimic flies at this player.
    public void SendScream(byte prey) { if (Hosting) PassScream(0, prey); else if (Ready) Send(toHost, Scream, prey); }

    // A mimic has your body. The other headsets have to know, or they could not listen for what their players say about it.
    public void SendHere() { if (Hosting) PassHere(0); else if (Ready) Send(toHost, Here, MyNumber); }
    void PassHere(byte who) { foreach (var l in links) if (l.number != 0 && l.number != who) Send(l.link, Here, who); if (who != 0) MimicIs?.Invoke(who); }
    void Send(NetworkConnection to, byte kind, byte number) { if (driver.BeginSend(sure, to, out var w) != 0) return; w.WriteByte(kind); w.WriteByte(number); driver.EndSend(w); }

    // One of you two is a mimic, and the other one has found it out.
    public void SendStare(byte other, float seconds) { if (Hosting) PassStare(0, other, seconds); else if (Ready) SendStare(toHost, MyNumber, other, seconds); }
    void PassStare(byte from, byte to, float seconds)
    {
        if (to == 0) { Stared?.Invoke(from, seconds); return; }
        int i = links.FindIndex(l => l.number == to); if (i >= 0) SendStare(links[i].link, from, to, seconds);
    }
    void SendStare(NetworkConnection link, byte from, byte to, float seconds)
    {
        if (driver.BeginSend(sure, link, out var w) != 0) return;
        w.WriteByte(Found); w.WriteByte(from); w.WriteByte(to); w.WriteFloat(seconds); driver.EndSend(w);
    }
    static bool ReadStare(ref DataStreamReader r, out byte to, out float seconds) { to = r.ReadByte(); seconds = r.ReadFloat(); return !r.HasFailedReads && seconds >= 0 && seconds <= Stare.Longest; }

    void PassScream(byte who, byte prey)
    {
        foreach (var l in links) if (l.number != 0 && l.number != who) Send(l.link, Scream, who, l.number == prey ? prey : All);
        if (who != 0) Screamed?.Invoke(who, prey == 0 ? prey : All);
    }
    void Send(NetworkConnection to, byte kind, byte number, byte more)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(kind); w.WriteByte(number); w.WriteByte(more); driver.EndSend(w);
    }

    // Tells everybody that the monster comes out of your body.
    public void SendTurned(Vector3 at, float yaw)
    {
        if (!Ready) return;
        if (host) { foreach (var l in links) if (l.number != 0) SendTurned(l.link, 0, at, yaw); }
        else SendTurned(toHost, MyNumber, at, yaw);
    }

    void SendTurned(NetworkConnection to, byte number, Vector3 at, float yaw)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(Changed); w.WriteByte(number); Place(ref w, new Pose3(at, G.Turn(G.Up, yaw))); driver.EndSend(w);
    }

    static bool ReadTurned(ref DataStreamReader r, out Vector3 at, out float yaw)
    {
        var p = Place(ref r); at = p.p; Vector3 way = p.q * G.Back; yaw = Mathf.Atan2(way.x, way.z);
        return !r.HasFailedReads;
    }

    // ---- arms that come off
    public void SendTorn(Torn t) { if (Hosting) PassTorn(0, t); else if (Ready) SendTorn(toHost, MyNumber, t); }
    void PassTorn(byte who, Torn t) { foreach (var l in links) if (l.number != 0 && l.number != who) SendTorn(l.link, who, t); if (who != 0) TornIs?.Invoke(who, t); }
    void SendTorn(NetworkConnection to, byte number, Torn t)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(Limb); w.WriteByte(number); w.WriteByte((byte)(t.side & 1 | (t.fresh ? 2 : 0) | (t.flip ? 4 : 0) | t.way << 3)); w.WriteShort(Step(t.along));
        Spot(ref w, t.a); Spot(ref w, t.b); Spot(ref w, t.c); Spot(ref w, t.d); Spot(ref w, t.speed); Spot(ref w, t.back); driver.EndSend(w);
    }
    static bool ReadTorn(ref DataStreamReader r, out Torn t)
    {
        byte f = r.ReadByte(); t = new Torn { side = (byte)(f & 1), fresh = (f & 2) != 0, flip = (f & 4) != 0, way = (byte)(f >> 3), along = r.ReadShort() / Fine };
        t.a = Spot(ref r); t.b = Spot(ref r); t.c = Spot(ref r); t.d = Spot(ref r); t.speed = Spot(ref r); t.back = Spot(ref r);
        return !r.HasFailedReads && t.way <= (byte)Arms.Way.Fused && t.along >= 0 && t.along <= Ape.UpperLength + Ape.ForeLength;
    }
    static sbyte In(float v) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(v / Block), sbyte.MinValue, sbyte.MaxValue);
    static void Spot(ref DataStreamWriter w, Vector3 v) { sbyte x = In(v.x), z = In(v.z); w.WriteByte((byte)x); w.WriteByte((byte)z); w.WriteShort(Step(v.x - x * Block)); w.WriteShort(Step(v.y)); w.WriteShort(Step(v.z - z * Block)); }
    static Vector3 Spot(ref DataStreamReader r) { var block = new Vector3((sbyte)r.ReadByte(), 0, (sbyte)r.ReadByte()) * Block; return block + new Vector3(r.ReadShort(), r.ReadShort(), r.ReadShort()) / Fine; }

    // False when there is no room for it now, so it has to be tried again.
    public bool SendPool(byte to, Vector3 at, float area, float idle)
    {
        foreach (var l in links) if (l.number == to && to != 0) { if (driver.BeginSend(sure, l.link, out var w) != 0) return false; w.WriteByte(Lake); w.WriteByte(0); Spot(ref w, at); w.WriteFloat(area); w.WriteFloat(idle); return driver.EndSend(w) >= 0; }
        return true;
    }

    // ---- the bells
    public void SendBell(byte index) { if (Ready && !host) Send(toHost, Bell, MyNumber, index); }
    public void SendGot(byte number) { int i = links.FindIndex(l => l.number == number); if (Hosting && number != 0 && i >= 0) Send(links[i].link, Grabbed, number, 0); }
    public void SendBells(byte seed, byte rung, float rest)
    {
        if (!Hosting) return;
        foreach (var l in links) if (l.number != 0 && driver.BeginSend(sure, l.link, out var w) == 0) { w.WriteByte(AllBells); w.WriteByte(0); w.WriteByte(seed); w.WriteByte(rung); w.WriteFloat(rest); driver.EndSend(w); }
    }
    public void SendNest(byte stage, byte who, float age, byte seed)
    {
        if (!Hosting) return;
        foreach (var l in links) if (l.number != 0 && driver.BeginSend(sure, l.link, out var w) == 0) { w.WriteByte(Inside); w.WriteByte(0); w.WriteByte(stage); w.WriteByte(who); w.WriteFloat(age); w.WriteByte(seed); driver.EndSend(w); }
    }
    // Host: this player is taken, or has the hunter inside, so the monster may come out of them.
    public bool Marked(byte number) => marked.Contains(number);
    public void Mark(byte number) { if (Hosting && number != 0) marked.Add(number); }
    public void Unmark(byte number) => marked.Remove(number);
    public void SendOoze(Ooze o, bool must)
    {
        if (!Hosting) return;
        foreach (var l in links) if (l.number != 0 && driver.BeginSend(must ? sure : fast, l.link, out var w) == 0)
        {
            w.WriteByte(Flood); w.WriteByte(0); w.WriteByte(o.stage); w.WriteByte(o.who); w.WriteByte(o.seed); w.WriteByte(o.limbs); w.WriteByte(o.roars); w.WriteByte(o.turn); w.WriteByte((byte)(o.way | (o.hunts ? 4 : 0))); w.WriteByte((byte)o.x); w.WriteByte((byte)o.z);
            w.WriteFloat(o.age); w.WriteShort(Step(o.off)); w.WriteShort(Step(o.reach)); w.WriteShort(Step(o.eaten)); w.WriteShort(Step(o.speed)); w.WriteFloat(o.place.x); w.WriteFloat(o.place.y); w.WriteFloat(o.place.z); w.WriteShort(Step(o.faces)); driver.EndSend(w);
        }
    }
    static bool ReadOoze(ref DataStreamReader r, out Ooze o)
    {
        o = new Ooze { stage = r.ReadByte(), who = r.ReadByte(), seed = r.ReadByte(), limbs = r.ReadByte(), roars = r.ReadByte(), turn = r.ReadByte() }; byte w = r.ReadByte(); o.way = (byte)(w & 3); o.hunts = (w & 4) != 0; o.x = (sbyte)r.ReadByte(); o.z = (sbyte)r.ReadByte();
        o.age = r.ReadFloat(); o.off = r.ReadShort() / Fine; o.reach = r.ReadShort() / Fine; o.eaten = r.ReadShort() / Fine; o.speed = r.ReadShort() / Fine; o.place = new Vector3(r.ReadFloat(), r.ReadFloat(), r.ReadFloat()); o.faces = r.ReadShort() / Fine;
        return !r.HasFailedReads && w < 8 && o.stage <= (byte)Goo.Stage.Drains && (o.who < MaxPlayers || o.who >= Goo.Puppet && o.who < Goo.Puppet + MaxPuppets) && o.limbs <= Goo.Arms_ && o.age >= 0 && o.age < 36000
            && o.off >= 0 && o.off <= Tunnels.Cell && o.reach >= -10 && o.reach <= GooLook.Most + 8 && o.eaten >= 0 && o.eaten <= 1 && o.speed >= 0 && o.speed < 8 && (o.stage != (byte)Goo.Stage.Holds || Mathf.Abs(o.place.x - Tunnels.Middle) < 1200 && o.place.y > 0 && o.place.y < Tunnels.Top && Mathf.Abs(o.place.z) < 1200);
    }
    public void SendLurk(Vector3 at, Quaternion way)
    {
        if (!Hosting) return;
        foreach (var l in links) if (l.number != 0 && driver.BeginSend(fast, l.link, out var w) == 0) { w.WriteByte(Lurk); w.WriteByte(0); Place(ref w, new Pose3(at, way)); driver.EndSend(w); }
    }

    // ---- the way out
    public void SendCube(byte index, byte pose) { if (Ready && !host && driver.BeginSend(sure, toHost, out var w) == 0) { w.WriteByte(Cube); w.WriteByte(MyNumber); w.WriteByte(index); w.WriteByte(pose); driver.EndSend(w); } }
    public void SendRound(byte phase, byte seed, float left, byte[] poses)
    {
        if (!Hosting) return;
        foreach (var l in links) if (l.number != 0 && driver.BeginSend(sure, l.link, out var w) == 0) { w.WriteByte(Round); w.WriteByte(0); w.WriteByte(phase); w.WriteByte(seed); w.WriteFloat(left); foreach (byte p in poses) w.WriteByte(p); driver.EndSend(w); }
    }

    // ---- the owner

    void Send(NetworkConnection to, byte kind, byte number, string text = null)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(kind); w.WriteByte(number); if (text != null) Text(ref w, text); driver.EndSend(w);
    }
    public void SendClaim() { if (Ready && !host) Send(toHost, Claim, MyNumber); }
    public void SendProof() { if (Ready && !host) Send(toHost, Proof, MyNumber); }
    public void SendChallenge(byte number, string word) { int i = links.FindIndex(l => l.number == number); if (Hosting && number != 0 && i >= 0) Send(links[i].link, Challenge, number, word); }

    // Host only: from now on this player's orders count, as far as the rank goes. 0 takes the rank away.
    public void Trust(byte number, byte rank = Ranks.Owner)
    {
        int i = links.FindIndex(l => l.number == number);
        if (!Hosting || number == 0 || i < 0) return;
        if (rank < RankOf(number)) Thaw(number);
        if (rank == Ranks.Owner) owner = number; else if (owner == number) owner = -1;
        if (rank == 0) ranks.Remove(number); else ranks[number] = rank;
        titleIn = 0; Send(links[i].link, Obeys, number, rank);
    }

    // Nobody stays frozen when the one who did it is gone, or may not do it any more.
    void Thaw(byte by)
    {
        foreach (byte who in new List<byte>(iced.Keys))
        {
            if (iced[who] != by) continue;
            iced.Remove(who); int i = links.FindIndex(l => l.number == who);
            if (who == 0) Ordered?.Invoke(Freeze, Vector3.zero); else if (i >= 0) SendOrder(links[i].link, Ordering, Freeze, who, Vector3.zero);
        }
    }

    // For the owner. The caller has made sure that the player of this headset is the owner; an order to another host is checked there.
    public void GiveOrder(byte what, byte who, Vector3 v)
    {
        if (Hosting) Obey(0, what, who, v);
        else if (Ready) SendOrder(toHost, Order, what, who, v);
    }

    // Only the owner has dummies. An older host or player does not know these messages and leaves them out.
    public void SendPuppets(List<Puppet> all)
    {
        if (Hosting) { foreach (var l in links) if (l.number != 0) SendPuppets(l.link, 0, clock, all); }
        else if (Ready && Obeyed) SendPuppets(toHost, MyNumber, clock, all);
    }
    void SendPuppets(NetworkConnection to, byte number, float sent, List<Puppet> all)
    {
        if (driver.BeginSend(fast, to, out var w) != 0) return;
        w.WriteByte(Puppets); w.WriteByte(number); w.WriteFloat(sent); w.WriteByte((byte)all.Count);
        foreach (var p in all) { w.WriteByte(p.index); w.WriteByte(p.voice); Place(ref w, p.s.neck); Place(ref w, p.s.left); Place(ref w, p.s.right); Turn(ref w, p.s.head); }
        driver.EndSend(w);
    }
    bool ReadPuppets(ref DataStreamReader r, out float sent)
    {
        sent = r.ReadFloat(); int n = r.ReadByte(); got.Clear(); if (n > MaxPuppets) return false;
        for (int i = 0; i < n; i++) got.Add(new Puppet { index = r.ReadByte(), voice = r.ReadByte(), s = new Stance { neck = Place(ref r), left = Place(ref r), right = Place(ref r), head = Turn(ref r) } });
        return !r.HasFailedReads && !float.IsNaN(sent) && !float.IsInfinity(sent);
    }
    public void SendPuppetDid(byte index, byte what, Vector3 at, float yaw)
    {
        if (Hosting) { foreach (var l in links) if (l.number != 0) SendPuppetDid(l.link, 0, index, what, at, yaw); }
        else if (Ready && Obeyed) SendPuppetDid(toHost, MyNumber, index, what, at, yaw);
    }
    void SendPuppetDid(NetworkConnection to, byte number, byte index, byte what, Vector3 at, float yaw)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(PuppetDid); w.WriteByte(number); w.WriteByte(index); w.WriteByte(what); Place(ref w, new Pose3(at, G.Turn(G.Up, yaw))); driver.EndSend(w);
    }
    static bool ReadPuppetDid(ref DataStreamReader r, out byte index, out byte what, out Vector3 at, out float yaw) { index = r.ReadByte(); what = r.ReadByte(); return ReadTurned(ref r, out at, out yaw); }

    void SendOrder(NetworkConnection to, byte kind, byte what, byte who, Vector3 v)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(kind); w.WriteByte(who); w.WriteByte(what); w.WriteFloat(v.x); w.WriteFloat(v.y); w.WriteFloat(v.z); driver.EndSend(w);
    }

    static bool ReadOrder(ref DataStreamReader r, out byte what, out Vector3 v)
    {
        what = r.ReadByte(); v = new Vector3(r.ReadFloat(), r.ReadFloat(), r.ReadFloat());
        return !r.HasFailedReads && Mathf.Abs(v.x) < 8192 && Mathf.Abs(v.y) < 1000 && Mathf.Abs(v.z) < 8192; // the tunnels are far away. Also false for what is not a number
    }

    // Host only: does what the owner (by) wants, or somebody with another rank, as far as that rank goes.
    void Obey(byte by, byte what, byte who, Vector3 v)
    {
        byte rank = RankOf(by); if (!Ranks.May(rank, what)) return;
        if (what == Pour) { Poured?.Invoke(v); return; }
        if (what != Hour && who != by && RankOf(who) >= rank) return; // nobody can do anything to their equals or to those above them
        if (what == Hour)
        {
            hour = v.x; Ordered?.Invoke(Hour, v);
            foreach (var l in links) if (l.number != 0) SendOrder(l.link, Ordering, Hour, l.number, v);
            return;
        }
        if (who == by && what is not (Mimic or Monster or Yell or Be) || what == Be && who != by) return; // only a mimic can be wished for yourself
        int i = links.FindIndex(l => l.number == who);
        if (who != 0 && i < 0) return;
        if (what == Freeze) { if (v.x > 0) iced[who] = by; else iced.Remove(who); }
        if (what == Rerank)
        {
            // the owner has changed the list: the old rank is gone, and the player has to prove the new one
            if (who == 0) Ordered?.Invoke(Rerank, v); else { Trust(who, 0); asked.Remove(who); SendOrder(links[i].link, Ordering, Rerank, who, v); }
        }
        else if (what is Bring or Freeze) { if (who == 0) Ordered?.Invoke(what, v); else SendOrder(links[i].link, Ordering, what, who, v); }
        else if (what is Mimic or Monster or Yell or Be) { byte how = (byte)(what == Monster ? 2 : what == Yell ? 3 : what == Be ? 4 : 0); if (who == 0) TakenOver?.Invoke(how); else Take(who, how); }
        else if (what is Kick or Ban && who != 0 && peers.TryGetValue(who, out var p))
        {
            if (what == Ban) banned.Add(p.playerId); // somebody who was only kicked can come back
            SendOrder(links[i].link, Ordering, what, who, v);
            going.Add((links[i].link, clock + 1)); Kicked?.Invoke(p.playerId); // a second to read why
        }
    }

    void SayHello()
    {
        if (driver.BeginSend(sure, toHost, out var w) != 0) return;
        w.WriteByte(Hello); Text(ref w, myName); Text(ref w, myPlayerId);
        driver.EndSend(w);
    }

    void Take(NetworkConnection from, ref DataStreamReader r)
    {
        byte kind = r.ReadByte();
        if (host)
        {
            int i = links.FindIndex(l => l.link == from);
            if (i < 0) return;
            byte number = links[i].number;
            if (kind == Hello && number == 0)
            {
                var p = new Peer { name = Text(ref r), playerId = Text(ref r) };
                if (r.HasFailedReads) return;
                if (banned.Contains(p.playerId)) { driver.Disconnect(from); links.RemoveAt(i); return; }
                for (number = 1; peers.ContainsKey(number); number++) { }
                links[i] = (from, number);
                if (driver.BeginSend(sure, from, out var w) == 0) { w.WriteByte(Welcome); w.WriteByte(number); driver.EndSend(w); }
                SendNamed(from, 0, myName, myPlayerId);
                foreach (var other in peers) SendNamed(from, other.Key, other.Value.name, other.Value.playerId);
                foreach (var l in links) if (l.number != 0 && l.number != number) SendNamed(l.link, number, p.name, p.playerId);
                peers[number] = p; titleIn = 0;
                if (hour >= 0) SendOrder(from, Ordering, Hour, number, new Vector3(hour, 0, 0));
            }
            else if (kind == Moved && number != 0)
            {
                r.ReadByte(); // the number a client claims is ignored: the host knows who sent this
                if (!ReadMoved(ref r, out float sent, out var s)) return;
                peers[number].Add(clock, sent, s);
                foreach (var l in links) if (l.number != 0 && l.number != number) SendMoved(l.link, number, sent, s);
            }
            else if (kind == Changed && number != 0 && marked.Remove(number))
            {
                r.ReadByte();
                if (!ReadTurned(ref r, out var at, out float yaw)) return;
                foreach (var l in links) if (l.number != 0 && l.number != number) SendTurned(l.link, number, at, yaw);
                Turned?.Invoke(number, at, yaw);
            }
            else if (kind == Scream && number != 0 && marked.Contains(number))
            {
                byte prey = r.ReadByte(); // only somebody whose body the host gave away, and only once each time
                if (!r.HasFailedReads && prey != number && (prey == 0 || peers.ContainsKey(prey))) { marked.Remove(number); PassScream(number, prey); }
            }
            else if (kind == Here && number != 0 && marked.Contains(number)) PassHere(number);
            else if (kind == Found && number != 0)
            {
                r.ReadByte(); if (!ReadStare(ref r, out byte to, out float seconds) || to == number || to != 0 && !peers.ContainsKey(to)) return;
                // the host is never in the list of those it has taken: its own mimic knows by itself whether it is one
                if (marked.Contains(number) || to == 0 || marked.Contains(to)) PassStare(number, to, seconds);
            }
            else if (kind == Bell && number != 0) { r.ReadByte(); byte index = r.ReadByte(); if (!r.HasFailedReads && index < Bells.Count) BellTouched?.Invoke(number, index); }
            else if (kind == Cube && number != 0) { r.ReadByte(); byte index = r.ReadByte(), pose = r.ReadByte(); if (!r.HasFailedReads && (index < Escape.Count || index == 255) && pose < Escape.Poses.Length) CubeTurned?.Invoke(number, index, pose); }
            else if (kind == Limb && number != 0) { r.ReadByte(); if (ReadTorn(ref r, out var torn)) PassTorn(number, torn); }
            else if (kind == Claim && number != 0)
            {
                asked.TryGetValue(number, out int times); asked[number] = times + 1;
                if (times < 4 && RankOf(number) == 0) Claimed?.Invoke(number); // every question costs the host a look at the account service
            }
            else if (kind == Proof && number != 0 && RankOf(number) == 0) Proven?.Invoke(number);
            else if (kind == Order && number != 0 && RankOf(number) > 0)
            {
                byte whom = r.ReadByte();
                if (ReadOrder(ref r, out byte what, out var v)) Obey(number, what, whom, v);
            }
            else if (kind == Puppets && number != 0 && number == owner)
            {
                r.ReadByte(); if (!ReadPuppets(ref r, out float sent)) return;
                foreach (var l in links) if (l.number != 0 && l.number != number) SendPuppets(l.link, number, sent, got);
                PuppetsMoved?.Invoke(sent, got);
            }
            else if (kind == PuppetDid && number != 0 && number == owner)
            {
                r.ReadByte(); if (!ReadPuppetDid(ref r, out byte index, out byte what, out var at, out float yaw)) return;
                foreach (var l in links) if (l.number != 0 && l.number != number) SendPuppetDid(l.link, number, index, what, at, yaw);
                PuppetActed?.Invoke(index, what, at, yaw);
            }
            return;
        }
        byte who = r.ReadByte();
        if (r.HasFailedReads || who >= MaxPlayers) return;
        if (kind == Challenge && who == MyNumber) { string word = Text(ref r); if (!r.HasFailedReads) Challenged?.Invoke(word); }
        else if (kind == Scream && who != MyNumber) { byte prey = r.ReadByte(); if (!r.HasFailedReads) Screamed?.Invoke(who, prey); }
        else if (kind == Here && who != MyNumber) MimicIs?.Invoke(who);
        else if (kind == Found && who != MyNumber) { if (ReadStare(ref r, out byte to, out float seconds) && to == MyNumber) Stared?.Invoke(who, seconds); }
        else if (kind == Grabbed && who == MyNumber) Got?.Invoke();
        else if (kind == Lake) { Vector3 at = Spot(ref r); float area = r.ReadFloat(), idle = r.ReadFloat(); if (!r.HasFailedReads && area > 0 && area < 20 && idle >= 0 && idle < Blood.PoolStays) PoolIs?.Invoke(at, area, idle); }
        else if (kind == AllBells) { byte seed = r.ReadByte(), rung = r.ReadByte(); float rest = r.ReadFloat(); if (!r.HasFailedReads && rest >= 0 && rest <= Bells.Calm) BellsAre?.Invoke(seed, rung, rest); }
        else if (kind == Round)
        {
            byte phase = r.ReadByte(), seed = r.ReadByte(); float left = r.ReadFloat(); bool good = phase <= (byte)Escape.Phase.Over && left >= 0 && left <= Escape.Runs;
            for (int i = 0; i < lies.Length; i++) good &= (lies[i] = r.ReadByte()) < Escape.Poses.Length;
            if (good && !r.HasFailedReads) RoundIs?.Invoke(phase, seed, left, lies);
        }
        else if (kind == Lurk) { var p = Place(ref r); if (!r.HasFailedReads) Lurks?.Invoke(p.p, p.q); }
        else if (kind == Inside) { byte stage = r.ReadByte(), whom = r.ReadByte(); float age = r.ReadFloat(); byte seed = r.ReadByte(); if (!r.HasFailedReads && stage <= (byte)Nest.Stage.Stirs && whom < MaxPlayers && age >= 0 && age < 3600) NestIs?.Invoke(stage, whom, age, seed); }
        else if (kind == Flood) { if (ReadOoze(ref r, out var o)) OozeIs?.Invoke(o); }
        else if (kind == Limb && who != MyNumber) { if (ReadTorn(ref r, out var torn)) TornIs?.Invoke(who, torn); }
        else if (kind == Obeys && who == MyNumber) { byte rank = r.ReadByte(); Given = r.HasFailedReads ? Ranks.Owner : rank <= Ranks.Owner ? rank : Ranks.None; } // an older host only knows the owner
        else if (kind == Crown)
        {
            int n = r.ReadByte(); if (r.HasFailedReads || n > MaxPlayers) return;
            ranks.Clear(); for (int i = 0; i < n; i++) { byte number = r.ReadByte(), rank = r.ReadByte(); if (!r.HasFailedReads && number < MaxPlayers && rank <= Ranks.Owner) ranks[number] = rank; }
        }
        else if (kind == Ordering && who == MyNumber) { if (ReadOrder(ref r, out byte what, out var v)) Ordered?.Invoke(what, v); }
        else if (kind == Puppets && who != MyNumber) { if (ReadPuppets(ref r, out float sent)) PuppetsMoved?.Invoke(sent, got); }
        else if (kind == PuppetDid && who != MyNumber) { if (ReadPuppetDid(ref r, out byte index, out byte what, out var at, out float yaw)) PuppetActed?.Invoke(index, what, at, yaw); }
        else if (kind == Welcome) { MyNumber = who; Ready = true; }
        else if (kind == Named && who != MyNumber)
        {
            string name = Text(ref r), id = Text(ref r);
            if (!r.HasFailedReads) peers[who] = new Peer { name = name, playerId = id };
        }
        else if (kind == Left) { peers.Remove(who); ranks.Remove(who); }
        else if (kind == Taken && who == MyNumber) TakenOver?.Invoke(r.ReadByte()); // an older host does not say, and that reads as 0
        else if (kind == Changed && who != MyNumber) { if (ReadTurned(ref r, out var at, out float yaw)) Turned?.Invoke(who, at, yaw); }
        else if (kind == Moved && peers.TryGetValue(who, out var peer) && ReadMoved(ref r, out float sent, out var s)) peer.Add(clock, sent, s);
    }

    void Drop(NetworkConnection c)
    {
        int i = links.FindIndex(l => l.link == c);
        if (i < 0) return;
        byte number = links[i].number;
        links.RemoveAt(i);
        if (number == 0) return;
        peers.Remove(number); marked.Remove(number); asked.Remove(number);
        if (number == owner) owner = -1;
        ranks.Remove(number); iced.Remove(number); Thaw(number); titleIn = 0;
        foreach (var l in links)
            if (l.number != 0 && driver.BeginSend(sure, l.link, out var w) == 0) { w.WriteByte(Left); w.WriteByte(number); driver.EndSend(w); }
    }

    void SendNamed(NetworkConnection to, byte number, string name, string id)
    {
        if (driver.BeginSend(sure, to, out var w) != 0) return;
        w.WriteByte(Named); w.WriteByte(number); Text(ref w, name); Text(ref w, id);
        driver.EndSend(w);
    }

    void SendMoved(NetworkConnection to, byte number, float sent, Stance s)
    {
        if (driver.BeginSend(fast, to, out var w) != 0) return;
        w.WriteByte(Moved); w.WriteByte(number); w.WriteFloat(sent);
        Place(ref w, s.neck); Place(ref w, s.left); Place(ref w, s.right); Turn(ref w, s.head);
        driver.EndSend(w);
    }

    static bool ReadMoved(ref DataStreamReader r, out float sent, out Stance s)
    {
        sent = r.ReadFloat();
        s = new Stance { neck = Place(ref r), left = Place(ref r), right = Place(ref r), head = Turn(ref r) };
        return !r.HasFailedReads && !float.IsNaN(sent) && !float.IsInfinity(sent);
    }

    static short Step(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * Fine), short.MinValue, short.MaxValue);
    static void Place(ref DataStreamWriter w, Pose3 p) { Spot(ref w, p.p); Turn(ref w, p.q); }
    static Pose3 Place(ref DataStreamReader r) { var p = Spot(ref r); return new Pose3(p, Turn(ref r)); }
    static void Turn(ref DataStreamWriter w, Quaternion q) { for (int i = 0; i < 4; i++) w.WriteShort((short)Mathf.RoundToInt(Mathf.Clamp(q[i], -1, 1) * 32767)); }
    static Quaternion Turn(ref DataStreamReader r)
    {
        var v = new Vector4(r.ReadShort(), r.ReadShort(), r.ReadShort(), r.ReadShort()) / 32767;
        if (v.magnitude < 0.5f) return Quaternion.identity;
        v.Normalize(); return new Quaternion(v.x, v.y, v.z, v.w);
    }

    static void Text(ref DataStreamWriter w, string s) { var f = new FixedString64Bytes(); f.CopyFromTruncated(s ?? ""); w.WriteFixedString64(f); }
    static string Text(ref DataStreamReader r) => Clean(r.ReadFixedString64().ToString());

    // Only plain characters, so a name can never break the menu.
    public static string Clean(string s)
    {
        var b = new System.Text.StringBuilder();
        foreach (char c in s ?? "") if (b.Length < 60 && (char.IsLetterOrDigit(c) || c is '#' or '_' or '-' or '.' or ' ')) b.Append(c);
        return b.ToString();
    }
}
