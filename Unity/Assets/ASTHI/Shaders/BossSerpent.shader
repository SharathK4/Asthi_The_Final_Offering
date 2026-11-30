// ASTHI — Vritra's hide. _Mode 0 = body tube (uv = around, along in metres): frosted slate scales, a paler belly, frost rimed in
// the gaps, a wet sheen and a cold rim from the moon; _Mode 1 = the head (baked albedo/normal from the concept, scale detail on top).
// Both dissolve into the mist with distance (noise-dithered, alpha-to-coverage) so the serpent emerges from fog, never pops.
Shader "ASTHI/BossSerpent"
{
    Properties
    {
        _Scales ("Scales albedo", 2D) = "grey" {}
        _ScalesN ("Scales normal (GL)", 2D) = "bump" {}
        _Head ("Head albedo (baked)", 2D) = "grey" {}
        _HeadN ("Head normal (baked)", 2D) = "bump" {}
        _Mode ("Mode (0 body, 1 head)", Float) = 0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Belly ("Belly colour", Color) = (0.55, 0.58, 0.6, 1)
        _Frost ("Frost", Range(0, 2)) = 1
        _Mist ("Mist dissolve start/end (m)", Vector) = (45, 85, 0, 0)
        _Rim ("Rim", Float) = 1
        _Hurt ("Hurt flash", Range(0, 1)) = 0
        _ClipSide ("Clip side (1 above water, -1 mirror below)", Float) = 0
        _Sil ("Silhouette style (desert)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_Scales); SAMPLER(sampler_Scales); TEXTURE2D(_ScalesN); SAMPLER(sampler_ScalesN);
            TEXTURE2D(_Head); SAMPLER(sampler_Head); TEXTURE2D(_HeadN); SAMPLER(sampler_HeadN);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Belly, _Mist; float _Mode, _Frost, _Rim, _Hurt, _ClipSide, _Sil;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 tWS : TEXCOORD3; float4 screen : TEXCOORD4; float4 color : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.tWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w);
                o.uv = v.uv; o.screen = ComputeScreenPos(o.positionCS); o.color = v.color;
                return o;
            }
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float3 unpackGL(float4 t, float s) { float3 n = t.xyz * 2.0 - 1.0; n.xy *= s; return normalize(n); }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_ClipSide != 0) clip(i.posWS.y * _ClipSide + 0.02);
                float d = length(i.posWS - _WorldSpaceCameraPos);
                // mist dissolve: noisy, so coils thin into fog instead of fading flat
                float2 sp = i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy;
                float nz = h21(floor(sp * 0.5)) * 0.35 + h21(floor(i.posWS.xz * 0.6) + floor(i.posWS.y * 0.6)) * 0.65;
                float keep = 1.0 - saturate((d - _Mist.x) / max(_Mist.y - _Mist.x, 1.0));
                float a = (keep - nz * 0.85 + 0.15) / max(fwidth(keep) + 0.02, 1e-3);
                clip(a);
                float3 n = normalize(i.nWS); float3 tw = i.tWS.xyz;
                float3 P = i.posWS, camP = _WorldSpaceCameraPos;
                if (_ClipSide < 0) { n.y = -n.y; tw.y = -tw.y; P.y = -P.y; camP.y = -camP.y; }     // light the reflection as the original
                float3 t = normalize(tw - n * dot(tw, n) + 1e-5); float3 b = cross(n, t) * (i.tWS.w < 0 ? -1.0 : 1.0);
                float3 albedo, tn;
                if (_Mode < 0.5)
                {
                    float2 uv = float2(i.uv.x * 6.0, i.uv.y / 2.7);
                    albedo = SAMPLE_TEXTURE2D(_Scales, sampler_Scales, uv).rgb * 1.05;
                    tn = unpackGL(SAMPLE_TEXTURE2D(_ScalesN, sampler_ScalesN, uv), 1.5);
                    if (i.color.g > 0.5) { albedo = albedo * 0.35 + 0.015; tn = float3(0, 0, 1); }     // horn spines
                    float belly = i.color.r;                                   // 1 = underside
                    albedo = lerp(albedo, _Belly.rgb * (0.7 + 0.6 * dot(albedo, 0.33)), belly * 0.85);
                }
                else
                {
                    albedo = SAMPLE_TEXTURE2D(_Head, sampler_Head, i.uv).rgb * 1.25;
                    tn = unpackGL(SAMPLE_TEXTURE2D(_HeadN, sampler_HeadN, i.uv), 1.0);
                    float3 det = unpackGL(SAMPLE_TEXTURE2D(_ScalesN, sampler_ScalesN, i.posWS.xz * 0.45 + i.posWS.y * 0.3), 0.5);
                    tn = normalize(float3(tn.xy + det.xy, tn.z));
                }
                float3 nn = normalize(tn.x * t + tn.y * b + tn.z * n);
                // frost settles on the upper surfaces
                float up = saturate(nn.y * 1.4 - 0.2);
                float lum = dot(albedo, float3(0.3, 0.59, 0.11));
                albedo = lerp(albedo, float3(0.78, 0.82, 0.86) * (0.6 + 0.5 * lum), up * 0.22 * _Frost);
                albedo *= _Tint.rgb;
                float3 col = MW_Light(albedo, P, nn, 0.0, 0.35);
                float3 Vd = normalize(camP - P);
                float fres = pow(1.0 - saturate(dot(nn, Vd)), 4.0);
                float back = saturate(dot(-Vd, normalize(_MW_MoonDir.xyz)) * 0.7 + 0.3);
                col += (_MW_MoonColor.rgb * _MW_MoonColor.a * 2.5 + _MW_FogColor.rgb * 0.35) * fres * _Rim * back * saturate(1.0 - nn.y * 1.6);   // a rim on the silhouette against the moon
                float3 h = normalize(_MW_MoonDir.xyz + Vd);
                col += _MW_MoonColor.rgb * _MW_MoonColor.a * pow(saturate(dot(nn, h)), 50.0) * 2.0;          // wet scales catch the moon
                float3 Le; float ae = MW_LanternAtten(P, Le);
                col += _MW_LanternColor.rgb * _MW_LanternColor.a * ae * pow(saturate(dot(nn, normalize(Le + Vd))), 24.0) * 0.12;
                col += float3(0.7, 0.06, 0.02) * saturate(_Hurt) * (0.03 + fres * 0.45) * back;          // pain: a red pulse along the silhouette
                if (_Sil > 0.5)
                {
                    // the references: a near-black mass in lit dust; only the edges facing the hidden sun catch a thin gold line,
                    // the head's scales throw faint glints, thin membranes glow amber when the light is behind them
                    float3 sunD = normalize(_MW_MoonDir.xyz);
                    float3 sunC = _MW_FogSun.rgb * _MW_FogSun.a;
                    float3 dark = albedo * 0.06 * (0.6 + 0.4 * saturate(nn.y * 0.5 + 0.5));
                    float rimS = pow(1.0 - saturate(dot(nn, Vd)), 3.0) * saturate(dot(nn, sunD) * 0.8 + 0.25);
                    float glint = pow(saturate(dot(nn, normalize(sunD + Vd))), 40.0) * (_Mode > 0.5 && _Mode < 1.5 ? 1.0 : 0.35);
                    float membrane = _Mode > 1.5 ? pow(saturate(dot(-Vd, sunD)), 3.0) * 0.5 : 0.0;
                    col = dark + sunC * (rimS * 0.55 * _Rim + glint * 0.35) + sunC * membrane * float3(1.0, 0.55, 0.25) * 0.6;
                    col += MW_Light2(P, nn, 0.3) * 0.25;                                                   // the throat's fire on its own jaws
                    col += float3(0.7, 0.08, 0.02) * saturate(_Hurt) * (0.04 + rimS);
                }
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, sp);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
