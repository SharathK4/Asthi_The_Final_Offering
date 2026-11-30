// ASTHI — text pack renderer (R coverage, G glow, B glyph order). Letters ignite one by one; a light sweep runs across.
Shader "ASTHI/Text"
{
    Properties
    {
        _MainTex ("Text pack", 2D) = "black" {}
        _ColorTop ("Top color", Color) = (1.0, 0.86, 0.60, 1)
        _ColorBottom ("Bottom color", Color) = (0.72, 0.45, 0.22, 1)
        _GlowColor ("Glow color", Color) = (1.0, 0.45, 0.12, 1)
        _GlowStrength ("Glow", Float) = 0.5
        _Reveal ("Reveal 0..1", Range(0,1)) = 1
        _RevealSoft ("Reveal softness", Range(0.01,1)) = 0.25
        _Alpha ("Alpha", Range(0,1)) = 1
        _Ignite ("Ignite flash", Float) = 0
        _SweepPos ("Sweep position", Float) = -1
        _SweepWidth ("Sweep width", Float) = 0.08
        _Melt ("Melt", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Unlit"
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _ColorTop, _ColorBottom, _GlowColor;
                float _GlowStrength, _Reveal, _RevealSoft, _Alpha, _Ignite, _SweepPos, _SweepWidth, _Melt;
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
                // melt: columns slide downward and smear (end-title dissolve)
                float colN = AsthiNoise(float2(uv.x * 90.0, 0.0));
                float2 suv = uv;
                suv.y += _Melt * (0.15 + 0.85 * colN) * 0.9;
                float4 p = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, suv);
                float order = p.b;
                float letter = saturate((_Reveal * (1.0 + _RevealSoft) - order) / _RevealSoft);
                float justLit = saturate(1.0 - abs(letter - 0.6) * 2.5);

                float3 base = lerp(_ColorBottom.rgb, _ColorTop.rgb, saturate(uv.y * 1.2 - 0.1));
                float sweep = exp(-pow((uv.x - (1.0 - uv.y) * 0.18 - _SweepPos) / _SweepWidth, 2.0));
                float cov = p.r * letter;
                float glow = p.g * letter * (_GlowStrength + justLit * 1.5 + _Ignite);
                float3 col = base * cov * (1.0 + sweep * 1.6 + justLit * 1.2) + _GlowColor.rgb * glow * 0.6;
                float a = saturate(cov + glow * 0.35);
                float meltFade = 1.0 - _Melt * _Melt;
                col *= _Alpha * meltFade; a *= _Alpha * meltFade;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
