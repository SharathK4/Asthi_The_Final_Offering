// ASTHI — falling snow around the viewer: a fixed set of quads whose positions wrap in a box that follows the camera (GPU only),
// soft round flakes, drifting with the wind, lit faintly by the moon and the lantern, fading near the eye and into the fog.
Shader "ASTHI/BossSnow"
{
    Properties { _Size ("Flake size", Float) = 0.035 _Box ("Box size (m)", Float) = 26 _Fall ("Fall speed", Float) = 1.1 _Density ("Density", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            float4 _BW_Snow;    // x = time scale (slow-mo), y = extra wind
            CBUFFER_START(UnityPerMaterial)
                float _Size, _Box, _Fall, _Density;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; float3 posWS : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t = _MW_Wind.w;
                float3 cam = _WorldSpaceCameraPos;
                float3 s = v.seed.xyz;                                   // 0..1 per flake
                float2 wind = normalize(_MW_Wind.xy + 1e-4) * (_MW_Wind.z * 1.4 + _BW_Snow.y);
                float3 p = s * _Box;
                p.y -= t * _Fall * (0.7 + 0.6 * v.seed.w);
                p.xz += wind * t * (0.6 + 0.4 * v.seed.w);
                p.x += sin(t * 0.9 + v.seed.w * 40.0) * 0.35; p.z += cos(t * 0.7 + v.seed.w * 31.0) * 0.35;
                p = cam + (frac((p - cam) / _Box + 0.5) - 0.5) * _Box;   // wrap around the camera
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float sz = _Size * (0.6 + 0.8 * frac(v.seed.w * 7.31));
                float3 w = p + (right * (v.uv.x - 0.5) + up * (v.uv.y - 0.5)) * sz;
                o.posWS = w; o.positionCS = TransformWorldToHClip(w); o.uv = v.uv;
                float d = length(p - cam);
                o.a = saturate((d - 0.35) / 0.8) * saturate((_Box * 0.5 - d) / 3.0) * step(v.seed.w, _Density);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv - 0.5) * 2.0;
                float a = saturate(1.0 - r * r) * i.a;
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float3 col = float3(0.78, 0.8, 0.84) * 0.55 + _MW_MoonColor.rgb * _MW_MoonColor.a * 0.6 + _MW_LanternColor.rgb * _MW_LanternColor.a * att * 0.05;
                float f = MW_FogFactor(i.posWS);
                col = lerp(col, _MW_FogColor.rgb, f * 0.7);
                return half4(col, a * 0.85);
            }
            ENDHLSL
        }
    }
}
