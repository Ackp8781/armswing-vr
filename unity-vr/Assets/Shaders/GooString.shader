// The taut strands that the goo spins through the tunnel when it has somebody, all of them in one mesh (GooShape.Strings): black and wide where they come out of it, pale and wet where they are thin.
Shader "Game/Goo string"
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
            #define MANY 56
            // Of each: where it comes out of the goo, and how thick it is; where it ends, and how far it hangs through; how much it trembles, how much blood is on it, whether it ends in the goo again, and a number of its own
            float4 _Strings[MANY * 3];
            float4 _Head; // where your head is, and how far they stay away from the middle of it, as in GooHand.shader
            struct Input { float4 at : POSITION; float4 what : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 away : TEXCOORD0; half3 normal : TEXCOORD1; half3 what : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int i = (int)(v.what.y + 0.5) * 3; float4 a = _Strings[i], b = _Strings[i + 1], c = _Strings[i + 2]; float u = v.at.x, t = _SkyTime, any = c.w;
                float3 to = b.xyz - a.xyz; float long_ = length(to) + 1e-4; float3 f = to / long_, x = normalize(cross(f, abs(f.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), y = cross(f, x);
                float3 mid = a.xyz + to * u + (x * sin(t * (41 + 17 * any) + any * 30) + y * sin(t * (37 + 13 * any) + any * 50)) * (c.x * sin(3.14159 * u * (1 + floor(any * 3)))); mid.y -= b.w * 4 * u * (1 - u);
                // drops run along it, and it flows out of the goo
                float from = u * long_, left = (1 - u) * long_, drop = saturate(sin(from * 9 + any * 40 - t * 0.9)); drop *= drop; drop *= drop; drop *= drop;
                float foot = 0.050 * saturate(long_ * 2), thick = a.w * (1 + 0.25 * sin(from * 31 + any * 60) + 0.9 * drop) + foot * exp(-from * 13) + (c.z > 0.5 ? foot * exp(-left * 13) : a.w * 1.6 * exp(-left * 26));
                float3 n = x * cos(v.at.y) + y * sin(v.at.y), w = mid + n * thick, off = w - _Head.xyz; float d2 = dot(off, off) + 1e-6, r2 = _Head.w * _Head.w + 1e-6; w = _Head.xyz + off * sqrt(1 + r2 * exp(-0.7 * d2 / r2) / d2);
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.away = w - _WorldSpaceCameraPos; o.normal = n; o.what = half3(smoothstep(0.05, 0.42, c.z > 0.5 ? min(from, left) : from), c.y, any); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 eye = -normalize(i.away), n = normalize(i.normal); if (dot(n, eye) < 0) n = -n; float3 at = i.away + _WorldSpaceCameraPos, p = float3(at.x - 3000, at.y, at.z); half rim = 1 - saturate(dot(n, eye));
                // black goo runs down it here and there, and blood where somebody hangs on it
                half pale = i.what.x * smoothstep(-1.3, 0.2, sin(p.x * 13 + i.what.z * 20) + sin(p.y * 17 + p.z * 11)), red = saturate(i.what.y * 1.6 - 0.5 + 0.45 * sin(p.y * 29 + 2 * sin(p.x * 17)) + 0.35 * sin(p.z * 23 + p.x * 19)) * saturate(i.what.y * 4);
                half3 own = lerp(lerp(half3(0.0060, 0.0062, 0.0070), half3(0.33, 0.34, 0.29), pale), Red(0.8), red);
                half3 c = own * (_SkyLight.rgb + Extra(at, n)) * 1.6 + Wet(at, n, eye, 36) * lerp(0.10, 0.55, pale);
                c += own * saturate(1.5 - length(i.away) * 0.33) * (0.020 + 0.075 * rim * rim); // and those that are near can be seen without any lamp
                return half4(Grain(Fog(c, i.away), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
