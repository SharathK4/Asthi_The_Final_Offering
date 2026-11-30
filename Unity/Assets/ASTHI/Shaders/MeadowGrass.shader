// ASTHI — meadow grass/heath cards (atlas of plants keyed from the image-18-matched sheets), baked into chunk meshes.
// Per vertex: uv = atlas uv, uv1 = (height fraction, phase, stiffness, kind), uv2 = root position (object space), uv3 = tint (rgb, calibrated to the photo) + glint (a).
// Wind + gust fronts + the pilgrim's trail bend the plants; the lantern lights them through (translucency) and makes the frost glint.
Shader "ASTHI/MeadowGrass"
{
    Properties
    {
        _Atlas ("Plant atlas (RGBA)", 2D) = "black" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.42
        _Far ("Fade distance", Float) = 40
        _Bright ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Grass"
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float _Cutoff, _Far, _Bright;
            CBUFFER_END
            struct A
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 info : TEXCOORD1; float3 rootOS : TEXCOORD2;
                float4 tint : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2;
                float4 color : TEXCOORD3; float4 info : TEXCOORD4; float4 screen : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO
            };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 rootWS = TransformObjectToWorld(v.rootOS);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float h = v.info.x;
                // distance thinning, plant by plant (rank in info.w): extras shrink away between 12 and 24 m, the base third by 24..37 m
                float dCam = length(rootWS - _WorldSpaceCameraPos);
                float rk = v.info.w;
                float fadeEnd = rk < 0.333 ? 25.0 + 12.0 * (rk / 0.333) : 12.0 + 10.0 * ((1.0 - rk) / 0.667);
                float grow = saturate((fadeEnd - dCam) / 3.5);
                grow = grow * grow * (3.0 - 2.0 * grow);
                posWS = rootWS + (posWS - rootWS) * grow;
                posWS += MW_WindOffset(rootWS, h, v.info.y, max(v.info.z, 0.2)) * (posWS.y - rootWS.y + 0.05);
                posWS += MW_Trail(rootWS, h) * max(posWS.y - rootWS.y, 0.0) * 1.6;
                o.posWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.color = v.tint; o.info = v.info;
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 tex = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, i.uv);
                float dist = length(i.posWS - _WorldSpaceCameraPos);
                float fade = saturate((_Far - dist) / 6.0);
                // at the photo's eye the photograph itself is the meadow beyond ~7 m: 3D plants there appear only as the photo dissolves
                float eyeDist = length(i.posWS.xz - _MW_Eye.xz);
                float hide = _MW_Eye.w * saturate((eyeDist - 6.5) / 1.5);
                fade *= 1.0 - hide;
                float a = tex.a * fade;
                // sharpen coverage for alpha-to-coverage (crisp blades without aliasing under MSAA)
                a = (a - _Cutoff) / max(fwidth(tex.a), 1e-4) + 0.5;
                clip(a);
                float3 n = normalize(i.nWS) * (front ? 1.0 : -1.0);
                n = normalize(lerp(n, float3(0, 1, 0), 0.55));
                // the reference meadow is neutral frost-grey: pull heather-purple / olive casts toward grey, keep saturated flowers
                float lumT = dot(tex.rgb, float3(0.3, 0.59, 0.11));
                float satT = (max(tex.r, max(tex.g, tex.b)) - min(tex.r, min(tex.g, tex.b))) / max(max(tex.r, max(tex.g, tex.b)), 1e-3);
                float3 texN = lerp(tex.rgb, lumT.xxx, 0.85 * (1.0 - saturate((satT - 0.42) * 4.0)));
                float3 albedo = texN * i.color.rgb * _Bright;
                // darker toward the roots (self-shadowed clump interior)
                albedo *= lerp(0.45, 1.0, saturate(i.info.x * 1.4));
                float3 col = MW_Light(albedo, i.posWS, n, 0.85, 0.45);
                float3 V = normalize(_WorldSpaceCameraPos - i.posWS);
                col += MW_Glint(dot(tex.rgb, float3(0.3, 0.59, 0.11)), i.posWS, V, i.color.a * 2.0) * saturate(i.info.x * 2.0 - 0.4);
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
