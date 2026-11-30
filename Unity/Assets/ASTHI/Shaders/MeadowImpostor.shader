// ASTHI — spruce billboards (atlas keyed from spruces generated to match image 18). Cylindrical: they turn to face the viewer.
// Per vertex: uv = corner (0..1), uv1 = root (world), uv2 = (width, height, inPhoto, phase), uv3 = atlas rect (x, y, w, h).
Shader "ASTHI/MeadowImpostor"
{
    Properties
    {
        _Atlas ("Spruce atlas", 2D) = "black" {}
        _Tint ("Tint", Color) = (0.62, 0.66, 0.64, 1)
        _Cutoff ("Cutoff", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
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
                float4 _Tint; float _Cutoff;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float3 root : TEXCOORD1; float4 size : TEXCOORD2; float4 rect : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float inPhoto : TEXCOORD2; float4 screen : TEXCOORD3; float2 corner : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 root = v.root;
                float3 toCam = _WorldSpaceCameraPos - root; toCam.y = 0; toCam = normalize(toCam + float3(1e-4, 0, 0));
                float3 right = normalize(cross(float3(0, 1, 0), toCam));
                float h = v.uv.y;
                float sway = (sin(_MW_Wind.w * 0.55 + v.size.w * 6.28) * 0.5 + _MW_Gust.x * 0.8) * 0.010 * _MW_Wind.z * h * h * v.size.y;
                float3 p = root + right * ((v.uv.x - 0.5) * v.size.x + sway) + float3(0, h * v.size.y, 0);
                o.posWS = p; o.positionCS = TransformWorldToHClip(p);
                o.uv = v.rect.xy + v.uv * v.rect.zw; o.corner = v.uv; o.inPhoto = v.size.z;
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // trees inside the photo's view only appear as the photo dissolves: never a double of the photo's own spruces
                float vis = 1.0 - i.inPhoto * _MW_Eye.w;
                half4 c = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, i.uv);
                c.a *= vis;
                float a = (c.a - _Cutoff) / max(fwidth(c.a), 1e-4) + 0.5;
                clip(a);
                float3 n = normalize(float3(0, 0.55, 0) + normalize(_WorldSpaceCameraPos - i.posWS) * 0.45);
                float3 albedo = c.rgb * _Tint.rgb * lerp(0.55, 1.0, saturate(i.corner.y * 1.6));
                float ambLum = max(dot(_MW_Ambient.rgb, float3(0.3, 0.59, 0.11)), 0.01);
                float3 col = MW_Light(albedo / ambLum * 0.35, i.posWS, n, 0.3, 0.6);
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
