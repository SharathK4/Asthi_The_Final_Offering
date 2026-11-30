// ASTHI — soft drifting mist cards and light shafts (alpha blended, lit by the lantern, fade near camera to avoid VR clipping).
Shader "ASTHI/Mist"
{
    Properties
    {
        _MainTex ("Puff", 2D) = "white" {}
        _Color ("Color", Color) = (0.2, 0.21, 0.22, 0.35)
        _NearFade ("Near fade (m)", Float) = 1.5
        _Additive ("Additive amount", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
            #include "AsthiWorld.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Color; float _NearFade, _Additive;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS); o.uv = v.uv; o.color = v.color;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * _Color.a * i.color.a;
                a *= saturate((distance(i.posWS, _WorldSpaceCameraPos) - 0.3) / _NearFade);
                float3 light = _AsthiAmbient.rgb * 2.2 + AsthiLighting(i.posWS, float3(0, 1, 0), 1.0) * 0.8;
                float3 col = _Color.rgb * i.color.rgb * lerp(light * 3.0, 1.0, _Additive);
                return half4(col * a, a * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
}
