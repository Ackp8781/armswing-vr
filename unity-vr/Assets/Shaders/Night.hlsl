// Shared light of the night and the day. Mood.cs sets these every frame.
// Colours are given as painted (sRGB) and worked with in linear light.
static const half3 NIGHT = half3(0.030, 0.042, 0.060);
static const half3 MIST = half3(0.105, 0.140, 0.165);
static const half3 LAMP = half3(1.0, 0.60, 0.27);   // linear
static const float3 MOON = float3(0.41917, 0.49901, 0.75850); // the way to the moon
static const half3 MOONLIGHT = half3(0.50, 0.78, 1.25), SKYLIGHT = half3(0.085, 0.140, 0.235); // linear
half _LampPower;                                    // 1 is normal, 0 is a power cut
half _Night;                                        // 1 in the playground; 0 on the loading screen, which has no sky and no shadows
half _Below;                                        // 1 in the tunnels: what is far away is black, there is no sky
half _Flash;                                        // far lightning
float4 _GlowPos[3];                                 // xyz place, w = 1 / reach
half4 _GlowColor[3];
float4 _TorchPos, _TorchDir;
half4 _TorchColor;
// Seen from above, 128 x 128 m round the middle (LightBake.cs). MoonMap: how high the thing is that stops the moonlight on its way to this spot, in red and green.
// GroundMap: lamp light on the ground, as sqrt(light / 4), and how much of the sky the ground sees.
sampler2D _MoonMap, _GroundMap;
// The time of day (Sun.cs). On the loading screen it is always night.
half _Day;                                          // 0 at night, 1 by day
half _MoonOn;                                       // the moon fades at dawn
float4 _LightDir;                                   // the way to the moon or the sun, whichever shines now
half4 _Direct, _SkyLight;                           // its light, and that of the sky, linear
sampler2D _LightMapA, _LightMapB;                   // the same kind of picture as the MoonMap, for the light that shines now
float4 _WayA, _WayB; half _LightMix;                // which way the light came in them, w is their size; how much of the second one counts
half4 _HazeLow, _HazeHigh, _SunGlow; float4 _SunDir;
float4 _Fog;                                        // how thick it is, how much lies on the ground, how flat it lies
sampler2D _Clouds; float _SkyTime;
half _Dread;                                        // 1 while a screaming mimic flies at you: the whole world turns red

half _Gray;                                         // 1 while everybody stares at you: no colour is left, only dull gray

// Light that is added to what is there already, like the glow of the lamps, only loses its colour.
half3 Drained(half3 c) { return lerp(c, dot(c, half3(0.33, 0.45, 0.22)).xxx, _Gray); }

half _Break;                                        // 0 to 1: how far the world has fallen apart, see Escape.cs. What is empty gets dark then, and what is left stands out

// The world in blood light. Bright things stay bright, so you still see what is coming.
half3 Dread(half3 c) { half g = dot(c, half3(0.33, 0.45, 0.22)); c = lerp(c, half3(1, 1, 1) * (g * (2.3 + 1.5 * _Break) + 0.045 * (1 - 0.85 * _Break)), _Gray); half l = dot(c, half3(0.40, 0.45, 0.15)); return lerp(c, half3(l * 2.1 + 0.010, l * l * 0.55 + l * 0.10, l * 0.07), _Dread * 0.92); }

// The empty sky in one direction. Everything far away fades into it. Bluish round the moon, and something burns on the other side.
half3 Haze(float3 dir)
{
    half up = saturate(dir.y), low = exp(-up * 5.5), m = saturate(dot(dir, MOON) * 0.5 + 0.5);
    half3 c = lerp(half3(0.0014, 0.0026, 0.0062), half3(0.0085, 0.0155, 0.0245), low) * (0.7 + 0.9 * m * m);
    half red = saturate(-dot(dir.xz, normalize(MOON.xz))); c += half3(0.034, 0.0062, 0.0022) * red * red * exp(-up * 9);
    c = c * (1 - _Day) * 0.20 + lerp(_HazeHigh.rgb, _HazeLow.rgb, low);
    half s = saturate(dot(dir, _SunDir.xyz)); s *= s; s *= s; c += _SunGlow.rgb * (s * 0.5 + s * s * s);
    return lerp(GammaToLinearSpace(NIGHT), c + _Flash * half3(0.020, 0.026, 0.040) * low, _Night) * (1 - _Below);
}

// Does light that comes this way reach the place? 1 is yes.
half Open(sampler2D map, float4 way, float3 at)
{
    float n = way.w;
    float2 p = ((at.xz - way.xz * (at.y / way.y)) / 128 + 0.5) * n - 0.5, f = frac(p); p = (floor(p) + 0.5) / n;
    float4 h; const float2 to = float2(65280, 255) * (16.0 / 65535), s = float2(1.0 / n, 0);
    h.x = dot(tex2Dlod(map, float4(p, 0, 0)).rg, to); h.y = dot(tex2Dlod(map, float4(p + s.xy, 0, 0)).rg, to);
    h.z = dot(tex2Dlod(map, float4(p + s.yx, 0, 0)).rg, to); h.w = dot(tex2Dlod(map, float4(p + s.xx, 0, 0)).rg, to);
    half4 lit = step(h - 0.08, at.y); half open = lerp(lerp(lit.x, lit.y, f.x), lerp(lit.z, lit.w, f.x), f.y);
    return all(abs(p - 0.5) < 0.498) ? open : 1;
}
// Is this place in the light of the moon or the sun?
half Moonlight(float3 at)
{
    if (_Night < 0.5) return 1;
    half a = Open(_LightMapA, _WayA, at);
    UNITY_BRANCH if (_LightMix > 0.002) a = lerp(a, Open(_LightMapB, _WayB, at), _LightMix);
    return a;
}

// x: lamp light on the ground here. y: how much sky the ground sees here
half2 Ground(float2 at) { half2 g = tex2D(_GroundMap, at / 128 + 0.5).rg; return half2(g.x * g.x * 4, g.y); }

// How much of the night hides a point. Mist lies near the ground.
half FogAmount(float3 away) { return 1 - exp(-length(away) * _Fog.x); }
half3 Mist(float3 dir) { return lerp(lerp(GammaToLinearSpace(MIST) * (0.55 + 0.45 * _LampPower) * (1 - 0.35 * _Night), Haze(dir) * 1.6, 0.35 * _Night), Haze(dir) * 1.08, _Day); }
half3 Fog(half3 c, float3 away)
{
    float d = length(away), y = max(0, away.y + _WorldSpaceCameraPos.y);
    half mist = (1 - exp(-max(0, d - 3) * 0.040)) * exp(-y * _Fog.z) * _Fog.y;
    half3 dir = away / max(d, 0.001), haze = Haze(dir);
    // it lies in patches that drift with the wind
    half patch_ = tex2Dlod(_Clouds, float4((away.xz + _WorldSpaceCameraPos.xz) * 0.017 - _SkyTime * float2(0.0088, 0.0058), 0, 2)).r;
    mist = min(0.96, mist * lerp(1, 0.35 + 1.25 * smoothstep(0.32, 0.72, patch_), _Night));
    // the mist shows in front of the dark distance; on the loading screen the dark lies over it
    half far_ = 1 - exp(-d * _Fog.x);
    return Dread(lerp(lerp(c, haze, far_), lerp(Mist(dir), haze, far_ * (1 - 0.8 * _Night)), mist));
}

// Hides the steps between very dark colours.
half3 Grain(half3 c, float2 pixel) { return max(0, c + (frac(52.9829 * frac(dot(pixel, float2(0.0671106, 0.0058372)))) - 0.5) * 0.0006); }

// The dim light all round that whatever moves is painted with. It is made for the night up there: in the tunnels the sky takes more away from it than there is, first of all the green and the blue,
// so that hands glow red and blood turns black. Down there is only the little that _SkyLight says.
half3 Dim(half3 light) { return lerp(light, _SkyLight.rgb, _Below); }

// The coloured glows and the head torch. n points out of the surface.
half3 Extra(float3 at, half3 n)
{
    half3 sum = 0;
    for (int i = 0; i < 3; i++)
    {
        float3 to = _GlowPos[i].xyz - at; float d2 = dot(to, to);
        half fade = saturate(1 - d2 * _GlowPos[i].w * _GlowPos[i].w);
        sum += _GlowColor[i].rgb * fade * fade * saturate(dot(n, to * rsqrt(d2 + 0.01)) * 0.7 + 0.3);
    }
    float3 to = _TorchPos.xyz - at; float d2 = dot(to, to); half3 dir = to * rsqrt(d2 + 0.0001);
    half cone = smoothstep(0.80, 0.965, dot(-dir, _TorchDir.xyz));
    return sum + _TorchColor.rgb * cone * saturate(dot(n, dir) * 0.8 + 0.2) / (1 + 0.075 * d2);
}
