using System;
using UnityEngine;

// What time it is in the playground. One round of day and night takes 12 minutes and follows the world's clock,
// so everybody in a server has the same time without sending anything.
// Seconds into the round: 0 is midnight, 190 to 245 it gets light, 475 to 530 it gets dark.
public static class Sun
{
    public const float Round = 720, Rises = 205, Sets = 520;
    public const float LampsOff = 225, LampsStart = 500;
    public static float? Fixed;                            // for the checks and pictures

    // Everything that slowly changes. Colours are linear light.
    public struct Look { public Vector3 sky, low, high, glow, fog; } // light from the sky; the sky at the horizon and above you; the shine round the sun; fog: how thick, how much lies on the ground, how flat it lies
    static readonly (float at, Look look)[] Looks =
    {
        (0, Of(.085f, .140f, .235f, .0110f, .0165f, .0220f, 0, 0, 0, 0, 0, 0, .034f, 1.45f, .32f)),
        (180, Of(.085f, .140f, .235f, .0130f, .0190f, .0250f, 0, 0, 0, 0, 0, 0, .038f, 1.45f, .30f)),
        (215, Of(.16f, .17f, .22f, .075f, .060f, .065f, .025f, .032f, .048f, .10f, .045f, .025f, .045f, 1.05f, .35f)),
        (250, Of(.30f, .30f, .30f, .20f, .19f, .165f, .10f, .115f, .125f, .14f, .10f, .06f, .038f, .95f, .40f)),
        (360, Of(.40f, .41f, .40f, .26f, .27f, .255f, .15f, .175f, .19f, .12f, .11f, .085f, .024f, .70f, .70f)),
        (470, Of(.32f, .28f, .26f, .21f, .165f, .125f, .10f, .10f, .11f, .18f, .09f, .04f, .028f, .75f, .60f)),
        (510, Of(.17f, .12f, .15f, .12f, .045f, .028f, .028f, .022f, .040f, .20f, .05f, .015f, .034f, .90f, .45f)),
        (550, Of(.085f, .140f, .235f, .0130f, .0165f, .0220f, 0, 0, 0, 0, 0, 0, .036f, 1.40f, .35f)),
        (Round, Of(.085f, .140f, .235f, .0110f, .0165f, .0220f, 0, 0, 0, 0, 0, 0, .034f, 1.45f, .32f)),
    };
    static Look Of(float a, float b, float c, float d, float e, float f, float g, float h, float i, float j, float k, float l, float m, float n, float o) =>
        new Look { sky = new Vector3(a, b, c), low = new Vector3(d, e, f), high = new Vector3(g, h, i), glow = new Vector3(j, k, l), fog = new Vector3(m, n, o) };

    public static float Now => Fixed ?? (Application.isPlaying ? (float)(DateTime.UtcNow.Ticks / 1e7 % Round) : 0);

    // 0 at night, 1 by day.
    public static float Day(float s) => G.Smooth(190, 245, s) * (1 - G.Smooth(475, 530, s));

    // The street lamps burn from dusk to dawn. They start with a stutter.
    public static float Lamps(float s)
    {
        if (s >= LampsOff + 1 && s < LampsStart) return 0;
        if (s < LampsOff) return 1;
        if (s < LampsOff + 1) return LampsOff + 1 - s;
        float a = s - LampsStart;
        return a < 0.3f ? a * 2 : a < 0.8f ? Mathf.Lerp(0.6f, 0.15f, (a - 0.3f) * 2) : Mathf.Lerp(0.15f, 1, (a - 0.8f) / 0.8f);
    }

    // The sun has its place between rising (0) and setting (1). It rises on the moon's side and sets where the sky burns at night. In Unity's space.
    public static float Path(float s) => (s - Rises) / (Sets - Rises);
    public static readonly Vector3 Moon = new Vector3(0.42f, 0.50f, 0.76f).normalized;
    public static Vector3 Way(float u)
    {
        float high = 42 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)) * Mathf.Deg2Rad;
        var flat = Quaternion.Euler(0, 180 * Mathf.Clamp01(u), 0) * new Vector3(Moon.x, 0, Moon.z).normalized;
        return flat * Mathf.Cos(high) + Vector3.up * Mathf.Sin(high);
    }
    // Shadows were worked out for these places of the sun (LightBake.cs); in between, one fades into the next.
    public static readonly float[] Baked = { 0.12f, 0.31f, 0.5f, 0.69f, 0.88f };

    public static float MoonOn(float s) => s < 360 ? 1 - G.Smooth(194, 211, s) : G.Smooth(527, 560, s);
    public static Vector3 Shine(float u)
    {
        float up = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u));
        return Vector3.Lerp(new Vector3(1, 0.42f, 0.16f), new Vector3(0.95f, 0.87f, 0.70f), up * 1.3f) * (0.95f * G.Smooth(0.03f, 0.17f, u) * (1 - G.Smooth(0.83f, 0.97f, u)));
    }

    public static Look At(float s)
    {
        for (int i = 1; i < Looks.Length; i++)
        {
            if (s > Looks[i].at) continue;
            float k = G.Smooth(0, 1, Mathf.InverseLerp(Looks[i - 1].at, Looks[i].at, s)); var a = Looks[i - 1].look; var b = Looks[i].look;
            return new Look { sky = Vector3.Lerp(a.sky, b.sky, k), low = Vector3.Lerp(a.low, b.low, k), high = Vector3.Lerp(a.high, b.high, k), glow = Vector3.Lerp(a.glow, b.glow, k), fog = Vector3.Lerp(a.fog, b.fog, k) };
        }
        return Looks[0].look;
    }
}
