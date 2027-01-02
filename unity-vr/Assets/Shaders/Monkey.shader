// The monkeys and the orbs: cold moonlight, a warm glow from the other side and dim night light all round.
Shader "Game/Monkey"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} _Color ("Colour", Color) = (1,1,1,1) _Glow ("Glow", Float) = 0 _Mark ("Marked", Float) = 0
        [Toggle(BLOODY)] _Bloody ("An arm was torn off", Float) = 0 _Veins ("Veins, blotches, runs, grain", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local BLOODY
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            sampler2D _MainTex; half4 _Color; half _Glow, _Mark; float4 _Lump[4]; float _Lumps; // something crawls under the skin, see Nest.cs: where, in the world, and how far that is felt. The second one: how many
            #if BLOODY
            #include "Blood.hlsl"
            sampler2D _Veins; float4 _Soak; // how far the blood has come from the left and the right shoulder, in cm, and how much of it is on the left and the right hand, 0 to 1
            float4 _Touch[32]; float _Touched; // where this body was in a pool: places on the resting monkey, and how far the blood reaches from there. The second one: how many
            // lay: where the picture of the veins lies, and how far it is from either tear in cm. red: how much of either hand it is
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 lay : TEXCOORD1; float2 red : TEXCOORD2; float3 rest : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 light : TEXCOORD1; float3 away : TEXCOORD2; half3 normal : TEXCOORD3; float4 lay : TEXCOORD4; half3 red : TEXCOORD5; half lump : TEXCOORD6; UNITY_VERTEX_OUTPUT_STEREO };
            #else
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 light : TEXCOORD1; float3 away : TEXCOORD2; half3 normal : TEXCOORD3; half lump : TEXCOORD6; UNITY_VERTEX_OUTPUT_STEREO };
            #endif
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv;
                float3 w = mul(unity_ObjectToWorld, v.at).xyz; half3 n = UnityObjectToWorldNormal(v.normal); float much = 0, high = 0; float3 lean = 0;
                for (int q = 0; q < (int)_Lumps; q++)
                {
                    float3 off = w - _Lump[q].xyz; float k = saturate(1 - length(off) / _Lump[q].w); k = k * k * (3 - 2 * k); much = max(much, k); high = max(high, k * _Lump[q].w * 0.62); lean += off * k;
                }
                if (much > 0) { w += n * high; n = normalize(n + lean * 5); o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); }
                o.lump = much; o.away = w - _WorldSpaceCameraPos;
                half3 warm = GammaToLinearSpace(half3(1.0, 0.72, 0.45)) * 0.10 * _LampPower * saturate(dot(n, normalize(half3(-0.5, 0.7, -0.8))));
                o.light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 * (1 + 2 * _Flash) + (_SkyLight.rgb - SKYLIGHT) * _Night * (0.75 + 0.25 * n.y)) + warm + _Glow; o.normal = n;
                #if BLOODY
                o.lay = v.lay; float pool = -1; for (int k = 0; k < (int)_Touched; k++) pool = max(pool, 1 - distance(v.rest, _Touch[k].xyz) / _Touch[k].w); o.red = half3(v.red, pool);
                #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal); float3 at = i.away + _WorldSpaceCameraPos;
                // the moon, and the lamp that lights the ground here
                half3 light = i.light + Extra(at, n) + _Direct.rgb * 0.85 * saturate(dot(n, _LightDir.xyz)) * Moonlight(at + n * 0.05) + LAMP * Ground(at.xz).x * (0.45 * _LampPower * _Night) * saturate(n.y * 0.65 + 0.35);
                half3 skin = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                #if BLOODY
                half4 v = tex2D(_Veins, i.lay.xy); half h = tex2D(_Veins, i.uv * 2.6).g; float2 come = saturate((_Soak.xy - i.lay.zw + (v.g - 0.5) * 9 + (v.b - 0.5) * 10 * saturate(1.7 - i.lay.zw * 0.1)) * 0.9); half2 held = saturate((i.red.xy * _Soak.zw * 1.5 + (h - 0.5) * 1.8 - 0.55) * 3.5) * saturate(_Soak.zw * 4) * saturate(i.red.xy * 4);
                half2 spots = saturate((h - 0.57) * 8) * saturate((_Soak.xy * 2.4 - i.lay.zw) * 0.12); // what has splashed on the chest
                half wet = max(max(come.x, come.y), max(max(held.x, held.y), max(spots.x, spots.y))); wet = max(wet, saturate((i.red.z + 0.12 + (h - 0.5) * 0.9) * 5)) * 0.94; skin = lerp(skin, Red(v.g), wet);
                half3 c = Fog(skin * light + Shine(normalize(n + (half3(v.g, v.a, v.b) - 0.5) * 0.8), -normalize(i.away), i.away, Moonlight(at + n * 0.05), LAMP * Ground(at.xz).x * (0.45 * _LampPower * _Night), 0.45) * wet * wet, i.away);
                #else
                half3 c = Fog(skin * light, i.away);
                #endif
                // the skin is stretched thin over it, and the blood stands under it
                c = lerp(c, c * half3(0.62, 0.13, 0.13) + half3(0.006, 0, 0), saturate(i.lump * 1.4) * 0.8);
                // the one that is marked burns from its edges inwards, and no fog hides it
                half edge = 1 - saturate(dot(n, -normalize(i.away))); c = lerp(c, half3(1.0, 0.035, 0.02) * (0.10 + 0.9 * dot(skin, half3(0.3, 0.5, 0.2)) + 1.3 * edge * edge), _Mark);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
