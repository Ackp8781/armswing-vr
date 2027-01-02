// The skin of the black goo in the tunnels (GooLook.cs). Its shape lies on the walls of one cell; where the goo is, and how thick, is worked out here for every corner.
Shader "Game/Goo"
{
    Properties { [HideInInspector] _Cull ("", Float) = 2 } // 0 where you may have your head in it: from there it is black
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-10" } // before the walls, which it hides
        Pass
        {
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Goo.hlsl"
            struct Input { float4 at : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 away : TEXCOORD0; half3 normal : TEXCOORD1; float4 spot : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            // v: a place on the wall, from the middle of the cell in Unity space
            float3 Out(float3 v, float3 n, out float e)
            {
                float3 q = float3(v.x, v.y, -v.z), w = mul(unity_ObjectToWorld, float4(v, 1)).xyz, p = float3(w.x - 3000, w.y, -w.z); e = Deep(q, p); return v + n * Swell(e, q, p, float3(n.x, n.y, -n.z), _SkyTime) + Closing(e, p) * float3(1, 1, -1);
            }
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); const float Step = 0.09;
                float3 n = v.normal, a = normalize(cross(n, abs(n.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), b = cross(n, a); float e, x; float3 at = Out(v.at.xyz, n, e), da = Out(v.at.xyz + a * Step, n, x) - at, db = Out(v.at.xyz + b * Step, n, x) - at;
                float3 w = mul(unity_ObjectToWorld, float4(at, 1)).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.away = w - _WorldSpaceCameraPos;
                o.normal = normalize(cross(da, db)); o.spot = float4(w.x - 3000, w.y, -w.z, e); return o; // a cell is never turned
            }
            half4 frag(Mid i, half face : VFACE) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); if (face < 0) return half4(0, 0, 0, 1);
                half3 eye = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos; half3 n = Rippled(normalize(i.normal), i.spot.xyz, _SkyTime, saturate(1.3 - length(i.away) * 0.10));
                return half4(Grain(Fog(Goo(at, n, eye, Bled(at, i.spot.xyz, i.spot.w, _SkyTime), 1), i.away), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
