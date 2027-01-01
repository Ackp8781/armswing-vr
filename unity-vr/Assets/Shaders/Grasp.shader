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
            float4 _Grasp; // how strong it is; black over everything; the beat of the heart; how much you are hunted
            float4 _Hunt; // how near it is, 0 to 1; how far the streaks have run; the beat of your own heart; 1 when it is only your own pain, and nothing races at you
            float Dice(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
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
                // hunted: red closes in with veins that swell with the heart, and streaks race in from the edges. The middle stays free
                if (_Grasp.w > 0.003)
                {
                    float beat = _Hunt.z, rim = smoothstep(0.62 - 0.20 * _Hunt.x - 0.05 * beat, 1.10 - 0.12 * _Hunt.x, r + 0.20 * (v.g - 0.3));
                    float vein = smoothstep(0.30, 0.85, v.r) * smoothstep(0.34, 0.80, r);
                    float turn = (atan2(i.p.y, i.p.x) / 6.2831853 + 0.5) * 150, ray = floor(turn), side = abs(frac(turn) - 0.5) * 2;
                    float run = frac(Dice(float2(ray, 3)) + _Hunt.y * (0.6 + 0.5 * Dice(float2(ray, 9)))), head = lerp(1.25, 0.42, run);
                    float streak = step(0.45, Dice(float2(ray, 21))) * smoothstep(1, 0.2, side) * smoothstep(head, head + 0.22, r) * smoothstep(head + 0.70, head + 0.22, r) * smoothstep(0, 0.15, run) * smoothstep(1, 0.7, run);
                    streak *= 1 - _Hunt.w;
                    float cover = saturate(rim * 0.72 + vein * (0.30 + 0.25 * beat) + streak * 0.30) * _Grasp.w;
                    float3 red = lerp(float3(0.16, 0.003, 0.002), float3(0.42, 0.012, 0.006), saturate(vein * 0.8 + streak)) * (0.8 + 0.2 * beat) * smoothstep(1.5, 0.75, r);
                    light = light * (1 - cover) + red * cover; dark = 1 - (1 - dark) * (1 - cover);
                }
                return float4(light * (1 - _Grasp.y), max(dark * 0.94, _Grasp.y));
            }
            ENDHLSL
        }
    }
}
