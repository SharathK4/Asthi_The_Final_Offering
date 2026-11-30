// ASTHI — the pilgrim's wool cloak & hood: scanned CC0 wool (caban) tiled at true scale (UVs are in metres), near-black charcoal,
// double sided, lantern light bleeding through the thin edges, frost/mud darkening the hem, and a frayed hem edge.
Shader "ASTHI/MeadowCloth"
{
    Properties
    {
        _Wool ("Wool albedo", 2D) = "grey" {}
        _WoolN ("Wool normal (GL)", 2D) = "bump" {}
        _Tile ("Wool tile (m)", Float) = 0.38
        _Tint ("Tint", Color) = (0.06, 0.057, 0.055, 1)
        _HemV ("Hem distance (m, UV v)", Float) = 1.48
        _Fray ("Fray", Range(0, 1)) = 1
        _Trans ("Translucency", Range(0, 1)) = 0.12
        _NStrength ("Normal strength", Float) = 1.2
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
            TEXTURE2D(_Wool); SAMPLER(sampler_Wool);
            TEXTURE2D(_WoolN); SAMPLER(sampler_WoolN);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Tile, _HemV, _Fray, _Trans, _NStrength;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 screen : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS); o.uv = v.uv; o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uvw = i.uv / _Tile;
                // frayed hem: threads hang below the last few centimetres
                float toHem = _HemV - i.uv.y;
                float threads = hash(float2(floor(i.uv.x * 260.0), 3.1)) * 0.05 + hash(float2(floor(i.uv.x * 90.0), 7.7)) * 0.03;
                float a = saturate((toHem + 0.004 - threads * _Fray) / max(fwidth(toHem), 1e-4) + 0.5);
                clip(a - 0.01);
                float3 wool = SAMPLE_TEXTURE2D(_Wool, sampler_Wool, uvw).rgb;
                float wl = dot(wool, float3(0.3, 0.59, 0.11));
                float3 albedo = lerp(wool, wl.xxx, 0.7) * _Tint.rgb * 2.2;
                // mud + frost wicking up from the hem
                float hem = saturate(1.0 - toHem / 0.22);
                albedo = lerp(albedo, albedo * float3(0.62, 0.58, 0.55), hem * 0.8);
                // detail normal from the wool scan (approximate tangent frame from screen derivatives)
                float3 n = normalize(i.nWS) * (front ? 1.0 : -1.0);
                float3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_WoolN, sampler_WoolN, uvw), _NStrength);
                float3 dp1 = ddx(i.posWS), dp2 = ddy(i.posWS); float2 du1 = ddx(uvw), du2 = ddy(uvw);
                float3 t = normalize(dp1 * du2.y - dp2 * du1.y); float3 b = normalize(cross(n, t));
                n = normalize(tn.x * t + tn.y * b + tn.z * n);
                float3 col = MW_LightNear(albedo, i.posWS, n, _Trans, 0.25, 1.1);
                // a thin warm rim where the lantern grazes the wool fibres
                float3 Vd = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 L; float att = MW_LanternAtten(i.posWS, L);
                col += _MW_LanternColor.rgb * _MW_LanternColor.a * att * pow(1.0 - saturate(dot(n, Vd)), 4.0) * 0.03;
                col = MW_Fog(col, i.posWS);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
