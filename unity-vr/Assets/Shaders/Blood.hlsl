// Blood and wet flesh. Needs Night.hlsl first.
// The colour of blood in linear light, from nearly black to bright.
half3 Red(half k) { return lerp(half3(0.026, 0.0009, 0.0009), half3(0.185, 0.0046, 0.0034), k); }
float4 _Over; // the nearest lamp: its place, and how bright it is now

// What a wet surface sends back of the moon, the lamps, the glows, your torch and the sky. n points out of it, view points to your eye.
half3 Shine(half3 n, half3 view, float3 away, half moon, half3 lamp, half wet)
{
    float3 at = away + _WorldSpaceCameraPos, to = _Over.xyz - at; half3 sum = half3(1.0, 0.72, 0.45) * (_Over.w * 4.5 * pow(saturate(dot(n, normalize(view + normalize(to)))), 130) / (1 + 0.05 * dot(to, to)));
    for (int i = 0; i < 3; i++)
    {
        to = _GlowPos[i].xyz - at; half fade = saturate(1 - dot(to, to) * _GlowPos[i].w * _GlowPos[i].w);
        sum += _GlowColor[i].rgb * (0.30 * fade * fade * pow(saturate(dot(n, normalize(view + normalize(to)))), 90));
    }
    half edge = 1 - saturate(dot(n, view)); edge *= edge; edge *= edge;
    half cone = smoothstep(0.80, 0.965, dot(-view, _TorchDir.xyz));
    float sun = pow(saturate(dot(n, normalize(view + _LightDir.xyz))), 70), over = pow(saturate(dot(n, normalize(view + half3(0, 1, 0)))), 40), back = pow(saturate(dot(n, view)), 50);
    return wet * (sum + _Direct.rgb * (0.5 * sun * moon) + lamp * (0.4 * over) + _SkyLight.rgb * (0.35 * edge * (n.y * 0.5 + 0.5)) + _TorchColor.rgb * (0.9 * cone * back / (1 + 0.075 * dot(away, away))));
}
