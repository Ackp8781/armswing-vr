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

    // Is a ball clear of the ground and of everything solid?
    public static bool Clear(Vector3 at, float radius) => at.y >= radius && !Physics.CheckSphere(G.U(at), radius, 1, QueryTriggerInteraction.Ignore);

    // Height of the ground or whatever is under a point.
    public static float FloorUnder(Vector3 p) =>
        p.y > 0 && Physics.Raycast(G.U(p), Vector3.down, out var h, p.y, 1, QueryTriggerInteraction.Ignore) ? p.y - h.distance : 0;
}
