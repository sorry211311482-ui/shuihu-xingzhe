#ifndef SONGFENG_NOISE_INCLUDED
#define SONGFENG_NOISE_INCLUDED
float roadHash(float2 p)
{
    p = frac(p * float2(.1031, .11369));
    p += dot(p, p.yx + 19.19);
    return frac(p.x * p.y * 17.31);
}

float roadNoise(float3 p)
{
    float3 base = floor(p);
    float3 a = frac(p);
    a = a * a * (3 - 2 * a);
    float2 xy = base.xy + base.z * float2(31, 17);
    float2 next = xy + float2(31, 17);
    float lower = lerp(lerp(roadHash(xy), roadHash(xy + float2(1,0)), a.x),
                       lerp(roadHash(xy + float2(0,1)), roadHash(xy + 1), a.x), a.y);
    float upper = lerp(lerp(roadHash(next), roadHash(next + float2(1,0)), a.x),
                       lerp(roadHash(next + float2(0,1)), roadHash(next + 1), a.x), a.y);
    return lerp(lower, upper, a.z);
}

float roadForwardScatter(float cosine, float g)
{
    float denominator = max(.04, 1 + g * g - 2 * g * cosine);
    return (1 - g * g) / (denominator * sqrt(denominator));
}
#endif
