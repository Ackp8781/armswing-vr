// The playground. Moonlight and lamp light are baked into the corners; the few moving lights are added.
Shader "Game/Map"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} [Enum(Off,0,Back,2)] _Cull ("Cull", Float) = 2 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            sampler2D _MainTex;
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 light : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 color : TEXCOORD1; float3 away : TEXCOORD2; half3 light : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.color = GammaToLinearSpace(v.color.rgb);
                float4 l = v.light * v.light * 4; o.light = l.rgb + LAMP * l.a * _LampPower;
                o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(cross(ddy(i.away), ddx(i.away))); // the flat side facing you
                n = dot(n, i.away) > 0 ? -n : n;
                half3 light = i.light + Extra(i.away + _WorldSpaceCameraPos, n);
                return half4(Fog(tex2D(_MainTex, i.uv).rgb * i.color * light, i.away), 1);
            }
            ENDHLSL
        }
    }
}
