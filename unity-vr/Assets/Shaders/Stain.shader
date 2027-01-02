// Blood on the ground. The picture knows when it gets to each spot (red), which way its surface leans (green, blue) and where there ever is any (alpha).
Shader "Game/Stain"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+440" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Offset -2, -2 Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            #include "Night.hlsl"
            #include "Blood.hlsl"
            sampler2D _MainTex; float _Now; half _Dry, _Fade; float4 _Across, _Along; // the two sides of the picture on the ground
            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 away : TEXCOORD1; half3 normal : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos; o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 s = tex2D(_MainTex, i.uv); half there = saturate((_Now - s.r * 14.5) * 5 + 0.5) * saturate(s.a * 2.4 - 0.6); clip(there - 0.01);
                half2 lean = (s.gb * 2 - 1) * (0.55 - 0.45 * _Dry);
                half deep = smoothstep(0.45, 1, tex2Dbias(_MainTex, float4(i.uv, 0, 4)).a) * 0.6 + smoothstep(0.6, 1, tex2Dbias(_MainTex, float4(i.uv, 0, 6)).a) * 0.4; // thick blood is darker
                half3 n = normalize(i.normal + lean.x * _Across.xyz + lean.y * _Along.xyz), view = -normalize(i.away); float3 at = i.away + _WorldSpaceCameraPos;
                half moon = Moonlight(at); half2 g = Ground(at.xz); half3 lamp = LAMP * g.x * (_LampPower * _Night);
                half3 light = Dim(GammaToLinearSpace(half3(0.55, 0.66, 0.9)) * 0.20 * (1 + 2 * _Flash) + (_SkyLight.rgb - SKYLIGHT) * _Night) + Extra(at, n) + _Direct.rgb * 0.85 * saturate(dot(n, _LightDir.xyz)) * moon + lamp * 0.6;
                return half4(Fog(Red((0.95 - 0.80 * deep) * (1 - 0.7 * _Dry)) * light + Shine(n, view, i.away, moon, lamp * 0.6, 1 - 0.85 * _Dry), i.away), there * 0.96 * _Fade);
            }
            ENDHLSL
        }
    }
}
