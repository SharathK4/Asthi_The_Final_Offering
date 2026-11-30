#ifndef ASTHI_COMMON_INCLUDED
#define ASTHI_COMMON_INCLUDED

// Cheap hash / value noise (no textures) — good enough for shimmer & organic fronts on Quest.
float AsthiHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float AsthiNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = AsthiHash21(i);
    float b = AsthiHash21(i + float2(1, 0));
    float c = AsthiHash21(i + float2(0, 1));
    float d = AsthiHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// 16-bit value packed as RG8 (R high byte, G low byte). Linear, so bilinear filtering stays exact.
float AsthiDecode16(float2 rg)
{
    return (rg.x * 65280.0 + rg.y * 255.0) / 65535.0;
}

// Triangular-PDF dither to kill banding in the deep darks (critical on Quest's displays).
float3 AsthiDither(float3 col, float2 screenPos)
{
    float n = AsthiHash21(screenPos) + AsthiHash21(screenPos + 17.17) - 1.0;
    return col + n / 255.0;
}

#endif
