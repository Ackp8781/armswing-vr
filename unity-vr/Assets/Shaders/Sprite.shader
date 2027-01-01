// Lamp glow, the moon and the eyes: flat pictures that turn to face you.
Shader "Game/Sprite"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {} _Color ("Colour", Color) = (1,1,1,1)
        [Toggle] _Flat ("Lies still", Float) = 0
        [Toggle] _Fogged ("Fades in the fog", Float) = 1
        [Toggle] _Lamp ("Fails with the lamps", Float) = 0
        [Enum(Add,1,Blend,10)] _Dst ("Mix", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Blend SrcAlpha [_Dst], Zero One
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            sampler2D _MainTex; half4 _Color; half _Flat, _Fogged, _Lamp, _Halo;
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, v.at).xyz;
                if (_Flat < 0.5)
                {
                    float3 centre = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float w = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                    float h = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                    world = centre + UNITY_MATRIX_V[0].xyz * v.at.x * w + UNITY_MATRIX_V[1].xyz * v.at.y * h;
                }
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1)); o.uv = v.uv; o.away = world - _WorldSpaceCameraPos;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = tex2D(_MainTex, i.uv) * _Color;
                // the glow round a lamp is worked out here: a picture has too few steps and shows rings
                float2 off = i.uv * 2 - 1; float r2 = dot(off, off), left = saturate(1 - r2);
                if (_Halo > 0.5) c = half4(_Color.rgb, _Color.a * 0.028 / (r2 + 0.028) * left * left * left);
                c.rgb = Drained(c.rgb) * lerp(1, half3(1, 0.18, 0.12), _Dread);
                c.a *= 1 - FogAmount(i.away) * _Fogged;
                c.a *= lerp(1, _LampPower, _Lamp);
                if (_Halo > 0.5) { half3 l = c.rgb * c.a; c = half4(max(0, l + (frac(52.9829 * frac(dot(i.pos.xy, float2(0.0671106, 0.0058372)))) - 0.5) * (0.0006 + 0.0086 * pow(l, 0.545) * _Night)), 1); } // as much as one step of the screen, which is larger where it is brighter. The alpha has too few steps for it
                return c;
            }
            ENDHLSL
        }
    }
}
