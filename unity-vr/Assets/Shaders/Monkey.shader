// The monkeys and the orbs: cold moonlight, a warm glow from the other side and dim night light all round.
Shader "Game/Monkey"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} _Color ("Colour", Color) = (1,1,1,1) _Glow ("Glow", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            sampler2D _MainTex; half4 _Color; half _Glow;
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 light : TEXCOORD1; float3 away : TEXCOORD2; half3 normal : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv;
                o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos;
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 moon = GammaToLinearSpace(half3(0.62, 0.75, 1.0)) * 0.42 * saturate(dot(n, normalize(half3(0.42, 0.50, 0.76))));
                half3 warm = GammaToLinearSpace(half3(1.0, 0.72, 0.45)) * 0.3 * _LampPower * saturate(dot(n, normalize(half3(-0.5, 0.7, -0.8))));
                o.light = GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.24 + moon + warm + _Glow; o.normal = n;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 light = i.light + Extra(i.away + _WorldSpaceCameraPos, normalize(i.normal));
                return half4(Fog(tex2D(_MainTex, i.uv).rgb * _Color.rgb * light, i.away), 1);
            }
            ENDHLSL
        }
    }
}
