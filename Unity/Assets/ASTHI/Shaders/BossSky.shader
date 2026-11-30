// ASTHI — the boss sky (reference: the warrior on the dais under a colossal blood moon). Crimson haze at the horizon, near-black maroon
// overhead, a huge softly textured red moon sunk into the fog, drifting mist banks across it. Below the horizon the sky is mirrored
// (the still lake shows it through the water). _BW_Dawn turns the blood moon to a pale silver dawn when the rivers return.
Shader "ASTHI/BossSky"
{
    Properties { _MoonSize ("Moon angular radius (deg)", Float) = 17 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            float4 _BW_MoonSky; float4 _BW_Dawn;    // x = dawn 0..1
            CBUFFER_START(UnityPerMaterial)
                float _MoonSize;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(p);
                o.dir = p - _WorldSpaceCameraPos; o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y); }
            float fbm(float2 p) { return vn(p) * 0.5 + vn(p * 2.1 + 3.1) * 0.25 + vn(p * 4.3 + 7.7) * 0.125 + vn(p * 8.7 + 1.3) * 0.0625; }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                if (_BW_Dawn.y > 0.5)
                {
                    // the desert: no disc, only haze lit from within where the sun hides behind the creature; darker overhead and away from it
                    float3 sunD = normalize(_MW_MoonDir.xyz);
                    float s = saturate(dot(d, sunD));
                    float h = d.y;
                    float3 haze = _MW_FogColor.rgb;
                    float3 c = haze * (0.62 + 0.38 * pow(1.0 - saturate(abs(h)), 4.0));
                    c *= lerp(1.0, 0.38, saturate(h * 1.5));
                    float2 dh = normalize(d.xz + 1e-5), sh = normalize(sunD.xz + 1e-5);
                    c *= lerp(0.72, 1.0, saturate(dot(dh, sh) * 0.5 + 0.5));
                    c += _MW_FogSun.rgb * _MW_FogSun.a * (pow(s, 10.0) * 0.9 + pow(s, 3.0) * 0.35 + pow(s, 1.2) * 0.12);
                    float bank = fbm(float2(atan2(d.x, d.z) * 3.0 + _MW_Wind.w * 0.02, h * 7.0 + 1.0));
                    c *= 0.93 + 0.14 * bank;                                                  // slow banks of blowing dust
                    float3 dawnSky = lerp(float3(0.52, 0.6, 0.66), float3(0.2, 0.3, 0.42), saturate(h * 1.4));
                    c = lerp(c, dawnSky + float3(0.4, 0.32, 0.2) * pow(s, 3.0), _BW_Dawn.x);
                    float dn0 = frac(sin(dot(i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                    return half4(c + dn0 / 255.0, 1);
                }
                float mirror = d.y < 0.0 ? 1.0 : 0.0;
                d.y = abs(d.y);
                float dawn = _BW_Dawn.x;
                float3 fogc = _MW_FogColor.rgb;
                float3 top = lerp(float3(0.016, 0.006, 0.006), float3(0.045, 0.042, 0.052), dawn);
                top = lerp(top, fogc * lerp(0.82, 1.1, dawn), _BW_Dawn.y);                 // the desert sky is all golden haze
                float3 col = lerp(fogc * 1.1, top, pow(saturate(d.y * 1.5), 0.75));
                // the moon
                float3 md = normalize(_MW_MoonDir.xyz);
                float ang = acos(clamp(dot(d, md), -1, 1)); float R = radians(_MoonSize);
                float3 up = abs(md.y) > 0.98 ? float3(1, 0, 0) : float3(0, 1, 0);
                float3 ex = normalize(cross(up, md)), ey = cross(md, ex);
                float2 q = float2(dot(d, ex), dot(d, ey)) / R;
                float rr = length(q);
                float disc = smoothstep(1.0, 0.994, rr);
                float limb = sqrt(saturate(1.0 - rr * rr));
                float maria = fbm(q * 1.6 + 4.0) * 0.55 + fbm(q * 4.7 + 1.0) * 0.3 + fbm(q * 13.0 + 9.0) * 0.15;
                float3 red = float3(0.72, 0.085, 0.032) * (0.5 + 0.5 * limb) * (0.8 + 0.45 * (maria - 0.45));
                float3 silver = float3(0.74, 0.71, 0.68) * (0.68 + 0.32 * limb) * (0.82 + 0.36 * (maria - 0.45));
                float desert = _BW_Dawn.y;
                red = lerp(red, float3(1.7, 1.25, 0.72) * (0.85 + 0.15 * limb), desert);
                top = lerp(top, float3(0.2, 0.1, 0.035), desert * (1.0 - dawn));
                float3 moon = lerp(red, silver, dawn) * disc;
                float out1 = max(ang - R, 0.0);
                float3 glowC = lerp(lerp(float3(0.62, 0.07, 0.03), float3(1.0, 0.62, 0.28), _BW_Dawn.y), float3(0.75, 0.6, 0.48), dawn);
                float glow = exp(-out1 / (R * 0.08)) * 0.16 + exp(-out1 / (R * 0.8)) * 0.07 + exp(-out1 / (R * 3.0)) * 0.025;
                // the fog swallows its lower part; mist banks drift across its face
                float bank = fbm(float2(atan2(d.x, d.z) * 2.2 + _MW_Wind.w * 0.004, d.y * 6.5 + 2.0));
                float hz = smoothstep(0.0, 0.26, d.y);
                float veil = hz * (0.62 + 0.38 * smoothstep(0.32, 0.72, bank));
                col = lerp(col, moon * _BW_MoonSky.a, disc * veil) + glowC * glow * (0.35 + 0.65 * hz);
                col += glowC * 0.06 * pow(saturate(dot(d, md) * 0.5 + 0.5), 8.0);      // the whole hemisphere breathes red
                col += float3(0.32, 0.15, 0.07) * dawn * exp(-d.y * 7.0) * (0.55 + 0.45 * pow(saturate(dot(d, md) * 0.5 + 0.5), 3.0));   // first light along the horizon
                col *= lerp(1.0, 0.86, mirror);
                float dn = frac(sin(dot(i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                return half4(col + dn / 255.0, 1);
            }
            ENDHLSL
        }
    }
}
