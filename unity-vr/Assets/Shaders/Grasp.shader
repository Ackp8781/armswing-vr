// What you see while something else has your body. _Kind 0: darkness with veins that closes in from the edges. 1: letters and bars.
// 2: a picture with its own colours, soft at its edges. It hangs two metres in front of the head like the picture of the old camera, the same for both eyes. Nothing in it flashes; it only swells slowly.
Shader "Game/Grasp"
{
    Properties { _MainTex ("Veins or letters", 2D) = "white" {} _Kind ("1: letters, 0: darkness", Float) = 0 _Color ("Colour", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue" = "Overlay+120" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Kind; half4 _Color;
            float4 _Grasp; // how strong it is; black over everything; the beat of the heart; not used
            struct Vert { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Vert v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = v.at.xy; o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; return o;
            }
            float4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_Kind > 1.5) { half2 e = smoothstep(0, 0.12, i.uv) * smoothstep(0, 0.12, 1 - i.uv); half a = e.x * e.y * _Color.a; return half4(tex2D(_MainTex, i.uv).rgb * half3(1, 0.93, 0.90) * a, a); }
                if (_Kind > 0.5) { half a = tex2D(_MainTex, i.uv).a * _Color.a; return half4(_Color.rgb * a, a); }
                float r = length(i.p * float2(1, 1.12));
                half4 v = tex2D(_MainTex, i.p * 0.75 + 0.37);
                float edge = r + 0.10 * _Grasp.z + 0.22 * (v.g - 0.3), dark = _Grasp.x * smoothstep(0.42, 0.98, edge);
                float3 blood = float3(0.085, 0.003, 0.002) * (0.35 + 0.65 * _Grasp.z) + float3(0.22, 0.01, 0.006) * smoothstep(0.35, 0.9, v.r);
                float3 light = blood * dark * smoothstep(1.35, 0.5, r);
                return float4(light * (1 - _Grasp.y), max(dark * 0.94, _Grasp.y));
            }
            ENDHLSL
        }
    }
}
