// ASTHI — soft additive light shapes, procedural (no texture): the red pillar of light, the door's glow, the bees.
// _Mode 0 = vertical beam (uv.x across, uv.y up), 1 = radial halo / bee, 2 = door (rectangular, hot core).
Shader "ASTHI/MeadowGlow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.1, 0.04, 1)
        _Intensity ("Intensity", Float) = 1
        _Mode ("Mode", Float) = 0
        _Breathe ("Breathe", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Intensity, _Mode, _Breathe;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float4 color : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = v.uv; o.color = v.color; return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _MW_Wind.w;
                float3 col;
                if (_Mode < 0.5)
                {
                    float x = abs(i.uv.x - 0.5) * 2.0;
                    float hm = i.uv.y * 170.0;                                    // metres above the ground
                    float base = exp(-hm / 2.2);
                    float core = exp(-x * x * (300.0 - 190.0 * base)), glow = exp(-x * x * 14.0) * (0.16 + 0.9 * base) + exp(-x * x * 3.0) * 0.04;
                    float near = saturate((length(i.posWS - _WorldSpaceCameraPos) - 2.0) / 10.0);    // never a wall of red when close
                    glow *= near; core *= lerp(0.5, 1.0, near);
                    float breathe = 1.0 + 0.12 * sin(t * 1.3) * _Breathe + 0.05 * sin(t * 7.7 + i.uv.y * 20.0);
                    float h = i.uv.y;
                    float fade = saturate(h * 12.0) * pow(saturate(1.0 - h), 3.5) * (0.35 + 0.65 * exp(-hm / 45.0));
                    float ground = base * 1.6;
                    col = _Color.rgb * (core * 1.7 * lerp(0.4, 1.0, exp(-hm / 9.0)) + glow * 0.8) * breathe * (fade + ground);
                    col += float3(1.0, 0.55, 0.28) * core * base * 2.4 * breathe;      // white-hot where it meets the earth
                }
                else if (_Mode < 1.5)
                {
                    float r = length(i.uv - 0.5) * 2.0;
                    float k = (exp(-r * r * 18.0) * 1.4 + exp(-r * r * 3.2) * 0.25) * saturate(1.0 - r) * saturate(1.0 - r);
                    col = _Color.rgb * k * i.color.a;
                }
                else if (_Mode < 2.5)
                {
                    float2 q = abs(i.uv - 0.5) * 2.0;
                    float inside = smoothstep(1.0, 0.97, q.x) * smoothstep(1.0, 0.985, q.y);
                    float hot = exp(-q.x * q.x * 1.2) * (0.9 + 0.1 * sin(t * 0.7));
                    float g = 1.0 - q.y * 0.25;                                     // brightest at the threshold
                    col = _Color.rgb * inside * (0.75 + hot) * g + float3(0.25, 0.22, 0.16) * inside * exp(-q.x * q.x * 6.0);
                }
                else if (_Mode > 4.5)
                {
                    // soft puffs (spray, frost breath, ice dust): colour and strength per vertex
                    float r = length(i.uv - 0.5) * 2.0;
                    float k = exp(-r * r * 3.5) * saturate(1.0 - r);
                    col = _Color.rgb * i.color.rgb * k * i.color.a;
                }
                else if (_Mode > 3.5)
                {
                    // streak (line renderers: arrow trails, frost lances, sword arcs): u along (0 = head), v across; vertex alpha fades
                    float x = abs(i.uv.y - 0.5) * 2.0;
                    float k = (exp(-x * x * 10.0) * 1.2 + exp(-x * x * 2.5) * 0.2) * pow(saturate(1.0 - i.uv.x), 1.4);
                    col = _Color.rgb * k * i.color.a + float3(1, 1, 1) * exp(-x * x * 40.0) * pow(saturate(1.0 - i.uv.x), 6.0) * i.color.a * 0.5;
                }
                else
                {
                    // the door's light laid across the ground toward you: a fan, brightest at the threshold
                    float wv = lerp(0.12, 0.5, i.uv.y);
                    float k = saturate(1.0 - abs(i.uv.x - 0.5) / wv); k = k * k * (3.0 - 2.0 * k);
                    col = _Color.rgb * k * pow(saturate(1.0 - i.uv.y), 1.7) * (0.92 + 0.08 * sin(t * 0.6));
                }
                // fog veils the light a little (never fully)
                float f = MW_FogFactor(i.posWS) * 0.6;
                return half4(col * _Intensity * (1.0 - f), 1);
            }
            ENDHLSL
        }
    }
}
