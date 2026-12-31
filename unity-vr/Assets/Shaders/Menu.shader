// The menu, its text and its pointers. Its pictures get darker when the light fails (_MenuLight), its text does not. Always drawn on top, so it can never be stuck inside a wall.
Shader "Game/Menu"
{
    Properties { _MainTex ("Shape", 2D) = "white" {} [MainColor] _Color ("Color", Color) = (1,1,1,1) _Picture ("1: the colours of the picture count, 0: only its shape", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            sampler2D _MainTex; half4 _Color; half _Picture, _MenuLight;
            struct Vert { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Vert v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o;
            }
            half4 frag(Mid i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); half4 c = tex2D(_MainTex, i.uv); return half4(_Color.rgb * lerp(1, c.rgb * _MenuLight, _Picture), _Color.a * c.a); }
            ENDHLSL
        }
    }
}
