// ASTHI — the still black lake (reference: a mirror under the blood moon). The water is drawn over a mirrored copy of the world
// (BossMirror flips the serpent, the warrior, the dais and the mountains under y = 0; the sky mirrors itself), so it only has to be
// a dark film: transparent where it reflects (Fresnel), with moon glints wobbling on the ripples and rings where the serpent breaks
// the surface. Far out lie thin plates of ice that melt when the rivers return (_Thaw).
Shader "ASTHI/BossWater"
{
    Properties
    {
        _Ice ("Ice albedo", 2D) = "grey" {}
        _IceN ("Ice normal (GL)", 2D) = "bump" {}
        _Noise ("Noise", 2D) = "grey" {}
        _IceAmount ("Ice amount", Range(0, 1)) = 0.35
        _Thaw ("Thaw (0 frozen .. 1 rivers return)", Range(0, 1)) = 0
        _WaterTint ("Water tint", Color) = (0.008, 0.005, 0.005, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_Ice); SAMPLER(sampler_Ice); TEXTURE2D(_IceN); SAMPLER(sampler_IceN); TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            float4 _BW_Ripple[6];        // xyz pos, w = start time
            float4 _BW_MoonSky;          // rgb moon colour, a = moon reflection strength
            float4 _BW_Dawn;
            CBUFFER_START(UnityPerMaterial)
                float4 _WaterTint; float _IceAmount, _Thaw;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            float3 unpackGL(float4 t, float s) { float3 n = t.xyz * 2.0 - 1.0; n.xy *= s; return normalize(float3(n.x, n.z, n.y)); }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.posWS; float t = _MW_Wind.w;
                float2 sp = i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy;
                float dist = length(p - _WorldSpaceCameraPos);
                // ripples: a faint breath of wind (stronger once the rivers run again) + the rings of the serpent's passes
                float2 w1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.xz * 0.07 + t * 0.006).rg - 0.5;
                float2 w2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.31, p.z * 0.9) - t * 0.013).ba - 0.5;
                float2 slope = (w1 * 0.035 + w2 * 0.02) * (1.0 + _Thaw * 2.5) * saturate(1.4 - dist / 260.0);
                for (int k = 0; k < 6; k++)
                {
                    float age = t - _BW_Ripple[k].w; if (age < 0.0 || age > 10.0) continue;
                    float2 dv = p.xz - _BW_Ripple[k].xz; float r = length(dv);
                    float front = r - age * 4.0;
                    float wave = sin(front * 2.6) * exp(-front * front * 0.05) * exp(-age * 0.38);
                    slope += (dv / max(r, 0.01)) * wave * 0.16;
                }
                float3 nW = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 Vd = normalize(_WorldSpaceCameraPos - p);
                float3 R = reflect(-Vd, nW);
                float fres = 0.02 + 0.98 * pow(1.0 - saturate(dot(nW, Vd)), 5.0);
                float refl = lerp(0.74, 0.97, fres);                          // a dark mirror everywhere
                // glints: the moon breaks into a long wobbling column on the ripples
                float3 md = normalize(_MW_MoonDir.xyz);
                float2 rh = normalize(R.xz + 1e-5), mh = normalize(md.xz + 1e-5);
                float az = saturate(dot(rh, mh));
                float column = (pow(az, 140.0) * 0.6 + pow(az, 900.0)) * smoothstep(0.6, 0.0, abs(R.y - md.y)) * (0.35 + 3.0 * length(slope));
                float3 glint = _BW_MoonSky.rgb * _BW_MoonSky.a * column * 0.6;
                float3 Le; float ae = MW_LanternAtten(p, Le);
                glint += _MW_LanternColor.rgb * _MW_LanternColor.a * ae * pow(saturate(dot(reflect(-Le, nW), Vd)), 60.0) * 0.5;
                glint += MW_Light2(p, nW, 0.0) * 0.06;
                float a = 1.0 - refl;
                float3 col = _WaterTint.rgb * a + glint;
                // thin ice plates far out (they melt as the rivers return)
                float2 q1 = float2(p.x * 0.8 + p.z * 0.6, -p.x * 0.6 + p.z * 0.8);
                float m = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.xz * 0.0045).r * 0.55 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, q1 * 0.013 + 0.37).g * 0.3
                        + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.xz * 0.05 + 0.71).b * 0.15;
                float far = saturate((length(p.xz) - 45.0) / 40.0);
                float ice = smoothstep(0.54, 0.6, m + (_IceAmount - 0.5) * 0.5 - _Thaw * 0.9) * far;
                float3 ia = SAMPLE_TEXTURE2D(_Ice, sampler_Ice, p.xz / 11.0).rgb * 0.6 + SAMPLE_TEXTURE2D(_Ice, sampler_Ice, q1 / 4.3 + 0.21).rgb * 0.4;
                float3 nI = unpackGL(SAMPLE_TEXTURE2D(_IceN, sampler_IceN, p.xz / 11.0), 1.0);
                float3 iceCol = MW_Light(ia * 0.55, p, nI, 0.0, 0.2);
                col = lerp(col, iceCol, ice); a = lerp(a, 1.0, ice);
                // the water's own film greys into the fog with distance (the mirrored world fogs itself)
                float f = MW_FogFactor(p);
                col = lerp(col, _MW_FogColor.rgb * a, f * 0.85);
                col = MW_Grade(col, sp);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
