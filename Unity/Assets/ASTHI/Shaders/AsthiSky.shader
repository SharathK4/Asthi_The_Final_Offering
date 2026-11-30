// ASTHI — night sky dome: fog-grey gradient with drifting cloud banks and an optional red horizon wash (behind the shrine).
Shader "ASTHI/Sky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.05, 0.055, 0.06, 1)
        _Horizon ("Horizon", Color) = (0.16, 0.165, 0.17, 1)
        _Noise ("Noise", 2D) = "grey" {}
        _RedDir ("Red wash direction (xyz) strength (w)", Vector) = (0, 0.2, 1, 0)
        _RedColor ("Red wash", Color) = (0.45, 0.02, 0.02, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiWorld.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST, _Top, _Horizon, _RedDir, _RedColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.dir = p - _WorldSpaceCameraPos;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float3 col = lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.55));
                float2 uv = d.xz / (0.25 + up) * 0.18 + _AsthiWind.w * float2(0.004, 0.0015);
                float4 nz = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv);
                float cloud = smoothstep(0.35, 0.8, nz.r * 0.7 + nz.g * 0.3);
                col *= 0.85 + 0.35 * cloud;
                float red = pow(saturate(dot(d, normalize(_RedDir.xyz)) * 0.5 + 0.5), 6.0) * _RedDir.w * saturate(1.2 - up * 1.5);
                col += _RedColor.rgb * red;
                col = lerp(col, _AsthiFogColor.rgb, saturate(1.0 - up * 3.0) * 0.6);
                col += AsthiGrain(i.positionCS.xy) * 0.006;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
