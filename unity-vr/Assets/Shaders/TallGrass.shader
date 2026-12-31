// The wall of tall grass behind the fence: rows of standing pictures that sway in the wind.
Shader "Game/TallGrass"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="Geometry+420" "DisableBatching"="True" } // after the sky, so that soft edges mix with it
        Pass
        {
            Cull Off AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            sampler2D _MainTex; float _SkyTime;
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 at = mul(unity_ObjectToWorld, v.at).xyz; float along = at.x * 0.8 + at.z * 0.6;
                float wind = sin(_SkyTime * 0.7 - along * 0.13) * 0.16 + sin(_SkyTime * 1.9 - along * 0.55) * 0.05; // slow gusts run along the fence
                at.xz += float2(0.8, 0.6) * wind * v.uv.y * v.uv.y;
                o.pos = mul(UNITY_MATRIX_VP, float4(at, 1)); o.uv = v.uv; o.away = at - _WorldSpaceCameraPos; return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = tex2D(_MainTex, i.uv); half solid = saturate((c.a - 0.5) / max(fwidth(c.a), 0.05) + 0.5); clip(solid - 0.02);
                float3 at = i.away + _WorldSpaceCameraPos; half up = i.uv.y;
                // moonlight falls in from above; your torch and the glows reach the front row
                half3 n = normalize(half3(-at.x, 25, -at.z)), light = SKYLIGHT * (0.7 + up) * (1 + 3 * _Flash) + MOONLIGHT * 0.75 * up + LAMP * 0.05 * _LampPower + Extra(at, n);
                return half4(Grain(Fog(c.rgb * light * 2.0, i.away), i.pos.xy), solid);
            }
            ENDHLSL
        }
    }
}
