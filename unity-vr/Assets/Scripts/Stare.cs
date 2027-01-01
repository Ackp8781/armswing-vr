using System.Collections.Generic;
using UnityEngine;

// You have called a mimic by its name. On your headset, and on no other, everybody stops in the middle of what they do and only their heads turn to you, whichever way their bodies stand.
// It ends when the mimic comes, see Mimic.cs. The toys of the park do the same, see Faces.cs.
public class Stare
{
    public const float Shortest = 3, Longest = 8;  // seconds until it comes
    const float GivesUp = Longest + 3, Snap = 0.13f, Loose = 0.3f;

    class Held { public Stance s; public Quaternion head; public float wait, turned, free, tilt; public bool cracked; }
    readonly Dictionary<Ape, Held> held = new Dictionary<Ape, Held>(); readonly System.Random dice = new System.Random(11);
    Vector3 eye; float dt, time;
    public bool On { get; private set; }
    public float Gray { get; private set; }        // 0 to 1: how much of the colour is gone
    public int Turned { get { int n = 0; foreach (var h in held.Values) if (h.turned >= 1) n++; return n; } }

    public void Begin() { if (On) return; On = true; time = 0; held.Clear(); }
    public void End() => On = false;

    public void Step(float dt, Vector3 eye)
    {
        this.dt = dt; this.eye = eye; time += dt; if (On && time > GivesUp) On = false;
        Gray = Mathf.MoveTowards(Gray, On ? 1 : 0, dt * (On ? 6 : 1.6f));
    }

    // Shows somebody as they are, or as they were when it began. Returns what is to be seen.
    public Stance Show(Ape ape, Stance live) { var s = Seen(ape, live, out bool wrung); ape.Show(s); if (wrung) ape.Wring(s.head); return s; }
    // The same for somebody whose body is already where it has to be: only the head.
    public void Turn(Ape ape, Stance live) { var s = Seen(ape, live, out bool wrung); if (wrung) ape.Wring(s.head); }

    Stance Seen(Ape ape, Stance live, out bool wrung)
    {
        wrung = held.TryGetValue(ape, out var h);
        if (!On)
        {
            if (!wrung) return live;
            // and back to what they are really doing
            h.free += dt / Loose; if (h.free >= 1) { held.Remove(ape); wrung = false; return live; }
            return Stance.Mix(h.s, live, G.Smooth(0, 1, h.free));
        }
        // all at once, but not like one machine
        if (!wrung) { held[ape] = h = new Held { s = live, head = live.head, wait = held.Count == 0 ? 0 : 0.14f * (float)dice.NextDouble(), tilt = (0.10f + 0.16f * (float)dice.NextDouble()) * (dice.Next(2) * 2 - 1) }; wrung = true; }
        if ((h.wait -= dt) > 0) return h.s;
        Vector3 from = h.s.neck.p + new Vector3(0, 0.15f, 0), to = eye - from;
        if (!h.cracked) { h.cracked = true; if (from.y > -20) Sounds.Play("neck", from, 1, 0.9f + 0.25f * (float)dice.NextDouble(), 5); if (to.magnitude < 6) Buzz.Both(0.9f, 0.08f); }
        h.turned = Mathf.Min(1, h.turned + dt / Snap);
        if (to.sqrMagnitude > 0.01f) h.s.head = Quaternion.Slerp(h.head, Quaternion.LookRotation(to.normalized, Vector3.up) * G.Turn(G.Back, h.tilt), h.turned * h.turned);
        return h.s;
    }
}
