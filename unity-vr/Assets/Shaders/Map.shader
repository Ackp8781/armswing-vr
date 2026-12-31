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
            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 light : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 color : TEXCOORD1; float3 away : TEXCOORD2; half3 light : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.at); o.uv = v.uv; o.color = GammaToLinearSpace(v.color.rgb);
                o.light = v.light.xyz; // sky, moon, lamps
                o.away = mul(unity_ObjectToWorld, v.at).xyz - _WorldSpaceCameraPos;
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(cross(ddy(i.away), ddx(i.away))); // the flat side facing you
                n = dot(n, i.away) > 0 ? -n : n;
                if (_Ground > 1.5) n = half3(0, 1, 0);
                float3 at = i.away + _WorldSpaceCameraPos; half rise = 1;
                if (_Ground > 0.5 && _Ground < 1.5) { n = normalize(half3(n.x * 2.6, n.y, n.z * 2.6)); rise = lerp(0.50, 1.20, saturate(at.y * 5.5)); } // the bumps are low: their slopes and hollows are drawn stronger
                half2 g = Ground(at.xz);
                half on = saturate(n.y * 5 - 3) * max(saturate(_Ground), saturate(2 - at.y * 12)) * (max(abs(at.x), abs(at.z)) < 62), sky = lerp(i.light.x, g.y * g.y, on), lamp = lerp(i.light.z, g.x, on);
                half3 light = _SkyLight.rgb * sky * (1 + 3 * _Flash) + _Direct.rgb * saturate(dot(n, _LightDir.xyz)) * Moonlight(at + n * 0.07) + LAMP * lamp * _LampPower + Extra(at, n);
                return half4(Grain(Fog(tex2D(_MainTex, i.uv).rgb * i.color * light * rise, i.away), i.pos.xy), 1);
            }
            ENDHLSL
        }
    }
}
