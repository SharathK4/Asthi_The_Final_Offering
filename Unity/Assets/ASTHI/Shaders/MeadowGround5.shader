// ASTHI — the basin floor: frozen soil and short rimed grass between the maze hedges, giving way past the maze exit to the fine
// dark sand of the plain before the door (image 29). Grazing light from the door rakes the sand's grain into relief.
Shader "ASTHI/MeadowGround5"
{
    Properties
    {
        _Frost ("Frost ground albedo", 2D) = "grey" {}
        _FrostN ("Frost ground normal (GL)", 2D) = "bump" {}
        _Sand ("Sand albedo", 2D) = "grey" {}
        _SandN ("Sand normal (GL)", 2D) = "bump" {}
        _TileFrost ("Frost tile (m)", Float) = 1.4
        _TileSand ("Sand tile (m)", Float) = 1.8
        _SandZ ("Sand begins (z0, z1)", Vector) = (262, 268, 0, 0)
        _FrostTint ("Frost tint", Color) = (0.55, 0.55, 0.57, 1)
        _SandTint ("Sand tint", Color) = (0.62, 0.55, 0.45, 1)
        _SandBump ("Sand normal strength", Float) = 2.2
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
            TEXTURE2D(_Frost); SAMPLER(sampler_Frost); TEXTURE2D(_FrostN); SAMPLER(sampler_FrostN);
            TEXTURE2D(_Sand); SAMPLER(sampler_Sand); TEXTURE2D(_SandN); SAMPLER(sampler_SandN);
            CBUFFER_START(UnityPerMaterial)
                float4 _SandZ, _FrostTint, _SandTint; float _TileFrost, _TileSand, _SandBump;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            float3 unpackGL(float4 t, float s) { float3 n = t.xyz * 2.0 - 1.0; n.xy *= s; return normalize(float3(n.x, n.z, n.y)); }   // tangent (x, y-up-in-texture) -> world xz
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.posWS;
                float s = smoothstep(_SandZ.x, _SandZ.y, p.z);
                float2 uf = p.xz / _TileFrost, us = p.xz / _TileSand;
                float3 fa = SAMPLE_TEXTURE2D(_Frost, sampler_Frost, uf).rgb * _FrostTint.rgb;
                fa *= lerp(0.7, 1.0, SAMPLE_TEXTURE2D(_Frost, sampler_Frost, uf * 0.13 + 0.3).r * 1.4);
                float3 sa = SAMPLE_TEXTURE2D(_Sand, sampler_Sand, us).rgb * _SandTint.rgb;
                sa *= lerp(0.8, 1.1, SAMPLE_TEXTURE2D(_Sand, sampler_Sand, us * 0.11 + 0.7).r);
                float3 nf = unpackGL(SAMPLE_TEXTURE2D(_FrostN, sampler_FrostN, uf), 1.2);
                float3 ns = unpackGL(SAMPLE_TEXTURE2D(_SandN, sampler_SandN, us), _SandBump);
                float3 n = normalize(lerp(nf, ns, s));
                float3 albedo = lerp(fa, sa, s);
                float3 col = MW_Light(albedo, p, n, 0.0, 0.05);
                col = MW_Fog(col, p);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
