// Black, all around your head. It hides everything that was drawn before it, also from what is drawn after it: the depth starts anew.
Shader "Game/Dark"
{
    Properties { [MainColor] _Color ("Colour, its alpha is how much it hides", Color) = (0,0,0,1) }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite On ZTest Always Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            half4 _Color;
            struct Vert { float4 at : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Vert v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at);
                #if defined(UNITY_REVERSED_Z)
                o.pos.z = 0; // as far away as can be
                #else
                o.pos.z = o.pos.w;
                #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
