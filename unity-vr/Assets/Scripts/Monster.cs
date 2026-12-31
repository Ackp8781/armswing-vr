using UnityEngine;

// The thing under the dying lamp. It never leaves its place. It breathes, its jaw dangles and its head jerks after you.
// It only turns round while its lamp is out, so each time the light comes back it faces you. Come close and it bends down to you.
// Nothing is sent to other players: everybody sees it look at them.
public class Monster : MonoBehaviour
{
    public Transform hips, spine, chest, neck, head, jaw;
    public Transform[] upper, fore, hand, fingers; // left, right
    public Renderer skin;
    public Transform[] halos;                      // the shine of its eyes, only seen from far away
    public Vector3 lamp;                           // the lamp above it, in map coordinates
    public float yaw;                              // which way the body faces; 0 is +z on the map

    static readonly int Over = Shader.PropertyToID("_Over");
    MaterialPropertyBlock block;
    Vector3 jawRest, chestRest;
    Vector2 aim, look;                             // left-right and down, in radians
    float near, nextLook, tilt, swing, swingSpeed;
    bool begun;

    // A slow random value from -1 to 1. Every line has its own rhythm.
    static float Drift(float t, float line) => Mathf.Clamp(Mathf.PerlinNoise(t, line * 7.31f) * 2 - 1, -1, 1);

    // light: how bright its lamp is now, 0 to 1.
    public void Step(float dt, float t, Vector3 player, float light)
    {
        if (!begun) { begun = true; block = new MaterialPropertyBlock(); jawRest = jaw.localPosition; chestRest = chest.localPosition; }
        Vector3 to = player - G.U(head.position);
        float flat = new Vector2(to.x, to.z).magnitude, way = Mathf.Atan2(to.x, to.z);
        if (light < 0.05f) yaw = G.LerpAngle(yaw, way, Mathf.Min(1, dt * 9));
        G.Place(transform, G.U(transform.position), G.Turn(G.Up, yaw));
        Vector3 feet = player - G.U(transform.position);
        float away = new Vector2(feet.x, feet.z).magnitude;
        near = Mathf.MoveTowards(near, G.Smooth(5.5f, 2.6f, away), dt * 0.7f);
        foreach (var h in halos) h.localScale = new Vector3(1, 1, 0) * (0.03f + 0.17f * G.Smooth(5, 16, away)) + Vector3.forward;

        // the head stays still, then jumps to where you are now
        var want = new Vector2(Mathf.Clamp(G.Wrap(way - yaw), -1.25f, 1.25f), Mathf.Clamp(Mathf.Atan2(-to.y, Mathf.Max(flat, 0.3f)), -0.6f, 0.95f));
        if (t > nextLook || t < nextLook - 5 || Vector2.Distance(want, aim) > 0.14f)
        {
            aim = want; nextLook = t + 1.4f + Drift(t, 1);
            tilt = Drift(t * 0.9f, 2) * 0.75f; tilt = Mathf.Abs(tilt) > 0.25f ? tilt : 0;
        }
        Vector2 before = look;
        look = Vector2.Lerp(look, aim, 1 - Mathf.Exp(-dt * 14));

        // breathing, and bending down to somebody who is close
        float breath = Mathf.Sin(t * 1.25f), lean = near * 1.05f, shake = near * Mathf.Sin(t * 23) * 0.010f;
        var body = G.Turn(G.Up, yaw);
        hips.localRotation = G.U(G.Turn(G.Back, Drift(t * 0.2f, 3) * 0.03f));
        spine.localRotation = G.U(G.Turn(G.Right, lean * 0.45f - breath * 0.012f));
        chest.localRotation = G.U(G.Turn(G.Right, lean * 0.55f + breath * 0.028f) * G.Turn(G.Up, look.x * 0.22f));
        chest.localPosition = chestRest + new Vector3(0, breath * 0.008f, 0);
        var face = body * G.Turn(G.Up, look.x) * G.Turn(G.Right, look.y + shake) * G.Turn(G.Back, G.Smooth(0, 1, Mathf.Abs(tilt)) * Mathf.Sign(tilt) + shake);
        neck.rotation = G.U(Quaternion.Slerp(G.U(chest.rotation), face, 0.45f));
        head.rotation = G.U(face);

        // the jaw hangs straight down on its strings of skin and swings after every jerk
        swingSpeed += (-swing * 60 - swingSpeed * 3.2f) * Mathf.Min(dt, 0.03f) - (look.x - before.x) * 3.5f;
        swing = Mathf.Clamp(swing + swingSpeed * Mathf.Min(dt, 0.03f), -0.35f, 0.35f);
        jaw.rotation = G.U(body * G.Turn(G.Up, look.x) * G.Turn(G.Right, look.y * 0.35f - 0.05f - 0.04f * breath + shake) * G.Turn(G.Back, swing + tilt * 0.35f));
        jaw.localPosition = jawRest + new Vector3(0, Mathf.Lerp(0.085f + 0.05f * Mathf.Sin(t * 0.83f), -0.03f + shake, near), 0);

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1, sway = Drift(t * 0.33f, 5 + i), twitch = Mathf.Pow(Mathf.Abs(Drift(t * 1.9f, 8 + i)), 4) * 2.2f;
            upper[i].localRotation = G.U(G.Turn(G.Right, -near * 1.45f - 0.05f * sway) * G.Turn(G.Back, side * (0.03f + 0.02f * breath + near * 0.34f)));
            fore[i].localRotation = G.U(G.Turn(G.Right, -near * 0.66f - 0.10f - 0.06f * sway - 0.12f * twitch) * G.Turn(G.Back, -side * near * 0.42f));
            hand[i].localRotation = G.U(G.Turn(G.Right, near * 0.85f + 0.08f + 0.10f * sway) * G.Turn(G.Back, side * near * 0.12f));
            fingers[i].localRotation = G.U(G.Turn(G.Right, -0.10f - 0.5f * twitch - near * (0.12f + 0.10f * Mathf.Sin(t * 2.1f + i))));
        }
        Vector3 u = G.U(lamp);
        block.SetVector(Over, new Vector4(u.x, u.y, u.z, light));
        skin.SetPropertyBlock(block);
    }
}
