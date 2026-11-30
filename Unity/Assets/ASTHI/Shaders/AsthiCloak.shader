// ASTHI — the pilgrim's cloak. Morphs kneel <-> stand (UV1 holds kneel positions), walk sway, hem flutter in wind,
// near-black wool with a lantern rim so it reads as the silhouette in the reference.
Shader "ASTHI/Cloak"
{
    Properties
    {
        _Color ("Wool", Color) = (0.035, 0.032, 0.03, 1)
        _Stand ("Stand 0..1", Range(0, 1)) = 0
        _Walk ("Walk amount", Range(0, 1)) = 0
        _WalkPhase ("Walk phase", Float) = 0
        _Rim ("Rim from lantern", Float) = 1.4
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

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Stand, _Walk, _WalkPhase, _Rim;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 kneel : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float hem : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = lerp(v.kneel, v.positionOS.xyz, _Stand);
                float hem = v.color.r;                 // 1 at the hem, 0 at shoulders
                float t = _AsthiWind.w;
                float fl = sin(t * 2.3 + p.x * 5.0 + p.z * 3.0) * 0.5 + sin(t * 3.9 + p.x * 9.0) * 0.25;
                p.x += fl * 0.045 * hem * hem * (0.4 + 0.6 * _Stand) + _AsthiWind.x * 0.05 * hem * hem;
                p.z += fl * 0.03 * hem * hem + _AsthiWind.y * 0.05 * hem * hem;
                // walking: hem swings with the stride, body sways
                float stride = sin(_WalkPhase);
                p.z += stride * 0.09 * hem * hem * _Walk * sign(p.x + 1e-4);
                p.x += cos(_WalkPhase) * 0.015 * (1 - hem) * _Walk;
                o.posWS = TransformObjectToWorld(p);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.hem = hem;
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.nWS);
                float3 vdir = normalize(_WorldSpaceCameraPos - i.posWS);
                float3 light = AsthiLighting(i.posWS, n, 0.2);
                float rim = pow(1.0 - saturate(dot(n, vdir)), 3.0);
                float3 L = normalize(_AsthiLantern.xyz - i.posWS);
                float back = saturate(dot(-vdir, L) * 0.5 + 0.5);
                float3 lantern = _AsthiLanternColor.rgb * _AsthiLantern.w * AsthiAtten(distance(_AsthiLantern.xyz, i.posWS), _AsthiLanternColor.a);
                float3 col = _Color.rgb * light + lantern * rim * back * _Rim * 0.35;
                col = AsthiFog(col, i.posWS);
                return half4(max(col, 0), 1);
            }
            ENDHLSL
        }
    }
}
