// The monster: its wrinkles catch the dying lamp above it, the moon, the coloured glows and your torch. The alpha of the picture says how wet it is.
Shader "Game/Monster"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} _Relief ("Wrinkles", 2D) = "bump" {} _Over ("Lamp above it, w is its power", Vector) = (0,6,0,1)
        _Sky ("How much light it gets from the night sky", Float) = 1 _Sink ("Black below the first height, all there above the second", Vector) = (-1000,-999,0,0)
        [Toggle(BLOODY)] _Bloody ("Covered in blood", Float) = 0 _Blood ("How much of it", Range(0,1)) = 1 _Veins ("Veins, blotches, runs, grain", 2D) = "black" {} }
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
            #include "Blood.hlsl"
            sampler2D _MainTex, _Relief, _Veins; float4 _Sink; half _Sky, _Blood;
            float4 _Gulp, _Throat; // drawn into a hole, see Nest.cs: where it is and how much of it happens; which way in, and how narrow the body gets there
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; half3 normal : TEXCOORD2; half3 along : TEXCOORD3; half3 across : TEXCOORD4; half out_ : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.out_ = 1;
                float3 w = mul(unity_ObjectToWorld, v.at).xyz;
                if (_Gulp.w > 0)
                {
                    // the closer to the hole, the narrower; what is through it is not drawn
                    float3 off = w - _Gulp.xyz; float before = -dot(off, _Throat.xyz); float3 aside = off + _Throat.xyz * before;
                    w = _Gulp.xyz - _Throat.xyz * before + aside * lerp(1, lerp(_Throat.w, 1, smoothstep(0, 1.15, before)), _Gulp.w); o.out_ = lerp(1, before, _Gulp.w); o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                }
                o.away = w - _WorldSpaceCameraPos;
                o.normal = UnityObjectToWorldNormal(v.normal); o.along = UnityObjectToWorldDir(v.tangent.xyz);
                o.across = cross(o.normal, o.along) * v.tangent.w * unity_WorldTransformParams.w;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(i.out_); half3 bump = tex2D(_Relief, i.uv).xyz * 2 - 1; half4 paint = tex2D(_MainTex, i.uv);
                half3 n = normalize(bump.x * i.along + bump.y * i.across + bump.z * i.normal), view = -normalize(i.away);
                #if BLOODY
                half4 v = tex2D(_Veins, i.uv * 3.1); half red = saturate((_Blood * 1.15 - v.g * 0.75 - v.b * 0.35) * 3.5); paint = lerp(paint, half4(Red(v.a) * (0.45 + 3 * dot(paint.rgb, half3(0.4, 0.4, 0.2))), 1), red * 0.92);
                #endif
                float3 at = i.away + _WorldSpaceCameraPos, to = _Over.xyz - at; float d2 = dot(to, to); half3 dir = to * rsqrt(d2);
                half3 light = (GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * (0.10 + 0.05 * n.y) + (_SkyLight.rgb - SKYLIGHT) * _Night * (0.55 + 0.25 * n.y)
                    + lerp(GammaToLinearSpace(half3(0.62, 0.75, 1.0)) * 0.34 * _MoonOn, _Direct.rgb * 0.8, _Day) * saturate(dot(n, _LightDir.xyz)) * Moonlight(at + n * 0.05)) * _Sky + Extra(at, n);
                half3 lamp = LAMP * (_Over.w * 17 / (1 + d2)); light += lamp * saturate(dot(n, dir));
                // shine: your torch sits at your eyes, so it shines straight back
                half cone = smoothstep(0.80, 0.965, dot(-view, _TorchDir.xyz));
                half back = saturate(dot(n, view)), over = saturate(dot(n, normalize(view + dir)));
                half3 shine = paint.a * (0.7 * _TorchColor.rgb * cone * pow(back, 40) / (1 + 0.075 * dot(i.away, i.away)) + lamp * pow(over, 32));
                return half4(Fog(paint.rgb * light + shine, i.away) * smoothstep(_Sink.x, _Sink.y, at.y), 1);
            }
            ENDHLSL
        }
    }
}
