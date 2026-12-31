// The scratched name and the bar of the loading screen. The alpha of the picture says when a spot appears: 0 at once, 1 at the very end.
// Black in the picture is clear. Always drawn on top.
Shader "Game/Sign"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} _Done ("How much of it is there", Range(0,1)) = 1 _Show ("Brightness", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            sampler2D _MainTex; half _Done, _Show;
            struct Vert { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Vert v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 p = tex2D(_MainTex, i.uv);
                half3 c = p.rgb * saturate((_Done - p.a) * 60 + 1) * _Show;
                return half4(c, saturate(max(c.r, max(c.g, c.b)) * 4));
            }
            ENDHLSL
        }
    }
}
