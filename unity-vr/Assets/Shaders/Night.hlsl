// Colours are given as painted (sRGB) and worked with in linear light.
static const half3 NIGHT = half3(0.06, 0.09, 0.135);
half FogAmount(float3 away) { return 1 - exp(-length(away) * 0.022); }
half3 Fog(half3 c, float3 away) { return lerp(c, GammaToLinearSpace(NIGHT), FogAmount(away)); }
