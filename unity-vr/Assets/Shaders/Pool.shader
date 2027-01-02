// A pool of blood under somebody who bleeds. It lies on the bumps of the ground and gets wider as long as more runs into it. See Blood.cs, which also decides who stands in it.
Shader "Game/Pool"
{
    Properties { _Veins ("Veins, blotches, runs, grain", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+442" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Offset -2, -2 Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Blood.hlsl"
            sampler2D _Veins; float4 _Pool; // how far it reaches in metres, a number of its own, how dry it is, and how much of it is left
            // uv: metres from its middle, in map coordinates. when.x: is there any ground for it
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 when : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; float3 away : TEXCOORD1; half3 normal : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, v.at).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(world, 1)); o.uv = float3(v.uv, v.when.x); o.away = world - _WorldSpaceCameraPos; o.normal = v.normal;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 v = tex2D(_Veins, i.uv.xy * 0.9 + _Pool.y * 7.3), big = tex2D(_Veins, i.uv.xy * 0.21 + _Pool.y * 13.7);
                // the same edge as in Blood.cs, only a little more ragged
                float r = length(i.uv.xy), turn = atan2(i.uv.y, i.uv.x), s = _Pool.y, edge = _Pool.x * (0.84 + 0.075 * sin(turn * 3 + s * 40) + 0.05 * sin(turn * 5 + s * 90) + 0.035 * sin(turn * 9 - s * 70));
                float in_ = edge - r + ((v.g - 0.5) * 0.10 + (big.b - 0.5) * 0.10) * saturate(_Pool.x * 2), there = saturate(in_ * 45) * saturate(i.uv.z * 8 - 6); clip(there - 0.01);
                half thick = saturate(in_ * 5), dry = _Pool.z;
                // it stands still like a mirror, but for its rim
                half3 n = normalize(i.normal + half3(v.g - 0.5, 0, big.b - 0.5) * lerp(0.5, 0.16, thick)), view = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos;
                half moon = Moonlight(at); half2 g = Ground(at.xz); half3 lamp = LAMP * g.x * (_LampPower * _Night);
                half3 light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 * (1 + 2 * _Flash) + (_SkyLight.rgb - SKYLIGHT) * _Night) + Extra(at, n) + _Direct.rgb * 0.85 * saturate(dot(n, _LightDir.xyz)) * moon + lamp * 0.6;
                half deep = (1 - 0.78 * thick) * (0.75 + 0.5 * big.g) * (1 - 0.6 * dry);
                return half4(Fog(Red(deep) * light + Shine(n, view, i.away, moon, lamp * 0.15, 0.14 * (1 - 0.85 * dry)), i.away), there * 0.97 * _Pool.w);
            }
            ENDHLSL
        }
    }
}
