// ASTHI — desert sand in the references' style: smooth golden dunes with fine wind ripples (procedural: no tiling, no speckle), a sheen
// on the crests toward the hidden sun, the fire's glow on the sand, everything melting into the dust haze. _Green turns it to grass at the end.
Shader "ASTHI/BossSand"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Ripple ("Ripple frequency (1/m)", Float) = 3.4
        _Green ("Green (the rivers return)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Ripple, _Green;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float4 screen : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS); o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y); }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.posWS;
                float dist = length(p - _WorldSpaceCameraPos);
                float2 w = normalize(_MW_Wind.xy + 1e-4);
                // ripples: crests across the wind, gently meandering
                float warp = (vn(p.xz * 0.11) - 0.5) * 4.0 + (vn(p.xz * 0.47 + 7.0) - 0.5) * 1.1;
                float ph = dot(p.xz, w) * _Ripple + warp * 2.2;
                float rip = sin(ph), drip = cos(ph);
                float fadeR = saturate(1.0 - dist / 55.0);                                      // no shimmering stripes in the distance
                float3 n = normalize(normalize(i.nWS) + float3(w.x, 0, w.y) * drip * 0.28 * fadeR);
                float3 sunD = normalize(_MW_MoonDir.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - p);
                float3 albedo = float3(0.6, 0.39, 0.2) * _Tint.rgb;
                float wrapL = saturate(dot(n, sunD) * 0.5 + 0.5);
                float3 col = albedo * (_MW_Ambient.rgb * 1.3 + _MW_MoonColor.rgb * _MW_MoonColor.a * wrapL * wrapL);
                col *= 0.8 + 0.2 * (rip * 0.5 + 0.5) * fadeR + 0.2 * (1.0 - fadeR);
                float3 H = normalize(V + sunD);
                col += _MW_FogSun.rgb * _MW_FogSun.a * pow(saturate(dot(n, H)), 28.0) * 0.18;     // crests catching the light
                col += MW_Light2(p, n, 0.4) * albedo * 2.0;                                       // the dragon's fire on the sand
                float3 grass = float3(0.11, 0.24, 0.06) * (0.55 + 0.45 * wrapL) * (0.8 + 0.4 * vn(p.xz * 0.6));
                col = lerp(col, grass * (_MW_Ambient.rgb * 2.2 + _MW_MoonColor.rgb * _MW_MoonColor.a), _Green);
                col = MW_Fog(col, p);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
