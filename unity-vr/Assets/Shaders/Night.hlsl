// Shared light of the night. Mood.cs sets these every frame.
// Colours are given as painted (sRGB) and worked with in linear light.
static const half3 NIGHT = half3(0.030, 0.042, 0.060);
static const half3 MIST = half3(0.105, 0.140, 0.165);
static const half3 LAMP = half3(1.0, 0.60, 0.27);   // linear
static const float3 MOON = float3(0.41917, 0.49901, 0.75850); // the way to the moon
static const half3 MOONLIGHT = half3(0.50, 0.78, 1.25), SKYLIGHT = half3(0.085, 0.140, 0.235); // linear
half _LampPower;                                    // 1 is normal, 0 is a power cut
half _Night;                                        // 1 in the playground; 0 on the loading screen, which has no sky and no shadows
half _Flash;                                        // far lightning
float4 _GlowPos[3];                                 // xyz place, w = 1 / reach
half4 _GlowColor[3];
float4 _TorchPos, _TorchDir;
half4 _TorchColor;
// Seen from above, 128 x 128 m round the middle (LightBake.cs). MoonMap: how high the thing is that stops the moonlight on its way to this spot, in red and green.
// GroundMap: lamp light on the ground, as sqrt(light / 4), and how much of the sky the ground sees.
sampler2D _MoonMap, _GroundMap;

// The empty sky in one direction. Everything far away fades into it. Bluish round the moon, and something burns on the other side.
half3 Haze(float3 dir)
{
    half up = saturate(dir.y), low = exp(-up * 5.5), m = saturate(dot(dir, MOON) * 0.5 + 0.5);
    half3 c = lerp(half3(0.0014, 0.0026, 0.0062), half3(0.0085, 0.0155, 0.0245), low) * (0.7 + 0.9 * m * m);
    half red = saturate(-dot(dir.xz, normalize(MOON.xz))); c += half3(0.034, 0.0062, 0.0022) * red * red * exp(-up * 9);
    return lerp(GammaToLinearSpace(NIGHT), c + _Flash * half3(0.020, 0.026, 0.040) * low, _Night);
}

// Is this place in the moonlight? 1 is yes.
half Moonlight(float3 at)
{
    float2 p = ((at.xz - MOON.xz * (at.y / MOON.y)) / 128 + 0.5) * 2048 - 0.5, f = frac(p); p = (floor(p) + 0.5) / 2048;
    float4 h; const float2 to = float2(65280, 255) * (16.0 / 65535), s = float2(1.0 / 2048, 0);
    h.x = dot(tex2Dlod(_MoonMap, float4(p, 0, 0)).rg, to); h.y = dot(tex2Dlod(_MoonMap, float4(p + s.xy, 0, 0)).rg, to);
    h.z = dot(tex2Dlod(_MoonMap, float4(p + s.yx, 0, 0)).rg, to); h.w = dot(tex2Dlod(_MoonMap, float4(p + s.xx, 0, 0)).rg, to);
    half4 lit = step(h - 0.08, at.y); half open = lerp(lerp(lit.x, lit.y, f.x), lerp(lit.z, lit.w, f.x), f.y);
    return _Night > 0.5 && all(abs(p - 0.5) < 0.498) ? open : 1;
}

// x: lamp light on the ground here. y: how much sky the ground sees here
half2 Ground(float2 at) { half2 g = tex2D(_GroundMap, at / 128 + 0.5).rg; return half2(g.x * g.x * 4, g.y); }

// How much of the night hides a point. Mist lies near the ground.
half FogAmount(float3 away) { return 1 - exp(-length(away) * 0.017); }
half3 Fog(half3 c, float3 away)
{
    float d = length(away), y = max(0, away.y + _WorldSpaceCameraPos.y);
    half mist = (1 - exp(-max(0, d - 3) * 0.040)) * exp(-y * 1.0) * 0.70;
    half3 haze = Haze(away / max(d, 0.001));
    c = lerp(c, lerp(GammaToLinearSpace(MIST) * (0.55 + 0.45 * _LampPower), haze * 1.6, 0.35 * _Night), mist);
    return lerp(c, haze, 1 - exp(-d * 0.017));
}

// Hides the steps between very dark colours.
half3 Grain(half3 c, float2 pixel) { return max(0, c + (frac(52.9829 * frac(dot(pixel, float2(0.0671106, 0.0058372)))) - 0.5) * 0.0006); }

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
