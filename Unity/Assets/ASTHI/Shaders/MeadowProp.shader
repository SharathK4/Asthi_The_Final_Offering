// ASTHI — baked PBR-ish props (lantern, staff, fence, shrine stones) in the meadow's one-light world.
// _Mask: R metallic, G AO, B emission mask, A unused. Emission is driven by the lantern level (light through the pierced roof).
Shader "ASTHI/MeadowProp"
{
    Properties
    {
        _Albedo ("Albedo (A = cutout)", 2D) = "white" {}
        _Normal ("Normal", 2D) = "bump" {}
        _Rough ("Roughness", 2D) = "white" {}
        _Metal ("Metallic", 2D) = "black" {}
        _Emis ("Emission mask", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _EmisColor ("Emission colour", Color) = (1, 0.35, 0.1, 1)
        _EmisLevel ("Emission level", Float) = 0
        _Cutoff ("Cutoff", Range(0,1)) = 0.5
        _NearFade ("Lantern near fade (m, 0 = off)", Float) = 0
        _Desat ("Desaturate", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_Albedo); SAMPLER(sampler_Albedo);
            TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
            TEXTURE2D(_Rough); TEXTURE2D(_Metal); TEXTURE2D(_Emis);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _EmisColor; float _EmisLevel, _Cutoff, _NearFade, _Desat;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 tWS : TEXCOORD3; float4 screen : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.tWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w);
                o.uv = v.uv; o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 alb = SAMPLE_TEXTURE2D(_Albedo, sampler_Albedo, i.uv);
                clip(alb.a - _Cutoff);
                float3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, i.uv));
                float3 n = normalize(i.nWS), t = normalize(i.tWS.xyz), bt = cross(n, t) * i.tWS.w;
                n = normalize(tn.x * t + tn.y * bt + tn.z * n);
                float rough = SAMPLE_TEXTURE2D(_Rough, sampler_Albedo, i.uv).r;
                float metal = SAMPLE_TEXTURE2D(_Metal, sampler_Albedo, i.uv).r;
                float3 albedo = lerp(alb.rgb, dot(alb.rgb, float3(0.3, 0.59, 0.11)).xxx, _Desat) * _Tint.rgb;
                float3 col = _NearFade > 0.0 ? MW_LightNear(albedo, i.posWS, n, 0.0, 0.2, _NearFade) : MW_Light(albedo * (1.0 - 0.6 * metal), i.posWS, n, 0.0, 0.2);
                // a soft specular from the lantern on worn edges / iron
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float3 Vd = normalize(_WorldSpaceCameraPos - i.posWS); float3 Hh = normalize(L + Vd);
                float spec = pow(saturate(dot(n, Hh)), lerp(64.0, 6.0, rough)) * (1.0 - rough) * lerp(0.04, 0.9, metal);
                col += _MW_LanternColor.rgb * _MW_LanternColor.a * att * spec * lerp(1.0.xxx, albedo * 2.0, metal);
                col += _EmisColor.rgb * _EmisLevel * SAMPLE_TEXTURE2D(_Emis, sampler_Albedo, i.uv).r;
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
