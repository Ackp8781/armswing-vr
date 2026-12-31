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
    const float SendEvery = 0.05f, Fine = 500; // positions travel in steps of 2 mm
    const byte Hello = 1, Welcome = 2, Named = 3, Moved = 4, Left = 5, Taken = 6, Changed = 7;

    public readonly Dictionary<byte, Peer> peers = new Dictionary<byte, Peer>();
    public bool Running { get; private set; }
    public bool Ready { get; private set; }     // the host is listening, or this client has its number
    public byte MyNumber { get; private set; }
    public string myName = "", myPlayerId = "";
    public event Action TakenOver;              // the host says: a mimic has your body now
    public event Action<byte, Vector3, float> Turned; // whose body became the monster, where on the ground, and which way it looks
    public bool Hosting => host && Ready;
    public event Action Lost;                   // the connection to the host broke

    NetworkDriver driver;
    NetworkPipeline sure, fast;
    bool host;
    NetworkConnection toHost;
    readonly List<(NetworkConnection link, byte number)> links = new List<(NetworkConnection, byte)>(); // host only; number 0 until it says hello
    float sendIn, clock;
    readonly HashSet<byte> marked = new HashSet<byte>(); // host only: taken players, the only ones who may become the monster, once each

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

    // Host only: gives a mimic the body of this player. Nobody else hears about it.
    public void Take(byte number)
    {
        int i = links.FindIndex(l => l.number == number);
        if (!Hosting || number == 0 || i < 0 || driver.BeginSend(sure, links[i].link, out var w) != 0) return;
        w.WriteByte(Taken); w.WriteByte(number); driver.EndSend(w);
        marked.Add(number);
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
                for (number = 1; peers.ContainsKey(number); number++) { }
                links[i] = (from, number);
                if (driver.BeginSend(sure, from, out var w) == 0) { w.WriteByte(Welcome); w.WriteByte(number); driver.EndSend(w); }
                SendNamed(from, 0, myName, myPlayerId);
                foreach (var other in peers) SendNamed(from, other.Key, other.Value.name, other.Value.playerId);
                foreach (var l in links) if (l.number != 0 && l.number != number) SendNamed(l.link, number, p.name, p.playerId);
                peers[number] = p;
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
            return;
        }
        byte who = r.ReadByte();
        if (r.HasFailedReads || who >= MaxPlayers) return;
        if (kind == Welcome) { MyNumber = who; Ready = true; }
        else if (kind == Named && who != MyNumber)
        {
            string name = Text(ref r), id = Text(ref r);
            if (!r.HasFailedReads) peers[who] = new Peer { name = name, playerId = id };
        }
        else if (kind == Left) peers.Remove(who);
        else if (kind == Taken && who == MyNumber) TakenOver?.Invoke();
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
        peers.Remove(number); marked.Remove(number);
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
    static void Place(ref DataStreamWriter w, Pose3 p) { w.WriteShort(Step(p.p.x)); w.WriteShort(Step(p.p.y)); w.WriteShort(Step(p.p.z)); Turn(ref w, p.q); }
    static Pose3 Place(ref DataStreamReader r) { var p = new Vector3(r.ReadShort(), r.ReadShort(), r.ReadShort()) / Fine; return new Pose3(p, Turn(ref r)); }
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
