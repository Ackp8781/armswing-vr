// The eyes in the black goo, all of them in one mesh (GooShape.Eyes). They do not glow: they are only wet, and lighter than what is round them.
Shader "Game/Goo eye"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-9" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Goo.hlsl"
            #define MANY 36
            float4 _Eyes[MANY * 3]; // of each: where its middle is and how big it is; where it looks and how far it is open; which way it faces, and a number that is different for each
            struct Input { float4 at : POSITION; float4 what : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 away : TEXCOORD0; half3 normal : TEXCOORD1; half3 look : TEXCOORD2; half3 what : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int i = (int)(v.what.y + 0.5) * 3; float4 mid = _Eyes[i], look = _Eyes[i + 1], way = _Eyes[i + 2]; float r = mid.w, any = way.w; float3 n = way.xyz, d, normal; half shade = 1;
                float3 up = abs(n.y) > 0.8 ? float3(sin(any * 40), 0, cos(any * 40)) : float3(sin(any * 40) * 0.4, 1, cos(any * 40) * 0.4), x = normalize(cross(up, n)), y = cross(n, x);
                // how far the lids are open, as angles up and down from the middle
                float over = lerp(-0.10, 0.95 - 0.35 * frac(any * 7.3), look.w), low = lerp(0.12, 0.72 - 0.25 * frac(any * 3.1), look.w);
                if (v.what.x < 0.5) { d = x * v.at.x + y * v.at.y + n * v.at.z; normal = d; d *= r; float a = atan2(v.at.y, max(0.02, v.at.z)); shade = smoothstep(over + 0.10, over - 0.42, a) * smoothstep(-low - 0.10, -low + 0.30, a); }
                else if (v.what.x < 2.5)
                {
                    float side = v.at.z, from = (side > 0 ? over : low) + 0.07 * sin(v.at.x * 3 + any * 50) * look.w, a = lerp(from, 2.2, v.at.y) * side, s = sin(v.at.x);
                    d = x * cos(v.at.x) + s * (y * sin(a) + n * cos(a)); normal = d; d *= r * lerp(1.03, v.what.z, s);
                }
                else
                {
                    float3 out_ = x * cos(v.at.x) + y * sin(v.at.x); float k = v.at.y; d = (out_ * lerp(1.03, 2.0 + 0.30 * sin(v.at.x * 3 + any * 30) + 0.2 * sin(v.at.x * 5 - any * 20), k) + n * (0.42 - 0.70 * smoothstep(0, 0.7, k) - 1.9 * max(0, k - 0.6))) * r; normal = normalize(lerp(out_ * 0.8 + n * 0.5, n, smoothstep(0, 0.6, k)));
                }
                float3 w = mid.xyz + d; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.away = w - _WorldSpaceCameraPos; o.normal = normal; o.look = look.xyz; o.what = half3(v.what.x < 0.5 ? 0 : 1, any, shade); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 eye = -normalize(i.away), n = normalize(i.normal), c; float3 at = i.away + _WorldSpaceCameraPos;
                if (i.what.x > 0.5) { if (dot(n, eye) < 0) n = -n; c = Goo(at, Rippled(n, float3(at.x - 3000, at.y, at.z), _SkyTime, 0.7), eye, 0, 0.7); return half4(Grain(Fog(c, i.away), i.pos.xy), 1); }
                half far_ = sqrt(max(0, 2 - 2 * dot(n, i.look))), any = i.what.y; float3 s = n * 9 + any * 30; // how far from the middle of the iris
                half vein = abs(sin(s.x * 1.7 + 2 * sin(s.y * 1.3 + 1.1 * s.z)) + sin(s.y * 1.9 + 2 * sin(s.z * 1.6 - s.x)));
                half3 white = lerp(half3(0.40, 0.36, 0.27), half3(0.30, 0.035, 0.022), saturate(smoothstep(0.34, 0.04, vein) * smoothstep(0.45, 1.05, far_) + 0.55 * smoothstep(0.8, 1.6, far_)));
                // amber, dark brown, or nearly white with a small pupil
                half pick = frac(any * 5.7), ring = 0.50 + 0.06 * sin(any * 60), hole = pick > 0.8 ? 0.11 : 0.20 + 0.05 * sin(_SkyTime * 0.7 + any * 9);
                half3 iris = pick > 0.8 ? half3(0.30, 0.31, 0.30) : pick > 0.35 ? half3(0.055, 0.018, 0.005) : half3(0.19, 0.085, 0.012); iris *= 0.65 + 0.35 * sin(atan2(dot(n, cross(i.look, half3(0, 1, 0))), dot(n, half3(0, 1, 0)) - i.look.y * dot(n, i.look)) * 21) * smoothstep(hole, ring, far_); iris *= 1 - 0.75 * smoothstep(ring - 0.14, ring, far_);
                c = lerp(white, iris, smoothstep(ring + 0.025, ring - 0.025, far_)); c *= 1 - 0.98 * smoothstep(hole + 0.02, hole - 0.02, far_);
                c = c * i.what.z * (_SkyLight.rgb + Extra(at, n)) + Wet(at, n, eye, 160) * 0.9 * i.what.z + Wet(at, n, eye, 20) * 0.02;
                return half4(Grain(Fog(c, i.away), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
