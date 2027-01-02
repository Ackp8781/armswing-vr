using UnityEngine;

// Questions about the solid shapes of the playground, in map coordinates.
public static class World
{
    public struct Hit { public Vector3 at, n; public float skin; }

    static SphereCollider probe;
    static readonly Collider[] found = new Collider[32];

    static SphereCollider Probe(float radius)
    {
        if (probe == null)
        {
            var g = new GameObject("Probe") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
            g.transform.position = new Vector3(0, -5000, 0);
            probe = g.AddComponent<SphereCollider>();
            probe.isTrigger = true;
        }
        probe.radius = radius;
        return probe;
    }

    // Deepest overlap of a ball with anything solid. n points out of the surface.
    public static bool Touch(Vector3 at, float radius, out Vector3 n, out float depth)
    {
        n = Vector3.up; depth = 0;
        Vector3 u = G.U(at);
        int count = Physics.OverlapSphereNonAlloc(u, radius, found, 1, QueryTriggerInteraction.Ignore);
        var ball = Probe(radius);
        for (int i = 0; i < count; i++)
        {
            var c = found[i];
            if (Physics.ComputePenetration(ball, u, Quaternion.identity, c, c.transform.position, c.transform.rotation, out var dir, out var d) && d > depth)
            { depth = d; n = G.U(dir); }
        }
        return depth > 0;
    }

    // The same for a ball that may be so deep in the ground that its middle is under it, where nothing would push it out any more. Returns how it has to move.
    public static Vector3 Out(Vector3 at, float radius)
    {
        const float Deep = 0.2f; Vector3 move = Vector3.zero, u = G.U(at);
        // a surface above it, and no underside of anything between them
        if (Physics.Raycast(u + Vector3.up * Deep, Vector3.down, out var h, Deep, 1, QueryTriggerInteraction.Ignore) && !Physics.Raycast(u, Vector3.up, h.point.y - u.y, 1, QueryTriggerInteraction.Ignore)) move.y = h.point.y - u.y + radius;
        if (Touch(at + move, radius, out var n, out float depth)) move += n * depth;
        return move;
    }

    // Moves a ball from one point to another. Returns false when the way is clear, or else
    // where its centre stops (at) and which way the surface faces (n).
    public static bool Sweep(Vector3 from, Vector3 to, float radius, out Hit hit)
    {
        hit = default;
        Vector3 way = G.U(to) - G.U(from);
        float length = way.magnitude;
        if (Touch(from, radius, out var n, out var depth) && depth > 0.0005f)
        {
            hit.at = from; hit.n = n;
            return true;
        }
        if (length < 1e-6f || !Physics.SphereCast(G.U(from), radius, way / length, out var h, length, 1, QueryTriggerInteraction.Ignore)) return false;
        hit.at = from + (to - from) * (Mathf.Max(0, h.distance - 0.001f) / length);
        hit.n = G.U(h.normal);
        return true;
    }

    static readonly string[] Kinds = { "soft", "wood", "metal", "stone", "grass" };
    static Playground map;

    // What a place on a surface is made of: the name of the sound it makes. at is on the surface or a hand's width in front of it, n points out of it.
    public static string Surface(Vector3 at, Vector3 n)
    {
        if (map == null) map = Object.FindAnyObjectByType<Playground>();
        if (!Physics.Raycast(G.U(at + n * 0.05f), G.U(-n), out var h, 0.25f, 1, QueryTriggerInteraction.Ignore)) return "grass";
        if (map != null && h.collider == map.solid) return h.triangleIndex >= 0 && h.triangleIndex < map.kinds.Length ? Kinds[map.kinds[h.triangleIndex]] : "soft";
        if (h.collider.name == "Tunnel") return h.point.y < 0.05f ? "splash" : "stone"; // the bottom of the water, see Tunnels.cs
        if (h.collider.name.StartsWith("Cube ")) return h.collider.name.Substring(5); // a piece of the map that can be turned, see Escape.cs
        return h.collider.name is "Fence wall" or "Bell post" ? "wood" : h.collider is MeshCollider ? "grass" : "soft";
    }
    // Which of the kinds a piece of the map is, by the name of its picture.
    public static byte Kind(string look) => (byte)(look switch { "wood" or "gate" => 1, "paint" or "glow" => 2, "stone" => 3, "ground" or "hill" or "sand" or "grass" => 4, _ => 0 });

    // Is a ball clear of the ground and of everything solid?
    public static bool Clear(Vector3 at, float radius) => at.y >= radius && !Physics.CheckSphere(G.U(at), radius, 1, QueryTriggerInteraction.Ignore);

    // Height of the ground or whatever is under a point.
    public static float FloorUnder(Vector3 p) =>
        p.y > 0 && Physics.Raycast(G.U(p), Vector3.down, out var h, p.y, 1, QueryTriggerInteraction.Ignore) ? p.y - h.distance : 0;
}
