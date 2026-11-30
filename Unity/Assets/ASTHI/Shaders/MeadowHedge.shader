// ASTHI — the maze hedges (image 21): dense clipped hedges of frosted grass and heather.
// _Mode 0 = the hedge body: triplanar top/side textures (generated from the reference), normal-mapped, the frost catching light on
//           the clipped tops, the sides sinking into darkness toward the corridor floor.
// _Mode 1 = fuzz: a shell over the tops and fringe cards along the edges, alpha-tested on the frost tips so the silhouettes bristle.
Shader "ASTHI/MeadowHedge"
{
    Properties
    {
        _Top ("Top albedo", 2D) = "grey" {}
        _TopN ("Top normal (GL)", 2D) = "bump" {}
        _Side ("Side albedo", 2D) = "grey" {}
        _SideN ("Side normal (GL)", 2D) = "bump" {}
        _TileTop ("Top tile (m)", Float) = 1.6
        _TileSide ("Side tile (m)", Float) = 1.3
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Frost ("Frost lift on tops", Float) = 1.25
        _Floor ("Maze floor y", Float) = 0
        _Height ("Hedge height", Float) = 2.1
        _Mode ("Mode (0 body, 1 fuzz)", Float) = 0
        _Cut ("Fuzz cutoff", Range(0, 1)) = 0.5
        _Bump ("Normal strength", Float) = 1.3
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
            TEXTURE2D(_Top); SAMPLER(sampler_Top); TEXTURE2D(_TopN); SAMPLER(sampler_TopN);
            TEXTURE2D(_Side); SAMPLER(sampler_Side); TEXTURE2D(_SideN); SAMPLER(sampler_SideN);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _TileTop, _TileSide, _Frost, _Floor, _Height, _Mode, _Cut, _Bump;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float4 screen : TEXCOORD2; float2 uv : TEXCOORD3; float4 color : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                // the fuzz stirs a little in the wind (tips only)
                if (_Mode > 0.5) p += MW_WindOffset(p, saturate(v.color.a), v.color.r, 3.0) * 0.12 * v.color.a;
                o.posWS = p; o.positionCS = TransformWorldToHClip(p);
                o.nWS = TransformObjectToWorldNormal(v.normalOS); o.screen = ComputeScreenPos(o.positionCS);
                o.uv = v.uv; o.color = v.color;
                return o;
            }
            float3 unpackGL(float4 t, float s) { float3 n = t.xyz * 2.0 - 1.0; n.xy *= s; return normalize(n); }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.posWS; float3 n = normalize(i.nWS) * (front ? 1.0 : -1.0);
                float3 an = abs(n);
                float wTop = saturate((an.y - 0.55) / 0.3);
                // triplanar: top texture on up-facing, side texture on the walls (projected on the dominant axis)
                float2 uvT = p.xz / _TileTop;
                float2 uvS = (an.x > an.z ? p.zy : p.xy) / _TileSide;
                float4 tA = SAMPLE_TEXTURE2D(_Top, sampler_Top, uvT);
                float4 sA = SAMPLE_TEXTURE2D(_Side, sampler_Side, uvS + float2(0.37, 0.11) * floor(p.y / 2.0));
                float3 alb = lerp(sA.rgb, tA.rgb, wTop);
                float lum = dot(alb, float3(0.3, 0.59, 0.11));
                float a = 1.0;
                if (_Mode > 0.5)
                {
                    // fuzz: keep only the frosted tips (bright texels), thinning toward the tip of each card/shell
                    float tip = saturate(i.color.a);
                    float thr = lerp(_Cut * 0.55, _Cut * 1.2, tip);
                    float lm = lum;                                          // shell: the top texture's frosted tips
                    if (i.uv.x > -1.0)                                       // fringe card: uv = (metres along the edge, 0..1 up)
                        lm = dot(SAMPLE_TEXTURE2D(_Side, sampler_Side, float2(i.uv.x / _TileSide, i.uv.y * 0.32)).rgb, float3(0.3, 0.59, 0.11));
                    a = (lm - thr) / max(fwidth(lm), 1e-3) + 0.5;
                    clip(a);
                }
                // normals
                float3 nT = unpackGL(SAMPLE_TEXTURE2D(_TopN, sampler_TopN, uvT), _Bump);
                float3 nS = unpackGL(SAMPLE_TEXTURE2D(_SideN, sampler_SideN, uvS), _Bump);
                float3 nn;
                if (wTop > 0.5) nn = normalize(float3(nT.x, nT.z * sign(n.y + 1e-4), nT.y));
                else if (an.x > an.z) nn = normalize(float3(nS.z * sign(n.x + 1e-4), nS.y, nS.x));
                else nn = normalize(float3(nS.x, nS.y, nS.z * sign(n.z + 1e-4)));
                nn = normalize(lerp(n, nn, 0.75));
                // depth darkening: the walls fall into the corridor's shadow (image 21: the corridors are near-black)
                float hgt = saturate((p.y - _Floor) / max(_Height, 0.1));
                float ao = lerp(0.12, 1.0, pow(hgt, 1.35));
                // frost: the clipped tops are pale with rime, brightest on the frosted tips
                float rimZone = saturate(1.0 - abs(an.y - 0.62) / 0.3);                  // the rounded clip where top meets side
                float macro = SAMPLE_TEXTURE2D(_Top, sampler_Top, p.xz * 0.047 + 0.31).r * 1.6 + 0.35;   // clumps, thinner patches
                float frost = lerp(1.0, _Frost, wTop) * lerp(0.9, 1.15, saturate(lum * 2.0)) * (1.0 + rimZone * 0.55) * lerp(1.0, macro, 0.85);
                float3 albedo = alb * _Tint.rgb * ao * frost;
                if (_Mode > 0.5) albedo *= 1.08;
                float3 col = MW_Light(albedo, p, nn, 0.35, 0.35);
                col = MW_Fog(col, p);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
