// ASTHI — the pilgrim's robe: the sculpted cloak (Hunyuan3D from the concept sheet) with its baked albedo / normal / AO,
// a scanned wool micro-detail on top, velvet-like fibre sheen on the grazing edges, the inside of the hood and hem in deep shade,
// mud and frost wicking up from the hem. Lit by the world model (lantern near-field faded so he stays a heavy dark silhouette).
Shader "ASTHI/MeadowRobe"
{
    Properties
    {
        _MainTex ("Albedo (baked)", 2D) = "grey" {}
        _BumpMap ("Normal (baked)", 2D) = "bump" {}
        _AO ("AO (baked)", 2D) = "white" {}
        _Wool ("Wool detail albedo", 2D) = "grey" {}
        _WoolN ("Wool detail normal (GL)", 2D) = "bump" {}
        _WoolTile ("Wool tile (per uv)", Float) = 14
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Sheen ("Sheen", Range(0, 2)) = 0.6
        _Trans ("Translucency", Range(0, 1)) = 0.05
        _NearFade ("Lantern near fade (m)", Float) = 0.9
        _HemCut ("Hem above the ground (m)", Float) = 0.24
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_AO); SAMPLER(sampler_AO);
            TEXTURE2D(_Wool); SAMPLER(sampler_Wool);
            TEXTURE2D(_WoolN); SAMPLER(sampler_WoolN);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _WoolTile, _Sheen, _Trans, _NearFade, _HemCut;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 screen : TEXCOORD3; float hy : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                float hy0 = o.posWS.y - _MW_Pilgrim.y;
                float slim = lerp(0.8, 1.0, smoothstep(0.35, 1.35, hy0));                        // the robe hangs closer to the body below the chest
                o.posWS.xz = _MW_Pilgrim.xz + (o.posWS.xz - _MW_Pilgrim.xz) * slim;
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS); o.uv = v.uv; o.screen = ComputeScreenPos(o.positionCS);
                o.hy = o.posWS.y - _MW_Pilgrim.y;                 // height above his feet
                return o;
            }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float fray = frac(sin(floor(i.uv.x * 240.0) * 12.9898) * 43758.5453) * 0.035;
                clip(i.hy - _HemCut + fray);                                   // a frayed hem above the ankles: the wrapped feet walk beneath
                float3 base = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                float ao = SAMPLE_TEXTURE2D(_AO, sampler_AO, i.uv).r;
                float2 uw = i.uv * _WoolTile;
                float wl = dot(SAMPLE_TEXTURE2D(_Wool, sampler_Wool, uw).rgb, float3(0.3, 0.59, 0.11));
                float3 albedo = base * _Tint.rgb * (0.65 + 0.7 * wl);
                albedo *= lerp(0.35, 1.0, ao);
                // mud and frost wick up from the hem
                float hem = saturate(1.0 - (i.hy - _HemCut) / 0.28);
                albedo = lerp(albedo, albedo * float3(0.70, 0.64, 0.58), hem * 0.75);
                // normals: baked folds + wool detail, tangent frame from derivatives (the mesh deforms every frame)
                float3 n = normalize(i.nWS) * (front ? 1.0 : -1.0);
                float3 dp1 = ddx(i.posWS), dp2 = ddy(i.posWS); float2 du1 = ddx(i.uv), du2 = ddy(i.uv);
                float3 t = dp1 * du2.y - dp2 * du1.y; t = normalize(t - n * dot(t, n) + 1e-6); float3 b = cross(n, t);
                float3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), 1.0);
                float3 td = UnpackNormalScale(SAMPLE_TEXTURE2D(_WoolN, sampler_WoolN, uw), 0.8);
                tn = normalize(float3(tn.xy + td.xy, tn.z * td.z));
                float3 nn = normalize(tn.x * t + tn.y * b + tn.z * n);
                if (!front) albedo *= 0.35;                                   // the inside of the hood / under the hem
                float3 col = MW_LightNear(albedo, i.posWS, nn, _Trans, 0.3, _NearFade);
                // fibre sheen: wool catches light at grazing angles (velvet rim), from the ambient sky-fog and the lights
                float3 Vd = normalize(_WorldSpaceCameraPos - i.posWS);
                float rim = pow(1.0 - saturate(abs(dot(nn, Vd))), 3.0);
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float dl = length(_MW_LanternPos.xyz - i.posWS);
                att *= saturate((dl - 0.15) / 0.6);
                float3 sheen = _MW_Ambient.rgb * 0.9 + _MW_LanternColor.rgb * _MW_LanternColor.a * att * saturate(dot(nn, L) + 0.6) * 0.06
                             + MW_Light2(i.posWS, nn, 0.6) * 0.25;
                col += sheen * rim * _Sheen * ao * (front ? 1.0 : 0.2) * (0.6 + 0.8 * wl);
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
