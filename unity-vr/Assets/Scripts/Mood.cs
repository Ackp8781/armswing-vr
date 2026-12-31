using System;
using UnityEngine;

// The light that changes: lamps that lose power together, coloured glows by the worst toys, and your weak head torch.
// Nothing flashes more than three times a second.
public class Mood : MonoBehaviour
{
    [Serializable] public struct Glow { public Vector3 at; public Color color; public float reach; } // in map coordinates
    public Glow[] glows;
    [NonSerialized] public Glow guest; [NonSerialized] public float guestPower; // one more glow that comes and goes, see Burst.cs
    public Texture2D moonMap, groundMap, clouds;   // where the moon and the lamps shine, see Night.hlsl

    // Lamp power over one round of 38 seconds: time, power.
    static readonly Vector2[] Power = { new(0, 1), new(31, 1), new(31.3f, 0.4f), new(31.8f, 0.9f), new(32.3f, 0.2f), new(32.8f, 0.6f), new(33.2f, 0.02f), new(36, 0.02f), new(36.4f, 0.5f), new(36.9f, 0.2f), new(37.6f, 1), new(38, 1) };
    static readonly int PowerId = Shader.PropertyToID("_LampPower"), PosId = Shader.PropertyToID("_GlowPos"), ColorId = Shader.PropertyToID("_GlowColor"),
        TorchPosId = Shader.PropertyToID("_TorchPos"), TorchDirId = Shader.PropertyToID("_TorchDir"), TorchColorId = Shader.PropertyToID("_TorchColor");
    static readonly int NightId = Shader.PropertyToID("_Night"), FlashId = Shader.PropertyToID("_Flash"), TimeId = Shader.PropertyToID("_SkyTime");
    readonly Vector4[] places = new Vector4[3], colors = new Vector4[3];
    readonly float[] near = new float[3];

    public static float LampPower(float t)
    {
        t = Mathf.Repeat(t, 38);
        for (int i = 1; i < Power.Length; i++)
            if (t <= Power[i].x) return Mathf.Lerp(Power[i - 1].y, Power[i].y, Mathf.InverseLerp(Power[i - 1].x, Power[i].x, t));
        return 1;
    }

    static readonly Vector4[] Nowhere = { new(0, -100, 0, 1), new(0, -100, 0, 1), new(0, -100, 0, 1) }, Nothing = new Vector4[3];

    // For the loading screen: one lamp and your torch, which fail together. No coloured glows.
    // torch: how strong the torch is, 1 is as strong as in the playground.
    public static void OnlyLamp(float power, Vector3 head, Vector3 look, float torch = 1)
    {
        Shader.SetGlobalFloat(PowerId, power); Shader.SetGlobalFloat(NightId, 0); Shader.SetGlobalFloat(FlashId, 0);
        Shader.SetGlobalVectorArray(PosId, Nowhere);
        Shader.SetGlobalVectorArray(ColorId, Nothing);
        Torch(head, look, new Vector3(1f, 0.90f, 0.72f) * (power * torch));
    }

    // Silent lightning far away, behind the clouds: two soft pulses every 47 seconds.
    public static float Lightning(float t)
    {
        t = Mathf.Repeat(t, 47) - 21;
        float Pulse(float s) => s < 0 ? 0 : Mathf.Min(1, s / 0.08f) * Mathf.Exp(-Mathf.Max(0, s - 0.08f) * 5);
        return Mathf.Max(0.6f * Pulse(t), Pulse(t - 0.55f));
    }

    static void Torch(Vector3 head, Vector3 look, Vector3 color)
    {
        Shader.SetGlobalVector(TorchPosId, G.U(head));
        Shader.SetGlobalVector(TorchDirId, G.U((look + new Vector3(0, -0.12f, 0)).normalized));
        Shader.SetGlobalVector(TorchColorId, color * 0.62f);
    }

    public void Step(float t, Vector3 head, Vector3 look)
    {
        float power = LampPower(t);
        Shader.SetGlobalFloat(PowerId, power);
        Shader.SetGlobalFloat(NightId, 1); Shader.SetGlobalFloat(FlashId, Lightning(t)); Shader.SetGlobalFloat(TimeId, t);
        Shader.SetGlobalTexture("_MoonMap", moonMap); Shader.SetGlobalTexture("_GroundMap", groundMap); Shader.SetGlobalTexture("_Clouds", clouds);
        // the three nearest glows; they fade in with distance, so a change is never seen
        for (int k = 0; k < 3; k++) { near[k] = 45; colors[k] = Vector4.zero; places[k] = new Vector4(0, -100, 0, 1); }
        for (int i = guestPower > 0 ? -1 : 0; i < glows.Length; i++)
        {
            var g = i < 0 ? guest : glows[i];
            float d = Vector3.Distance(g.at, head);
            int k = 2;
            if (d >= near[2]) continue;
            for (; k > 0 && d < near[k - 1]; k--) { near[k] = near[k - 1]; places[k] = places[k - 1]; colors[k] = colors[k - 1]; }
            near[k] = d;
            Vector3 u = G.U(g.at);
            places[k] = new Vector4(u.x, u.y, u.z, 1 / g.reach);
            // breathes slowly, and grows when the lamps are out
            colors[k] = (Vector4)g.color.linear * ((i < 0 ? guestPower : (0.8f + 0.25f * Mathf.Sin(t * 1.1f + i * 2)) * (1.9f - 0.9f * power)) * 1.5f * G.Smooth(45, 28, d));
        }
        Shader.SetGlobalVectorArray(PosId, places);
        Shader.SetGlobalVectorArray(ColorId, colors);
        Torch(head, look, new Vector3(0.36f, 0.37f, 0.36f) * (0.94f + 0.06f * Mathf.Sin(t * 2.3f) * Mathf.Sin(t * 3.7f)));
    }
}
