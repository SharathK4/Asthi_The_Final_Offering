// ASTHI — Story panel lit only by light: reveal-time map + moving spotlights + strobe flashes + glowing red ink.
Shader "ASTHI/RevealPanel"
{
    Properties
    {
        _MainTex ("Panel", 2D) = "black" {}
        _RevealTex ("Reveal time (R16)", 2D) = "white" {}
        _RevealT ("Reveal map range (s)", Float) = 16
        _LocalTime ("Panel time (s)", Float) = -10
        _AnimTime ("Anim time (s)", Float) = 0
        _Width ("Front width (s)", Float) = 0.9
        _Exposure ("Exposure", Float) = 1.05
        _Intensity ("Overall light", Range(0,2)) = 1
        _Flash ("Flash", Range(0,4)) = 0
        _FlashColor ("Flash color", Color) = (1, 0.93, 0.85, 1)
        _FrontColor ("Front color", Color) = (1, 0.45, 0.2, 1)
        _FrontIntensity ("Front intensity", Float) = 0.8
        _RedGlow ("Red ink glow", Float) = 0.35
        _Spot0 ("Spot0 (uv, radius, intensity)", Vector) = (0.5, 0.5, 0.2, 0)
        _Spot1 ("Spot1 (uv, radius, intensity)", Vector) = (0.5, 0.5, 0.2, 0)
        _SpotColor0 ("Spot0 color", Color) = (1, 0.8, 0.6, 1)
        _SpotColor1 ("Spot1 color", Color) = (0.8, 0.9, 1, 1)
        _EdgeFade ("Edge fade (x u, y v)", Vector) = (0.05, 0.08, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_RevealTex); SAMPLER(sampler_RevealTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _RevealT, _LocalTime, _AnimTime, _Width, _Exposure, _Intensity, _Flash, _FrontIntensity, _RedGlow;
                float4 _FlashColor, _FrontColor, _Spot0, _Spot1, _SpotColor0, _SpotColor1, _EdgeFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float Spot(float4 s, float2 uv)
            {
                float d = length((uv - s.xy) * float2(1.6, 1.0));
                return s.w * smoothstep(s.z, 0.0, d);
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float3 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float rt = AsthiDecode16(SAMPLE_TEXTURE2D(_RevealTex, sampler_RevealTex, uv).rg) * _RevealT;
                float2 iuv = float2(uv.x, 1.0 - uv.y);   // image space (v down) for authored spot positions
                float n = AsthiNoise(uv * float2(48, 30) + _AnimTime * 0.07);
                float x = (_LocalTime - rt) / _Width + (n - 0.5) * 0.3;
                float lit = smoothstep(0.0, 1.0, x);
                float front = saturate(1.0 - abs(x - 0.5) * 2.0); front *= front;

                float lum = dot(a, float3(0.3, 0.59, 0.11));
                float red = saturate((a.r - 1.6 * max(a.g, a.b)) * 4.0);

                float3 light = lit.xxx;
                light += _Flash * _FlashColor.rgb * (1.0 - 0.6 * lit);
                light += Spot(_Spot0, iuv) * _SpotColor0.rgb;
                light += Spot(_Spot1, iuv) * _SpotColor1.rgb;

                float3 col = a * light * _Exposure;
                float breathe = 0.85 + 0.15 * sin(_AnimTime * 1.3 + uv.x * 3.0);
                col += a * red * _RedGlow * lit * breathe;
                col += front * _FrontColor.rgb * _FrontIntensity * (0.02 + 0.98 * max(lum, red));
                col *= _Intensity;

                float2 e = min(uv, 1.0 - uv);
                col *= smoothstep(0.0, _EdgeFade.x, e.x) * smoothstep(0.0, _EdgeFade.y, e.y);
                col = AsthiDither(col, i.positionCS.xy);
                return half4(max(col, 0), 1);
            }
            ENDHLSL
        }
    }
}
