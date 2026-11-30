// ASTHI — world surfaces (ground, stone, hedges, posts). Triplanar albedo+normal, frost on top faces, custom night lighting + height fog.
Shader "ASTHI/WorldSurface"
{
    Properties
    {
        _MainTex ("Albedo (A height)", 2D) = "grey" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Scale ("Triplanar scale (m)", Float) = 2
        _NormalStrength ("Normal strength", Range(0, 2)) = 1
        _Frost ("Frost on top faces", Range(0, 1)) = 0
        _FrostColor ("Frost color", Color) = (0.75, 0.76, 0.78, 1)
        _Emission ("Emission", Color) = (0, 0, 0, 0)
        _Rise ("Rise (maze walls)", Range(0, 1)) = 1
        _Wrap ("Light wrap", Range(0, 1)) = 0.3
        _GroundMask ("Use vertex color as ground path mask", Range(0, 1)) = 0
        _PathColor ("Path color", Color) = (0.09, 0.075, 0.06, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiWorld.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Tint, _FrostColor, _Emission, _PathColor;
                float _Scale, _NormalStrength, _Frost, _Rise, _Wrap, _GroundMask;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float4 color : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.positionOS.xyz;
                p.y *= _Rise;
                o.posWS = TransformObjectToWorld(p);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.color = v.color;
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.nWS);
                float3 w = pow(abs(n), 4.0); w /= (w.x + w.y + w.z);
                float3 p = i.posWS / _Scale;
                float4 ax = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.zy);
                float4 ay = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xz);
                float4 az = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xy);
                float4 alb = ax * w.x + ay * w.y + az * w.z;
                float3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.zy));
                float3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.xz));
                float3 nz = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.xy));
                // whiteout-style triplanar normal blend
                float3 tn = normalize(float3(nx.z, nx.y, nx.x) * w.x + float3(ny.x, ny.z, ny.y) * w.y + float3(nz.x, nz.y, nz.z) * w.z);
                n = normalize(lerp(n, normalize(n + (tn - float3(0, 0, 0)) * _NormalStrength * 0.6), 1.0));

                float3 col = alb.rgb * _Tint.rgb;
                float pathMask = _GroundMask * i.color.r;
                col = lerp(col, _PathColor.rgb * (0.7 + 0.6 * alb.a), pathMask);
                float frost = _Frost * saturate(n.y * 2.2 - 0.5) * saturate(alb.a * 1.8 - 0.15);
                frost = max(frost, _Frost * 0.35 * saturate(alb.a * 2.0 - 1.1));
                col = lerp(col, _FrostColor.rgb * (0.6 + 0.4 * alb.a), frost);

                float3 lit = col * AsthiLighting(i.posWS, n, _Wrap) + _Emission.rgb;
                lit += frost * _FrostColor.rgb * _AsthiAmbient.rgb * 2.6;   // frost catches the moonlight
                lit = AsthiFog(lit, i.posWS);
                lit += AsthiGrain(i.positionCS.xy) * 0.008;
                return half4(max(lit, 0), 1);
            }
            ENDHLSL
        }
    }
}
