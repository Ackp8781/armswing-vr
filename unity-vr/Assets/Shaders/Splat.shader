// Blood that has landed: small splashes and slowly growing pools. Every mark is a few flat triangles that lie on the ground; its ragged edge is worked out here.
// It is wet and bright at first, then it dries to a dark brown, and after a minute and a half it is gone.
Shader "Game/Splat"
{
    Properties { _Veins ("Veins, blotches, runs, grain", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+441" "DisableBatching"="True" }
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
            sampler2D _Veins; float _Now;
            // when: the moment it lands, how many seconds it grows, a number of its own, and how big it is in metres
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 when : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; half3 normal : TEXCOORD2; float4 life : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float age = _Now - v.when.x; if (age < 0 || age > 95 || v.when.w <= 0) { o.pos = float4(2, 2, 2, 1); return o; }
                // how far it has spread, how dry it is, how much of it is left, and its own number
                float grown = saturate(age / max(v.when.y, 0.01)); o.life = float4(1 - (1 - grown) * (1 - grown), smoothstep(12, 60, age), 1 - smoothstep(78, 95, age), v.when.z);
                float3 world = mul(unity_ObjectToWorld, v.at).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(world, 1)); o.uv = v.uv; o.away = world - _WorldSpaceCameraPos; o.normal = v.normal;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv); half4 big = tex2D(_Veins, i.uv * 0.16 + i.life.w * 13.7), v = tex2D(_Veins, i.uv * 0.42 + i.life.w * 7.3);
                // the edge goes in and out, with thin fingers that reach further
                float turn = atan2(i.uv.y, i.uv.x), ray = sin(turn * 5 + i.life.w * 40) * 0.5 + sin(turn * 11 + i.life.w * 90) * 0.35 + sin(turn * 17 - i.life.w * 70) * 0.25;
                float edge = (0.56 + 0.13 * ray + 0.38 * (big.g - 0.4) + 0.16 * (v.b - 0.5)) * i.life.x, there = saturate((edge - r) * 14); clip(there - 0.01);
                half thick = saturate((edge - r) * 2.4), dry = i.life.y;
                // nearly flat, like a liquid: only small spots of it send the light back
                half3 n = normalize(i.normal + (half3(v.g, 0.5, big.b) - 0.5) * 0.55), view = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos;
                half moon = Moonlight(at); half2 g = Ground(at.xz); half3 lamp = LAMP * g.x * (_LampPower * _Night);
                half3 light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 * (1 + 2 * _Flash) + (_SkyLight.rgb - SKYLIGHT) * _Night) + Extra(at, n) + _Direct.rgb * 0.85 * saturate(dot(n, _LightDir.xyz)) * moon + lamp * 0.6;
                return half4(Fog(Red((0.95 - 0.65 * thick) * (1 - 0.7 * dry)) * light + Shine(n, view, i.away, moon, lamp * 0.6, 0.14 * (1 - 0.85 * dry)), i.away), there * 0.96 * i.life.z);
            }
            ENDHLSL
        }
    }
}
