// The mark round the way out (Escape.cs): seen through everything, and the only thing that keeps its colour while the world falls apart.
Shader "Game/Exit"
{
    Properties { _Color ("Colour", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One One, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            half4 _Color;
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; half k : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v) { Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = UnityObjectToClipPos(v.at); o.k = v.uv.x; return o; }
            half4 frag(Mid i) : SV_Target { return half4(_Color.rgb * _Color.a * i.k * i.k, 1); }
            ENDHLSL
        }
    }
}
