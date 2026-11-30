// ASTHI — the dragon as a painted depth card: the reference painting itself, cut out by its depth, displaced into real 3D (stereo depth
// in the headset), always facing the viewer. It strikes by pushing its head out of the plane at you; it breathes; it bleeds red light;
// its throat burns before it breathes fire; it melts into the sand where it meets it and into the haze with distance.
Shader "ASTHI/BossCard"
{
    Properties
    {
        _MainTex ("Card (rgba)", 2D) = "white" {}
        _Fade ("Dissolve", Range(0, 1)) = 0
        _Lunge ("Lunge", Range(0, 1)) = 0
        _Hurt ("Hurt", Range(0, 1)) = 0
        _Mouth ("Mouth glow", Range(0, 1)) = 0
        _HeadUV ("Head uv (xy), radius (z), strike reach m (w)", Vector) = (0.32, 0.43, 0.3, 12)
        _MouthUV ("Mouth uv (xy), radius (z)", Vector) = (0.43, 0.33, 0.07, 0)
        _WingUV ("Wing uv (xy), radius (z), beat m (w)", Vector) = (0, 0, 0, 0)
        _Fog ("Fog", Range(0, 1)) = 0.45
        _Bright ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AsthiMeadow.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _HeadUV, _MouthUV, _WingUV; float _Fade, _Lunge, _Hurt, _Mouth, _Fog, _Bright;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float4 screen : TEXCOORD2; float head : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + 1), f.x), f.y); }
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.positionOS.xyz; float2 uv = v.uv;
                float hm = saturate(1.0 - length((uv - _HeadUV.xy) * float2(1.0, 1.2)) / _HeadUV.z); hm = hm * hm * (3.0 - 2.0 * hm);
                p.z -= _Lunge * _HeadUV.w * hm;                  // the strike: the head leaves the painting and comes at you
                p.y -= _Lunge * _HeadUV.w * 0.22 * hm;
                if (_WingUV.w > 0) { float wm = saturate(1.0 - length(uv - _WingUV.xy) / _WingUV.z); p.y += sin(_Time.y * 2.0) * _WingUV.w * wm * wm; p.z += cos(_Time.y * 2.0) * _WingUV.w * 0.5 * wm * wm; }
                p *= 1.0 + 0.008 * sin(_Time.y * 1.25);        // breathing
                o.posWS = TransformObjectToWorld(p); o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = uv; o.screen = ComputeScreenPos(o.positionCS); o.head = hm;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float a = c.a;
                float n = vn(i.uv * 38.0) * 0.6 + vn(i.uv * 9.0 + 3.1) * 0.4;
                a *= saturate((n - _Fade * 1.15 + 0.08) * 7.0);                       // dissolves into dust when it changes pose
                a *= saturate(i.posWS.y / 1.8);                                       // it rises out of the sand, not off a cut
                clip(a - 0.02);
                float3 col = c.rgb * _Bright;
                float mm = saturate(1.0 - length((i.uv - _MouthUV.xy) * float2(1.0, 0.8)) / _MouthUV.z);
                col += float3(1.0, 0.42, 0.1) * _Mouth * mm * mm * 2.2;               // the throat burns before the fire
                col += float3(0.55, 0.06, 0.02) * _Hurt * (0.25 + i.head * 0.5);       // pain: a red pulse
                col = lerp(col, MW_FogTint(i.posWS), MW_FogFactor(i.posWS) * _Fog);
                col = MW_Grade(col, i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
