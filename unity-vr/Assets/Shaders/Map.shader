// _Break: the world falls apart (Escape.cs). Corners jump to a coarse grid, whole blocks of it rise and slip, and pictures turn into plain colours. Blocks that come loose tear off from each other. Never close to you, or you would lose your footing, and never at the way out or on your way to it.
// The playground. Sky light and lamp light are baked into the corners, on the ground into a picture; moonlight with its shadows and the few moving lights are added.
Shader "Game/Map"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} [Enum(Off,0,Back,2)] _Cull ("Cull", Float) = 2 _Ground ("1: ground, 2: grass on it", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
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
            sampler2D _MainTex; half _Ground;
            float _BreakTick; float4 _Mouth; // a number that changes two and a half times a second; where the way out is
            float3 Dice(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            // w: a place in the world, which is moved. Returns how much of its picture is gone, and a number of its block once that is loose.
            half2 Shatter(inout float3 w)
            {
                float2 way = _Mouth.xz - _TorchPos.xz, off = w.xz - _TorchPos.xz; off -= way * saturate(dot(off, way) / max(dot(way, way), 0.01));
                half far_ = smoothstep(2.0, 5, length(off)) * smoothstep(5, 10, distance(w.xz, _Mouth.xz)), much = _Break * far_;
                float3 cell = floor(w / 3.2), d = Dice(cell + 71), now = Dice(cell + _BreakTick * 7 + 13); float grid = 0.02 + 1.15 * much;
                half loose = saturate((much * 1.45 - d.x) * 3);
                w = lerp(w, round(w / grid) * grid, saturate(much * 3));
                float3 mid = (cell + 0.5) * 3.2, r = w - mid; float s, c; sincos((d.z - 0.5) * loose * much * 5, s, c); r.xy = float2(r.x * c - r.y * s, r.x * s + r.y * c); w = mid + r; // loose blocks roll over
                w.y += loose * loose * (0.6 + 12 * d.y * much); w += (now - 0.5) * loose * 1.8; w.xz += (d.yz - 0.5) * loose * much * 9;
                return half2(saturate(much * 2.2 - d.z * 0.9), loose > 0.02 ? 0.1 + d.x : 0);
            }
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 light : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 color : TEXCOORD1; float3 away : TEXCOORD2; half4 light : TEXCOORD3; float block : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = mul(unity_ObjectToWorld, v.at).xyz; half2 plain = 0;
                UNITY_BRANCH if (_Break > 0.001) { plain = Shatter(w); o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); } else o.pos = UnityObjectToClipPos(v.at);
                o.uv = v.uv; o.color = GammaToLinearSpace(v.color.rgb);
                o.light = half4(v.light.xyz, plain.x); // sky, moon, lamps
                o.block = plain.y;
                o.away = w - _WorldSpaceCameraPos;
                return o;
            }
            // While the world ends: arrows of light on the ground that run from your feet to the way out.
            half3 Arrows(float3 at, half up)
            {
                float2 way = _Mouth.xz - _TorchPos.xz, off = at.xz - _TorchPos.xz; float far_ = max(length(way), 0.1); way /= far_;
                float along = dot(off, way), side = abs(off.x * way.y - off.y * way.x), k = frac((along + side * 1.1 - _Time.y * 4) / 2.6);
                return half3(1, 0.16, 0.08) * (0.75 * smoothstep(0.85, 0.7, side) * smoothstep(0.9, 1.6, along) * step(along, far_) * smoothstep(0, 0.06, k) * smoothstep(0.42, 0.36, k) * saturate(up * 4 - 2) * saturate(2 - at.y * 3));
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_Break > 0.001) clip(0.0005 - fwidth(i.block)); // what would hang between two blocks
                float3 n = normalize(cross(ddy(i.away), ddx(i.away))); // the flat side facing you
                n = dot(n, i.away) > 0 ? -n : n;
                if (_Ground > 1.5) n = half3(0, 1, 0);
                float3 at = i.away + _WorldSpaceCameraPos; half rise = 1;
                if (_Ground > 0.5 && _Ground < 1.5) { n = normalize(half3(n.x * 2.6, n.y, n.z * 2.6)); rise = lerp(0.50, 1.20, saturate(at.y * 5.5)); } // the bumps are low: their slopes and hollows are drawn stronger
                half2 g = Ground(at.xz);
                half on = saturate(n.y * 5 - 3) * max(saturate(_Ground), saturate(2 - at.y * 12)) * (max(abs(at.x), abs(at.z)) < 62), sky = lerp(i.light.x, g.y * g.y, on), lamp = lerp(i.light.z, g.x, on);
                half own = i.block > 0.05 ? saturate(i.block - 0.1) * 0.16 * _Break : 0; // loose blocks have a pale light of their own, some more than others, and the fog hides them less
                half3 light = own * (0.45 + 0.55 * saturate(n.y * 0.5 + 0.5 + n.x * 0.35)) + _SkyLight.rgb * sky * (1 + 3 * _Flash) + _Direct.rgb * saturate(dot(n, _LightDir.xyz)) * Moonlight(at + n * 0.07) + LAMP * lamp * _LampPower + Extra(at, n);
                return half4(Grain(Fog(lerp(tex2D(_MainTex, i.uv).rgb, 0.42, i.light.w) * i.color * light * rise, i.away * (own > 0 ? 0.55 : 1)), i.pos.xy) + (_Mouth.w > 0.5 ? Arrows(at, n.y) : 0), 1);
            }
            ENDHLSL
        }
    }
}
