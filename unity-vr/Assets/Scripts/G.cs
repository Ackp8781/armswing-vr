using UnityEngine;

// The game logic uses the coordinates of the map: x right, y up, -z forward, right-handed.
// Unity is left-handed with +z forward. These helpers convert, and nothing else has to.
public static class G
{
    public static Vector3 U(Vector3 v) => new Vector3(v.x, v.y, -v.z);
    public static Quaternion U(Quaternion q) => new Quaternion(-q.x, -q.y, q.z, q.w);
    public static Quaternion Turn(Vector3 axis, float radians) => Quaternion.AngleAxis(radians * Mathf.Rad2Deg, axis);
    public static readonly Vector3 Right = new Vector3(1, 0, 0), Up = new Vector3(0, 1, 0), Back = new Vector3(0, 0, 1), Forward = new Vector3(0, 0, -1);

    public static float LerpAngle(float a, float b, float k) => a + Wrap(b - a) * k;
    public static float Wrap(float a) => Mathf.Repeat(a + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
    public static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
    // Which way somebody faces who looks like this, also when they look straight up or down.
    public static float Heading(Quaternion view)
    {
        Vector3 look = view * Forward;
        if (new Vector2(look.x, look.z).magnitude < 0.2f) look = view * Up * (look.y < 0 ? 1 : -1);
        return Mathf.Atan2(-look.x, -look.z);
    }
    public static void Place(Transform t, Vector3 p, Quaternion q) => t.SetPositionAndRotation(U(p), U(q));
}

// A place and a direction, in map coordinates.
public struct Pose3
{
    public Vector3 p; public Quaternion q;
    public Pose3(Vector3 p, Quaternion q) { this.p = p; this.q = q; }
    public Vector3 Apply(Vector3 v) => p + q * v;
    public Vector3 Undo(Vector3 v) => Quaternion.Inverse(q) * (v - p);
}
