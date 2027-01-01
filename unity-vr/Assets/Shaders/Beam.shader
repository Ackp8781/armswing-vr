// The light of a lamp in the mist: a cone that is brightest at the lamp and has no hard edge.
Shader "Game/Beam"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend One One, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 away : TEXCOORD0; float3 normal : TEXCOORD1; float down : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos; o.normal = v.normal; o.down = v.uv.y; return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half edge = abs(dot(normalize(i.normal.xz), normalize(i.away.xz + 1e-4))), left = 1 - i.down;
                half k = edge * edge * edge * left * left * 0.060 * _LampPower * saturate(length(i.away) * 0.5 - 0.4) * (1 - FogAmount(i.away));
                return half4(Grain(Drained(LAMP) * k * lerp(1, half3(1, 0.15, 0.1), _Dread), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
