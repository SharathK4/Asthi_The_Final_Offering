// ASTHI — meadow ground. Near the start it is the reference photograph itself (clean plate, projected from the photo's eye),
// so the 3D meadow lines up with image 18; elsewhere a ground tile cut from the same photo. Lantern-lit, fogged, graded.
Shader "ASTHI/MeadowTerrain"
{
    Properties
    {
        _Ground ("Ground tile (from the photo)", 2D) = "grey" {}
        _Masks ("Masks R path G heath B photo A dry", 2D) = "black" {}
        _Noise ("Noise", 2D) = "grey" {}
        _MaskRect ("Mask rect (x0, z0, size, 0)", Vector) = (-120, -60, 240, 0)
        _Tile ("Ground tile size (m)", Float) = 3.5
        _PathColor ("Worn path colour", Color) = (0.085, 0.082, 0.08, 1)
        _GroundTint ("Ground tint", Color) = (1, 1, 1, 1)
        _PlateGain ("Photo albedo estimate gain", Float) = 2.4
        _Rock ("Rock (steep slopes)", 2D) = "grey" {}
        _RockTint ("Rock tint", Color) = (0.32, 0.31, 0.30, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Terrain"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            TEXTURE2D(_Masks); SAMPLER(sampler_Masks);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            CBUFFER_START(UnityPerMaterial)
                float4 _MaskRect, _PathColor, _GroundTint, _RockTint;
                float _Tile, _PlateGain;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float4 screen : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.posWS; float3 n = normalize(i.nWS);
                float2 muv = (p.xz - _MaskRect.xy) / _MaskRect.z;
                float4 m = SAMPLE_TEXTURE2D(_Masks, sampler_Masks, muv);
                // ground tile with two scales + macro variation to kill repetition
                float3 g1 = SAMPLE_TEXTURE2D(_Ground, sampler_Ground, p.xz / _Tile).rgb;
                float3 g2 = SAMPLE_TEXTURE2D(_Ground, sampler_Ground, p.xz / (_Tile * 3.7) + 0.37).rgb;
                float nz = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.xz * 0.013).r;
                float3 ground = lerp(g1, g2, 0.35) * lerp(0.75, 1.25, nz) * _GroundTint.rgb;
                ground = lerp(ground, ground * 0.7, m.g * 0.5);                  // dense heath reads darker
                ground = lerp(ground, _PathColor.rgb * lerp(0.8, 1.2, nz), m.r * 0.8);   // the worn path
                // the tile IS the photo (already lit by the night ambient): divide the ambient back out to get albedo, so lit = photo
                float ambLum = max(dot(_MW_Ambient.rgb, float3(0.3, 0.59, 0.11)) * 0.95, 0.01);
                float3 albedo = ground / ambLum * lerp(0.42, 0.5, m.r);    // the soil under the heath is in its shadow
                // steep faces (the shrine hill, the gorge, the basin walls): weathered rock, triplanar
                float steep = smoothstep(0.78, 0.55, n.y);
                if (steep > 0.001)
                {
                    float3 an = abs(n) / max(dot(abs(n), 1.0), 1e-3);
                    float3 rk = SAMPLE_TEXTURE2D(_Rock, sampler_Rock, p.zy / 3.2).rgb * an.x + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, p.xy / 3.2).rgb * an.z
                              + SAMPLE_TEXTURE2D(_Rock, sampler_Rock, p.xz / 3.2).rgb * an.y;
                    albedo = lerp(albedo, rk * _RockTint.rgb * lerp(0.7, 1.2, nz), steep);
                }
                float3 gen = MW_Light(albedo, p, n, 0.0, 0.3);   // (includes the second light)
                gen = MW_Fog(gen, p);
                // the photograph, seen from its eye: already lit by the night ambient (and its own mist)
                float2 puv = MW_PlateUV(p);
                float3 plate = SAMPLE_TEXTURE2D(_MW_Plate, sampler_MW_Plate, puv).rgb;
                float3 L; float att = MW_LanternAtten(p, L);
                float ndl = saturate((dot(n, L) + 0.3) / 1.3);
                float3 photo = plate + plate / ambLum * _MW_LanternColor.rgb * (_MW_LanternColor.a * att * ndl);
                float inside = step(0.0, puv.x) * step(puv.x, 1.0) * step(0.0, puv.y) * step(puv.y, 1.0);
                // projection mapping: from the photo's eye, every ground point the photo covers shows the photo (any distance)
                float edge = saturate(min(min(puv.x, 1.0 - puv.x), min(puv.y, 1.0 - puv.y)) * 40.0);
                float w = saturate(inside * edge * _MW_Eye.w);
                gen = MW_Grade(gen, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);   // the photo itself is never re-graded
                return half4(lerp(gen, photo, w), 1);
            }
            ENDHLSL
        }
    }
}
