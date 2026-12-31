// Shared light of the night. Mood.cs sets these every frame.
// Colours are given as painted (sRGB) and worked with in linear light.
static const half3 NIGHT = half3(0.030, 0.042, 0.060);
static const half3 MIST = half3(0.085, 0.115, 0.125);
static const half3 LAMP = half3(1.0, 0.60, 0.27);   // linear
half _LampPower;                                    // 1 is normal, 0 is a power cut
float4 _GlowPos[3];                                 // xyz place, w = 1 / reach
half4 _GlowColor[3];
float4 _TorchPos, _TorchDir;
half4 _TorchColor;

// How much of the night hides a point. Mist lies near the ground.
half FogAmount(float3 away) { return 1 - exp(-length(away) * 0.024); }
half3 Fog(half3 c, float3 away)
{
    float d = length(away), y = max(0, away.y + _WorldSpaceCameraPos.y);
    half mist = (1 - exp(-max(0, d - 2) * 0.050)) * exp(-y * 1.1) * 0.75;
    c = lerp(c, GammaToLinearSpace(MIST) * (0.55 + 0.45 * _LampPower), mist);
    return lerp(c, GammaToLinearSpace(NIGHT), 1 - exp(-d * 0.024));
}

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
