// The night sky: the moon behind drifting clouds, and black shapes on the horizon.
Shader "Game/Sky"
{
    Properties { _Moon ("Moon", 2D) = "black" {} _Skyline ("Horizon, white is solid", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+400" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Sky.hlsl"
            sampler2D _Moon, _Skyline;
            struct Input { float4 at : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.dir = v.at.xyz; o.pos = FarAway(v.at.xyz); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 dir = normalize(i.dir); half3 haze = Haze(dir), c = haze; float m = saturate(dot(dir, MOON)); half thick = Cloud(dir); // m needs all its digits for the high powers
                half ring = pow(m, 700) * 0.50 + pow(m, 90) * 0.085 + pow(m, 14) * 0.032 + pow(m, 4) * 0.010; ring *= _MoonOn;     // light round the moon
                float3 side = normalize(cross(float3(0, 1, 0), MOON)), top = cross(MOON, side); float2 at = float2(dot(dir, side), dot(dir, top)) / 0.150;
                half4 moon = tex2Dlod(_Moon, float4(at + 0.5, 0, 0)) * (all(abs(at) < 0.5) && m > 0.5);
                c = lerp(c + half3(0.55, 0.72, 1.0) * ring * 0.55, moon.rgb * half3(1.0, 0.97, 0.92) * 0.95, moon.a * _MoonOn);
                // the sun is a pale disc behind the mist
                float s = saturate(dot(dir, _SunDir.xyz)); half disc = smoothstep(0.99965, 0.99978, s); half3 sun = _SunGlow.rgb * (pow(s, 900) * 2.5 + pow(s, 60) * 0.7);
                c += sun + _SunGlow.rgb * disc * 5;
                // thin edges catch the moon, the thick middle stays dark
                half3 cloud = haze * 1.15 + half3(0.0035, 0.0050, 0.0080) + half3(0.62, 0.78, 1.0) * ring * (1.35 - thick) + half3(0.0130, 0.0185, 0.0280) * (1 - thick) * (1 - _Day) + (sun + _SunGlow.rgb * disc * 2.5) * (1.2 - thick) - haze * _Day * (0.42 * thick) + _Flash * half3(0.10, 0.12, 0.17) * (0.3 + thick) * saturate(dir.x * 0.6 - dir.z * 0.6 + 0.4);
                c = lerp(c, cloud, thick * (0.94 - 0.40 * pow(m, 260)));
                c = haze + (c - haze) * 0.16; // the clouds let hardly anything through
                half solid = tex2Dlod(_Skyline, float4(atan2(dir.x, dir.z) / 6.2831853 + 0.5, asin(dir.y) / 0.3927, 0, 0)).r * step(abs(dir.y - 0.19), 0.191);
                c = lerp(c, haze * lerp(lerp(0.36, 1, saturate(_Fog.x * 14)), 1, saturate(-dir.y * 14)), max(solid, step(dir.y, 0)));
                return half4(Grain(Dread(c), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
