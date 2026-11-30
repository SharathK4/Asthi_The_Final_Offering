#ifndef ASTHI_WORLD_INCLUDED
#define ASTHI_WORLD_INCLUDED
// Shared lighting for the night world: the lantern is the only true light (+ bees / exit beam / checkpoint),
// everything else is ambient moon-fog. Globals are pushed by AsthiWorldLighting.

float4 _AsthiLantern;        // xyz pos, w intensity
float4 _AsthiLanternColor;   // rgb, a radius
float4 _AsthiLight2;         // secondary point light (bees / checkpoint / door)
float4 _AsthiLight2Color;
float4 _AsthiBeam;           // xyz base of the vertical red pillar, w intensity
float4 _AsthiBeamColor;      // rgb, a radius
float4 _AsthiAmbient;        // rgb ambient (moonlit fog), a = exposure
float4 _AsthiFogColor;       // rgb, a = max opacity
float4 _AsthiFogParams;      // x density, y height falloff, z fog base height, w near clear distance
float4 _AsthiPlayerPos;      // xyz character pos, w trample radius
float4 _AsthiWind;           // xy dir, z strength, w time

float AsthiAtten(float d, float radius)
{
    float f = saturate(1.0 - (d * d) / (radius * radius));
    return f * f / (1.0 + 2.5 * d * d / (radius * radius));
}

float3 AsthiPoint(float3 p, float3 n, float4 lp, float4 lc, float wrap)
{
    float3 L = lp.xyz - p;
    float d = length(L);
    L /= max(d, 1e-3);
    float ndl = saturate((dot(n, L) + wrap) / (1.0 + wrap));
    return lc.rgb * lp.w * ndl * AsthiAtten(d, lc.a);
}

float3 AsthiLighting(float3 p, float3 n, float wrap)
{
    float3 c = _AsthiAmbient.rgb * (0.55 + 0.45 * saturate(n.y * 0.5 + 0.5));
    c += AsthiPoint(p, n, _AsthiLantern, _AsthiLanternColor, wrap);
    c += AsthiPoint(p, n, _AsthiLight2, _AsthiLight2Color, wrap);
    // vertical light pillar: distance to its axis
    float2 dxz = p.xz - _AsthiBeam.xz;
    float db = length(dxz);
    float3 Lb = normalize(float3(-dxz.x, 0.25, -dxz.y) + 1e-4);
    c += _AsthiBeamColor.rgb * _AsthiBeam.w * AsthiAtten(db, _AsthiBeamColor.a) * saturate((dot(n, Lb) + 0.6) / 1.6);
    return c;
}

float AsthiFogFactor(float3 p)
{
    float d = max(0.0, distance(p, _WorldSpaceCameraPos) - _AsthiFogParams.w);
    float h = max(0.0, p.y - _AsthiFogParams.z);
    float dens = _AsthiFogParams.x * exp(-h * _AsthiFogParams.y);
    return min(1.0 - exp(-d * dens), _AsthiFogColor.a);
}

float3 AsthiFog(float3 col, float3 p)
{
    // fog glows where the lantern / beam light it (cheap in-scattering)
    float3 fogc = _AsthiFogColor.rgb;
    float dl = distance(p, _AsthiLantern.xyz);
    fogc += _AsthiLanternColor.rgb * _AsthiLantern.w * 0.06 * AsthiAtten(dl, _AsthiLanternColor.a * 1.6);
    fogc += _AsthiBeamColor.rgb * _AsthiBeam.w * 0.05 * AsthiAtten(length(p.xz - _AsthiBeam.xz), _AsthiBeamColor.a * 2.0);
    return lerp(col, fogc, AsthiFogFactor(p));
}

float AsthiGrain(float2 sp)
{
    float2 q = frac(sp * float2(0.1031, 0.1030));
    q += dot(q, q.yx + 33.33);
    return frac((q.x + q.y) * q.x) - 0.5;
}

#endif
