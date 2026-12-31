using System.Collections.Generic;
using UnityEngine;

// Shows a monkey with a name above it for every other player in the server.
public class Others
{
    class Body { public Ape ape; public TextMesh label; }
    readonly Ape model;
    readonly Dictionary<Peer, Body> bodies = new Dictionary<Peer, Body>();
    readonly List<Peer> gone = new List<Peer>();

    public Others(Ape model) => this.model = model;
    public int Count => bodies.Count;
    public Ape Find(Peer p) => bodies.TryGetValue(p, out var b) ? b.ape : null;

    public void Step(Net net, Vector3 eye)
    {
        gone.Clear();
        foreach (var p in bodies.Keys) if (!net.peers.ContainsValue(p)) gone.Add(p);
        foreach (var p in gone)
        {
            if (Application.isPlaying) Object.Destroy(bodies[p].ape.gameObject); else Object.DestroyImmediate(bodies[p].ape.gameObject);
            bodies.Remove(p);
        }
        foreach (var p in net.peers.Values)
        {
            if (!p.Read(net.Clock, out var s)) continue;
            if (!bodies.TryGetValue(p, out var b)) bodies[p] = b = Make(p);
            b.ape.Show(s);
            Vector3 at = G.U(s.neck.p + new Vector3(0, 0.5f, 0)), away = at - G.U(eye);
            b.label.transform.position = at;
            if (away.sqrMagnitude > 0.01f) b.label.transform.rotation = Quaternion.LookRotation(away);
            b.label.gameObject.SetActive(away.magnitude < 15); // further away, the dark hides who it is
        }
    }

    Body Make(Peer p)
    {
        var ape = Object.Instantiate(model);
        ape.name = "Player " + p.name; ape.gameObject.SetActive(true); ape.remote = true;
        var label = new GameObject("Name").AddComponent<TextMesh>();
        label.transform.SetParent(ape.transform, false);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
        label.richText = false; label.anchor = TextAnchor.MiddleCenter; label.fontSize = 48; label.characterSize = 0.018f;
        label.color = new Color(0.95f, 0.88f, 0.75f); label.text = Online.Short(p.name);
        return new Body { ape = ape, label = label };
    }
}
