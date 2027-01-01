// Banks of fog that drift across the playground: tall soft pictures that stand on the ground and turn to face you.
// There are only a few. They wrap round you as you move, and fade away before you reach them, so you never see one flat.
Shader "Game/FogBank"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            float4 _FogRound; // where your head is, the same for both eyes
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; half2 much : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                const float Size = 84;
                float2 off = (frac(v.seed + _SkyTime * float2(0.0062, 0.0041) - _FogRound.xz / Size) - 0.5) * Size; float d = length(off); float2 side = float2(off.y, -off.x) / max(d, 0.01);
                float3 at = float3(_FogRound.xz + off, 0).xzy; at.xz += side * v.at.x; at.y = v.at.y;
                o.much = half2(smoothstep(7, 17, d) * smoothstep(41, 30, d), v.seed.x * 7 + v.seed.y * 3);
                o.pos = mul(UNITY_MATRIX_VP, float4(at, 1)); o.uv = v.uv; o.away = at - _WorldSpaceCameraPos; return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1; half edge = saturate(1 - p.x * p.x), low = smoothstep(0, 0.16, i.uv.y) * pow(1 - i.uv.y, 1.3);
                half torn = tex2D(_Clouds, i.uv * float2(0.34, 0.13) + float2(i.much.y + _SkyTime * 0.004, i.much.y * 0.37)).r;
                half a = edge * edge * low * smoothstep(0.20, 0.62, torn) * i.much.x * saturate(_Fog.y) * _Night * 0.85;
                return half4(Grain(Dread(Mist(normalize(i.away))), i.pos.xy), a);
            }
            ENDHLSL
        }
    }
}
