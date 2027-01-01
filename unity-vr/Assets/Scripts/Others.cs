using System.Collections.Generic;
using UnityEngine;

// Shows a monkey with a name above it for every other player in the server.
public class Others
{
    class Body { public Ape ape; public TextMesh label, title; public byte rank; public float hidden; public bool away; public readonly float[] high = new float[2], fall = new float[2]; }
    readonly Ape model;
    readonly Dictionary<Peer, Body> bodies = new Dictionary<Peer, Body>();
    readonly List<Peer> gone = new List<Peer>();

    public Others(Ape model) => this.model = model;
    public int Count => bodies.Count;
    public IEnumerable<Ape> Bodies { get { foreach (var b in bodies.Values) yield return b.ape; } }
    public Ape Find(Peer p) => bodies.TryGetValue(p, out var b) ? b.ape : null;

    // A body that broke open is not to be seen until its owner has a new one.
    public void Hide(Peer p, float seconds) { if (bodies.TryGetValue(p, out var b)) { b.hidden = seconds; b.ape.gameObject.SetActive(false); } }
    public bool Hidden(Peer p) => bodies.TryGetValue(p, out var b) && (b.hidden > 0 || b.away);
    // A mimic that flies at you, see Mimic.cs: this body is shown there and not where its player is. Only your headset does that.
    public Ape wraith; public Stance wraithAt;
    public bool allNames;                // the owner can see every name, however far away and through everything

    static readonly Color Quiet = new Color(0.95f, 0.88f, 0.75f), Speaking = new Color(0.74f, 0.95f, 0.36f);

    // talk: the name of a player lights up while they speak
    // stare: on this headset they stand still and look at you, see Stare.cs
    public void Step(Net net, Vector3 eye, Talk talk = null, Stare stare = null)
    {
        gone.Clear();
        foreach (var p in bodies.Keys) if (!net.peers.ContainsValue(p)) gone.Add(p);
        foreach (var p in gone)
        {
            Sounds.Play("leave", G.U(bodies[p].ape.body.position), 0.7f, 0.8f, 6); Buzz.Both(0.15f, 0.05f);
            if (Application.isPlaying) Object.Destroy(bodies[p].ape.gameObject); else Object.DestroyImmediate(bodies[p].ape.gameObject);
            bodies.Remove(p);
        }
        foreach (var (number, p) in net.peers)
        {
            if (!p.Read(net.Clock, out var s)) continue;
            if (!bodies.TryGetValue(p, out var b)) { bodies[p] = b = Make(p); Sounds.Play("join", s.neck.p, 0.5f, 0.6f, 6); Buzz.Both(0.25f, 0.1f); }
            if (wraith != null && wraith == b.ape) s = wraithAt;
            if (b.hidden > 0) { if ((b.hidden -= Time.deltaTime) > 0) continue; b.ape.gameObject.SetActive(true); Sounds.Play("join", s.neck.p, 0.5f, 0.6f, 6); }
            // somebody who is invisible is far below the ground, see Owner.cs
            if (b.away != s.neck.p.y < -20) { b.away = !b.away; b.ape.gameObject.SetActive(!b.away); }
            if (b.away) continue;
            if (stare != null) s = stare.Show(b.ape, s); else b.ape.Show(s);
            Taps(b, s, eye);
            Vector3 at = G.U(s.neck.p + new Vector3(0, 0.5f, 0)), away = at - G.U(eye);
            b.label.transform.position = at;
            if (away.sqrMagnitude > 0.01f) b.label.transform.rotation = Quaternion.LookRotation(away);
            b.label.color = talk != null && talk.Speaks(p.playerId) ? Speaking : Quiet;
            b.label.transform.localScale = Vector3.one * (allNames ? Mathf.Max(1, away.magnitude / 6) : 1);
            Title(b, net.RankOf(number), s.neck.p);
            b.label.gameObject.SetActive(allNames || away.magnitude < 15); // further away, the dark hides who it is
        }
    }

    // The owner of the game and everybody with another rank (Ranks.cs) have a title above the name. It hangs on the name, so it is seen whenever that is.
    static void Title(Body b, byte rank, Vector3 at)
    {
        if (b.rank == rank) return; bool more = rank > b.rank; b.rank = rank;
        if (b.title == null) { b.title = Label(b.ape, ""); b.title.name = "Title"; b.title.transform.SetParent(b.label.transform, false); b.title.transform.localPosition = new Vector3(0, 0.125f, 0); b.title.fontStyle = FontStyle.Bold; }
        b.title.text = Ranks.Title(rank); b.title.color = Ranks.Paint(rank); b.title.gameObject.SetActive(rank > 0);
        if (more) { Sounds.Play("bell", at, 0.6f, 0.5f, 6); Buzz.Both(0.3f, 0.2f); }
    }

    // A hand that comes down fast and stops on something makes the same sound as yours does.
    static void Taps(Body b, Stance s, Vector3 eye)
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = i == 0 ? s.left.p : s.right.p;
            if (b.ape.gone[i]) { b.high[i] = p.y; b.fall[i] = 0; continue; } // no arm, no sound
            float now = Mathf.Lerp(b.fall[i], (b.high[i] - p.y) / dt, 0.5f);
            if (b.fall[i] > 0.5f && now <= 0.5f && Vector3.Distance(p, eye) < 25 && (p.y < 0.12f || World.Touch(p, 0.1f, out _, out _))) Sounds.Play(World.Surface(p, Vector3.up), p, 0.6f, 1, 1);
            b.high[i] = p.y; b.fall[i] = now;
        }
    }

    Body Make(Peer p)
    {
        var ape = Object.Instantiate(model);
        ape.name = "Player " + p.name; ape.gameObject.SetActive(true); ape.remote = true;
        return new Body { ape = ape, label = Label(ape, p.name) };
    }

    public static TextMesh Label(Ape ape, string name)
    {
        var label = new GameObject("Name").AddComponent<TextMesh>();
        label.transform.SetParent(ape.transform, false);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
        label.richText = false; label.anchor = TextAnchor.MiddleCenter; label.fontSize = 48; label.characterSize = 0.018f;
        label.color = Quiet; label.text = Online.Short(name);
        return label;
    }
}
