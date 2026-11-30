// ASTHI — Title diorama: depth-displaced painting revealed by a baked choreography map.
Shader "ASTHI/TitleDiorama"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "black" {}
        _Masks ("Masks (R gold, G ribbon, B cloud, A wave)", 2D) = "black" {}
        _RevealTex ("Reveal time (R16)", 2D) = "white" {}
        _RevealT ("Reveal map range (s)", Float) = 20
        _SeqTime ("Sequence time (s)", Float) = 0
        _AnimTime ("Anim time (s)", Float) = 0
        _Exposure ("Exposure", Float) = 1.0
        _FadeOut ("Fade out", Range(0,1)) = 0
        _GoldColor ("Gold glow", Color) = (1.0, 0.62, 0.25, 1)
        _EmberColor ("Reveal front", Color) = (1.0, 0.32, 0.08, 1)
        _FrontIntensity ("Front intensity", Float) = 0.9
        _GoldGlow ("Gold glow amount", Float) = 0.55
        _Eclipse ("Eclipse uv", Vector) = (0.501, 0.158, 0, 0)
        _EdgeFade ("Edge fade (x u, y v)", Vector) = (0.07, 0.06, 0, 0)
        _Flow ("Flow amounts (ribbon, cloud, wave)", Vector) = (1, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Masks); SAMPLER(sampler_Masks);
            TEXTURE2D(_RevealTex); SAMPLER(sampler_RevealTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _RevealT, _SeqTime, _AnimTime, _Exposure, _FadeOut, _FrontIntensity, _GoldGlow;
                float4 _GoldColor, _EmberColor, _Eclipse, _EdgeFade, _Flow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float t = _AnimTime;
                float4 m = SAMPLE_TEXTURE2D(_Masks, sampler_Masks, uv);

                // living painting: ribbons ripple, clouds drift, waves swell
                float2 duv = 0;
                duv += _Flow.x * m.g * 0.0017 * float2(sin(uv.y * 38.0 + t * 0.70) + 0.5 * sin(uv.x * 61.0 - t * 1.10), cos(uv.x * 29.0 + t * 0.60));
                duv += _Flow.y * m.b * 0.0011 * float2(sin(t * 0.23 + uv.y * 9.0), 0.35 * sin(t * 0.31 + uv.x * 7.0));
                duv += _Flow.z * m.a * 0.0022 * float2(0.3 * sin(uv.y * 20.0 + t), sin(uv.x * 22.0 + t * 1.15));
                float3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + duv).rgb;

                // reveal choreography
                float rt = AsthiDecode16(SAMPLE_TEXTURE2D(_RevealTex, sampler_RevealTex, uv).rg) * _RevealT;
                float gold = saturate(m.r * 2.0);
                float width = lerp(1.35, 0.30, gold);
                float n = AsthiNoise(uv * float2(60, 34) + t * 0.05);
                float x = (_SeqTime - rt) / width + (n - 0.5) * 0.25;
                float lit = smoothstep(0.0, 1.0, x);
                float front = saturate(1.0 - abs(x - 0.55) * 2.3); front *= front;

                float3 col = albedo * lit * _Exposure;

                // gold linework: slow sparkle + energy rings radiating from the eclipse
                float sparkle = pow(AsthiNoise(uv * float2(140, 80) + float2(t * 0.35, -t * 0.2)), 5.0) * 2.5;
                float2 iuv = float2(uv.x, 1.0 - uv.y);   // image space (v down), matches authored coordinates
                float d = length((iuv - _Eclipse.xy) * float2(1.7778, 1.0));
                float ring = exp(-pow((d - frac(t * 0.085) * 0.75) * 26.0, 2.0)) * 0.9;
                col += _GoldColor.rgb * gold * lit * _GoldGlow * (0.35 + sparkle + ring);

                // the light front itself: ember on the painting, gold on the linework
                col += front * lerp(_EmberColor.rgb, _GoldColor.rgb, gold) * _FrontIntensity * (0.25 + 0.75 * max(gold, dot(albedo, float3(0.4, 0.4, 0.2))));

                // soft frame into the void
                float2 e = min(uv, 1.0 - uv);
                float edge = smoothstep(0.0, _EdgeFade.x, e.x) * smoothstep(0.0, _EdgeFade.y, e.y);
                col *= edge * (1.0 - _FadeOut);
                col = AsthiDither(col, i.positionCS.xy);
                return half4(max(col, 0), 1);
            }
            ENDHLSL
        }
    }
}
