using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The owner's own menu. It hangs above the left hand, Y opens it, and it is pressed with the tip of the right hand.
// The player who holds the username Online.OwnerUser gets all of it, and those with another rank the part that Ranks.cs gives them. What it does to others goes through the host of the server,
// which first checks with the account service that it is really the owner who asks, see Online.cs.
public class Owner : MonoBehaviour
{
    public Menu look;                              // pictures and letters come from the big menu
    public Dummies dummies;
    public Material plank;                         // for the platforms
    const float W = 100, H = 116, Scale = 0.0024f; // the layout and its size in metres
    static readonly Rect Board = new Rect(-15, -20, 130, 156);
    static readonly Color Cream = new Color(0.94f, 0.87f, 0.74f), Dim = new Color(0.66f, 0.59f, 0.51f), Good = new Color(0.74f, 0.80f, 0.36f), Off = new Color(1, 1, 1, 0.45f);
    static readonly int LightId = Shader.PropertyToID("_MenuLight");
    public static readonly Vector3 Nowhere = new Vector3(64, -60, 64); // where the others see an invisible owner: deep in the ground outside the fence
    public const float FlySpeed = 7, FastFly = 14, Ceiling = 30;

    // what is switched on
    public bool fly, fast, light, ghost, platforms, hidden, safe, names;
    public bool Flies => fly || ghost;             // without walls there is no ground either
    public bool Open { get; private set; }

    class Button { public string text; public Rect at; public Action act; public Renderer face; public bool lit; }
    readonly List<Button> buttons = new List<Button>();
    Online online; Locomotion loco; Mimic mimic;
    Transform sheet, tip; readonly GameObject[] boards = new GameObject[2]; readonly bool[] held = new bool[2];
    Dummies.Dummy puppet;                          // the one that was picked
    string page = "me", sure = "", status = "", said = ""; byte chosen; bool stale, ready, placed, yDown; float cool, redraw; Vector2? over;
    readonly HashSet<byte> frozen = new HashSet<byte>(); bool allFrozen;

    public void Begin(Online o, Locomotion l, Mimic m) { online = o; loco = l; mimic = m; o.Changed += () => stale = true; gameObject.SetActive(false); }

    // A new server: nobody is frozen in it yet.
    public void Fresh() { frozen.Clear(); allFrozen = false; said = ""; if (page == "one") page = "players"; stale = true; }

    // y: the Y button is down. grips: both grip buttons.
    public void Step(float dt, Vector3?[] hands, Quaternion[] turns, bool y, bool[] grips)
    {
        if (online.Rank != rank) { rank = online.Rank; page = "me"; stale = true; fly &= Can("FLY"); fast &= Can("SPEED"); light &= Can("LOW GRAVITY"); ghost &= Can("NO WALLS"); platforms &= Can("PLATFORMS"); hidden &= Can("INVISIBLE"); names &= Can("SEE NAMES"); safe &= Can("NO MIMIC"); }
        if (rank == 0)
        {
            if (Open) Show(false);
            fly = fast = light = ghost = platforms = hidden = safe = names = false;
        }
        else if (y && !yDown) Toggle();
        yDown = y;
        loco.power = fast ? 1.8f : 1; loco.weight = light ? 0.3f : 1; mimic.immune = safe;
        Planks(hands, grips);
        if (Open) Panel(dt, hands, turns);
    }

    // Where flying goes: the left thumbstick, the way you look.
    public Vector3 Push(Quaternion view, Vector2 stick) => stick.magnitude < 0.15f ? Vector3.zero : view * Vector3.ClampMagnitude(new Vector3(stick.x, 0, -stick.y), 1) * (fast ? FastFly : FlySpeed);

    public void Toggle() => Show(!Open);

    void Show(bool on)
    {
        Open = on; gameObject.SetActive(on); placed = ready = false; stale = true; sure = said = ""; over = null;
        Sounds.Play(on ? "open" : "close", null, 0.4f, 1.1f); Buzz.Hand(0, 0.4f, 0.06f);
    }

    // A board under each hand for as long as its grip is held.
    void Planks(Vector3?[] hands, bool[] grips)
    {
        for (int i = 0; i < 2; i++)
        {
            bool on = platforms && !Flies && grips[i] && hands[i] != null;
            if (on && !held[i])
            {
                if (boards[i] == null)
                {
                    var g = boards[i] = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "Owner platform"; g.transform.localScale = new Vector3(0.34f, 0.03f, 0.34f);
                    g.GetComponent<Renderer>().sharedMaterial = plank;
                }
                Vector3 at = loco.ToWorld(hands[i].Value);
                boards[i].transform.SetPositionAndRotation(G.U(at + new Vector3(0, -0.09f, 0)), Quaternion.Euler(0, -G.Heading(loco.turn) * Mathf.Rad2Deg, 0));
                boards[i].SetActive(true); Physics.SyncTransforms();
                Sounds.Play("wood", at, 0.6f, 1.2f, 2); Buzz.Hand(i, 0.5f, 0.04f);
            }
            else if (!on && held[i] && boards[i] != null) { boards[i].SetActive(false); loco.anchors[i] = null; Physics.SyncTransforms(); } // the hand holds nothing any more
            held[i] = on;
        }
    }

    void Panel(float dt, Vector3?[] hands, Quaternion[] turns)
    {
        if (!look.Open) Shader.SetGlobalFloat(LightId, 1);
        string now = !online.InServer || Rules ? "" : online.ownerWaits ? "Asking the server..." : "No power over others here";
        if (now != status) { status = now; stale = true; }
        if ((redraw -= dt) < 0) { redraw = 1; if (page is "players" or "world" or "one" or "mimic" or "dummies" or "dummy" or "ranks" or "rank") stale = true; }
        if (stale) Draw();
        cool -= dt;
        if (hands[0] != null)
        {
            // above the hand, and always turned to your face
            Vector3 at = loco.ToWorld(hands[0].Value + new Vector3(0, 0.21f, 0)), from = G.U(at) - G.U(loco.Head);
            var turn = Quaternion.LookRotation(from.sqrMagnitude > 0.001f ? from : Vector3.forward, Vector3.up);
            float k = placed ? 1 - Mathf.Exp(-dt * 25) : 1;
            transform.SetPositionAndRotation(placed ? Vector3.Lerp(transform.position, G.U(at), k) : G.U(at), placed ? Quaternion.Slerp(transform.rotation, turn, k) : turn); placed = true;
        }
        tip.gameObject.SetActive(hands[1] != null);
        if (hands[1] == null) { ready = false; return; }
        tip.SetPositionAndRotation(G.U(Tip(loco, hands[1].Value, turns[1])), transform.rotation);
        Vector3 p = transform.InverseTransformPoint(tip.position); var spot = new Vector2(p.x / Scale + W / 2, H / 2 - p.y / Scale);
        // a button is pressed when the finger comes through it from the front, and the finger has to come back before the next one
        Button b = p.z > -0.05f && p.z < 0.06f ? buttons.Find(x => x.act != null && x.at.Contains(spot)) : null;
        if (b != null && b.at.position != over) { Sounds.Play("point", G.U(tip.position), 0.1f, 0.9f, 2); Buzz.Hand(1, 0.12f, 0.015f); }
        over = b?.at.position;
        foreach (var x in buttons) x.face.sharedMaterial = Face(x, x == b);
        if (p.z < -0.012f) ready = true;
        else if (ready && b != null && cool <= 0)
        {
            ready = false; cool = 0.25f; Sounds.Play("press", G.U(tip.position), 0.6f, 1, 3); Buzz.Hand(1, 0.7f, 0.05f);
            Use(b);
        }
        else if (ready) ready = false; // it came through beside the buttons
    }

    // The end of the fingers, from the middle of the palm.
    public static Vector3 Tip(Locomotion loco, Vector3 hand, Quaternion turn) => loco.ToWorld(hand + turn * G.Forward * 0.11f);

    void Use(Button b) { said = ""; if (b.text != "SURE?") sure = ""; b.act(); stale = true; }

    // For the checks.
    public bool Press(string text) { if (stale) Draw(); var b = buttons.Find(x => x.text == text && x.act != null); if (b == null) return false; Use(b); return true; }
    public Vector3 Place(string text) { if (stale) Draw(); return buttons.First(x => x.text == text).face.transform.position; }

    // ---------------------------------------------------------------- what the buttons do

    void Flip(ref bool what) { what = !what; Sounds.Play(what ? "lampon" : "lampoff", null, 0.5f, 1.1f); Buzz.Both(0.3f, 0.05f); }

    void Order(byte what, byte who, Vector3 v) { online.net.GiveOrder(what, who, v); Sounds.Play("notice", null, 0.4f, 0.7f); Buzz.Both(0.4f, 0.1f); }

    void Time(float at)
    {
        if (online.InServer) Order(Net.Hour, Net.All, new Vector3(at, 0, 0));
        else { Sun.Fixed = at < 0 ? null : at; Sounds.Play("bell", null, 0.4f, 0.8f); Buzz.Both(0.3f, 0.2f); }
    }

    // A clear place next to you for somebody's head. The second one that comes gets another place than the first.
    Vector3 Beside(int n)
    {
        Vector3 me = loco.Head;
        for (int i = 0; i < 16; i++)
        {
            Vector3 at = me + G.Turn(G.Up, loco.bodyYaw + ((n + i + 1) / 2) * 0.7f * ((n + i) % 2 == 1 ? 1 : -1)) * G.Forward * 1.4f;
            at.y = Mathf.Max(me.y, World.FloorUnder(at) + 0.6f);
            if (Tunnels.Fits(at, 0) && World.Clear(at, 0.3f)) return at;
        }
        return me;
    }

    void GoTo(Peer p)
    {
        if (!p.Read(online.net.Clock, out var s) || s.neck.p.y < -20) { said = "Not here"; return; }
        Vector3 to = s.neck.p + new Vector3(0, 0.25f, 0), spot = to;
        for (int i = 0; i < 12; i++) { Vector3 at = to + G.Turn(G.Up, i * 0.55f) * G.Back * 1.4f; if (Tunnels.Fits(at, 0) && World.Clear(at, 0.3f)) { spot = at; break; } }
        loco.Teleport(spot - loco.turn * loco.headLocal); Sounds.Play("jump", null, 0.6f, 0.8f); Buzz.Both(0.5f, 0.1f);
    }

    // ---------------------------------------------------------------- drawing

    public System.Action level;                    // takes you to the other level, see Game.cs
    [System.NonSerialized] public Goo goo;         // in the tunnels it can be called, and sent away
    byte rank;
    bool Can(string power) => Ranks.Has(online.Rank, power);
    bool May(byte what) => Ranks.May(online.Rank, what);
    bool Below(byte who) => online.net.RankOf(who) < online.Rank; // only these can be given orders
    bool Rules => online.net.Hosting || online.net.Obeyed;

    Material Face(Button b, bool pointed)
    {
        string name = b.at.width / b.at.height > 1.9f ? "wide" : "key";
        return b.act == null ? look.Look(name, Off) : look.Look(pointed || b.lit ? name + "_lit" : name, Color.white);
    }

    void Key(string text, float x, float y, float w, float h, Action act, bool lit = false, float size = 4.6f)
    {
        var b = new Button { text = text, at = new Rect(x, y, w, h), act = act, lit = lit };
        b.face = Box(text, b.at, Face(b, false), 142); buttons.Add(b);
        Say(text, x + w / 2, y + h / 2, size, act != null ? Cream : Dim, 0, w < 18 ? w - 1.6f : w - 4, true);
    }

    Renderer Box(string name, Rect r, Material m, int layer)
    {
        var g = new GameObject(name); g.transform.SetParent(sheet, false);
        g.transform.localPosition = new Vector3(r.center.x - W / 2, H / 2 - r.center.y, 0) * Scale; g.transform.localScale = new Vector3(r.width, r.height, 1) * Scale;
        g.AddComponent<MeshFilter>().sharedMesh = look.quad; var q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = m; q.sortingOrder = layer; return q;
    }

    void Say(string text, float x, float y, float size, Color c, int side, float width, bool scratched = false)
    {
        var g = new GameObject("Text"); g.transform.SetParent(sheet, false); g.transform.localPosition = new Vector3(x - W / 2, H / 2 - y, 0) * Scale;
        var t = g.AddComponent<TextMesh>(); t.font = scratched ? look.claw : look.font; t.fontSize = 72; t.richText = false; t.text = text;
        t.anchor = side < 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter; t.characterSize = size * Scale * 10 / t.fontSize;
        var m = g.GetComponent<MeshRenderer>(); m.sharedMaterial = look.Ink(c, t.font); m.sortingOrder = 145;
        if (m.localBounds.size.x > width * Scale) t.characterSize *= width * Scale / m.localBounds.size.x;
    }

    void Draw()
    {
        stale = false; buttons.Clear();
        if (sheet != null) { if (Application.isPlaying) Destroy(sheet.gameObject); else DestroyImmediate(sheet.gameObject); }
        sheet = new GameObject("Sheet").transform; sheet.SetParent(transform, false);
        if (tip == null)
        {
            tip = new GameObject("Tip").transform; tip.SetParent(transform, false); tip.localScale = Vector3.one * 0.022f;
            tip.gameObject.AddComponent<MeshFilter>().sharedMesh = look.quad; var r = tip.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = look.Look("ring", Color.white); r.sortingOrder = 150;
        }
        Box("Board", Board, look.Look("board", Color.white), 140);
        Say(Ranks.Title(online.Rank), W / 2, 6, 8.5f, online.isOwner ? Good : Ranks.Paint(online.Rank), 0, 60, true);
        var tabs = new List<(string text, string to)> { ("ME", "me"), ("PLAYERS", "players") };
        if (May(Net.Hour)) tabs.Add(("WORLD", "world"));
        if (May(Net.Be)) tabs.Add(("MIMIC ME", "mimic"));
        if (online.isOwner) { tabs.Add(("DUMMIES", "dummies")); tabs.Add(("RANKS", "ranks")); }
        float wide = Mathf.Min((W - 4) / tabs.Count, 32);
        void Tab(string text, string to, float x) => Key(text, x, 12.5f, wide - 0.8f, 11, () => { page = to; said = ""; }, page == to || page == "one" && to == "players" || page == "dummy" && to == "dummies" || page == "rank" && to == back, 4.4f);
        for (int i = 0; i < tabs.Count; i++) Tab(tabs[i].text, tabs[i].to, W / 2 - wide * tabs.Count / 2 + wide * i + 0.4f);
        if (page == "me") Me(); else if (page == "world") Whole(); else if (page == "mimic") Myself(); else if (page == "dummy" && dummies.all.Contains(puppet)) Puppet(); else if (page is "dummies" or "dummy") { page = "dummies"; Puppets(); } else if (page == "ranks") Ranked(); else if (page == "rank") Rank(); else if (page == "one" && online.net.peers.ContainsKey(chosen)) One(); else { page = "players"; Everybody(); }
        Say(said != "" ? said : status, W / 2, H - 5, 4, said != "" ? Good : Dim, 0, W - 6);
    }

    void Me()
    {
        int n = 0;
        void Toggle(string text, bool on, Action act) { if (!Can(text)) return; Key(text, n % 2 == 0 ? 2 : 51, 27 + n / 2 * 19, 47, 17, act, on, 5); n++; }
        Toggle("FLY", fly, () => Flip(ref fly));
        Toggle("SPEED", fast, () => Flip(ref fast));
        Toggle("LOW GRAVITY", light, () => Flip(ref light));
        Toggle("NO WALLS", ghost, () => Flip(ref ghost));
        Toggle("PLATFORMS", platforms, () => Flip(ref platforms));
        Toggle("INVISIBLE", hidden, () => Flip(ref hidden));
        Toggle("SEE NAMES", names, () => Flip(ref names));
        Toggle("NO MIMIC", safe, () => { Flip(ref safe); if (safe) mimic.Free(); });
    }

    // You as the mimic. Also shows whether its ears work and what they have just understood, so you can try them out with a friend.
    void Myself()
    {
        bool can = Rules && online.InServer && online.net.peers.Count > 0, taken = mimic.Now == Mimic.State.Taken, free = can && mimic.Now != Mimic.State.Dead && !Tunnels.In(loco.Head);
        Key("BE THE MIMIC", 2, 27, 47, 17, !free ? null : () => { if (mimic.Mine) mimic.Free(); else Self(Net.Be); }, mimic.Mine, 5);
        Key("LET IT TAKE ME", 51, 27, 47, 17, !free ? null : () => Self(Net.Mimic), taken && !mimic.Mine, 5);
        Key("SCREAM", 2, 46, 47, 17, !free ? null : () => Self(Net.Yell), false, 5);
        Key("MONSTER", 51, 46, 47, 17, !free ? null : () => Self(Net.Monster), false, 5);
        Key("STOP", 26.5f, 65, 47, 13, !taken ? null : () => mimic.Free(), false, 5);
        Say(mimic.ears.State, W / 2, 86, 4.2f, Cream, 0, W - 8);
        string heard = taken ? mimic.ears.Heard : ""; if (heard != "") Say(heard, W / 2, 95, 4.2f, Good, 0, W - 8);
        if (!can) Say(online.InServer && online.net.peers.Count == 0 ? "Needs another player" : !online.InServer ? "Needs a server" : "", W / 2, 103, 4, Dim, 0, W - 8);
    }

    void Self(byte what)
    {
        // what would stand in its way
        safe = hidden = mimic.immune = false; mimic.Hurry();
        if (mimic.Now == Mimic.State.Taken && what != Net.Yell) mimic.Free();
        Order(what, online.net.MyNumber, Vector3.zero);
    }

    // ---- test dummies, see Dummies.cs
    void Done(string sound = "notice") { Sounds.Play(sound, null, 0.4f, 0.8f); Buzz.Both(0.4f, 0.1f); }

    void Puppets()
    {
        var all = dummies.all; bool some = all.Count > 0;
        Key("SPAWN DUMMY", 2, 26, 47, 14, all.Count >= Dummies.Most ? null : () => { var d = dummies.Spawn(Beside(all.Count)); if (d == null) return; puppet = d; Done(); }, false, 5);
        Key("REMOVE ALL", 51, 26, 47, 14, !some ? null : () => { dummies.Clear(); Done("close"); }, false, 5);
        float y = 42;
        foreach (var d in all)
        {
            Box("Row", new Rect(2, y, W - 4, 10), look.Look("row", Color.white), 141);
            Say(d.name + (d.Doing != "" ? "  (" + d.Doing + ")" : ""), 5, y + 5, 4, Cream, -1, 66);
            Key("PICK", W - 27, y + 0.8f, 24, 8.4f, () => { puppet = d; page = "dummy"; said = ""; }, false, 4);
            y += 11.3f;
        }
        string heard = mimic.ears.Heard;
        if (some) Say(!online.InServer ? "No server: they cannot hear you" : !online.talk.Open ? "Your microphone is off" : !Parrot.Allowed ? "MIMIC VOICE is off" : heard != "" ? heard : mimic.ears.State, W / 2, 94, 4.2f, heard != "" ? Good : Cream, 0, W - 8);
    }

    void Puppet()
    {
        var d = puppet; int n = 0; bool here = !d.Gone, calm = here && !d.screams, drives = dummies.driven == d, up = !Tunnels.In(d.Head) && !Tunnels.In(loco.Head); // up: in the playground, the only place with monsters
        Say(d.name + (d.Doing != "" ? "  (" + d.Doing + ")" : ""), W / 2, 29, 5.5f, Cream, 0, W - 10);
        void Do(string text, Action act, bool lit = false) { Key(text, 2 + n % 3 * 32.4f, 34 + n / 3 * 14.3f, 31, 13, act, lit, 4.4f); n++; }
        void Goes(Dummies.Mode how) { dummies.driven = null; d.frozen = false; d.mode = how; Done(); }
        bool Is(Dummies.Mode how) => !drives && !d.frozen && d.mode == how;
        Do("FOLLOW ME", !calm ? null : () => Goes(Dummies.Mode.Follow), Is(Dummies.Mode.Follow));
        Do("STAY", !calm ? null : () => Goes(Dummies.Mode.Stay), Is(Dummies.Mode.Stay));
        Do("WALK AROUND", !calm ? null : () => Goes(Dummies.Mode.Walk), Is(Dummies.Mode.Walk));
        Do("DRIVE", !calm ? null : () => { dummies.driven = drives ? null : d; d.frozen = false; Done(); }, drives);
        Do("BRING HERE", !here ? null : () => { dummies.Put(d, Beside(d.index)); Done("jump"); });
        Do("GO THERE", !here ? null : () => { Vector3 to = d.Head, spot = to; for (int i = 0; i < 12; i++) { Vector3 at = to + G.Turn(G.Up, i * 0.55f) * G.Back * 1.4f; if (Tunnels.Fits(at, 0) && World.Clear(at, 0.3f)) { spot = at; break; } } loco.Teleport(spot - loco.turn * loco.headLocal); Done("jump"); });
        Do("TALK", !calm || d.frozen ? null : () => dummies.Speak(d));
        Do(d.mimic ? "NO MIMIC NOW" : "MAKE MIMIC", !calm || !up ? null : () => { dummies.Take(d, !d.mimic); Buzz.Both(0.6f, 0.2f); }, d.mimic);
        Do("SCREAM", !calm || !up ? null : () => said = dummies.Scream(d) ? "" : "Something else screams already", d.screams);
        Do("MONSTER", !here || !up ? null : () => said = dummies.Monster(d) ?? "");
        Do(d.frozen ? "UNFREEZE" : "FREEZE", !calm ? null : () => { d.frozen = !d.frozen; if (d.frozen && drives) dummies.driven = null; Done(d.frozen ? "lampoff" : "lampon"); }, d.frozen);
        Do("REMOVE", () => { dummies.Remove(d); page = "dummies"; Done("close"); });
        Key("BACK", 26.5f, 92, 47, 11, () => { page = "dummies"; said = ""; }, false, 4.4f);
    }

    void Everybody()
    {
        var all = online.net.peers.OrderBy(p => p.Key).ToList(); float y = 27;
        if (all.Count == 0) Say(online.InServer ? "Nobody else here" : "No server", W / 2, 60, 5, Dim, 0, W - 10);
        foreach (var p in all)
        {
            byte number = p.Key; string user = online.players.Find(x => x.id == p.Value.playerId)?.user ?? "";
            Box("Row", new Rect(2, y, W - 4, 10), look.Look("row", Color.white), 141);
            Say(Online.Short(p.Value.name) + (user != "" ? "  @" + user : "") + (frozen.Contains(number) ? "  (frozen)" : ""), 5, y + 5, 4, Cream, -1, 66);
            Key("PICK", W - 27, y + 0.8f, 24, 8.4f, () => { chosen = number; page = "one"; said = ""; }, false, 4);
            y += 11.3f;
        }
    }

    void One()
    {
        var p = online.net.peers[chosen]; byte who = chosen; string name = Online.Short(p.name); bool cold = frozen.Contains(who), host = !online.net.Hosting && who == 0;
        Say(name, W / 2, 30, 6, Cream, 0, W - 10);
        byte has = online.net.RankOf(who); if (has > 0) Say(Ranks.Title(has), W / 2, 35.5f, 3.6f, Ranks.Paint(has), 0, W - 10);
        bool can = Rules && Below(who), up = can && !(p.Read(online.net.Clock, out var at) && Tunnels.In(at.neck.p)); int n = 0;
        void Do(string text, byte what, Action act, bool lit = false) { if (what != 0 && !May(what)) return; Key(text, n % 2 == 0 ? 2 : 51, 39 + n / 2 * 13.4f, 47, 12.2f, act, lit, 5); n++; }
        Do("GO TO", 0, () => GoTo(p));
        Do("BRING", Net.Bring, !can ? null : () => Order(Net.Bring, who, Beside(0)));
        Do(cold ? "UNFREEZE" : "FREEZE", Net.Freeze, !can ? null : () => { if (cold) frozen.Remove(who); else frozen.Add(who); Order(Net.Freeze, who, new Vector3(cold ? 0 : 1, 0, 0)); }, cold);
        Do("MIMIC", Net.Mimic, !up ? null : () => Order(Net.Mimic, who, Vector3.zero));
        Do("MONSTER", Net.Monster, !up ? null : () => Order(Net.Monster, who, Vector3.zero));
        Do("SCREAM", Net.Yell, !up ? null : () => Order(Net.Yell, who, Vector3.zero));
        // the host carries the server, so it cannot be thrown out of it. Asks once more, so a slip of the hand throws nobody out
        void Out(string text, byte what)
        {
            if (sure == text + who) Do("SURE?", what, () => { sure = ""; Order(what, who, Vector3.zero); page = "players"; }, true);
            else Do(text, what, !can || host ? null : () => sure = text + who);
        }
        Out("KICK", Net.Kick); Out("BAN", Net.Ban);
        if (online.isOwner) Do("RANK", 0, () => { chosenId = p.playerId; chosenName = name; back = "players"; page = "rank"; });
        Do("BACK", 0, () => { page = "players"; said = ""; });
    }

    // ---- ranks, see Ranks.cs
    string chosenId = "", chosenName = "", back = "ranks"; int first; bool giving;

    void Ranked()
    {
        var all = online.ranked.OrderByDescending(x => x.Value).ThenBy(x => x.Key).ToList(); const int Rows = 6; float y = 27;
        if (first >= all.Count) first = 0;
        if (all.Count == 0) Say("Nobody has a rank", W / 2, 60, 5, Dim, 0, W - 10);
        foreach (var x in all.Skip(first).Take(Rows))
        {
            string id = x.Key, user = online.UserOf(id), name = user != "" ? "@" + user : "...";
            Box("Row", new Rect(2, y, W - 4, 10), look.Look("row", Color.white), 141);
            Say(name, 5, y + 5, 4, Cream, -1, 34); Say(Ranks.Title(x.Value), 41, y + 5, 3.6f, Ranks.Paint(x.Value), -1, 30);
            Key("PICK", W - 27, y + 0.8f, 24, 8.4f, () => { chosenId = id; chosenName = name; back = "ranks"; page = "rank"; }, false, 4);
            y += 11.3f;
        }
        if (all.Count > Rows) Key("MORE", 26.5f, 96, 47, 10, () => first += Rows, false, 4.4f);
    }

    void Rank()
    {
        online.ranked.TryGetValue(chosenId, out byte has); float y = 38; string id = chosenId;
        Say(chosenName, W / 2, 30, 6, Cream, 0, W - 10);
        foreach (byte r in Ranks.Given.Append(Ranks.None)) { byte to = r; Key(to == 0 ? "NO RANK" : Ranks.Title(to), 14, y, 72, 12.2f, giving || has == to ? null : () => _ = Give(id, to), has == to, 5); y += 13.4f; }
        Key("BACK", 26.5f, y, 47, 11, () => { page = back; said = ""; }, false, 4.4f);
    }

    async System.Threading.Tasks.Task Give(string id, byte to)
    {
        giving = true; bool done = await online.GiveRank(id, to); giving = false; stale = true;
        said = done ? "" : "Did not work"; Done(done ? "bell" : "close");
    }

    void Whole()
    {
        var low = online.net.peers.Keys.Where(Below).ToList(); bool can = !online.InServer || Rules, some = Rules && low.Count > 0;
        Key("DAY", 2, 27, 47, 17, !can ? null : () => Time(360), Sun.Fixed == 360, 5);
        Key("NIGHT", 51, 27, 47, 17, !can ? null : () => Time(0), Sun.Fixed == 0, 5);
        Key("NORMAL TIME", 2, 46, 47, 17, !can ? null : () => Time(-1), Sun.Fixed == null, 5);
        bool below = Tunnels.In(loco.Head);
        if (online.isOwner && level != null) Key(below ? "LEVEL 1" : "LEVEL 2", below ? 2 : 26.5f, 84, 47, 15, mimic.Now != Mimic.State.You ? null : () => level(), false, 5);
        if (online.isOwner && below && goo != null) Key("GOO", 51, 84, 47, 15, !can || goo.Holds ? null : () => { if (online.InServer) Order(Net.Pour, Net.All, loco.Head); else { goo.Call(loco.Head); Sounds.Play("notice", null, 0.4f, 0.7f); Buzz.Both(0.4f, 0.1f); } }, goo.There, 5);
        if (!May(Net.Mimic)) return;
        var above = low.Where(k => !(online.net.peers[k].Read(online.net.Clock, out var at) && Tunnels.In(at.neck.p))).ToList();
        Key("MIMIC SOMEBODY", 51, 46, 47, 17, !some || above.Count == 0 ? null : () => Order(Net.Mimic, above[UnityEngine.Random.Range(0, above.Count)], Vector3.zero), false, 5);
        Key("BRING ALL", 2, 65, 47, 17, !some ? null : () => { int n = 0; foreach (byte who in low) Order(Net.Bring, who, Beside(n++)); }, false, 5);
        Key(allFrozen ? "UNFREEZE ALL" : "FREEZE ALL", 51, 65, 47, 17, !some ? null : () =>
        {
            allFrozen = !allFrozen; frozen.Clear(); if (allFrozen) frozen.UnionWith(low);
            foreach (byte who in low) Order(Net.Freeze, who, new Vector3(allFrozen ? 1 : 0, 0, 0));
        }, allFrozen, 5);
    }
}
