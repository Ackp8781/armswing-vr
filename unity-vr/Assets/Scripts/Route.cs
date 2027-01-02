using System.Collections.Generic;
using UnityEngine;

// Finds the way of the hunter to somebody, over everything solid: along the ground, up walls and poles, across roofs, and down through the air where there is nothing to hold on to.
// The air of the playground is cut into cubes of half a metre, and those close to something solid are cheap. It looks at a few of them in each frame, so that no frame gets long.
// All places are in map coordinates.
public class Route
{
    const float Cell = 0.5f, Low = 0.35f, Body = 0.27f, Holds = 0.8f; const int Wide = 236, High = 24, Most = 9000; // Low: how high the middle of the lowest cubes is. Body: what has to fit through. Holds: how near something solid has to be
    const byte Unknown = 0, Blocked = 1, Open = 2, Near = 3;
    readonly byte[] kind = new byte[Wide * High * Wide]; readonly int[] seen = new int[Wide * High * Wide], came = new int[Wide * High * Wide]; readonly float[] cost = new float[Wide * High * Wide];
    readonly List<(float much, int cell)> heap = new List<(float, int)>();
    int round, goal, looked, best, checks; float bestFar; Vector3 end;

    public readonly List<Vector3> way = new List<Vector3>();
    public bool Seeks { get; private set; }
    public bool Whole { get; private set; }        // the way leads all the way there
    public int Looked => looked;                   // for the checks
    int next;

    // The playground has changed.
    public void Forget() { System.Array.Clear(kind, 0, kind.Length); way.Clear(); Seeks = false; }

    Vector3 home; // where the middle of all the cubes is: the playground, or somewhere in the tunnels
    Vector3 Middle(int c) => home + new Vector3((c % Wide + 0.5f - Wide / 2) * Cell, c / (Wide * Wide) * Cell + Low, (c / Wide % Wide + 0.5f - Wide / 2) * Cell);
    static int At(int x, int y, int z) => x < 0 || z < 0 || y < 0 || x >= Wide || z >= Wide || y >= High ? -1 : y * Wide * Wide + z * Wide + x;
    int At(Vector3 p) { p -= home; return At(Mathf.FloorToInt(p.x / Cell) + Wide / 2, Mathf.RoundToInt((p.y - Low) / Cell), Mathf.FloorToInt(p.z / Cell) + Wide / 2); }

    byte Kind(int c)
    {
        if (kind[c] != Unknown) return kind[c];
        if (Tunnels.In(home)) { Vector3 m = Middle(c); if (!Tunnels.There(m)) return Blocked; if (!Tunnels.Inside(m, 0.1f)) return kind[c] = Blocked; } // there is nothing between the tunnels
        checks++; Vector3 p = G.U(Middle(c)); if (Physics.CheckSphere(p, Body, 1, QueryTriggerInteraction.Ignore)) return kind[c] = Blocked;
        checks++; return kind[c] = Physics.CheckSphere(p, Holds, 1, QueryTriggerInteraction.Ignore) ? Near : Open;
    }

    // The free cube nearest to a place, with nothing between them.
    int Free(Vector3 p)
    {
        int c = At(p), found = -1; float near = 1e9f; if (c < 0) c = At(home + new Vector3(Mathf.Clamp(p.x - home.x, -58, 58), Mathf.Clamp(p.y, Low, 11), Mathf.Clamp(p.z - home.z, -58, 58)));
        for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++)
        {
            int k = At(c % Wide + x, c / (Wide * Wide) + y, c / Wide % Wide + z); if (k < 0 || Kind(k) == Blocked) continue;
            float far = Vector3.Distance(Middle(k), p); if (far < near && !Between(p, Middle(k))) { near = far; found = k; }
        }
        return found;
    }
    static bool Between(Vector3 a, Vector3 b) => Physics.Linecast(G.U(a), G.U(b), 1, QueryTriggerInteraction.Ignore);

    // Begins to look. The old way stays until the new one is there.
    public void Seek(Vector3 from, Vector3 to)
    {
        // in the tunnels the cubes go along with it
        bool below = Tunnels.In(from); if (below != Tunnels.In(home) || below && Mathf.Max(Mathf.Abs(from.x - home.x), Mathf.Abs(from.z - home.z)) > 24) { home = below ? Tunnels.Centre(Tunnels.At(from)) : Vector3.zero; Forget(); }
        int a = Free(from), b = Free(to); Seeks = false; if (a < 0 || b < 0) return;
        round++; heap.Clear(); goal = b; end = to; looked = 0; best = a; bestFar = 1e9f; Seeks = true; seen[a] = round; cost[a] = 0; came[a] = -1; Push(Far(a), a);
    }
    float Far(int c) => Vector3.Distance(Middle(c), Middle(goal)) * 1.25f;

    // most: how many questions it may ask about the playground now.
    public void Step(int most)
    {
        checks = 0;
        while (Seeks && checks < most)
        {
            if (heap.Count == 0 || looked > Most) { Done(best); return; }
            var (much, c) = Pop(); float far = Far(c); if (much > cost[c] + far + 0.001f) continue;
            looked++; checks++; if (far < bestFar) { bestFar = far; best = c; }
            if (c == goal) { Done(c); return; }
            int cx = c % Wide, cy = c / (Wide * Wide), cz = c / Wide % Wide; byte mine = Kind(c); Vector3 here = Middle(c);
            for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++)
            {
                int steps = x * x + y * y + z * z; if (steps == 0) continue;
                int k = At(cx + x, cy + y, cz + z); if (k < 0) continue; byte what = Kind(k); if (what == Blocked) continue;
                // through the air it can only fall, and it rather climbs down; and the ground is better than a wall
                bool holds = what == Near && mine == Near; if (!holds && y >= 0 && mine != Near) continue; // it may step off an edge
                float long_ = (steps == 1 ? 1 : steps == 2 ? 1.4142f : 1.7321f) * Cell, g = cost[c] + long_ * (holds ? y > 0 ? 1.25f : 1 : y < 0 ? 2.2f : 4);
                if (seen[k] == round && cost[k] <= g + 0.0001f) continue;
                if (steps > 1) { checks++; if (Between(here, Middle(k))) continue; }
                seen[k] = round; cost[k] = g; came[k] = c; Push(g + Far(k), k);
            }
        }
    }

    void Done(int c)
    {
        Seeks = false; Whole = c == goal; way.Clear(); for (int k = c; k >= 0; k = came[k]) way.Add(Middle(k));
        way.Reverse(); if (Whole) way.Add(end); next = 0;
    }

    // Which place to go to now from here: the furthest on the way that can be reached in a straight line.
    public bool Next(Vector3 at, out Vector3 to)
    {
        to = at; if (way.Count == 0) return false;
        float near = Vector3.Distance(way[next], at); for (int k = next + 1; k < Mathf.Min(next + 6, way.Count); k++) { float d = Vector3.Distance(way[k], at); if (d <= near) { near = d; next = k; } }
        if (near < 0.3f && next < way.Count - 1) next++;
        foreach (int ahead in Jumps) { int k = next + ahead; if (k < way.Count && Straight(at, way[k])) { to = way[k]; return true; } }
        to = way[next]; return true;
    }
    static readonly int[] Jumps = { 9, 5, 3, 1 };

    // Nothing in the way, and something to hold on to all along it.
    public static bool Straight(Vector3 a, Vector3 b)
    {
        if (World.Sweep(a, b, 0.22f, out _)) return false;
        float far = Vector3.Distance(a, b); int n = Mathf.CeilToInt(far / 0.6f);
        for (int i = 1; i < n; i++) if (!Physics.CheckSphere(G.U(Vector3.Lerp(a, b, (float)i / n)), Holds, 1, QueryTriggerInteraction.Ignore)) return false;
        return true;
    }

    void Push(float much, int cell)
    {
        heap.Add((much, cell)); int i = heap.Count - 1;
        while (i > 0) { int up = (i - 1) / 2; if (heap[up].much <= heap[i].much) break; (heap[up], heap[i]) = (heap[i], heap[up]); i = up; }
    }
    (float much, int cell) Pop()
    {
        var top = heap[0]; int last = heap.Count - 1; heap[0] = heap[last]; heap.RemoveAt(last);
        for (int i = 0; ;)
        {
            int a = i * 2 + 1, b = a + 1, least = i; if (a < last && heap[a].much < heap[least].much) least = a; if (b < last && heap[b].much < heap[least].much) least = b;
            if (least == i) return top; (heap[least], heap[i]) = (heap[i], heap[least]); i = least;
        }
    }

    // ---------------------------------------------------------------- what it holds on to

    const float Thin = 0.95f; static readonly Vector3[] Round = Rays();
    static Vector3[] Rays() { var all = new List<Vector3>(); for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++) { int n = x * x + y * y + z * z; if (n == 1 || n == 3) all.Add(new Vector3(x, y, z).normalized); } return all.ToArray(); }

    // The surface at a place in the air near it. going: which way it moves; what lies across that way counts less, so it leaves the ground when it goes up a wall. False when there is nothing.
    public static bool Feel(Vector3 mid, Vector3 going, Vector3 up, out Vector3 at, out Vector3 n)
    {
        Vector3 from = G.U(mid), sum = Vector3.zero, nearest = mid; float near = 1e9f;
        foreach (var d in Round)
        {
            if (!Physics.Raycast(from, d, out var h, 1.05f, 1, QueryTriggerInteraction.Ignore)) continue;
            Vector3 w = G.U(h.normal); float much = 1.1f - h.distance; much *= much * (w.y > 0.6f ? 2.2f : 1) * (1 - 0.92f * Mathf.Abs(Vector3.Dot(w, going)));
            sum += w * much; if (h.distance < near) { near = h.distance; nearest = G.U(h.point); }
        }
        at = nearest; n = up; if (near > 1e8f)
        {
            // thin things, like a pole, are between the rays
            if (!World.Touch(mid, Thin, out var off, out float depth)) return false;
            n = off; at = mid - off * (Thin - depth); return true;
        }
        if (sum.sqrMagnitude < 1e-6f) return true;
        n = sum.normalized; if (Physics.Raycast(from, G.U(-n), out var hit, 1.3f, 1, QueryTriggerInteraction.Ignore)) at = G.U(hit.point);
        return true;
    }
}
