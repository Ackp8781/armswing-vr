using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The panel that the menu button opens in front of you: servers, join codes and friends.
// Point with either hand and pull the trigger. It is drawn from scratch whenever something changes.
// It is a rotten board, and the monster holds it: first its fingers come round the edges, then it looks over the top.
public class Menu : MonoBehaviour
{
    public Mesh quad;
    public Material paint;              // Game/Menu
    public Font font, claw;             // claw is scratched and has only capitals: for buttons and headings, never for names or codes
    public Texture2D[] pictures;        // in the order of Names
    public static readonly string[] Names = { "board", "key", "key_lit", "wide", "wide_lit", "row", "title", "ring", "head", "hand" };

    public const float Scale = 0.0092f; // one unit of the layout, in metres
    const float W = 120, H = 92;        // everything you can press lies in here, laid out from the top left corner; the board is bigger
    static readonly Rect Board = new Rect(-18, -16, 156, 123.9f);
    const float Head = 68, HeadUp = 17, HandWide = 31; // how big the head is, how far its eyes are above the edge of the board, and how big a hand is
    static readonly Color Key = Color.white, Off = new Color(1, 1, 1, 0.45f), Cream = new Color(0.94f, 0.87f, 0.74f), Dim = new Color(0.66f, 0.59f, 0.51f), Good = new Color(0.74f, 0.80f, 0.36f), Blood = new Color(0.55f, 0.03f, 0.02f, 0.85f);

    class Button { public Rect at; public Action act; public Renderer face; public Material plain, lit; }
    readonly List<Button> buttons = new List<Button>();
    readonly Dictionary<Color, Material> paints = new Dictionary<Color, Material>(), inks = new Dictionary<Color, Material>(), scratches = new Dictionary<Color, Material>();
    readonly Dictionary<(string, Color), Material> looks = new Dictionary<(string, Color), Material>();
    readonly Transform[] grip = new Transform[2], eyes = new Transform[2];
    static readonly int LightId = Shader.PropertyToID("_MenuLight"), PictureId = Shader.PropertyToID("_Picture");
    Transform head;
    float age;                          // seconds since it was opened
    Vector2 gaze;                       // where it looks: to the right and up, about -1 to 1
    readonly Transform[] rays = new Transform[2], dots = new Transform[2];
    readonly bool[] held = { true, true };
    Transform sheet;
    Online online;
    bool stale, capital = true;
    int page;
    readonly Button[] over = new Button[2]; string told = "";
    string tab = "servers", typed = "", unfriend = "";
    Vector3 place; float yaw;           // in the player's own space, so the panel moves along with you

    public bool Open { get; private set; }
    public string Tab => tab;
    public Action openOwner;            // opens the menu in Owner.cs, for those who cannot find the Y button
    public bool later;                  // the name could not be saved, and the player went on without one
    string wanted = "";                 // the name, while the username is being typed
    public bool Choosing => online.signedIn && online.needsName;

    public void Begin(Online o) { online = o; o.Changed += () => stale = true; gameObject.SetActive(false); }

    public void Toggle(Locomotion loco, Quaternion headTurn)
    {
        Open = !Open;
        gameObject.SetActive(Open);
        Sounds.Play(Open ? "open" : "close", null, 0.5f, 0.7f); Buzz.Both(0.3f, 0.06f);
        if (!Open) return;
        yaw = G.Heading(headTurn);
        place = loco.headLocal + G.Turn(G.Up, yaw) * new Vector3(0, -0.12f, -1.15f);
        tab = "servers"; page = 0; typed = ""; unfriend = ""; stale = true; age = 0;
        held[0] = held[1] = true;       // a trigger that is already down does not count
        if (Choosing) { tab = "me"; capital = true; online.notice = ""; }
        else _ = online.signedIn ? online.Refresh() : online.SignIn();
    }

    // hands: where each hand points from, in the player's own space; null when it is not tracked.
    public void Step(Locomotion loco, Vector3?[] hands, Quaternion[] turns, bool[] trigger, float dt = 5)
    {
        if (!Open) return;
        float before = age;
        age += dt;
        if (stale) Draw();
        Vector3 board = G.U(transform.position);
        // the hands of the monster grab the board, one after the other, and then it looks over the top
        for (int i = 0; i < 2; i++) if (before < 0.3f + i * 0.35f && age >= 0.3f + i * 0.35f) { Sounds.Play("wood", board, 0.4f, 0.8f, 2); Buzz.Hand(i, 0.25f, 0.04f); }
        if (before < 1.1f && age >= 1.1f) Sounds.Play("neck", board, 0.4f, 0.8f, 2);
        if (online.notice != told) { told = online.notice; if (told != "" && !online.busy) { Sounds.Play("notice", board, 0.35f, 0.8f, 3); Buzz.Both(0.2f, 0.08f); } }
        Vector2? aim = null;
        G.Place(transform, loco.ToWorld(place), loco.turn * G.Turn(G.Up, yaw));
        Button lit = null;
        Action act = null;
        for (int i = 0; i < 2; i++)
        {
            bool pressed = trigger[i] && !held[i];
            held[i] = trigger[i];
            bool on = false; Button at_ = null;
            if (hands[i] != null)
            {
                Vector3 from = G.U(loco.ToWorld(hands[i].Value)), way = G.U(loco.turn * turns[i] * G.Forward);
                Vector3 a = transform.InverseTransformPoint(from), d = transform.InverseTransformDirection(way);
                float t = d.z > 0.01f ? -a.z / d.z : -1;
                Vector2 at = new Vector2((a.x + d.x * t) / Scale + W / 2, H / 2 - (a.y + d.y * t) / Scale);
                on = t > 0 && at.x >= 0 && at.y >= 0 && at.x <= W && at.y <= H;
                if (on)
                {
                    Vector3 end = from + way * t;
                    dots[i].position = end; aim = at;
                    rays[i].SetPositionAndRotation((from + end) / 2, Quaternion.LookRotation(way) * Quaternion.Euler(90, 0, 0));
                    rays[i].localScale = new Vector3(0.004f, t, 1);
                    var b = buttons.Find(x => x.act != null && x.at.Contains(at));
                    if (b != null) { lit = at_ = b; if (pressed) { act = b.act; Sounds.Play("press", G.U(end), 0.6f, 0.9f, 3); Buzz.Hand(i, 0.6f, 0.04f); } }
                }
            }
            // drawn again, it is another button but in the same place, and that is not worth a sound
            if (at_ != null && (over[i] == null || over[i].at != at_.at)) { Sounds.Play("point", dots[i] == null ? board : G.U(dots[i].position), 0.12f, 0.8f, 3); Buzz.Hand(i, 0.15f, 0.015f); }
            over[i] = at_;
            if (rays[i] != null) { rays[i].gameObject.SetActive(on); dots[i].gameObject.SetActive(on); }
            foreach (var b in buttons) if (i == 1) b.face.sharedMaterial = b == lit ? b.lit : b.plain;
        }
        Live(aim, dt);
        act?.Invoke();
    }

    // It holds the board, looks at what you point at, blinks, and its light fails for a moment every now and then.
    void Live(Vector2? aim, float dt)
    {
        // fingers first, one hand after the other, then the head comes up slowly
        for (int i = 0; i < 2; i++)
        {
            float k = G.Smooth(0.15f + i * 0.35f, 0.40f + i * 0.35f, age), side = i == 0 ? 1 : -1; // the picture is a left hand; the right one is its mirror image
            grip[i].localScale = new Vector3(side * HandWide * Hands.x * (0.05f + 0.95f * k), HandWide, 1) * Scale;
            grip[i].localPosition = new Vector3(side * (-W / 2 - 15.2f + grip[i].localScale.x / Scale / 2 * side), i == 0 ? -7 : 3, 0) * Scale;
            grip[i].gameObject.SetActive(k > 0);
        }
        float up = G.Smooth(0.9f, 2.1f, age), blink = Mathf.Repeat(age, 5.3f) is > 5.15f ? 0.08f : 1;
        head.localPosition = new Vector3(1.4f * Mathf.Sin(age * 0.43f), H / 2 + 14 + HeadUp - 42 * (1 - up) + 0.5f * Mathf.Sin(age * 1.1f), 6) * Scale;
        head.localRotation = Quaternion.Euler(0, 0, 4 * Mathf.Sin(age * 0.31f) * up);
        head.gameObject.SetActive(up > 0);
        // where you point; without a pointer at your face
        Vector2 want = aim == null ? new Vector2(0, -0.2f) : new Vector2((aim.Value.x - W / 2) / (W / 2), -0.35f - 0.65f * aim.Value.y / H);
        gaze = Vector2.Lerp(gaze, want, 1 - Mathf.Exp(-dt * 9));
        for (int i = 0; i < 2; i++)
        {
            eyes[i].localPosition = new Vector3((i == 0 ? -0.0812f : 0.0812f) + gaze.x * 0.021f, gaze.y * 0.024f + 0.002f, -0.01f);
            eyes[i].localScale = new Vector3(1, blink, 1) * 0.062f;
        }
        // two short dips every seven seconds; never dark, so you can always read
        float s = Mathf.Repeat(age, 7), dip = Mathf.Max(1 - Mathf.Abs(s - 5.2f) / 0.09f, 1 - Mathf.Abs(s - 5.55f) / 0.16f);
        Shader.SetGlobalFloat(LightId, (0.96f + 0.04f * Mathf.Sin(age * 9) * Mathf.Sin(age * 5.3f)) * (1 - 0.7f * Mathf.Clamp01(dip)));
    }
    Vector2 Hands { get { var t = pictures[Array.IndexOf(Names, "hand")]; return new Vector2((float)t.width / t.height, 1); } }

    // For the checks: presses a button by its text.
    public bool Press(string text)
    {
        if (stale) Draw();
        var t = sheet.GetComponentsInChildren<TextMesh>().FirstOrDefault(x => x.text == text && buttons.Any(b => b.act != null && b.face.name == text));
        if (t == null) return false;
        buttons.First(b => b.act != null && b.face.name == text).act();
        return true;
    }
    public void Redraw() => Draw();

    // ---------------------------------------------------------------- drawing

    Material Paint(Color c) { if (!paints.TryGetValue(c, out var m) || m == null) paints[c] = m = new Material(paint) { color = c }; return m; }
    internal Material Ink(Color c, Font f) { var all = f == claw ? scratches : inks; if (!all.TryGetValue(c, out var m) || m == null) all[c] = m = new Material(paint) { color = c }; m.mainTexture = f.material.mainTexture; return m; }
    internal Material Look(string name, Color c)
    {
        if (looks.TryGetValue((name, c), out var m) && m != null) return m;
        looks[(name, c)] = m = new Material(paint) { color = c, mainTexture = pictures[Array.IndexOf(Names, name)] }; m.SetFloat(PictureId, 1);
        return m;
    }

    Renderer Box(string name, Rect r, Material look, int layer)
    {
        var g = new GameObject(name);
        g.transform.SetParent(sheet, false);
        g.transform.localPosition = new Vector3(r.center.x - W / 2, H / 2 - r.center.y, 0) * Scale;
        g.transform.localScale = new Vector3(r.width, r.height, 1) * Scale;
        g.AddComponent<MeshFilter>().sharedMesh = quad;
        var m = g.AddComponent<MeshRenderer>();
        m.sharedMaterial = look; m.sortingOrder = layer;
        return m;
    }

    Transform Put(string name, string picture, Transform parent, int layer)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = quad;
        var m = g.AddComponent<MeshRenderer>(); m.sharedMaterial = Look(picture, Color.white); m.sortingOrder = layer;
        if (picture == "ring") { m.sharedMaterial = new Material(paint) { color = Color.white, mainTexture = pictures[Array.IndexOf(Names, "ring")] }; } // glows by itself
        return g.transform;
    }

    // x is the left edge, the middle or the right edge, depending on side (-1, 0, 1). Long text shrinks to fit.
    void Say(string text, float x, float y, float size, Color c, int side = -1, float width = 0, bool scratched = false)
    {
        var g = new GameObject("Text");
        g.transform.SetParent(sheet, false);
        g.transform.localPosition = new Vector3(x - W / 2, H / 2 - y, 0) * Scale;
        var t = g.AddComponent<TextMesh>();
        t.font = scratched ? claw : font; t.fontSize = 72; t.richText = false; t.text = text;
        t.anchor = side < 0 ? TextAnchor.MiddleLeft : side == 0 ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
        t.characterSize = size * Scale * 10 / t.fontSize;
        var m = g.GetComponent<MeshRenderer>();
        m.sharedMaterial = Ink(c, t.font); m.sortingOrder = 120;
        if (width > 0 && m.localBounds.size.x > width * Scale) t.characterSize *= width * Scale / m.localBounds.size.x;
    }

    void Press(string text, float x, float y, float w, float h, Action act, bool lit = false, float size = 4)
    {
        bool can = act != null && !online.busy;
        var b = new Button { at = new Rect(x, y, w, h), act = can ? act : null };
        string look = w / h > 1.9f ? "wide" : "key";
        b.lit = Look(look + "_lit", Key); b.plain = !can ? Look(look, Off) : lit ? b.lit : Look(look, Key);
        b.face = Box(text, b.at, b.plain, 110);
        buttons.Add(b);
        Say(text, x + w / 2, y + h / 2, size, can ? Cream : Dim, 0, w - 3, text.Length > 1); // single letters and numbers are there to be typed, so they stay clear
    }

    void Go(string to) { tab = to; page = 0; typed = ""; unfriend = ""; capital = true; online.notice = ""; stale = true; }

    void Draw()
    {
        stale = false;
        if (sheet != null) { if (Application.isPlaying) Destroy(sheet.gameObject); else DestroyImmediate(sheet.gameObject); }
        sheet = new GameObject("Sheet").transform; sheet.SetParent(transform, false);
        buttons.Clear();
        for (int i = 0; i < 2 && rays[i] == null; i++)
        {
            Transform Mark(string name, Color c, int layer)
            {
                var g = new GameObject(name); g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = quad;
                var m = g.AddComponent<MeshRenderer>(); m.sharedMaterial = Paint(c); m.sortingOrder = layer;
                return g.transform;
            }
            rays[i] = Mark("Ray", Blood, 130); dots[i] = Put("Dot", "ring", transform, 131);
            dots[i].localScale = Vector3.one * 0.034f;
            rays[i].gameObject.SetActive(false); dots[i].gameObject.SetActive(false);
        }
        if (head == null)
        {
            head = Put("Head", "head", transform, 98); head.localScale = Vector3.one * Head * Scale;
            for (int i = 0; i < 2; i++) { eyes[i] = Put("Eye", "ring", head, 99); grip[i] = Put("Hand", "hand", transform, 125); }
        }
        Box("Board", Board, Look("board", Color.white), 100);
        if (Choosing) { if (tab != "user") tab = "me"; Keyboard(); Say(online.notice, W / 2, H - 4, 3.6f, Good, 0, W - 6); return; }
        if (tab is "me" or "user") { tab = "servers"; typed = ""; }
        Box("Title", new Rect(66.5f, 0, 27, 9.9f), Look("title", Color.white), 101);
        Press("SERVERS", 2, 1.5f, 30, 8, () => Go("servers"), tab is "servers" or "code");
        int asks = online.friends.Count(f => f.bond == Online.Bond.AsksYou);
        Press(asks > 0 ? "FRIENDS (" + asks + ")" : "FRIENDS", 34, 1.5f, 30, 8, () => Go("friends"), tab is "friends" or "name");
        Press("CLOSE", W - 24, 1.5f, 22, 8, () => { Open = false; Sounds.Play("close", G.U(transform.position), 0.6f, 0.7f, 3); gameObject.SetActive(false); });
        Say(online.notice, W / 2, H - 4, 3.6f, Good, 0, W - 6);
        if (!online.signedIn)
        {
            Say(online.busy ? "Connecting..." : "You are playing alone.", W / 2, 40, 6, Cream, 0, W - 6);
            Press("TRY AGAIN", W / 2 - 18, 52, 36, 10, () => _ = online.SignIn());
            return;
        }
        Say("Pokol " + Application.version, W - 3, H + 3, 2.8f, Dim, 1);
        // only the owner sees this. On a full list of players there is no room for it
        if (online.ShouldBeOwner && tab is "servers" or "friends" && !(tab == "servers" && online.InServer && online.players.Count > 6))
        {
            if (online.isOwner) Press("OWNER MENU", 3, 78, 36, 8.4f, () => { Open = false; Sounds.Play("close", G.U(transform.position), 0.6f, 0.7f, 3); gameObject.SetActive(false); openOwner?.Invoke(); }, true);
            else Say(online.notFirst ? "Not the owner: somebody had this username first" : "Asking if you are the owner...", 3, 82, 2.8f, Dim, -1, 38);
        }
        if (tab == "servers") { if (online.InServer) Inside(); else Servers(); }
        else if (tab == "friends") Friends();
        else Keyboard();
    }

    void Pages(int count, int per)
    {
        int last = Mathf.Max(0, (count - 1) / per);
        page = Mathf.Clamp(page, 0, last);
        if (last == 0) return;
        Press("<", W / 2 - 18, 79, 10, 7, page > 0 ? () => { page--; stale = true; } : null);
        Say(page + 1 + " / " + (last + 1), W / 2, 82.5f, 3.6f, Dim, 0);
        Press(">", W / 2 + 8, 79, 10, 7, page < last ? () => { page++; stale = true; } : null);
    }

    void Servers()
    {
        Press("NEW PUBLIC SERVER", 3, 14, 37, 10, () => _ = online.Create(true), false, 3.4f);
        Press("NEW PRIVATE SERVER", 41.5f, 14, 37, 10, () => _ = online.Create(false), false, 3.4f);
        Press("TYPE A CODE", 80, 14, 37, 10, () => Go("code"), false, 3.4f);
        Say("PUBLIC SERVERS", 3, 30, 4.8f, Cream, -1, 0, true);
        Press("REFRESH", W - 27, 26.5f, 24, 7, () => _ = online.Refresh(), false, 3.4f);
        const int Per = 5;
        Pages(online.servers.Count, Per);
        if (online.servers.Count == 0) Say("No public servers right now. Make one!", W / 2, 52, 4.2f, Dim, 0);
        float y = 36;
        foreach (var s in online.servers.Skip(page * Per).Take(Per))
        {
            Box("Row", new Rect(3, y, W - 6, 7.6f), Look("row", Color.white), 101);
            Say(s.name, 5, y + 3.8f, 3.6f, Cream, -1, 48);
            Say(s.code, 66, y + 3.8f, 3.8f, Good, 0, 20);
            Say(s.players + " / " + s.max, 86, y + 3.8f, 3.6f, Dim, 0);
            Press("JOIN", W - 23, y + 0.6f, 19, 6.4f, () => _ = online.Join(s), false, 3.6f);
            y += 8.4f;
        }
    }

    void Inside()
    {
        Say("SERVER CODE", 5, 18, 3.8f, Dim, -1, 0, true);
        Say(online.code, 5, 25.5f, 9, Good, -1, 37);
        Say(online.isPublic ? "Public: anyone can join from the list" : "Private: only with the code, or as a friend", 5, 33, 3.2f, Dim, -1, 70);
        Press("LEAVE SERVER", W - 40, 13.5f, 37, 10, () => _ = online.Leave());
        Press(Parrot.Allowed ? "MIMIC VOICE: ON" : "MIMIC VOICE: OFF", 43, 13.5f, 35, 10, () => { Parrot.Allowed = !Parrot.Allowed; Click(!Parrot.Allowed); stale = true; }, !Parrot.Allowed, 3.2f);
        var talk = online.talk;
        void Click(bool off) { Sounds.Play(off ? "lampoff" : "lampon", G.U(transform.position), 0.5f, 1, 3); Buzz.Both(0.3f, 0.05f); }
        if (talk.Refused) Say("No microphone permission", W - 3, 30, 3, Dim, 1, 42);
        else if (talk.Failed) Say("Voice chat not working", W - 3, 30, 3, Dim, 1, 42);
        else Press(!talk.Ready ? "MIC..." : talk.Muted ? "UNMUTE MIC" : "MUTE MIC", W - 40, 25, 37, 10, !talk.Ready ? null : () => { talk.Mute(!talk.Muted); Click(talk.Muted); }, talk.Ready && talk.Muted);
        float y = 37;
        foreach (var p in online.players.Take(Net.MaxPlayers))
        {
            Box("Row", new Rect(3, y, W - 6, 5.6f), Look("row", Color.white), 101);
            Say(p.name + (p.user == "" ? "" : "  @" + p.user) + (p.me ? "  (you)" : "") + (p.host ? "  - host" : ""), 5, y + 2.8f, 3.2f, Cream, -1, 60);
            if (!p.me) { bool off = talk.Silenced(p.id); Press(off ? "UNMUTE" : "MUTE", W - 52, y + 0.4f, 19, 4.8f, () => { talk.Silence(p.id, !off); Click(!off); }, off, 3); }
            if (!p.me && !p.friend) Press("ADD FRIEND", W - 31, y + 0.4f, 27, 4.8f, () => _ = online.AddPlayer(p), false, 3);
            else if (p.friend) Say("friend", W - 17, y + 2.8f, 3, Good, 0);
            y += 6.1f;
        }
    }

    void Friends()
    {
        Say(online.myName, 3, 16, 4, Cream, -1, 50);
        Say("@" + online.myUser, 3, 21.5f, 4, Good, -1, 50);
        Press("CHANGE", 55, 14, 24, 10, () => { online.needsName = true; failed = false; Go("me"); }, false, 3.6f);
        Press("ADD BY USERNAME", W - 39, 14, 36, 10, () => Go("name"), false, 3.6f);
        const int Per = 6;
        Pages(online.friends.Count, Per);
        if (online.friends.Count == 0) Say(online.friendsReady ? "No friends yet. Give them your username: @" + online.myUser + "." : "Friends could not load. Close the menu and open it again.", W / 2, 50, 4, Dim, 0, W - 8);
        float y = 27;
        foreach (var f in online.friends.Skip(page * Per).Take(Per))
        {
            Box("Row", new Rect(3, y, W - 6, 7.6f), Look("row", Color.white), 101);
            Say(f.name, 5, y + (f.user == "" ? 3.8f : 2.5f), 3.3f, Cream, -1, 44);
            if (f.user != "") Say("@" + f.user, 5, y + 5.7f, 2.4f, Dim, -1, 44);
            float by = y + 0.6f;
            if (f.bond == Online.Bond.AsksYou)
            {
                Say("wants to be friends", 51, y + 3.8f, 2.8f, Good, -1, 24);
                Press("ACCEPT", W - 44, by, 20, 6.4f, () => _ = online.Accept(f), false, 3.2f);
                Press("NO", W - 23, by, 19, 6.4f, () => _ = online.Remove(f), false, 3.2f);
            }
            else if (f.bond == Online.Bond.YouAsked)
            {
                Say("request sent", 51, y + 3.8f, 2.8f, Dim, -1, 24);
                Press("CANCEL", W - 23, by, 19, 6.4f, () => _ = online.Remove(f), false, 3.2f);
            }
            else
            {
                Say(!f.online ? "offline" : f.code != "" ? "in " + f.code : "online", 51, y + 3.8f, 2.8f, f.online ? Good : Dim, -1, 24);
                if (f.online && f.code != "" && f.code != online.code) Press("JOIN", W - 44, by, 20, 6.4f, () => _ = online.JoinCode(f.code), false, 3.2f);
                // asks once more, so a slip of the hand does not lose a friend
                if (unfriend == f.id) Press("SURE?", W - 23, by, 19, 6.4f, () => { unfriend = ""; _ = online.Remove(f); }, true, 3.2f);
                else Press("UNFRIEND", W - 23, by, 19, 6.4f, () => { unfriend = f.id; stale = true; }, false, 3.2f);
            }
            y += 8.4f;
        }
    }

    void Keyboard()
    {
        bool forCode = tab == "code", me = tab == "me", user = tab == "user"; // otherwise the username of a friend
        if (me || user)
        {
            Say(me ? "CHOOSE YOUR NAME" : "CHOOSE YOUR USERNAME", 3, 5, 6, Cream, -1, 84, true);
            if (failed) Press("LATER", W - 24, 1.5f, 22, 8, () => { later = true; Open = false; Sounds.Play("close", G.U(transform.position), 0.6f, 0.7f, 3); gameObject.SetActive(false); });
            else if (online.myUser != "") Press("CANCEL", W - 24, 1.5f, 22, 8, () => { online.needsName = false; Go("friends"); }); // only changing it
            else Box("Title", new Rect(W - 28, 0, 27, 9.9f), Look("title", Color.white), 101);
            Say(me ? "Everybody sees it above your head. Others can have the same name." : "Only you will have it. Friends use it to find you.", 3, 12.4f, 3.2f, Dim, -1, W - 6);
            Say(me ? "Do not use your real name." : "Letters, numbers, _ and . - at least " + Usernames.MinUser + " of them.", 3, 16.8f, 3.2f, Dim, -1, W - 6);
        }
        else Say(forCode ? "Type the server code" : "Type your friend's username", 3, 16, 3.8f, Dim, -1, W - 6);
        Box("Field", new Rect(3, 20, W - 6, 11), Look("row", Color.white), 101);
        Say((forCode || me ? "" : "@") + typed + "_", 6, 25.5f, 6.5f, Cream, -1, W - 12);
        string[] lines = forCode ? new[] { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" } : new[] { "1234567890", "QWERTYUIOP", "ASDFGHJKL", me ? "ZXCVBNM_-." : "ZXCVBNM_." };
        int most = forCode ? 12 : me ? Usernames.MaxName : Usernames.MaxUser;
        float y = 34;
        foreach (string line in lines)
        {
            float x = (W - line.Length * 11.4f) / 2 + 0.4f;
            foreach (char c in line)
            {
                string key = !forCode && !(me && capital) ? char.ToLowerInvariant(c).ToString() : c.ToString();
                // a new name starts with a capital, and small letters follow
                Press(key, x, y, 10.6f, 9.4f, () => { if (typed.Length < most) typed += key; if (char.IsLetter(key[0])) capital = false; stale = true; }, false, 5);
                x += 11.4f;
            }
            y += 10.2f;
        }
        if (me) Press("SPACE", 3, 76, 22, 9.4f, typed == "" || typed.EndsWith(" ") || typed.Length >= most ? null : () => { typed += " "; capital = true; stale = true; });
        else Press("BACK", 3, 76, 22, 9.4f, () => { Go(user ? "me" : forCode ? "servers" : "friends"); if (user) { typed = wanted; capital = false; } });
        if (me) Press(capital ? "abc" : "ABC", 27, 76, 20, 9.4f, () => { capital = !capital; stale = true; });
        Press("DELETE", 49, 76, 26, 9.4f, () => { if (typed != "") typed = typed.Substring(0, typed.Length - 1); if (typed == "") capital = true; stale = true; });
        if (me) { Press("NEXT", 77, 76, 40, 9.4f, Usernames.Tidy(typed) == "" ? null : () => { string t = Usernames.Tidy(typed); Go("user"); wanted = t; }, true); return; }
        if (user) { Press("DONE", 77, 76, 40, 9.4f, Usernames.Wrong(typed) != "" ? null : () => _ = Finish(typed), true); return; }
        Press(forCode ? "JOIN SERVER" : "SEND REQUEST", 77, 76, 40, 9.4f, typed == "" ? null : () =>
        {
            string t = typed;
            Go(forCode ? "servers" : "friends");
            _ = forCode ? online.JoinCode(t) : online.AddFriend(t);
        }, true);
    }

    // On success the menu goes on to the servers; a username that is taken can be changed and sent again.
    async System.Threading.Tasks.Task Finish(string user)
    {
        failed = false;
        await online.Choose(wanted, user);
        if (!online.needsName) { told = online.notice; Sounds.Play("join", G.U(transform.position), 0.5f, 0.8f, 3); Buzz.Both(0.5f, 0.2f); }
        else failed = !online.notice.EndsWith("Try another one.");
        stale = true;
    }

    bool failed;                        // the name could not be saved: offers a way past this screen
}
