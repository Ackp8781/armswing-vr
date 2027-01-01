// Stars: tiny squares on the inside of a ball round your head. Clouds hide them.
Shader "Game/Star"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+401" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend One One, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Sky.hlsl"
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 color : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 dir = normalize(v.at.xyz); o.pos = FarAway(dir); o.uv = v.uv * 2 - 1;
                o.color = v.color.rgb * (1 - _Day) * (1 - _Day) * (1 - Cloud(dir)) * (0.85 + 0.15 * sin(_SkyTime * (1 + 2 * v.color.a) + v.color.a * 90)) * (1 - 0.9 * pow(saturate(dot(dir, MOON)), 40)); return o;
            }
            half4 frag(Mid i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); half d = saturate(1 - dot(i.uv, i.uv)); return half4(Drained(i.color) * d * d, 1); }
            ENDHLSL
        }
    }
}
