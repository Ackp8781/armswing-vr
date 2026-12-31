// The playground. Its light is painted into the corners, so no lamps are calculated.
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            sampler2D _MainTex;
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 color : TEXCOORD1; float3 away : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.color = GammaToLinearSpace(v.color.rgb);
                o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos;
                return o;
            }
            half4 frag(Mid i) : SV_Target { return half4(Fog(tex2D(_MainTex, i.uv).rgb * i.color, i.away), 1); }
            ENDHLSL
        }
    }
}
