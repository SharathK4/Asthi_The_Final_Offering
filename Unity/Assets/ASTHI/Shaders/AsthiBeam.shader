// ASTHI — volumetric-looking light pillar / doorway glow / bee trails (additive, soft edges, rising noise).
Shader "ASTHI/Beam"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.12, 0.05, 1)
        _Intensity ("Intensity", Float) = 1.5
        _Noise ("Noise", 2D) = "grey" {}
        _Speed ("Rise speed", Float) = 0.3
        _EdgePower ("Edge softness", Float) = 2.0
        _TopFade ("Top fade", Float) = 1.0
        _Trail ("Trail mode (u fades)", Range(0, 1)) = 0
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
            #include "AsthiWorld.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST, _Color; float _Intensity, _Speed, _EdgePower, _TopFade, _Trail;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS); o.uv = v.uv; o.color = v.color;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 vd = normalize(_WorldSpaceCameraPos - i.posWS);
                float facing = abs(dot(normalize(i.nWS), vd));
                float edge = lerp(pow(facing, _EdgePower), pow(saturate(1.0 - abs(i.uv.y * 2.0 - 1.0)), 1.5) * (1.0 - i.uv.x), _Trail);
                float n = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(i.uv.x * 2.0, i.uv.y * 0.6 - _AsthiWind.w * _Speed)).r;
                float top = lerp(saturate(1.0 - pow(i.uv.y, _TopFade)), 1.0, _Trail);
                float a = edge * top * (0.6 + 0.8 * n) * _Intensity * i.color.a;
                float fog = 1.0 - AsthiFogFactor(i.posWS) * 0.6;
                return half4(_Color.rgb * i.color.rgb * a * fog, 0);
            }
            ENDHLSL
        }
    }
}
