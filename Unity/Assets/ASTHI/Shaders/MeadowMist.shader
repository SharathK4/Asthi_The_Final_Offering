// ASTHI — low drifting mist in the maze corridors: soft scrolling noise, additive, lit by the lantern and the red glow,
// fading near the camera so it never smears the view.
Shader "ASTHI/MeadowMist"
{
    Properties
    {
        _Noise ("Noise", 2D) = "grey" {}
        _Color ("Colour", Color) = (0.32, 0.18, 0.16, 1)
        _Intensity ("Intensity", Float) = 0.35
        _Scale ("Noise scale (m)", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Intensity, _Scale;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS); return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _MW_Wind.w;
                float2 w = normalize(_MW_Wind.xy + 1e-4);
                float2 uv = i.posWS.xz / _Scale;
                float n = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv + w * t * 0.018).r * 0.6 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * 2.3 - w * t * 0.03).g * 0.4;
                n = saturate((n - 0.38) * 2.4);
                float d = length(i.posWS - _WorldSpaceCameraPos);
                float fade = saturate((d - 2.5) / 6.0) * saturate((60.0 - d) / 25.0);
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float3 lit = _Color.rgb + _MW_LanternColor.rgb * _MW_LanternColor.a * att * 0.05 + MW_Light2(i.posWS, float3(0, 1, 0), 1.0) * 0.06;
                return half4(lit * n * fade * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
