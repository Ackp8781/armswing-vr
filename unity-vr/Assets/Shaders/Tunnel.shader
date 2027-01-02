// The endless tunnels (Tunnels.cs): brick and stone, the black water in them, and their lamps. There is no light but that of the nearest lamps and your torch.
Shader "Game/Tunnel"
{
    Properties { _MainTex ("Brick", 2D) = "white" {} _Stone ("Stone", 2D) = "white" {} [Enum(Wall,0,Water,1,Lamp,2)] _Kind ("What", Float) = 0 _Glow ("Glow", Color) = (0,0,0,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Goo.hlsl"
            sampler2D _MainTex, _Stone; half _Kind; half4 _Glow;
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; float3 away : TEXCOORD2; float3 spot : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = mul(unity_ObjectToWorld, v.at).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.uv = v.uv; o.color = v.color; o.away = w - _WorldSpaceCameraPos; o.spot = float3(v.at.x, v.at.y, -v.at.z); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 eye = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos;
                if (_Kind > 1.5) return half4(Grain(Fog(lerp(i.color.rgb * (0.02 + _Glow.rgb * 0.25), _Glow.rgb, i.color.a), i.away * 0.45), i.pos.xy), 1); // a burning lamp is seen from far away
                half3 c; half goo = 0; // how black it is here with what comes before the goo itself
                UNITY_BRANCH if (_Core.y > 0) { float3 spot = float3(at.x - 3000, at.y, -at.z); goo = Veins(spot, Deep(i.spot, spot)); }
                if (_Kind > 0.5)
                {
                    // slow rings on black water
                    float2 p = at.xz - float2(3000, 0); float t = _SkyTime; half2 s = half2(cos(p.x * 5.3 + p.y * 2.1 + t * 1.3) + cos(p.x * 11 - p.y * 7 - t * 1.9) * 0.6, cos(p.y * 6.1 - p.x * 1.7 - t * 1.1) + cos(p.y * 12 + p.x * 8 + t * 2.2) * 0.6);
                    half3 n = normalize(half3(s.x * 0.05, 1, s.y * 0.05)); half rim = 1 - saturate(eye.y); rim *= rim; c = half3(0.016, 0.021, 0.014) * (1 - goo) * Extra(at, half3(0, 1, 0)) + Wet(at, n, eye, 60) * (0.25 + 0.75 * rim);
                }
                else
                {
                    float3 n = normalize(cross(ddy(i.away), ddx(i.away))); n = dot(n, i.away) > 0 ? -n : n; // the flat side facing you
                    half3 stone = tex2D(_Stone, i.uv).rgb * half3(0.74, 0.80, 0.76); half damp = saturate(1 - at.y * 0.9) * (1 - i.color.a);
                    half3 look = lerp(stone * (1 - 0.45 * damp), tex2D(_MainTex, i.uv).rgb, i.color.a) * i.color.rgb * (1 - 0.97 * goo);
                    c = look * (_SkyLight.rgb + Extra(at, n)) + Wet(at, n, eye, 14) * look * (0.15 + 0.9 * damp); if (goo > 0.01) c += Wet(at, n, eye, 40) * (0.35 * goo);
                }
                return half4(Grain(Fog(c, i.away), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
