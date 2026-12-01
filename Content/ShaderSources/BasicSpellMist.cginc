float4 GustPuffsInk(float2 pixel, Shape shape)
{
    const float3 shade = float3(74, 121, 120);
    float2 sampleAt = float2(pixel.x, shape.anchor.w - pixel.y);
    float2 axis = shape.anchor.xy, side = float2(-axis.y, axis.x);
    float4 result = 0.0;
    for (uint index = 0u; index < (uint)shape.detail.z; index += 5u)
    {
        uint start = (uint)shape.detail.y + index;
        float2 delta = (sampleAt - _EffectsPoints[start]) / shape.anchor.z;
        float2 size = _EffectsPoints[start + 1u];
        float2 profile = float2(dot(delta, axis), dot(delta, side)) / size;
        float depth = dot(profile, profile);
        if (depth > 1.19) continue;
        float2 shapeAt = _EffectsPoints[start + 4u];
        float angle = atan2(profile.y, profile.x);
        float edge = 1.0 + 0.11 * cos(angle * 5.0 + shapeAt.x) + 0.065 * sin(angle * 3.0 - shapeAt.x);
        if (depth > edge) continue;
        if (shapeAt.y > 0.5)
        {
            float2 foot = _EffectsPoints[start + 2u] + delta;
            float distance = dot(foot, foot);
            float along = dot(foot, axis);
            if (along <= 0.0 || distance < shape.state.x || distance > shape.state.y ||
                abs(dot(foot, side)) > along * shape.state.z) continue;
        }
        float2 light = _EffectsPoints[start + 3u];
        float lit = profile.x * 0.73 + delta.y * 0.42 / size.y +
            0.21 * sin(profile.y * 3.6 - profile.x * 1.8 + shapeAt.x);
        float3 color = lit < -0.27 ? shade : (lit < 0.24 ? float3(132, 182, 168) : float3(207, 231, 198));
        bool rim = depth > edge - 0.19;
        if (rim && result.a < 96.0) color = light.y > 0.80 ? shade : float3(37, 66, 67);
        if (!rim && light.y > 0.0 && lit > 0.49 - 0.29 * light.y)
            color = floor(lerp(color, float3(244, 248, 213), light.y));
        if (shape.state.w > 0.5) color = depth > edge - 0.26 ? shade : float3(181, 184, 144);

        float alpha = round(255.0 * saturate(light.x));
        float weight = result.a * (255.0 - alpha) / 255.0;
        float coverage = alpha + weight;
        if (coverage <= 0.0) continue;
        result = float4(floor(lerp(color, result.rgb, weight / coverage)), round(coverage));
    }
    return Paint(result.rgb / 255.0, result.a / 255.0);
}

float MistBankNoise(float2 position, int seed)
{
    int2 cell = (int2)floor(position);
    float2 part = smoothstep(0.0, 1.0, frac(position));
    int origin = cell.x + cell.y * 7919;
    return lerp(lerp(SeededNoise(seed, origin), SeededNoise(seed, origin + 1), part.x),
        lerp(SeededNoise(seed, origin + 7919), SeededNoise(seed, origin + 7920), part.x), part.y);
}

float4 VenomMistInk(float2 pixel, Shape shape)
{
    float2 position = (pixel - 0.5 * shape.anchor.xx) * float2(1.0, -1.0) / shape.anchor.y;
    float distance = length(position);
    float depth = shape.anchor.z - distance;
    clip(depth);
    int seed = (int)shape.anchor.w;
    float clock = shape.state.x;
    float push = clock * 0.69 / max(0.95, distance);
    float swell = MistBankNoise(position * float2(0.94, 1.55) +
        float2(0.22 * position.y, 0.0) - position * push, seed);
    float gap = MistBankNoise(position * float2(1.87, 2.48) +
        float2(clock * 1.32, 0.46 * position.x + 0.58 * swell), seed ^ 917);
    float bank = 2.1 * (0.69 * swell + 0.31 * gap - 0.47);
    float edge = 1.0 - smoothstep(0.0, 0.41 + 0.26 * bank, depth);
    float torn = shape.state.y * lerp(0.98, 1.56, saturate((depth - 0.25) / 1.75));
    float density = bank + shape.paint.x + 0.13 - 0.18 * edge - torn;
    float thinning = lerp(0.28, 1.0, smoothstep(0.03, 0.38 + 0.23 * gap, depth));
    float body = 0.87 * smoothstep(-0.34, 0.28, density) * lerp(1.0, thinning, shape.paint.y);
    float skirt = edge * shape.state.w * lerp(0.245, 0.47, saturate((bank + 0.62) / 1.22));
    float3 color = density > 0.30 ? float3(49, 28, 68) : (density > -0.07 ? float3(78, 46, 102) : float3(110, 76, 126));
    return SpellColor(color, shape.state.z * max(body, skirt));
}

float4 VenomRollsInk(float2 pixel, Shape shape)
{
    float2 position = (pixel - 0.5 * shape.anchor.xx) * float2(1.0, -1.0) / shape.anchor.y;
    clip(shape.anchor.z - length(position));
    float4 color = 0.0;
    for (uint index = 0u; index < (uint)shape.detail.z; index += 7u)
    {
        uint start = (uint)shape.detail.y + index;
        float2 origin = _EffectsPoints[start];
        float2 axis = _EffectsPoints[start + 1u];
        float2 span = _EffectsPoints[start + 2u];
        float2 offset = position - origin;
        float along = dot(offset, axis) / span.x;
        float tail = saturate(-along);
        float2 shapeAt = _EffectsPoints[start + 4u];
        float across = dot(offset, float2(-axis.y, axis.x)) / span.y + shapeAt.x * tail * tail;
        float ripple = 0.13 * sin(3.2 * along + 4.7 * across + shapeAt.y);
        float outer = 1.0 - along * along - across * across + ripple;
        float2 bite = (float2(along, across) - _EffectsPoints[start + 3u]) * float2(1.77, 1.68);
        float hollow = dot(bite, bite) - 1.0;
        float2 edge = _EffectsPoints[start + 5u];
        float thickness = min(outer, hollow) - edge.x * (0.48 + 0.39 * tail);
        if (thickness <= 0.0) continue;
        bool lit = along > -0.23 && across > -0.48 && hollow < edge.y && outer > 0.18;
        float cover = shape.anchor.w * _EffectsPoints[start + 6u].x * lerp(0.22, 0.89, saturate(thickness / 0.36));
        cover *= lit ? 1.10 : 1.0;
        if (cover * 255.0 <= color.a) continue;
        color.rgb = lit ? (hollow < 0.48 && along > 0.12 ? float3(212, 224, 116) : float3(157, 173, 64)) :
            (thickness > 0.48 ? float3(78, 46, 102) : float3(103, 62, 128));
        color.a = round(255.0 * saturate(cover));
    }
    return Paint(color.rgb / 255.0, color.a / 255.0);
}
