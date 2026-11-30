// ASTHI — shared world model for the walkable meadow (terrain, grass, trees, pilgrim, props).
// One light only: the lantern (red-orange, warm), a dim fog-grey ambient, height fog, and one global wind.
// All values are globals pushed every frame by MeadowWorld.cs.
#ifndef ASTHI_MEADOW_INCLUDED
#define ASTHI_MEADOW_INCLUDED

float4 _MW_FogColor;        // rgb fog colour, a = density (1/m)
float4 _MW_FogParams;       // x = height falloff (1/m), y = fog base height, z = max fog, w = fog start (m)
float4 _MW_Ambient;         // rgb ambient (sky-fog light), a = ground bounce
float4 _MW_LanternPos;      // xyz, w = radius (m)
float4 _MW_LanternColor;    // rgb, a = intensity
float4 _MW_Wind;            // xy = direction (xz), z = strength, w = time
float4 _MW_Gust;            // x = gust 0..1, y = gust front position along wind, z = gust width
float4 _MW_Pilgrim;         // xyz = pilgrim feet, w = trail radius
float4 _MW_Eye;             // xyz = photo eye (projection origin), w = plate/dome fade (0..1)
float4 _MW_Grade;           // x = desaturate, y = exposure, z = cool shift, w = dither strength
float4 _MW_Light2Pos;       // the world's second light: the shrine's golden staff, then the maze's red pillar, then the door (xyz, w = radius)
float4 _MW_Light2Color;     // rgb, a = intensity
float4 _MW_RedSky;          // rgb = colour * level (behind the shrine hill / over the maze), w = unused
float4 _MW_RedSkyDir;       // xyz direction of the red glow
float4 _MW_MoonDir;         // xyz toward the moon
float4 _MW_MoonColor;       // rgb, a = intensity (soft wrapped key light)
float4 _MW_FogSun;          // rgb, a = strength: light scattered toward the viewer when looking into the sun (0 in the moonlit scenes)

TEXTURE2D(_MW_Plate); SAMPLER(sampler_MW_Plate);

// ---- the photo plate as seen from its eye: world position -> plate uv (equal-angle 174 x 98 deg, v up)
float2 MW_PlateUV(float3 posWS)
{
    float3 d = posWS - _MW_Eye.xyz;
    float az = degrees(atan2(d.x, d.z));
    float el = degrees(atan2(d.y, length(d.xz)));
    return float2(az / 174.0 + 0.5, 1.0 - (49.0 - el) / 98.0);
}

// ---- lantern: smooth inverse-square with a soft window at the radius
float MW_LanternAtten(float3 posWS, out float3 L)
{
    float3 dv = _MW_LanternPos.xyz - posWS;
    float d = length(dv);
    L = dv / max(d, 1e-4);
    float r = max(_MW_LanternPos.w, 0.01);
    float x = saturate(1.0 - pow(d / r, 4.0));
    float k = 1.0 / (1.0 + (d / 1.2) * (d / 1.2));
    return x * x * k * sqrt(k);                     // a hot core that falls off within ~3 m, like the photo's glow
}

float3 MW_Light2(float3 posWS, float3 n, float wrap)
{
    float3 dv = _MW_Light2Pos.xyz - posWS; float d = length(dv); float3 L = dv / max(d, 1e-4);
    float r = max(_MW_Light2Pos.w, 0.01);
    float x = saturate(1.0 - pow(d / r, 4.0));
    float att = x * x / (1.0 + (d / (r * 0.22)) * (d / (r * 0.22)));
    return _MW_Light2Color.rgb * (_MW_Light2Color.a * att * saturate((dot(n, L) + wrap) / (1.0 + wrap)));
}

// albedo lit by ambient + lantern. trans = translucency (grass blades, cloak edges), wrap = soft wrap lighting
float3 MW_Moon(float3 n)
{
    float k = saturate(dot(n, _MW_MoonDir.xyz) * 0.6 + 0.4);
    return _MW_MoonColor.rgb * (_MW_MoonColor.a * k * k);
}
float3 MW_Light(float3 albedo, float3 posWS, float3 n, float trans, float wrap)
{
    float hemi = 0.55 + 0.45 * n.y;
    float3 amb = _MW_Ambient.rgb * (hemi + _MW_Ambient.a * (1.0 - hemi)) + MW_Moon(n);
    float3 L; float att = MW_LanternAtten(posWS, L);
    float ndl = saturate((dot(n, L) + wrap) / (1.0 + wrap));
    float back = saturate(-dot(n, L)) * trans;            // light through thin blades / fabric
    float3 lan = _MW_LanternColor.rgb * (_MW_LanternColor.a * att) * (ndl + back);
    // photographic response: where the flame dominates, the night ambient sinks away (pure, saturated red like image 18)
    amb *= 1.0 / (1.0 + dot(lan, float3(0.3, 0.59, 0.11)) * 3.0);
    return albedo * (amb + lan + MW_Light2(posWS, n, wrap));
}

// the same, for the pilgrim himself: the lantern hangs centimetres from him, so its near field is faded (he stays a dark silhouette)
float3 MW_LightNear(float3 albedo, float3 posWS, float3 n, float trans, float wrap, float nearFade)
{
    float hemi = 0.55 + 0.45 * n.y;
    float3 amb = _MW_Ambient.rgb * (hemi + _MW_Ambient.a * (1.0 - hemi)) + MW_Moon(n);
    float3 L; float att = MW_LanternAtten(posWS, L);
    float d = length(_MW_LanternPos.xyz - posWS);
    att *= saturate((d - 0.12) / max(nearFade, 1e-3)) * 0.35;
    float ndl = saturate((dot(n, L) + wrap) / (1.0 + wrap));
    float3 lan = _MW_LanternColor.rgb * (_MW_LanternColor.a * att) * (ndl + saturate(-dot(n, L)) * trans);
    amb *= 1.0 / (1.0 + dot(lan, float3(0.3, 0.59, 0.11)) * 3.0);
    return albedo * (amb + lan + MW_Light2(posWS, n, wrap));
}

// frost glints on bright tips when the lantern is close
float3 MW_Glint(float lum, float3 posWS, float3 viewDir, float amount)
{
    float3 L; float att = MW_LanternAtten(posWS, L);
    float s = pow(saturate(lum * 1.25), 6.0) * amount;
    return _MW_LanternColor.rgb * (_MW_LanternColor.a * att * s) * (0.6 + 0.4 * saturate(dot(viewDir, L) * 0.5 + 0.5));
}

// ---- height + distance fog
float MW_FogFactor(float3 posWS)
{
    float3 cam = _WorldSpaceCameraPos;
    float dist = max(0.0, length(posWS - cam) - _MW_FogParams.w);
    float hgt = exp(-max(0.0, (posWS.y + cam.y) * 0.5 - _MW_FogParams.y) * _MW_FogParams.x);
    float f = 1.0 - exp(-dist * _MW_FogColor.a * (0.35 + 0.65 * hgt));
    return min(f, _MW_FogParams.z);
}

// the fog's own colour along a view ray: brightest looking toward the sun hidden in the haze (forward scattering)
float3 MW_FogTint(float3 posWS)
{
    float3 v = normalize(posWS - _WorldSpaceCameraPos);
    float s = saturate(dot(v, normalize(_MW_MoonDir.xyz)));
    return _MW_FogColor.rgb + _MW_FogSun.rgb * (_MW_FogSun.a * (pow(s, 8.0) * 0.85 + pow(s, 2.0) * 0.3));
}

float3 MW_Fog(float3 col, float3 posWS)
{
    return lerp(col, MW_FogTint(posWS), MW_FogFactor(posWS));
}

// ---- grade: the reference's palette (desaturated, cool greys, warm only where the lantern touches)
float3 MW_Grade(float3 c, float2 screenUV)
{
    // photographic highlight roll-off that keeps the hue: the lantern's red stays red instead of clipping to salmon-white,
    // and only the very hottest core warms toward orange-yellow (like the flame's glow in image 18)
    float m = max(c.r, max(c.g, c.b));
    if (m > 0.75)
    {
        float mm = 0.75 + 0.25 * (1.0 - exp(-(m - 0.75) / 0.25));
        float hot = saturate((m - 2.5) / 14.0);
        c = lerp(c * (mm / m), float3(1.0, 0.52, 0.22) * mm, hot * 0.55);
    }
    float l = dot(c, float3(0.3, 0.59, 0.11));
    c = lerp(c, l.xxx, _MW_Grade.x);
    c *= _MW_Grade.y;
    c += float3(-0.004, 0.0, 0.006) * _MW_Grade.z;
    // ordered dither against banding in the fog
    float d = frac(sin(dot(screenUV, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
    return c + d * _MW_Grade.w / 255.0;
}

// ---- wind: a slow rolling wave + gust front + per-plant flutter. h = height fraction 0..1, phase = per plant
float3 MW_WindOffset(float3 rootWS, float h, float phase, float stiffness)
{
    float t = _MW_Wind.w;
    float2 dir = normalize(_MW_Wind.xy + 1e-4);
    float along = dot(rootWS.xz, dir);
    float roll = 0.5 + 0.5 * sin(along * 0.35 - t * 1.1 + sin(t * 0.21) * 1.5);
    float gust = _MW_Gust.x * exp(-pow((along - _MW_Gust.y) / max(_MW_Gust.z, 0.1), 2.0));
    float amp = _MW_Wind.z * (0.35 + 0.65 * roll) + gust * 1.6;
    float flutter = sin(t * (2.3 + phase * 1.7) + phase * 6.2832 + along * 1.3) * (0.25 + 0.35 * amp);
    float bend = (amp * 0.55 + flutter * 0.25) * h * h / stiffness;
    float2 side = float2(-dir.y, dir.x) * sin(t * 1.7 + phase * 4.0) * 0.08 * h * amp;
    return float3(dir.x * bend + side.x, -bend * bend * 0.35, dir.y * bend + side.y);
}

// ---- trail: plants part around the pilgrim's feet and cloak hem
float3 MW_Trail(float3 rootWS, float h)
{
    float2 d = rootWS.xz - _MW_Pilgrim.xz;
    float r = length(d);
    float k = saturate(1.0 - r / max(_MW_Pilgrim.w, 0.01));
    k = k * k * (3.0 - 2.0 * k);
    float2 push = (r > 1e-3 ? d / r : float2(0, 1)) * k * 0.55 * h;
    return float3(push.x, -k * 0.35 * h, push.y);
}
#endif
