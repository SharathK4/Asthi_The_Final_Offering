// ASTHI — the lantern's smoky glass: dark and sooty when cold, glowing warm from the flame inside when lit.
Shader "ASTHI/MeadowGlass"
{
    Properties
    {
        _Smoke ("Smoke colour", Color) = (0.10, 0.10, 0.10, 0.45)
        _Glow ("Inner glow", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Smoke; float _Glow;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS); o.uv = v.uv; return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // soot streaks rising from the bottom, the centre of each pane clearer
                float2 q = i.uv * float2(6.0, 6.0);
                float soot = 0.55 + 0.45 * sin(q.x * 3.1 + sin(q.y * 1.7) * 2.0) * (1.0 - frac(i.uv.y * 6.0) * 0.6);
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float3 glow = _MW_LanternColor.rgb * _MW_LanternColor.a * saturate(att * 3.0) * _Glow * (1.15 - soot * 0.5);
                float3 col = _Smoke.rgb + glow;
                col = MW_Fog(col, i.posWS);
                return half4(col, saturate(_Smoke.a + length(glow) * 0.25));
            }
            ENDHLSL
        }
    }
}
