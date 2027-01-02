// The skin of a monkey that is breaking open. As long as nothing happens it looks exactly like Game/Monkey.
// Then things press against it from inside, black veins grow, the face changes twice, and blood soaks out of the tears.
Shader "Game/Torn"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} _Color ("Colour", Color) = (1,1,1,1) _Veins ("Veins, blotches, runs, grain", 2D) = "black" {}
        [Toggle(FACE)] _Face ("This is the face", Float) = 0 _Pain ("Second face", 2D) = "white" {} _Gone ("Third face, its alpha glows", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local FACE
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Blood.hlsl"
            sampler2D _MainTex, _Veins, _Pain, _Gone; half4 _Color;
            float4 _Press[3];                       // what presses from inside: the place on the resting body, and how far it comes out
            float _Now; half _Stage, _Vein;
            // lay: where the picture of the veins lies, when the blood gets here, how far it is from the middle of the chest in cm
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 lay : TEXCOORD1; float3 rest : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 lay : TEXCOORD1; float3 away : TEXCOORD2; half4 normal : TEXCOORD3; half3 light : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float out_ = 0;
                for (int k = 0; k < 3; k++) { float3 d = v.rest - _Press[k].xyz; out_ += _Press[k].w * exp(-dot(d, d) * 270); }
                v.at.xyz += v.normal * out_;
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.lay = v.lay;
                o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos;
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 warm = GammaToLinearSpace(half3(1.0, 0.72, 0.45)) * 0.10 * _LampPower * saturate(dot(n, normalize(half3(-0.5, 0.7, -0.8))));
                o.light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 * (1 + 2 * _Flash) + (_SkyLight.rgb - SKYLIGHT) * _Night * (0.75 + 0.25 * n.y)) + warm; o.normal = half4(n, saturate(out_ * 60));
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal.xyz), view = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos;
                half3 flat = normalize(cross(ddy(i.away), ddx(i.away))); flat *= sign(dot(flat, n) + 0.0001); n = normalize(lerp(n, flat, i.normal.w));
                half3 c = tex2D(_MainTex, i.uv).rgb * _Color.rgb; half4 v = tex2D(_Veins, i.lay.xy); half glow = 0;
                #if FACE
                half4 pain = tex2D(_Pain, i.uv), gone = tex2D(_Gone, i.uv); half last = saturate(_Stage - 1);
                c = lerp(lerp(c, pain.rgb * _Color.rgb, saturate(_Stage)), gone.rgb, last); glow = gone.a * last * 1.3;
                #else
                half grown = saturate((_Vein - i.lay.w + (v.g - 0.5) * 26) * 0.10);
                c = lerp(c, dot(c, half3(0.3, 0.45, 0.25)) * half3(0.55, 0.55, 0.62), grown * 0.60) * lerp(1, half3(0.07, 0.035, 0.06), saturate(v.r * 1.6) * grown);
                #endif
                half much = 0.94; float wet = saturate((_Now - i.lay.z + (v.g - 0.5) * 0.9 + (v.b - 0.5) * 0.7) * 4);
                #if FACE
                much = 0.55 * (1 - glow);
                #endif
                wet *= much; c = lerp(c, Red(v.g), wet);
                half moon = Moonlight(at + n * 0.05); half3 lamp = LAMP * Ground(at.xz).x * (0.45 * _LampPower * _Night);
                half3 light = i.light + Extra(at, n) + _Direct.rgb * 0.85 * saturate(dot(n, _LightDir.xyz)) * moon + lamp * saturate(n.y * 0.65 + 0.35);
                half3 rough = normalize(n + (half3(v.g, v.a, v.b) - 0.5) * 0.8);
                return half4(Fog(c * (light + glow) + Shine(rough, view, i.away, moon, lamp, 0.45) * wet * wet, i.away), 1);
            }
            ENDHLSL
        }
    }
}
