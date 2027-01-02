// The hands that come out of the black goo, all of them in one mesh (GooShape.Hands). Each one is bent here: an arm that flows out of the wall, a palm, and fingers that close.
Shader "Game/Goo hand"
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
            #include "Blood.hlsl"
            #include "Goo.hlsl"
            #define MANY 24
            // Of each: where it comes out and how thick it is there; which way out of the wall, and how big the hand is; where its wrist is and how far the fingers are closed;
            // where the fingers point, and whose arm it was: 0 its own, 1 that of a monkey it has eaten; where the thumb is not, and 1 or -1 for a right or a left hand
            float4 _Hands[MANY * 5];
            float4 _Head; // where your head is, and how far they stay away from the middle of it: nothing of them gets so near to your eyes that it would be cut open
            struct Input { float4 at : POSITION; float4 what : TEXCOORD0; float4 more : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 away : TEXCOORD0; half3 normal : TEXCOORD1; half3 what : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int i = (int)(v.what.y + 0.5) * 5; float4 root = _Hands[i], out_ = _Hands[i + 1], wrist = _Hands[i + 2], way = _Hands[i + 3], right = _Hands[i + 4]; float size = out_.w, side = right.w; float3 f = way.xyz, up = cross(f, right.xyz), w, n; half along = 1;
                if (v.what.x < 0.5)
                {
                    // from: 1 where it comes out of the goo, and it flows out wide there
                    float u = v.at.x, k = 1 - u, far_ = distance(root.xyz, wrist.xyz), from = exp(-13 * max(0, u * far_ - 0.14)); along = u; float3 a = root.xyz, b = a + out_.xyz * far_ * 0.42, d = wrist.xyz, c = d - f * far_ * 0.36;
                    float3 mid = a * (k * k * k) + b * (3 * k * k * u) + c * (3 * k * u * u) + d * (u * u * u), go = normalize((b - a) * (k * k) + (c - b) * (2 * k * u) + (d - c) * (u * u) + 1e-5);
                    float3 x = lerp(right.xyz - out_.xyz * dot(right.xyz, out_.xyz) + 1e-3, right.xyz, u); x = normalize(x - go * dot(x, go)); float3 y = cross(go, x);
                    // it is not the same all along: lumps run down it, and where it is long it gets thin
                    float thick = size * (0.030 + 0.016 * k) * (1 + 0.30 * sin(u * 19 + root.x * 7 - _SkyTime * 2.3) * k + 0.16 * sin(u * 47 + root.z * 9 - _SkyTime * 3.1)) * lerp(1, 0.72, saturate(far_ * 0.5) * 4 * u * k) + root.w * from;
                    float fits = smoothstep(0.80, 1, u); float2 r = lerp(thick, float2(0.0265, 0.0215) * size, fits); // at its end it is as wide as the hand there
                    n = x * cos(v.at.y) + y * sin(v.at.y); w = mid + x * (cos(v.at.y) * r.x) + y * (sin(v.at.y) * r.y); n = normalize(lerp(n, out_.xyz, from * 0.85));
                }
                else if (v.what.x < 1.5) { w = wrist.xyz + (right.xyz * (v.at.x * side) + up * v.at.y + f * v.at.z) * size; n = normalize(right.xyz * (v.more.x * side) + up * v.more.y + f * v.more.z); }
                else
                {
                    // a finger bends like a tentacle, the same all along, except in the palm
                    float a = v.more.x * side, close = max(0.02, wrist.w * (abs(v.more.x) > 0.9 ? 1.9 : 3.3)), b = close * max(0, v.at.y - 0.15) / 0.85, long_ = v.more.y * 0.85 / close, in_ = v.more.y * min(v.at.y, 0.15); float3 d = f * cos(a) + right.xyz * sin(a), x = right.xyz * cos(a) - f * sin(a), y = up * cos(b) + d * sin(b);
                    n = x * cos(v.what.z) + y * sin(v.what.z); w = wrist.xyz + (right.xyz * (v.at.x * side) + f * v.at.z + d * (in_ + sin(b) * long_) - up * ((1 - cos(b)) * long_) + n * v.what.w) * size;
                }
                if (size < 0.01) { w = root.xyz; }
                float3 off = w - _Head.xyz; float d2 = dot(off, off) + 1e-6, r2 = _Head.w * _Head.w + 1e-6; w = _Head.xyz + off * sqrt(1 + r2 * exp(-0.7 * d2 / r2) / d2);
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.away = w - _WorldSpaceCameraPos; o.normal = n; o.what = half3(way.w * smoothstep(0.25, 0.6, along), along, frac(root.x * 3.7)); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 eye = -normalize(i.away), n = normalize(i.normal); if (dot(n, eye) < 0) n = -n; float3 at = i.away + _WorldSpaceCameraPos, p = float3(at.x - 3000, at.y, at.z); n = Rippled(n, p * 1.7, _SkyTime, 0.8);
                half rim = 1 - saturate(dot(n, eye)); half3 c = Goo(at, n, eye, 0, 0.35) + Extra(at, n) * (0.003 + 0.07 * rim * rim) * smoothstep(0.1, 0.5, i.what.y); // a little lighter than the goo behind it
                half3 r = reflect(-eye, n); half shine = saturate(dot(r, half3(0.30, 0.90, 0.32))); shine *= shine; shine *= shine; shine *= shine; c += saturate(1.3 - length(i.away) * 0.6) * smoothstep(0.1, 0.5, i.what.y) * (0.0012 + 0.040 * rim * rim * rim + 0.075 * shine * shine * shine) * half3(0.66, 0.74, 0.80); // and those that are right in front of you can be seen without any lamp
                c *= 0.72 + 0.42 * sin(p.x * 17 + 2.3 * sin(p.y * 9 + _SkyTime * 0.9) + p.z * 7) * sin(p.z * 19 + 2.1 * sin(p.y * 7 - _SkyTime * 0.7) - p.x * 6); // it runs down them, thick here and thin there
                if (i.what.x > 0.01)
                {
                    // fur that can still be seen through what runs down it, and blood
                    half run = sin(p.x * 31 + 2 * sin(p.y * 13)) + sin(p.z * 29 + 2 * sin(p.y * 11 + 1)) + 0.9 * sin(p.y * 17 + p.x * 9), own = i.what.x * smoothstep(-0.7, 0.5, run); half3 fur = lerp(half3(0.060, 0.026, 0.012), Red(0.7), smoothstep(0.5, 1.7, run));
                    c = lerp(c, fur * (_SkyLight.rgb + Extra(at, n)) * 2 + Wet(at, n, eye, 24) * 0.10, own);
                }
                return half4(Grain(Fog(c, i.away), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
