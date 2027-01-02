using System;
using UnityEngine;

// The light that changes: lamps that lose power together, coloured glows by the worst toys, and your weak head torch.
// Nothing flashes more than three times a second.
public class Mood : MonoBehaviour
{
    [Serializable] public struct Glow { public Vector3 at; public Color color; public float reach; } // in map coordinates
    public Glow[] glows;
    [NonSerialized] public Glow guest; [NonSerialized] public float guestPower; // one more glow that comes and goes, see Burst.cs
    public Texture2D[] sunMaps;                    // where the sun shines, one for each place in Sun.Baked
    public Texture2D moonMap, groundMap, clouds;   // where the moon and the lamps shine, see Night.hlsl

    // Lamp power over one round of 38 seconds: time, power.
    static readonly Vector2[] Power = { new(0, 1), new(31, 1), new(31.3f, 0.4f), new(31.8f, 0.9f), new(32.3f, 0.2f), new(32.8f, 0.6f), new(33.2f, 0.02f), new(36, 0.02f), new(36.4f, 0.5f), new(36.9f, 0.2f), new(37.6f, 1), new(38, 1) };
    static readonly int PowerId = Shader.PropertyToID("_LampPower"), PosId = Shader.PropertyToID("_GlowPos"), ColorId = Shader.PropertyToID("_GlowColor"),
        TorchPosId = Shader.PropertyToID("_TorchPos"), TorchDirId = Shader.PropertyToID("_TorchDir"), TorchColorId = Shader.PropertyToID("_TorchColor");
    static readonly int NightId = Shader.PropertyToID("_Night"), FlashId = Shader.PropertyToID("_Flash"), TimeId = Shader.PropertyToID("_SkyTime");
    readonly Vector4[] places = new Vector4[3], colors = new Vector4[3];
    readonly float[] near = new float[3];

    // How much power the lamps have now: none by day.
    public static float LampPower(float t) => Steady(t) * Sun.Lamps(Sun.Now) * Level;
    public static float Level = 0.36f, Weak;       // how strong the lamps are, and how much the hunter troubles your torch, both from Bells.cs
    [NonSerialized] public Glow[] cubes;           // the cubes that lie wrong, and the mouth when it is open, see Escape.cs
    [NonSerialized] public Glow[] bells;           // the bells that wait to be struck
    const float DarkSky = 0.40f, DarkMoon = 0.10f, DarkDay = 0.17f; // how much is left of the light: it is nearly pitch dark at night, and the day is a grey dusk

    static float Steady(float t)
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
        Shader.SetGlobalFloat(DreadId, 0); Shader.SetGlobalFloat(GrayId, 0); Shader.SetGlobalFloat("_Break", 0); Shader.SetGlobalFloat(BelowId, 0); Shader.SetGlobalFloat(PowerId, power); Shader.SetGlobalFloat(NightId, 0); Shader.SetGlobalFloat(FlashId, 0);
        Shader.SetGlobalVectorArray(PosId, Nowhere);
        Shader.SetGlobalVectorArray(ColorId, Nothing);
        Midnight();
        Torch(head, look, new Vector3(1f, 0.90f, 0.72f) * (power * torch));
    }

    static readonly int DayId = Shader.PropertyToID("_Day"), MoonOnId = Shader.PropertyToID("_MoonOn"), LightDirId = Shader.PropertyToID("_LightDir"), DirectId = Shader.PropertyToID("_Direct"), SkyLightId = Shader.PropertyToID("_SkyLight"),
        MapAId = Shader.PropertyToID("_LightMapA"), MapBId = Shader.PropertyToID("_LightMapB"), WayAId = Shader.PropertyToID("_WayA"), WayBId = Shader.PropertyToID("_WayB"), MixId = Shader.PropertyToID("_LightMix"),
        LowId = Shader.PropertyToID("_HazeLow"), HighId = Shader.PropertyToID("_HazeHigh"), GlowId = Shader.PropertyToID("_SunGlow"), SunDirId = Shader.PropertyToID("_SunDir"), FogId = Shader.PropertyToID("_Fog"), RoundId = Shader.PropertyToID("_FogRound");
    static readonly Vector4 Moonshine = new(0.50f, 0.78f, 1.25f, 1), Skyshine = new(0.085f, 0.140f, 0.235f, 1); // the same as in Night.hlsl

    static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

    // The loading screen has neither day nor drifting fog.
    static void Midnight()
    {
        Shader.SetGlobalFloat(DayId, 0); Shader.SetGlobalFloat(MoonOnId, 1); Shader.SetGlobalVector(LightDirId, With(Sun.Moon, 0.62f)); Shader.SetGlobalVector(DirectId, Moonshine); Shader.SetGlobalVector(SkyLightId, Skyshine);
        Shader.SetGlobalVector(LowId, Vector4.zero); Shader.SetGlobalVector(HighId, Vector4.zero); Shader.SetGlobalVector(GlowId, Vector4.zero); Shader.SetGlobalVector(FogId, new Vector4(0.017f, 0.70f, 1, 0));
    }

    // Light, sky and fog at this time of the round, see Sun.cs.
    void Hour(float s, Vector3 head)
    {
        var look = Sun.At(s); float u = Sun.Path(s), moon = Sun.MoonOn(s); bool sun = u > 0 && u < 1 && moon <= 0; var way = sun ? Sun.Way(u) : Sun.Moon;
        Shader.SetGlobalFloat(DayId, Sun.Day(s)); Shader.SetGlobalFloat(MoonOnId, moon); Shader.SetGlobalVector(SkyLightId, look.sky * Mathf.Lerp(DarkSky, DarkDay, Sun.Day(s)));
        Shader.SetGlobalVector(LowId, look.low * DarkDay); Shader.SetGlobalVector(HighId, look.high * DarkDay); Shader.SetGlobalVector(GlowId, look.glow * DarkDay); Shader.SetGlobalVector(SunDirId, Sun.Way(u));
        Vector3 shine = sun ? Sun.Shine(u) * DarkDay : (Vector3)Moonshine * (moon * DarkMoon);
        if (way.y < 0.12f) { way.y = 0.12f; way.Normalize(); } // shadows never get endlessly long
        Shader.SetGlobalVector(DirectId, shine); Shader.SetGlobalVector(LightDirId, With(way, sun ? 0.5f * shine.x : 0.62f * moon));
        if (sun)
        {
            int a = 0; while (a < Sun.Baked.Length - 2 && u > Sun.Baked[a + 1]) a++;
            Shader.SetGlobalTexture(MapAId, sunMaps[a]); Shader.SetGlobalTexture(MapBId, sunMaps[a + 1]); Shader.SetGlobalVector(WayAId, With(Sun.Way(Sun.Baked[a]), sunMaps[a].width)); Shader.SetGlobalVector(WayBId, With(Sun.Way(Sun.Baked[a + 1]), sunMaps[a + 1].width));
            Shader.SetGlobalFloat(MixId, Mathf.InverseLerp(Sun.Baked[a], Sun.Baked[a + 1], u));
        }
        else { Shader.SetGlobalTexture(MapAId, moonMap); Shader.SetGlobalTexture(MapBId, moonMap); Shader.SetGlobalVector(WayAId, With(Sun.Moon, moonMap.width)); Shader.SetGlobalVector(WayBId, With(Sun.Moon, moonMap.width)); Shader.SetGlobalFloat(MixId, 0); }
        // the fog gets thicker and thinner by itself, over a minute or two
        float swell = 1 + 0.22f * Mathf.Sin(s * Mathf.PI * 2 / 90) + 0.10f * Mathf.Sin(s * Mathf.PI * 2 / 40);
        Shader.SetGlobalVector(FogId, new Vector4(look.fog.x * swell * 1.7f, look.fog.y, look.fog.z, 0)); Shader.SetGlobalVector(RoundId, G.U(head));
    }

    // Lightning far away, behind the clouds: two soft pulses every 47 seconds.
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

    public static float Dread;                     // 0 to 1: how red the world is, see Mimic.Hunt
    public static float Gray;                      // 0 to 1: how little colour is left, see Stare.cs
    static readonly int DreadId = Shader.PropertyToID("_Dread"), GrayId = Shader.PropertyToID("_Gray"), BelowId = Shader.PropertyToID("_Below");

    [NonSerialized] public Glow[] below;           // the lamps of the tunnels that are nearest to you, as bright as they are now, see Tunnels.cs

    // In the tunnels there is neither sky nor time: only their own lamps and your torch.
    void Below(float t, Vector3 head, Vector3 look)
    {
        Shader.SetGlobalFloat(BelowId, 1); Shader.SetGlobalFloat(DreadId, Dread); Shader.SetGlobalFloat(GrayId, Gray); Shader.SetGlobalFloat(PowerId, 0); Shader.SetGlobalFloat(NightId, 1); Shader.SetGlobalFloat(FlashId, 0); Shader.SetGlobalFloat(TimeId, t); Shader.SetGlobalFloat(DayId, 0); Shader.SetGlobalFloat(MoonOnId, 0);
        Shader.SetGlobalVector(LightDirId, With(Sun.Moon, 0)); Shader.SetGlobalVector(DirectId, Vector4.zero); Shader.SetGlobalVector(SkyLightId, new Vector4(0.0008f, 0.0009f, 0.0010f, 1)); Shader.SetGlobalVector(LowId, Vector4.zero); Shader.SetGlobalVector(HighId, Vector4.zero); Shader.SetGlobalVector(GlowId, Vector4.zero);
        Shader.SetGlobalTexture(MapAId, moonMap); Shader.SetGlobalTexture(MapBId, moonMap); Shader.SetGlobalVector(WayAId, With(Sun.Moon, moonMap.width)); Shader.SetGlobalVector(WayBId, With(Sun.Moon, moonMap.width)); Shader.SetGlobalFloat(MixId, 0);
        Shader.SetGlobalVector(FogId, new Vector4(0.085f, 0.03f, 1.1f, 0)); Shader.SetGlobalVector(RoundId, G.U(head)); Shader.SetGlobalTexture("_MoonMap", moonMap); Shader.SetGlobalTexture("_GroundMap", groundMap); Shader.SetGlobalTexture("_Clouds", clouds);
        for (int k = 0; k < 3; k++)
        {
            var g = below != null ? below[k] : default; bool own = k == 2 && guestPower > 0; if (own) g = guest; if (g.reach <= 0) { places[k] = new Vector4(0, -100, 0, 1); colors[k] = Vector4.zero; continue; }
            Vector3 u = G.U(g.at); places[k] = new Vector4(u.x, u.y, u.z, 1 / g.reach); colors[k] = (Vector4)g.color * (own ? guestPower * 1.5f : 1);
        }
        Shader.SetGlobalVectorArray(PosId, places); Shader.SetGlobalVectorArray(ColorId, colors);
        Torch(head, look, new Vector3(0.92f, 0.88f, 0.74f) * (0.72f * (1 - Weak * (0.45f + 0.35f * Mathf.Sin(t * 9) * Mathf.Sin(t * 2.3f))) * (0.94f + 0.06f * Mathf.Sin(t * 2.3f) * Mathf.Sin(t * 3.7f))));
    }

    public void Step(float t, Vector3 head, Vector3 look)
    {
        if (Tunnels.In(head)) { Below(t, head, look); return; }
        Shader.SetGlobalFloat(BelowId, 0);
        float power = LampPower(t), s = Sun.Now, night = 1 - Sun.Day(s);
        Hour(s, head); Shader.SetGlobalFloat(DreadId, Dread); Shader.SetGlobalFloat(GrayId, Gray);
        Shader.SetGlobalFloat(PowerId, power);
        Shader.SetGlobalFloat(NightId, 1); Shader.SetGlobalFloat(FlashId, Lightning(t)); Shader.SetGlobalFloat(TimeId, t);
        Shader.SetGlobalTexture("_MoonMap", moonMap); Shader.SetGlobalTexture("_GroundMap", groundMap); Shader.SetGlobalTexture("_Clouds", clouds);
        // the three nearest glows; they fade in with distance, so a change is never seen
        for (int k = 0; k < 3; k++) { near[k] = 45; colors[k] = Vector4.zero; places[k] = new Vector4(0, -100, 0, 1); }
        int hung = glows.Length + (bells?.Length ?? 0), many = hung + (cubes?.Length ?? 0);
        for (int i = guestPower > 0 ? -1 : 0; i < many; i++)
        {
            var g = i < 0 ? guest : i < glows.Length ? glows[i] : i < hung ? bells[i - glows.Length] : cubes[i - hung];
            if (i >= glows.Length && g.color.r == 0) continue; // this one has been struck, or fits
            float d = Vector3.Distance(g.at, head);
            int k = 2;
            if (d >= near[2]) continue;
            for (; k > 0 && d < near[k - 1]; k--) { near[k] = near[k - 1]; places[k] = places[k - 1]; colors[k] = colors[k - 1]; }
            near[k] = d;
            Vector3 u = G.U(g.at);
            places[k] = new Vector4(u.x, u.y, u.z, 1 / g.reach);
            // breathes slowly, and grows when the lamps are out
            colors[k] = (Vector4)g.color.linear * ((i < 0 ? guestPower : (0.8f + 0.25f * Mathf.Sin(t * 1.1f + i * 2)) * (1.9f - 0.9f * power) * (0.25f + 0.75f * night)) * 1.5f * G.Smooth(45, 28, d));
        }
        Shader.SetGlobalVectorArray(PosId, places);
        Shader.SetGlobalVectorArray(ColorId, colors);
        Torch(head, look, new Vector3(0.92f, 0.88f, 0.74f) * (0.45f + 0.55f * night) * (1 - Weak * (0.45f + 0.35f * Mathf.Sin(t * 9) * Mathf.Sin(t * 2.3f))) * (0.94f + 0.06f * Mathf.Sin(t * 2.3f) * Mathf.Sin(t * 3.7f)));
    }
}
