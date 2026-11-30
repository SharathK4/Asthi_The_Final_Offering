// ASTHI — the night sky behind everything: fog colour at the horizon to a darker top, the red glow over the maze, and THE MOON —
// the only clock. Dread 0: a pale veiled moon in the mist. As the night runs out it sinks, darkens, and turns into the burning
// blood-red ring of image 22 (a dark disc, a fiery limb, slow flame wisps); when it touches the earth the night is lost.
Shader "ASTHI/MeadowSky"
{
    Properties
    {
        _SkyTop ("Sky top", Color) = (0.075, 0.077, 0.082, 1)
        _GlowDir ("Glow direction", Vector) = (-0.55, 0.5, 0.67, 0)
        _GlowColor ("Glow colour", Color) = (0.20, 0.205, 0.21, 1)
    }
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
            float4 _MW_Moon;          // xyz direction, w = dread 0..1
            float4 _MW_MoonParams;    // x = angular radius (rad), y = brightness, z = veil (fog in front of it), w = visible 0..1
            CBUFFER_START(UnityPerMaterial)
                float4 _SkyTop, _GlowDir, _GlowColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.dir = normalize(p - _WorldSpaceCameraPos); o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }
            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(h21(i), h21(i + float2(1, 0)), f.x), lerp(h21(i + float2(0, 1)), h21(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { return vnoise(p) * 0.5 + vnoise(p * 2.03 + 1.7) * 0.25 + vnoise(p * 4.1 + 3.1) * 0.125 + vnoise(p * 8.3 + 5.3) * 0.0625; }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float3 col = lerp(_MW_FogColor.rgb, _MW_FogColor.rgb * 0.62, saturate(d.y * 1.6));      // the sky is the zone's own air, darker overhead
                col += _GlowColor.rgb * pow(saturate(dot(d, normalize(_GlowDir.xyz))), 6.0) * 0.6;
                // the crimson glow of the red pillar over the maze (behind the shrine hill in image 20)
                float rk = saturate(dot(d, normalize(_MW_RedSkyDir.xyz + 1e-4)) * 0.5 + 0.5);
                float rg = pow(rk, 6.0) * saturate(d.y * 5.0 + 0.35) * saturate(1.25 - d.y * 1.6);
                col = lerp(col, _MW_RedSky.rgb * 1.15, saturate(rg * saturate(_MW_RedSky.r * 6.0)));      // deep crimson, replacing the grey (image 20)

                // ---- the moon
                float dread = saturate(_MW_Moon.w);
                float3 md = normalize(_MW_Moon.xyz + 1e-5);
                float R = _MW_MoonParams.x;
                float ang = acos(clamp(dot(d, md), -1.0, 1.0));
                float rr = ang / max(R, 1e-4);                                  // 1 at the limb
                // local disc coordinates
                float3 up = abs(md.y) > 0.98 ? float3(1, 0, 0) : float3(0, 1, 0);
                float3 ex = normalize(cross(up, md)), ey = cross(md, ex);
                float2 q = float2(dot(d, ex), dot(d, ey)) / max(R, 1e-4);
                float t = _MW_Wind.w;
                float disc = smoothstep(1.02, 0.97, rr);
                float maria = fbm(q * 2.3 + 7.1) * 0.55 + fbm(q * 6.0 + 2.0) * 0.25;
                float3 pale = float3(0.80, 0.82, 0.86) * (0.72 + 0.4 * maria) * (1.0 - 0.25 * rr * rr);
                // eclipse: the umbra creeps over the disc, the face turns copper, then nearly black
                float creep = saturate(dread * 1.6);
                float shadowEdge = (q.x * 0.8 + q.y * 0.6) * 0.5 + 0.5;          // the shadow enters from the upper right
                float umbra = smoothstep(creep + 0.15, creep - 0.15, 1.0 - shadowEdge);
                float3 copper = float3(0.26, 0.045, 0.02) * (0.6 + 0.6 * maria);
                float3 face = lerp(pale, copper, umbra);
                face = lerp(face, float3(0.035, 0.006, 0.004) * (0.7 + 0.5 * maria), saturate((dread - 0.55) / 0.35));
                // the burning ring (image 22) and its flame wisps on the upper right
                float ringK = saturate((dread - 0.35) / 0.45);
                float ring = exp(-pow((rr - 1.0) / 0.035, 2.0)) * 1.4 + exp(-pow((rr - 1.0) / 0.12, 2.0)) * 0.35;
                float a2 = atan2(q.y, q.x);
                float wispZone = saturate(cos(a2 - 0.75) * 1.6 - 0.2);
                float wn = fbm(float2(a2 * 3.0, rr * 2.5 - t * 0.12)) ;
                float wisp = wispZone * saturate(1.0 - (rr - 1.0) / 0.9) * step(1.0, rr) * smoothstep(0.45, 0.85, wn) * 1.1;
                float3 fire = float3(1.0, 0.22, 0.05);
                float3 moon = face * disc * _MW_MoonParams.y + fire * (ring + wisp) * ringK * 1.6;
                // halo in the mist: silver at first, a red bloom at the end
                float halo = exp(-ang / max(R * 2.6, 1e-4)) * 0.2 + exp(-ang / max(R * 6.0, 1e-4)) * 0.035;
                moon += lerp(float3(0.55, 0.57, 0.62), float3(0.9, 0.12, 0.04), saturate(dread * 1.3)) * halo * _MW_MoonParams.y;
                // the moon sits behind the mist: veiled near the horizon, never fully hidden; below the horizon it is gone
                float above = smoothstep(-0.01, 0.02, d.y);
                col = lerp(col, col + moon, _MW_MoonParams.w * above * (1.0 - _MW_MoonParams.z * (1.0 - saturate(d.y * 4.0))));
                // the whole sky blushes as the night runs out
                col += float3(0.05, 0.004, 0.002) * dread * dread * saturate(1.0 - d.y * 1.2);

                float dn = frac(sin(dot(i.screen.xy / max(i.screen.w, 1e-4) * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                return half4(col + dn / 255.0, 1);
            }
            ENDHLSL
        }
    }
}
