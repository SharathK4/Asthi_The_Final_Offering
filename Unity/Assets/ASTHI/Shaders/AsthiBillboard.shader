// ASTHI — alpha-tested fogged cards (spruce silhouettes) and soft mist cards (transparent).
Shader "ASTHI/TreeCard"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _Color ("Color", Color) = (0.05, 0.06, 0.055, 1)
        _Cutoff ("Cutoff", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiWorld.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Color; float _Cutoff;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p.x += sin(_AsthiWind.w * 0.7 + p.z * 0.1) * 0.08 * v.uv.y * v.uv.y;
                o.posWS = p; o.positionCS = TransformWorldToHClip(p); o.uv = v.uv;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(t.a - _Cutoff);
                float3 col = _Color.rgb * t.rgb * AsthiLighting(i.posWS, float3(0, 0.3, 0), 1.0) * 4.0;
                col = AsthiFog(col, i.posWS);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
