// Everything that was inside. The colours come with the shape; their alpha says how wet it is. Both sides are drawn.
Shader "Game/Gore"
{
    Properties { _MainTex ("Fibres, alpha is how wet", 2D) = "white" {} _Relief ("Their bumps", 2D) = "bump" {} _Veins ("Veins, blotches, runs, grain", 2D) = "black" {} _Deep ("How deep the bumps are", Float) = 0.6 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Blood.hlsl"
            sampler2D _MainTex, _Relief, _Veins; half _Deep;
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; half3 normal : TEXCOORD2; half3 along : TEXCOORD3; half3 across : TEXCOORD4; half4 color : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos;
                o.normal = UnityObjectToWorldNormal(v.normal); o.along = UnityObjectToWorldDir(v.tangent.xyz); o.across = cross(o.normal, o.along) * v.tangent.w * unity_WorldTransformParams.w;
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                return o;
            }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 bump = tex2D(_Relief, i.uv).xyz * 2 - 1; half4 paint = tex2D(_MainTex, i.uv);
                half3 n = normalize((bump.x * i.along + bump.y * i.across) * _Deep + bump.z * i.normal) * (front ? 1 : -1), view = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos;
                half4 v = tex2D(_Veins, i.uv * 0.6); half coat = saturate((v.g * 0.9 + v.b * 0.5 - 0.52) * 3.2);
                half3 c = lerp(paint.rgb * i.color.rgb, Red(v.a * 0.9), coat * 0.72); half moon = Moonlight(at + n * 0.05); half3 lamp = LAMP * Ground(at.xz).x * (0.45 * _LampPower * _Night);
                half3 light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 * (1 + 2 * _Flash) + (_SkyLight.rgb - SKYLIGHT) * _Night) + Extra(at, n) + _Direct.rgb * 0.85 * saturate(dot(n, _LightDir.xyz) * 0.85 + 0.15) * moon + lamp * saturate(n.y * 0.5 + 0.5);
                return half4(Fog(c * light + Shine(n, view, i.away, moon, lamp, max(i.color.a * paint.a, coat * 0.9)), i.away), 1);
            }
            ENDHLSL
        }
    }
}
