// The pane between you and the monster on the loading screen. LOADING is scratched into it, and the bar is three bloody fingers wide.
// Its mesh is already cut into pieces. First cracks run along their edges, then the pieces fly off, with everything that was on them.
Shader "Game/Glass"
{
    Properties
    {
        _Word ("LOADING", 2D) = "black" {} _Bar ("Bar, its alpha says when a spot appears", 2D) = "black" {} _Dirt ("Dirt", 2D) = "black" {}
        _WordAt ("Place and size of the word", Vector) = (0,0,1,1) _BarAt ("Place and size of the bar", Vector) = (0,0,1,1)
        _Done ("How full the bar is", Range(0,1)) = 0 _Show ("How much you see of the word, of the bar, and of the glass", Vector) = (1,1,1,0)
        _Light ("Place of the lamp seen from the pane, and its power", Vector) = (0,0,1,0) _Breath ("Where it breathes on the glass, how wide, how much", Vector) = (0,0,1,0)
        _Hit ("Where it is hit, and how far the cracks are", Vector) = (0,0,0,0) _Broken ("Seconds since it broke", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNITY_SINGLE_PASS_STEREO STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
            #include "UnityCG.cginc"
            sampler2D _Word, _Bar, _Dirt; float4 _WordAt, _BarAt, _Light, _Breath, _Hit; half4 _Show; half _Done; float _Broken;
            // edge: how far it is to the edge of the piece, when the crack along it opens, how bright it is. piece: its middle and two random numbers
            struct Vert { float4 at : POSITION; float4 edge : TEXCOORD0; float4 piece : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float4 pane : TEXCOORD0; float3 edge : TEXCOORD1; half2 shine : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Mid vert(Vert v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Mid, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 at = v.at.xyz, n = float3(0, 0, -1); half flash = 0;
                if (_Broken > 0)
                {
                    // each piece tumbles round its own middle: away from the blow, towards you, and down
                    float2 from = v.piece.xy - _Hit.xy; float far = length(from), push = exp(-far * 2.0), s = max(0, _Broken - far * 0.08);
                    float3 axis = normalize(frac(float3(7.3, 5.1, 3.7) * (v.piece.z + 1.7 * v.piece.w)) * 2 - 1.01), arm = at - float3(v.piece.xy, 0);
                    float a = s * (1 + 2 * v.piece.z + 9 * v.piece.w * push), c = cos(a), d = sin(a);
                    arm = arm * c + cross(axis, arm) * d + axis * dot(axis, arm) * (1 - c); n = n * c + cross(axis, n) * d + axis * dot(axis, n) * (1 - c);
                    float3 speed = float3(from / (far + 0.05) * (0.2 + push * (0.35 + 0.9 * v.piece.z)), -(0.15 + push * (0.5 + 2.4 * v.piece.w)));
                    at = float3(v.piece.xy, 0) + arm + speed * s; at.y += (0.5 * push - 2.4 * s) * s;
                    flash = pow(abs(dot(n, normalize(float3(0.25, 0.75, -0.6)))), 18);
                }
                float3 world = mul(unity_ObjectToWorld, float4(at, 1)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1)); o.pane = float4(v.at.xy, at.xy); o.edge = v.edge.xyz;
                o.shine = half2(flash, saturate((length(world - _WorldSpaceCameraPos) - 0.10) * 7)); // gone before it touches your eyes
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 at = i.pane.xy;
                float2 w = (at - _WordAt.xy) / _WordAt.zw, b = (at - _BarAt.xy) / _BarAt.zw;
                half3 word = tex2D(_Word, w + 0.5).rgb * all(abs(w) < 0.5);
                half4 bar = tex2D(_Bar, b + 0.5) * half4((all(abs(b) < 0.5)).xxx, 1);
                half3 solid = word * _Show.x + bar.rgb * saturate((_Done - bar.a) * 60 + 1) * _Show.y;
                half broken = step(0.0001, _Broken);
                // the glass itself is only seen where the lamp catches the dirt on it, its breath, and the cracks
                float2 off = at - _Light.xy, puff = (at - _Breath.xy) / _Breath.z;
                half lamp = _Light.w / (1 + 5 * dot(off, off));
                half haze = tex2D(_Dirt, at / 2.4 + 0.5).r * lamp * 0.10 + _Breath.w * exp(-dot(puff, puff)) * lamp;
                // the lamp glows through the dirt, right where you see it; a little noise hides the steps between such dark colours
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz; float2 shine = at - lerp(eye.xy, _Light.xy, eye.z / (eye.z - _Light.z));
                half loose = smoothstep(0, 0.2, _Broken), glow = _Light.w * (1 - loose) * (0.045 * exp(-dot(shine, shine) * 150) + 0.012 * exp(-dot(shine, shine) * 26));
                glow += (frac(52.9829 * frac(dot(i.pos.xy, float2(0.0671106, 0.0058372)))) - 0.5) * 0.0005;
                half open = max(broken, saturate((_Hit.z - i.edge.y) * 14));
                float2 blow = at - _Hit.xy; half far = length(blow);
                half thin = max(fwidth(i.edge.x), 0.0004), crack = open * i.edge.z * (1 - smoothstep(0.0002, 0.0002 + thin * 1.3, i.edge.x));
                half dust = saturate(_Hit.z * 4) * exp(-far * far * 900) * 0.5;
                half3 glass = half3(0.80, 0.93, 1.0) * (crack * (0.05 + 0.60 * lamp + 0.16 * loose) * (0.25 + 0.75 * exp(-far * 1.6)) * exp(-_Broken * 2.6) + dust * (0.15 + 0.6 * lamp) + loose * (0.0015 + 0.30 * i.shine.x) * (1 - smoothstep(0.7, 1.3, _Broken))) + half3(1.0, 0.72, 0.45) * haze + half3(1.0, 0.55, 0.25) * glow;
                return half4((solid + glass * _Show.z) * i.shine.y, saturate(max(solid.r, max(solid.g, solid.b)) * 4) * i.shine.y);
            }
            ENDHLSL
        }
    }
}
