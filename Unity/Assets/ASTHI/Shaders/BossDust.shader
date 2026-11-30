// ASTHI — billowing sand dust: soft noise-shaped clouds that take the colour of the lit haze (bright toward the hidden sun, orange near the
// dragon's fire) and partly swallow whatever stands behind them. Vertex colour: rgb tint, a = opacity; uv2.x = seed, uv2.y = age 0..1.
Shader "ASTHI/BossDust"
{
    Properties { _Bright ("Brightness", Float) = 1.05 _Soft ("Softness", Float) = 1.0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Bright, _Soft;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; float4 color : TEXCOORD2; float3 posWS : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = v.uv; o.seed = v.uv2; o.color = v.color; return o;
            }
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y); }
            float fbm(float2 p) { return vn(p) * 0.5 + vn(p * 2.03 + 3.1) * 0.25 + vn(p * 4.1 + 7.7) * 0.15 + vn(p * 8.3 + 1.3) * 0.1; }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 q = i.uv - 0.5; float r = length(q) * 2.0;
                float t = _MW_Wind.w;
                float2 off = float2(i.seed.x * 17.3, i.seed.x * 31.7) + float2(t * 0.03, -t * 0.015) + i.seed.y * float2(0.6, 0.25);
                float n = fbm(i.uv * 2.2 + off);
                float body = saturate(1.0 - r);
                float a = saturate((n * 1.35 - r * 0.85 + 0.05) * 2.2 / _Soft) * body * body;
                float3 c = MW_FogTint(i.posWS) * _Bright * i.color.rgb;
                c += MW_Light2(i.posWS, float3(0, 1, 0), 1.0) * 0.55;                          // dust glowing around the fire
                c *= 0.88 + 0.24 * n;
                float camD = length(i.posWS - _WorldSpaceCameraPos);
                a *= i.color.a * saturate((camD - 0.6) / 2.5);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
