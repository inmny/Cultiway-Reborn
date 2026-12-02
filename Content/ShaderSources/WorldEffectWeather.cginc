float StormNoise(float2 coordinate, int seed)
{
    int2 cell = (int2)floor(coordinate);
    float2 part = frac(coordinate);
    float2 weight = part * part * (3.0 - 2.0 * part);
    int index = cell.x + cell.y * 157;
    return lerp(lerp(SeededNoise(seed, index), SeededNoise(seed, index + 1), weight.x),
        lerp(SeededNoise(seed, index + 157), SeededNoise(seed, index + 158), weight.x), weight.y);
}

// 地景里的雾、水与门光共享天气的平滑噪声和像素取样。
float4 Landscape(float2 pixel, Shape shape)
{
    float2 local = (pixel - shape.anchor.xy) / max(shape.anchor.zw, float2(1.0, 1.0));
    float time = shape.state.x;
    int mode = (int)shape.state.y;
    int seed = (int)shape.state.z;
    float soft = saturate(1.0 - dot(local, local));
    float alpha;
    if (mode == 1)
    {
        float band = StormNoise(float2(local.x * 8.0, local.y * 3.0 - time * 2.2), seed);
        alpha = smoothstep(0.0, 0.6, soft) * (0.24 + band * 0.76);
    }
    else if (mode == 2)
    {
        alpha = smoothstep(0.0, 0.48, soft) * pow(saturate(1.0 - abs(local.x)), 1.9);
        alpha *= 0.78 + 0.22 * sin(time * 2.0 + seed);
    }
    else if (mode == 3)
    {
        alpha = smoothstep(0.22, 0.32, soft) * (1.0 - smoothstep(0.33, 0.48, soft));
    }
    else
    {
        float2 wind = float2(local.x * 3.0 - time * 0.13, local.y * 2.3);
        float fold = StormNoise(wind, seed);
        float edge = StormNoise(wind * 2.2, seed + 19);
        alpha = smoothstep(0.0, 0.7, soft) * smoothstep(0.26, 0.68, fold * 0.76 + edge * 0.24);
    }
    return Paint(shape.paint.rgb, alpha * shape.paint.a);
}

float CloudMass(float2 position, Shape shape, out float tone)
{
    int seed = (int)shape.anchor.w;
    float billow = StormNoise(position * float2(0.45, 0.47), seed);
    float folds = StormNoise(position * float2(1.06, 1.10) + float2(billow, 0.0), seed + 71);
    float fringe = StormNoise(position * float2(3.2, 2.78), seed + 11);
    float2 warp = position + float2((billow - 0.5) * 3.0, (folds - 0.5) * 1.4);
    float width = shape.paint.x / shape.paint.z;
    float margin = 1.0 - length((warp - float2(0.0, 1.85)) / float2(width * 0.42, 3.42));
    for (uint index = 0u; index < (uint)shape.paint.w; index++)
    {
        float2 tip = _EffectsPoints[(uint)shape.detail.x + 2u * index] + float2(0.0, 0.35);
        if (abs(warp.x - tip.x) > 4.0 + abs(tip.x * 0.32)) continue;
        float2 stem = float2(tip.x * 0.68, 1.85) - tip;
        float2 delta = warp - tip;
        float along = saturate(dot(delta, stem) / max(0.001, dot(stem, stem)));
        float2 cone = (delta - stem * along) / lerp(float2(2.22, 1.05), float2(3.52, 2.24), along);
        margin = max(margin, 0.81 - length(cone));
    }
    float roughness = dot(float3(billow, folds, fringe) - 0.5, float3(0.36, 0.27, 0.11));
    tone = dot(float3(billow, folds, fringe), float3(0.40, 0.40, 0.20));
    return smoothstep(0.018, 0.50, margin + roughness);
}

float4 Storm(float2 pixel, Shape shape)
{
    float opacity = shape.anchor.z;
    clip(opacity - 0.01);
    float2 size = shape.paint.xy;
    float pixelsPerTile = shape.paint.z;
    float stride = max(1.0, floor(pixelsPerTile * 0.25));
    pixel = floor(pixel / stride) * stride + stride * 0.5;
    float2 world = (pixel - size * 0.5) * float2(1.0, -1.0) / pixelsPerTile;
    float span = round((shape.anchor.x - shape.anchor.y) * 2.6 +
        sin(world.y * 0.32 - shape.anchor.x * 2.1) * 2.5 * shape.state.w);
    float2 sample = world - float2(span / pixelsPerTile, 0.0);
    float tone, oldTone;
    float mass = CloudMass(sample, shape, tone);
    clip(mass * opacity - 0.01);
    float edge = mass - CloudMass(sample + float2(-2.0, 3.0) / pixelsPerTile, shape, oldTone);
    float baseLight = saturate(0.60 * tone + 0.22 * smoothstep(-1.7, 5.0, world.y) + edge * 0.36);
    float2 scatter = world - shape.state.xy;
    float light = shape.state.z * (1.0 - smoothstep(0.02, 1.0, dot(scatter * scatter, float2(1.0 / 47.0, 1.0 / 12.0))));
    for (uint index = 0u; index < (uint)shape.paint.w; index++)
    {
        uint offset = (uint)shape.detail.x + 2u * index;
        float strength = _EffectsPoints[offset + 1u].x;
        if (strength < 0.01) continue;
        float2 away = world - _EffectsPoints[offset] - float2(0.0, 0.7);
        light += strength * (1.0 - smoothstep(0.02, 1.0, dot(away * away, float2(0.04, 1.0 / 6.8))));
    }
    light = saturate(light * lerp(0.54, 1.04, tone) * lerp(0.75, 1.0, mass));
    float3 color = lerp(float3(32, 40, 52) + baseLight * float3(51, 53, 60), float3(222, 232, 246), light);
    return Paint(floor(color) / 255.0, (1.0 - (1.0 - mass) * (1.0 - mass)) * opacity * 0.86);
}

float4 WaterCurrent(float2 pixel, Shape shape)
{
    float2 offset = pixel - shape.anchor.xy;
    clip(shape.state.z * 0.5 - max(abs(offset.x), abs(offset.y)));
    float2 world = shape.anchor.zw + offset * float2(1.0, -1.0);
    float drift = shape.state.x * 17.0;
    float ripple = sin(world.y * 1.48 + sin(world.x * 0.20 + drift * 0.26) * 0.90 - drift);
    float ribbon = sin(world.x * 0.43 - world.y * 0.20 + drift * 0.26);
    float gleam = smoothstep(0.23, 0.96, ripple) * lerp(0.25, 1.0, smoothstep(-0.62, 0.85, ribbon));
    return Paint(float3(159, 208, 255) / 255.0, shape.state.y * (0.10 + gleam * 0.78));
}
