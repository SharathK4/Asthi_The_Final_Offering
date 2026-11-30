// ASTHI — geometric meadow grass. Vertex color: r = height along blade (0 root..1 tip), g = random, b = flower, a = blade AO.
// Wind gusts travel across the field, blades part around the pilgrim, tips frost silver, the lantern turns the meadow ember-red.
Shader "ASTHI/Grass"
{
    Properties
    {
        _Root ("Root color", Color) = (0.03, 0.035, 0.03, 1)
        _Blade ("Blade color", Color) = (0.17, 0.17, 0.15, 1)
        _Tip ("Frosted tip color", Color) = (0.62, 0.62, 0.62, 1)
        _Flower ("Flower color", Color) = (0.95, 0.55, 0.2, 1)
        _WindStrength ("Wind strength", Float) = 0.18
        _Translucency ("Translucency", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiWorld.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Root, _Blade, _Tip, _Flower;
                float _WindStrength, _Translucency;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float4 color : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float h = v.color.r;
                float bend = h * h;
                float t = _AsthiWind.w;
                float2 wd = normalize(_AsthiWind.xy + 1e-4);
                float phase = dot(p.xz, wd) * 0.22 - t * 1.3;
                float gust = 0.55 + 0.45 * sin(phase) * sin(phase * 0.37 + 1.7);
                float flutter = sin(t * 3.7 + v.color.g * 40.0 + p.x * 1.3) * 0.25;
                float s = _WindStrength * (_AsthiWind.z) * bend * (gust + flutter);
                p.xz += wd * s;
                p.y -= abs(s) * 0.35 * h;
                // part around the pilgrim
                float2 away = p.xz - _AsthiPlayerPos.xz;
                float dist = length(away);
                float push = saturate(1.0 - dist / max(_AsthiPlayerPos.w, 1e-3));
                p.xz += normalize(away + 1e-4) * push * 0.45 * bend;
                p.y -= push * 0.30 * h;
                o.posWS = p;
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(p);
                o.color = v.color;
                return o;
            }

            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float h = i.color.r;
                float3 n = normalize(i.nWS) * (front ? 1 : -1);
                n = normalize(n + float3(0, 0.9, 0));
                float3 col = lerp(_Root.rgb, _Blade.rgb * (0.7 + 0.6 * i.color.g), saturate(h * 1.6));
                col = lerp(col, _Tip.rgb * (0.75 + 0.5 * i.color.g), smoothstep(0.55, 1.0, h) * (0.55 + 0.45 * i.color.g));
                col = lerp(col, _Flower.rgb, i.color.b * smoothstep(0.75, 0.95, h));
                col *= lerp(0.45, 1.0, i.color.a);
                float3 light = AsthiLighting(i.posWS, n, 0.85);
                light += AsthiLighting(i.posWS, -n, 0.85) * _Translucency * h;
                float3 lit = col * light;
                lit = AsthiFog(lit, i.posWS);
                lit += AsthiGrain(i.positionCS.xy) * 0.008;
                return half4(max(lit, 0), 1);
            }
            ENDHLSL
        }
    }
}
