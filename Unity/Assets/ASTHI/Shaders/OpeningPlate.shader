// ASTHI — Opening scene: the reference photograph as a depth-displaced VR dome.
// _Light 0 = the meadow before the lantern wakes, 1 = exactly the photograph, >1 = the raised lantern throws more light.
// Wind sways only the grass, two fog veils drift through the distance; the figure, staff and fence never move.
Shader "ASTHI/OpeningPlate"
{
    Properties
    {
        _Plate ("Plate (lit photo)", 2D) = "black" {}
        _Unlit ("Unlit plate", 2D) = "black" {}
        _Masks ("Masks R light G fog B grass A sky", 2D) = "black" {}
        _Noise ("Noise", 2D) = "grey" {}
        _Light ("Lantern light", Float) = 0
        _Flash ("Strike flash", Float) = 0
        _Fade ("Fade to black", Range(0,1)) = 1
        _AnimTime ("Anim time", Float) = 0
        _Wind ("Wind", Float) = 1
        _Gust ("Gust", Float) = 0
        _FogDrift ("Fog drift", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiCommon.hlsl"
            TEXTURE2D(_Plate); SAMPLER(sampler_Plate);
            TEXTURE2D(_Unlit); SAMPLER(sampler_Unlit);
            TEXTURE2D(_Masks); SAMPLER(sampler_Masks);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Plate_ST;
                float _Light, _Flash, _Fade, _AnimTime, _Wind, _Gust, _FogDrift;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float t = _AnimTime;
                float4 m = SAMPLE_TEXTURE2D(_Masks, sampler_Masks, uv);
                // wind in the grass: a slow wave rolling left -> right plus each blade's own flutter (vertically coherent)
                float roll = 0.5 + 0.5 * sin(uv.x * 7.0 - t * 0.55 + sin(t * 0.23) * 1.7);
                float gust = saturate(roll * roll * 0.6 + _Gust);
                float n = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(uv.x * 9.0, uv.y * 2.0 + t * 0.03)).g;
                float sway = sin(uv.x * 160.0 + t * (1.6 + 1.4 * gust) + n * 6.2832) * 0.65 + sin(uv.x * 37.0 + t * 0.9) * 0.35;
                float2 uv2 = uv + float2(sway * m.b * (0.00012 + 0.00055 * gust) * _Wind, 0);
                float3 lit = SAMPLE_TEXTURE2D(_Plate, sampler_Plate, uv2).rgb;
                float3 un = SAMPLE_TEXTURE2D(_Unlit, sampler_Unlit, uv2).rgb;
                float3 extra = max(lit - un, 0);
                float k = max(_Light, 0);
                float3 col = lerp(un, lit, saturate(k)) + extra * (max(k - 1.0, 0) * 1.2 + _Flash);
                // fog veils drifting through the distance (and a low ground mist over the near grass)
                float f1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * float2(1.8, 1.2) + float2(t * 0.0060, t * 0.0012)).r;
                float f2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * float2(4.2, 2.4) + float2(t * 0.0150, -t * 0.0020)).g;
                float veil = (f1 * 0.62 + f2 * 0.38) - 0.5;
                col += m.g * veil * _FogDrift * float3(0.16, 0.16, 0.165);
                float f3 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * float2(2.6, 7.0) + float2(t * 0.011, 0)).r;
                col = lerp(col, float3(0.135, 0.135, 0.14), m.b * saturate((f3 - 0.48) * 2.0) * 0.16 * _FogDrift);
                // the dome dissolves into the night at its borders
                float2 e = min(uv, 1.0 - uv);
                col *= smoothstep(0.0, 0.07, e.x) * smoothstep(0.0, 0.06, e.y);
                col *= 1.0 - _Fade;
                col = AsthiDither(col, i.positionCS.xy);
                return half4(max(col, 0), 1);
            }
            ENDHLSL
        }
    }
}
