#ifndef CULTIWAY_CITY_RAIN_FIRE
#define CULTIWAY_CITY_RAIN_FIRE

float SeededNoise(int seed, int index)
{
    uint value = (uint)seed + (uint)index * 0x9e3779b9u;
    value = (value ^ (value >> 16)) * 0x7feb352du;
    value = (value ^ (value >> 15)) * 0x846ca68bu;
    return ((value ^ (value >> 16)) >> 8) / 16777216.0;
}

float FireHash(int index)
{
    return SeededNoise(67349, index);
}

float FireNoise(float2 coordinate)
{
    int2 cell = (int2)floor(coordinate);
    float2 fraction = frac(coordinate);
    float2 weight = fraction * fraction * (3.0 - 2.0 * fraction);
    int low = cell.x + 3251 * cell.y;
    return lerp(lerp(FireHash(low), FireHash(low + 1), weight.x),
        lerp(FireHash(low + 3251), FireHash(low + 3252), weight.x), weight.y);
}

float3 HeatColor(float heat)
{
    float temperature = floor(saturate(heat) * 191.0) * (6.0 / 191.0);
    if (temperature < 1.0)
        return lerp(float3(92, 21, 15), float3(164, 44, 23), temperature) / 255.0;
    if (temperature < 2.0)
        return lerp(float3(164, 44, 23), float3(230, 79, 30), temperature - 1.0) / 255.0;
    if (temperature < 3.0)
        return lerp(float3(230, 79, 30), float3(254, 135, 48), temperature - 2.0) / 255.0;
    if (temperature < 4.0)
        return lerp(float3(254, 135, 48), float3(255, 191, 88), temperature - 3.0) / 255.0;
    if (temperature < 5.0)
        return lerp(float3(255, 191, 88), float3(255, 233, 166), temperature - 4.0) / 255.0;
    return lerp(float3(255, 233, 166), float3(255, 251, 228), temperature - 5.0) / 255.0;
}

float MouthSplit(float u, float v, float size, float age, float height, out float grain)
{
    float opening = lerp(0.54, 1.0, smoothstep(0.0, 0.13, age));
    grain = FireNoise(float2(u * 1.24 + height, v * 0.92 - age * 5.0));
    float along = (u - 0.45) / ((1.45 + size * 1.85) * opening);
    float across = (v + (grain - 0.5) * 0.79) / ((0.60 + size * 1.32) * opening);
    return 1.0 - along * along - across * across;
}

#endif
