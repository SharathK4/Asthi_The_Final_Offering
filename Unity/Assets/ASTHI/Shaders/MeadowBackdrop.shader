// ASTHI — the far meadow: the clean reference plate on the depth-displaced dome, only beyond the 3D ground (near parts are discarded),
// fading to the fog sky as the viewer walks away from the photo's eye (the projection only holds near it).
Shader "ASTHI/MeadowBackdrop"
{
    Properties
    {
        _NearCut ("Discard dome nearer than (m)", Float) = 7
        _SkyTop ("Sky top", Color) = (0.20, 0.205, 0.215, 1)
        _PlateMix ("Plate mix", Float) = 1
        _ElScale ("Elevation scale", Float) = 98
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _NearCut, _PlateMix, _ElScale; float4 _SkyTop;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float depth : TEXCOORD2; float4 screen : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = v.uv; o.depth = length(v.positionOS.xyz);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(i.depth - _NearCut);
                clip(_MW_Eye.w - 0.003);                                   // fully gone once the viewer has left the photo's eye
                float3 plate = SAMPLE_TEXTURE2D(_MW_Plate, sampler_MW_Plate, i.uv).rgb;
                float el = (i.uv.y - 0.5) * _ElScale;
                float3 sky = lerp(_MW_FogColor.rgb, _SkyTop.rgb, saturate(el / 45.0));
                float3 col = lerp(sky, plate, _PlateMix);
                // the lantern lights the photographed meadow too (ground faces up; the photo is ambient-lit, so plate/ambient ~ albedo)
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float ambLum = max(dot(_MW_Ambient.rgb, float3(0.3, 0.59, 0.11)) * 0.95, 0.01);
                col += plate / ambLum * _MW_LanternColor.rgb * (_MW_LanternColor.a * att * saturate(L.y * 0.6 + 0.45)) * _PlateMix;
                float d = frac(sin(dot(i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                return half4(col + d / 255.0, _MW_Eye.w);              // crossfades smoothly into the 3D meadow behind it
            }
            ENDHLSL
        }
    }
}
