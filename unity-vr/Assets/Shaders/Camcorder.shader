// The picture of an old video camera, laid over everything. _Marks 1: the letters. 0: the tape itself, with lines, grain, dark corners and disturbances.
// It hangs two metres in front of the head, the same for both eyes, so it never swims or doubles.
Shader "Game/Camcorder"
{
    Properties { _MainTex ("Letters", 2D) = "black" {} _Marks ("1: letters, 0: tape", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Overlay+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Marks;
            float4 _Tape; // how much of all this there is; how disturbed the tape is; where the disturbance is (height); a number that changes 12 times a second
            struct Vert { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            float Dice(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            Mid vert(Vert v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = v.at.xy; // the letters slip sideways where the tape is disturbed
                v.at.x += _Marks * _Tape.y * 0.05 * exp(-abs(v.at.y - _Tape.z) * 9);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; return o;
            }
            float4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_Marks > 0.5) { half4 c = tex2D(_MainTex, i.uv) * 0.85; return half4(c.rgb * c.a, c.a) * _Tape.x; }
                float r = length(i.p * float2(1, 1.12));
                float dark = 0.78 * smoothstep(0.60, 1.20, r);
                float rows = 0.5 + 0.5 * sin(i.p.y * 780);
                dark = 1 - (1 - dark) * (1 - 0.12 * rows);
                float grain = Dice(floor(i.p * float2(240, 380)) + _Tape.w * 17.0 + 700);
                // black is never quite black on a tape
                float3 light = float3(0.0030, 0.0042, 0.0050) + 0.0075 * grain * grain;
                // the disturbance: short white streaks in a narrow band
                float off = abs(i.p.y - _Tape.z), band = _Tape.y * smoothstep(0.075, 0.0, off);
                float row = floor(i.p.y * 190), streak = Dice(float2(floor(i.p.x * 9 + Dice(float2(row, _Tape.w)) * 20), row + _Tape.w * 7.0) + 300);
                light += band * smoothstep(0.62, 1.0, streak) * 0.22; dark = lerp(dark, 1, band * 0.35);
                return float4(light * (1 - 0.8 * smoothstep(0.6, 1.15, r)), dark) * _Tape.x;
            }
            ENDHLSL
        }
    }
}
