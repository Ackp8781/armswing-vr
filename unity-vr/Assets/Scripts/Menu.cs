using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The panel that the menu button opens in front of you: servers, join codes and friends.
// Point with either hand and pull the trigger. It is drawn from scratch whenever something changes.
public class Menu : MonoBehaviour
{
    public Mesh quad;
    public Material paint;              // Game/Menu
    public Font font;

    const float Scale = 0.01f, W = 120, H = 92; // the panel is laid out in centimetres, from its top left corner
    static readonly Color Back = new Color(0.045f, 0.04f, 0.05f, 0.96f), Bar = new Color(0.33f, 0.05f, 0.05f), Row = new Color(0.12f, 0.105f, 0.115f), Key = new Color(0.24f, 0.075f, 0.07f),
        Lit = new Color(0.72f, 0.16f, 0.12f), Off = new Color(0.10f, 0.09f, 0.095f), Cream = new Color(0.94f, 0.87f, 0.74f), Dim = new Color(0.62f, 0.56f, 0.50f), Good = new Color(0.56f, 0.82f, 0.45f);

    class Button { public Rect at; public Action act; public Renderer face; public Color color; }
    readonly List<Button> buttons = new List<Button>();
    readonly Dictionary<Color, Material> paints = new Dictionary<Color, Material>(), inks = new Dictionary<Color, Material>();
    readonly Transform[] rays = new Transform[2], dots = new Transform[2];
    readonly bool[] held = { true, true };
    Transform sheet;
    Online online;
    bool stale, capital = true;
    int page;
    string tab = "servers", typed = "", unfriend = "";
    Vector3 place; float yaw;           // in the player's own space, so the panel moves along with you

    public bool Open { get; private set; }
    public string Tab => tab;

    public void Begin(Online o) { online = o; o.Changed += () => stale = true; gameObject.SetActive(false); }

    public void Toggle(Locomotion loco, Quaternion headTurn)
    {
        Open = !Open;
        gameObject.SetActive(Open);
        if (!Open) return;
        Vector3 look = headTurn * G.Forward;
        if (new Vector2(look.x, look.z).magnitude < 0.2f) look = headTurn * G.Up * (look.y < 0 ? 1 : -1);
        yaw = Mathf.Atan2(-look.x, -look.z);
        place = loco.headLocal + G.Turn(G.Up, yaw) * new Vector3(0, -0.05f, -1.15f);
        tab = "servers"; page = 0; typed = ""; unfriend = ""; stale = true;
        held[0] = held[1] = true;       // a trigger that is already down does not count
        _ = online.signedIn ? online.Refresh() : online.SignIn();
    }

    // hands: where each hand points from, in the player's own space; null when it is not tracked.
    public void Step(Locomotion loco, Vector3?[] hands, Quaternion[] turns, bool[] trigger)
    {
        if (!Open) return;
        if (stale) Draw();
        G.Place(transform, loco.ToWorld(place), loco.turn * G.Turn(G.Up, yaw));
        Button lit = null;
        Action act = null;
        for (int i = 0; i < 2; i++)
        {
            bool pressed = trigger[i] && !held[i];
            held[i] = trigger[i];
            bool on = false;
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
                    dots[i].position = end;
                    rays[i].SetPositionAndRotation((from + end) / 2, Quaternion.LookRotation(way) * Quaternion.Euler(90, 0, 0));
                    rays[i].localScale = new Vector3(0.004f, t, 1);
                    var b = buttons.Find(x => x.act != null && x.at.Contains(at));
                    if (b != null) { lit = b; if (pressed) act = b.act; }
                }
            }
            if (rays[i] != null) { rays[i].gameObject.SetActive(on); dots[i].gameObject.SetActive(on); }
            foreach (var b in buttons) if (i == 1) b.face.sharedMaterial = Paint(b == lit ? Lit : b.color);
        }
        act?.Invoke();
    }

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
    Material Ink(Color c) { if (!inks.TryGetValue(c, out var m) || m == null) inks[c] = m = new Material(paint) { color = c }; m.mainTexture = font.material.mainTexture; return m; }

    Renderer Box(string name, Rect r, Color c, int layer)
    {
        var g = new GameObject(name);
        g.transform.SetParent(sheet, false);
        g.transform.localPosition = new Vector3(r.center.x - W / 2, H / 2 - r.center.y, 0) * Scale;
        g.transform.localScale = new Vector3(r.width, r.height, 1) * Scale;
        g.AddComponent<MeshFilter>().sharedMesh = quad;
        var m = g.AddComponent<MeshRenderer>();
        m.sharedMaterial = Paint(c); m.sortingOrder = layer;
        return m;
    }

    // x is the left edge, the middle or the right edge, depending on side (-1, 0, 1). Long text shrinks to fit.
    void Say(string text, float x, float y, float size, Color c, int side = -1, float width = 0)
    {
        var g = new GameObject("Text");
        g.transform.SetParent(sheet, false);
        g.transform.localPosition = new Vector3(x - W / 2, H / 2 - y, 0) * Scale;
        var t = g.AddComponent<TextMesh>();
        t.font = font; t.fontSize = 72; t.richText = false; t.text = text;
        t.anchor = side < 0 ? TextAnchor.MiddleLeft : side == 0 ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
        t.characterSize = size * Scale * 10 / t.fontSize;
        var m = g.GetComponent<MeshRenderer>();
        m.sharedMaterial = Ink(c); m.sortingOrder = 120;
        if (width > 0 && m.localBounds.size.x > width * Scale) t.characterSize *= width * Scale / m.localBounds.size.x;
    }

    void Press(string text, float x, float y, float w, float h, Action act, Color? color = null, float size = 4)
    {
        bool can = act != null && !online.busy;
        var b = new Button { at = new Rect(x, y, w, h), act = can ? act : null, color = can ? color ?? Key : Off };
        b.face = Box(text, b.at, b.color, 110);
        buttons.Add(b);
        Say(text, x + w / 2, y + h / 2, size, can ? Cream : Dim, 0, w - 2);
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
            rays[i] = Mark("Ray", new Color(0.9f, 0.3f, 0.2f, 0.7f), 130); dots[i] = Mark("Dot", Cream, 131);
            dots[i].localScale = Vector3.one * 0.014f;
            rays[i].gameObject.SetActive(false); dots[i].gameObject.SetActive(false);
        }
        Box("Back", new Rect(0, 0, W, H), Back, 100);
        Box("Bar", new Rect(0, 0, W, 11), Bar, 101);
        Press("SERVERS", 2, 1.5f, 30, 8, () => Go("servers"), tab is "servers" or "code" ? Lit : Key);
        int asks = online.friends.Count(f => f.bond == Online.Bond.AsksYou);
        Press(asks > 0 ? "FRIENDS (" + asks + ")" : "FRIENDS", 34, 1.5f, 30, 8, () => Go("friends"), tab is "friends" or "name" ? Lit : Key);
        Press("CLOSE", W - 24, 1.5f, 22, 8, () => { Open = false; gameObject.SetActive(false); });
        Say(online.notice, W / 2, H - 4, 3.6f, Good, 0, W - 6);
        if (!online.signedIn)
        {
            Say(online.busy ? "Connecting..." : "You are playing alone.", W / 2, 40, 6, Cream, 0, W - 6);
            Press("TRY AGAIN", W / 2 - 18, 52, 36, 10, () => _ = online.SignIn());
            return;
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
        Press("NEW PUBLIC SERVER", 3, 14, 37, 10, () => _ = online.Create(true), null, 3.4f);
        Press("NEW PRIVATE SERVER", 41.5f, 14, 37, 10, () => _ = online.Create(false), null, 3.4f);
        Press("TYPE A CODE", 80, 14, 37, 10, () => Go("code"), null, 3.4f);
        Say("Public servers", 3, 30, 4.4f, Cream);
        Press("REFRESH", W - 27, 26.5f, 24, 7, () => _ = online.Refresh(), null, 3.4f);
        const int Per = 5;
        Pages(online.servers.Count, Per);
        if (online.servers.Count == 0) Say("No public servers right now. Make one!", W / 2, 52, 4.2f, Dim, 0);
        float y = 36;
        foreach (var s in online.servers.Skip(page * Per).Take(Per))
        {
            Box("Row", new Rect(3, y, W - 6, 7.6f), Row, 101);
            Say(s.name, 5, y + 3.8f, 3.6f, Cream, -1, 48);
            Say(s.code, 66, y + 3.8f, 3.8f, Good, 0, 20);
            Say(s.players + " / " + s.max, 86, y + 3.8f, 3.6f, Dim, 0);
            Press("JOIN", W - 23, y + 0.6f, 19, 6.4f, () => _ = online.Join(s), null, 3.6f);
            y += 8.4f;
        }
    }

    void Inside()
    {
        Say("Server code", 5, 18, 3.8f, Dim);
        Say(online.code, 5, 25.5f, 9, Good, -1, 62);
        Say(online.isPublic ? "Public: anyone can join from the list" : "Private: only with the code, or as a friend", 5, 33, 3.2f, Dim, -1, 72);
        Press("LEAVE SERVER", W - 40, 17, 37, 11, () => _ = online.Leave());
        float y = 37;
        foreach (var p in online.players.Take(Net.MaxPlayers))
        {
            Box("Row", new Rect(3, y, W - 6, 5.6f), Row, 101);
            Say(p.name + (p.me ? "  (you)" : "") + (p.host ? "  - host" : ""), 5, y + 2.8f, 3.2f, Cream, -1, 78);
            if (!p.me && !p.friend) Press("ADD FRIEND", W - 31, y + 0.4f, 27, 4.8f, () => _ = online.AddPlayer(p), null, 3);
            else if (p.friend) Say("friend", W - 17, y + 2.8f, 3, Good, 0);
            y += 6.1f;
        }
    }

    void Friends()
    {
        Say("Your name: " + online.myName, 3, 19, 4, Cream, -1, 74);
        Press("ADD BY NAME", W - 37, 14, 34, 10, () => Go("name"), null, 3.6f);
        const int Per = 6;
        Pages(online.friends.Count, Per);
        if (online.friends.Count == 0) Say(online.friendsReady ? "No friends yet. Give them your name, with the # and numbers." : "Friends could not load. Close the menu and open it again.", W / 2, 50, 4, Dim, 0, W - 8);
        float y = 27;
        foreach (var f in online.friends.Skip(page * Per).Take(Per))
        {
            Box("Row", new Rect(3, y, W - 6, 7.6f), Row, 101);
            Say(f.name, 5, y + 3.8f, 3.5f, Cream, -1, 44);
            float by = y + 0.6f;
            if (f.bond == Online.Bond.AsksYou)
            {
                Say("wants to be friends", 51, y + 3.8f, 2.8f, Good, -1, 24);
                Press("ACCEPT", W - 44, by, 20, 6.4f, () => _ = online.Accept(f), null, 3.2f);
                Press("NO", W - 23, by, 19, 6.4f, () => _ = online.Remove(f), null, 3.2f);
            }
            else if (f.bond == Online.Bond.YouAsked)
            {
                Say("request sent", 51, y + 3.8f, 2.8f, Dim, -1, 24);
                Press("CANCEL", W - 23, by, 19, 6.4f, () => _ = online.Remove(f), null, 3.2f);
            }
            else
            {
                Say(!f.online ? "offline" : f.code != "" ? "in " + f.code : "online", 51, y + 3.8f, 2.8f, f.online ? Good : Dim, -1, 24);
                if (f.online && f.code != "" && f.code != online.code) Press("JOIN", W - 44, by, 20, 6.4f, () => _ = online.JoinCode(f.code), null, 3.2f);
                // asks once more, so a slip of the hand does not lose a friend
                if (unfriend == f.id) Press("SURE?", W - 23, by, 19, 6.4f, () => { unfriend = ""; _ = online.Remove(f); }, Lit, 3.2f);
                else Press("UNFRIEND", W - 23, by, 19, 6.4f, () => { unfriend = f.id; stale = true; }, null, 3.2f);
            }
            y += 8.4f;
        }
    }

    void Keyboard()
    {
        bool forCode = tab == "code";
        Say(forCode ? "Type the server code" : "Type your friend's full name, with the # and numbers", 3, 16, 3.8f, Dim, -1, W - 6);
        Box("Field", new Rect(3, 20, W - 6, 11), Row, 101);
        Say(typed == "" ? "_" : typed + "_", 6, 25.5f, 6.5f, Cream, -1, W - 12);
        string[] lines = forCode ? new[] { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" } : new[] { "1234567890", "QWERTYUIOP", "ASDFGHJKL#", "ZXCVBNM_-." };
        float y = 34;
        foreach (string line in lines)
        {
            float x = (W - line.Length * 11.4f) / 2 + 0.4f;
            foreach (char c in line)
            {
                string key = !forCode && !capital ? char.ToLowerInvariant(c).ToString() : c.ToString();
                // a new name starts with a capital, and small letters follow
                Press(key, x, y, 10.6f, 9.4f, () => { if (typed.Length < (forCode ? 12 : 56)) typed += key; if (char.IsLetter(key[0])) capital = false; stale = true; }, null, 5);
                x += 11.4f;
            }
            y += 10.2f;
        }
        Press("BACK", 3, 76, 22, 9.4f, () => Go(forCode ? "servers" : "friends"));
        if (!forCode) Press(capital ? "abc" : "ABC", 27, 76, 20, 9.4f, () => { capital = !capital; stale = true; });
        Press("DELETE", 49, 76, 26, 9.4f, () => { if (typed != "") typed = typed.Substring(0, typed.Length - 1); if (typed == "") capital = true; stale = true; });
        Press(forCode ? "JOIN SERVER" : "SEND REQUEST", 77, 76, 40, 9.4f, typed == "" ? null : () =>
        {
            string t = typed;
            Go(forCode ? "servers" : "friends");
            _ = forCode ? online.JoinCode(t) : online.AddFriend(t);
        }, Lit);
    }
}
