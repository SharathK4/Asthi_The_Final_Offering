// ASTHI — weapons: generated material sheets (wood / leather / steel / bone) with a hard specular from the moon and lantern; the sword's
// edge (vertex colour R) carries the ember glow that grows with each perfect parry (_Ember), white-hot when fully charged.
Shader "ASTHI/BossBlade"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "grey" {}
        _BumpMap ("Normal (GL)", 2D) = "bump" {}
        _Tile ("Tile (uv)", Float) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Metal ("Metallic", Range(0, 1)) = 0
        _Gloss ("Gloss", Range(1, 256)) = 40
        _Ember ("Ember (edge glow)", Float) = 0
        _EmberColor ("Ember colour", Color) = (1, 0.28, 0.08, 1)
        _ClipSide ("Clip side", Float) = 0
        _Wet ("Wet reflection", Float) = 0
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _EmberColor; float _Tile, _Metal, _Gloss, _Ember, _ClipSide, _Wet;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 tWS : TEXCOORD3; float4 color : TEXCOORD4; float4 screen : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS); o.tWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w);
                o.uv = v.uv; o.color = v.color; o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_ClipSide != 0) clip(i.posWS.y * _ClipSide + 0.005);
                float2 uv = i.uv * _Tile;
                float3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb * _Tint.rgb;
                float3 n = normalize(i.nWS) * (front ? 1 : -1);
                float3 t = normalize(i.tWS.xyz - n * dot(i.tWS.xyz, n) + 1e-5); float3 b = cross(n, t) * (i.tWS.w < 0 ? -1 : 1);
                float3 tn = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv).xyz * 2 - 1;
                float3 nn = normalize(tn.x * t + tn.y * b + tn.z * n);
                float3 col = MW_Light(albedo * (1 - 0.7 * _Metal), i.posWS, nn, 0.0, 0.2);
                float3 Vd = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                float3 spec = _MW_MoonColor.rgb * _MW_MoonColor.a * 3.0 * pow(saturate(dot(nn, normalize(_MW_MoonDir.xyz + Vd))), _Gloss)
                            + _MW_LanternColor.rgb * _MW_LanternColor.a * att * pow(saturate(dot(nn, normalize(L + Vd))), _Gloss) * 0.4
                            + _MW_FogColor.rgb * pow(1 - saturate(dot(nn, Vd)), 4.0) * (0.3 + _Metal);
                col += spec * lerp(0.15, 1.0, _Metal) * lerp(float3(1, 1, 1), albedo * 2.5 + 0.2, _Metal * 0.5);
                float edge = i.color.r;
                float3 ember = _EmberColor.rgb * _Ember * (edge * 2.5 + 0.12);
                ember += float3(1, 0.8, 0.6) * saturate(_Ember - 2.0) * edge * 2.0;          // white-hot when fully charged
                col += ember;
                if (_Wet > 0)
                {
                    float3 Rw = reflect(-Vd, nn); float3 mdw = normalize(_MW_MoonDir.xyz);
                    float fw = 0.04 + 0.96 * pow(1.0 - saturate(dot(nn, Vd)), 5.0);
                    float azw = saturate(dot(normalize(Rw.xz + 1e-5), normalize(mdw.xz + 1e-5)));
                    float3 env = _MW_FogColor.rgb * 0.16 + _MW_MoonColor.rgb * (pow(azw, 80.0) * 0.9 + pow(azw, 10.0) * 0.12) * saturate(Rw.y * 3.0 + 0.6);
                    col = lerp(col, env, fw * _Wet * 0.85);
                }
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
