// Blood in the air. Each drop knows where and when it starts, how fast it flies and when it lands; the rest is worked out here from the time.
// Drops are drawn long along the way they fly. The big soft ones are mist: they slow down, grow and fade.
Shader "Game/Drops"
{
    Properties { _Veins ("Veins, blotches, runs, grain", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Blood.hlsl"
            float _Now; sampler2D _Veins;
            // when: start, seconds in the air, size, and 1 for mist
            struct Input { float4 at : POSITION; float3 speed : NORMAL; float2 corner : TEXCOORD0; float4 when : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; float3 away : TEXCOORD1; half3 up : TEXCOORD2; half3 side : TEXCOORD3; half fade : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float age = _Now - v.when.x; if (age < 0 || age > v.when.y) { o.pos = float4(2, 2, 2, 1); return o; }
                float3 speed = v.speed, at = v.at.xyz; float size = v.when.z;
                if (v.when.w > 0.5) { at += speed * (1 - exp(-3 * age)) / 3 - float3(0, 0.12, 0) * age * age; size *= 0.5 + 1.6 * age / v.when.y; }
                else { at += speed * age - float3(0, 4.9, 0) * age * age; speed.y -= 9.8 * age; }
                float3 world = mul(unity_ObjectToWorld, float4(at, 1)).xyz, away = world - _WorldSpaceCameraPos; speed = mul((float3x3)unity_ObjectToWorld, speed);
                size *= saturate((length(away) - 0.15) * 2.5); // none hangs right before your eyes
                if (v.when.w > 0.5) { o.up = UNITY_MATRIX_V[1].xyz; o.side = UNITY_MATRIX_V[0].xyz; world += (o.up * v.corner.y + o.side * v.corner.x) * size; o.fade = 0.42 * (1 - age / v.when.y); }
                else
                {
                    float fast = length(speed); o.up = speed / max(fast, 0.01); o.side = normalize(cross(o.up, away) + 0.0001);
                    world += o.up * v.corner.y * (size * 0.8 + min(fast * 0.007, size * 4)) + o.side * v.corner.x * size * 0.62; o.fade = 1;
                }
                o.uv = float3(v.corner, v.when.w + frac(v.when.x * 37)* 0.4); o.pos = mul(UNITY_MATRIX_VP, float4(world, 1)); o.away = world - _WorldSpaceCameraPos;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = dot(i.uv.xy, i.uv.xy); clip(1 - r); half3 view = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos; half moon = Moonlight(at);
                half3 lamp = LAMP * Ground(at.xz).x * (0.45 * _LampPower * _Night), n = i.uv.x * i.side + i.uv.y * i.up + sqrt(1 - r) * view;
                half3 light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 + (_SkyLight.rgb - SKYLIGHT) * _Night) + Extra(at, n) + _Direct.rgb * 0.85 * moon * saturate(dot(n, _LightDir.xyz) * 0.6 + 0.4) + lamp;
                if (i.uv.z >= 1) { half a = (1 - r) * saturate((1 - r) * 1.3 + tex2D(_Veins, i.uv.xy * 0.23 + i.uv.z * 7).g * 2.2 - 1.25); return half4(Fog(Red(0.7) * light * 1.3, i.away), a * i.fade); }
                return half4(Fog(Red(0.35 + i.uv.z) * light + Shine(n, view, i.away, moon, lamp, 0.09), i.away), saturate((1 - r) * 5));
            }
            ENDHLSL
        }
    }
}
