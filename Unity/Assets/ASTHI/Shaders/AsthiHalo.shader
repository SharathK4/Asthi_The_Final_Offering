// ASTHI — procedural additive glow (bloom stand-in, light pools, particles). Works with particle vertex colour.
Shader "ASTHI/Halo"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.5, 0.2, 1)
        _Intensity ("Intensity", Float) = 1
        _Falloff ("Falloff", Float) = 2.2
        _Core ("Core sharpness", Float) = 0
        _MainTex ("Optional mask", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Unlit"
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Intensity, _Falloff, _Core;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv * 2.0 - 1.0);
                float g = pow(saturate(1.0 - r), _Falloff);
                g += _Core * pow(saturate(1.0 - r * 3.0), 3.0);
                float m = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r;
                float3 c = _Color.rgb * i.color.rgb * i.color.a * g * m * _Intensity;
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
