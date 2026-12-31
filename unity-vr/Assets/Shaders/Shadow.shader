// The shadow that a monkey throws on the ground in the moonlight: its own shape, pressed flat along the light. By day the sun does the same.
Shader "Game/Shadow"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+450" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Offset -2, -2 Blend Zero OneMinusSrcAlpha, Zero One
            Stencil { Ref 1 Comp NotEqual Pass Replace } // every spot gets dark only once
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            struct Input { float4 at : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float high : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 at = mul(unity_ObjectToWorld, v.at).xyz; o.high = max(0, at.y); at -= _LightDir.xyz * (o.high / _LightDir.y);
                // the light map knows how high the ground is where this ray of light meets it
                float ground = dot(tex2Dlod(_LightMapA, float4(at.xz / 128 + 0.5, 0, 0)).rg, float2(65280, 255) * (16.0 / 65535)); if (ground > 0.45) ground = 0;
                at += _LightDir.xyz * (ground / _LightDir.y); at.y = ground + 0.035; o.high = max(0, o.high - ground); o.at = at;
                o.pos = mul(UNITY_MATRIX_VP, float4(at, 1)); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half lamp = Ground(i.at.xz).x * _LampPower; // lamp light fills it
                return half4(0, 0, 0, _LightDir.w * Moonlight(i.at) * _Night * saturate(1 - i.high / 5) * (1 - FogAmount(i.at - _WorldSpaceCameraPos)) / (1 + lamp * 1.5));
            }
            ENDHLSL
        }
    }
}
