// ASTHI — far backdrop for the boss lake: the generated misty mountain panorama on a ring, unlit (it is already lit by its own fog),
// pushed into the scene's fog colour; also the frost mane cards (_Mode 1: alpha-tested strands, lit, swaying).
Shader "ASTHI/BossBackdrop"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Mode ("Mode (0 backdrop, 1 mane)", Float) = 0
        _Fog ("Fog mix", Range(0, 1)) = 0.55
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Cut ("Cutoff", Range(0, 1)) = 0.35
        _ClipSide ("Clip side", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-60" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            AlphaToMask Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Mode, _Fog, _Cut, _ClipSide;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 color : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                if (_Mode > 0.5) p += MW_WindOffset(p, v.uv.y, v.color.g, 1.5) * 0.6 * (1.0 - v.uv.y);
                o.posWS = p; o.positionCS = TransformWorldToHClip(p); o.uv = v.uv; o.nWS = TransformObjectToWorldNormal(v.normalOS); o.color = v.color; return o;
            }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_ClipSide != 0) clip(i.posWS.y * _ClipSide + 0.02);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                if (_Mode > 1.5)
                {
                    // a painted plate (the generated art itself): opaque, soft at its sides and top, faintly veiled by the near haze
                    float edge = smoothstep(0.0, 0.14, i.uv.x) * smoothstep(1.0, 0.86, i.uv.x) * smoothstep(1.0, 0.82, i.uv.y);
                    float3 c = lerp(tex.rgb * _Tint.rgb, _MW_FogColor.rgb, _Fog);
                    return half4(c, edge);
                }
                if (_Mode < 0.5)
                {
                    float3 c = lerp(tex.rgb * _Tint.rgb, _MW_FogColor.rgb, _Fog);
                    return half4(c, saturate(tex.a * 1.3) * saturate(i.uv.y * 8.0) * (1.0 - smoothstep(0.4, 0.75, i.uv.y)));
                }
                clip(tex.a - _Cut);
                float3 n = normalize(i.nWS) * (front ? 1 : -1);
                float3 col = MW_Light(tex.rgb * _Tint.rgb, i.posWS, n, 0.6, 0.6);
                float3 Vd = normalize(_WorldSpaceCameraPos - i.posWS);
                col += _MW_MoonColor.rgb * _MW_MoonColor.a * 1.5 * pow(1.0 - abs(dot(n, Vd)), 2.0) * tex.a;
                col = MW_Fog(col, i.posWS);
                return half4(col, saturate((tex.a - _Cut) * 4.0) * i.color.a);
            }
            ENDHLSL
        }
    }
}
