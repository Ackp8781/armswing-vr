sampler2D _Clouds; float _SkyTime;
// How thick the clouds are in one direction, 0 to 1. They drift slowly over your head.
half Cloud(float3 dir)
{
    float2 at = dir.xz / (max(dir.y, 0) + 0.16) * 0.115; float t = _SkyTime * 0.0011;
    half big = tex2Dlod(_Clouds, float4(at + float2(t, t * 0.4), 0, 0)).r, torn = tex2Dlod(_Clouds, float4(at * 3.1 + float2(t * 2.2, -t), 0, 0)).g;
    return smoothstep(0.46, 0.72, big * 0.72 + torn * 0.32) * smoothstep(0.0, 0.22, dir.y);
}
// Always behind everything else
float4 FarAway(float3 dir) { float4 p = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + dir * 100, 1));
#if UNITY_REVERSED_Z
    p.z = p.w * 1e-6;
#else
    p.z = p.w * 0.999999;
#endif
    return p; }
