float4 Lightning(float2 pixel, Shape shape, bool trace)
{
    float2 delta = shape.anchor.zw - shape.anchor.xy;
    float2 offset = pixel - shape.anchor.xy;
    float along = saturate(dot(offset, delta) / max(0.01, dot(delta, delta)));
    float distance = length(offset - delta * along);
    float radius = lerp(shape.state.x, shape.state.y, along);
    float intensity = shape.state.z;
    float heat = shape.state.w;
    float3 ink;
    float alpha;
    if (trace)
    {
        float rim = radius + lerp(0.55, 1.45, intensity);
        float halo = rim + lerp(0.6, 3.2, intensity);
        clip(halo - distance);
        if (distance < min(0.98, radius * 0.39) * heat) { ink = float3(243, 251, 255); alpha = 255.0; }
        else if (distance < radius * 0.53) { ink = float3(109, 172, 255); alpha = 250.0; }
        else if (distance < radius) { ink = float3(73, 102, 242); alpha = 245.0; }
        else if (distance < rim) { ink = float3(36, 29, 99); alpha = 211.0; }
        else { ink = float3(68, 99, 211); alpha = 47.0 * (1.0 - smoothstep(rim, halo, distance)); }
    }
    else
    {
        float glow = lerp(0.85, 3.45, heat);
        clip(radius + glow - distance);
        float edge = shape.detail.x;
        if (distance < min(shape.detail.y, radius * 0.73) * heat)
        {
            ink = float3(248, 253, 255);
            alpha = 255.0;
        }
        else if (distance < radius)
        {
            float light = 1.0 - distance / radius;
            ink = float3(lerp(94.0, 199.0, light), lerp(154.0, 237.0, light), 255);
            alpha = lerp(220.0, 248.0, light);
        }
        else if (distance < radius + edge * 0.81 && offset.x * delta.y > offset.y * delta.x)
        {
            ink = float3(47, 72, 139);
            alpha = edge * 188.0;
        }
        else
        {
            ink = float3(135, 200, 255);
            alpha = (1.0 - smoothstep(radius, radius + glow, distance)) * lerp(70.0, 123.0, heat);
        }
    }
    return Paint(floor(ink) / 255.0, floor(intensity * alpha) / 255.0);
}

float4 DistrictFront(float2 pixel, Shape shape)
{
    const float3 sand[5] = { float3(68, 54, 46), float3(120, 98, 68), float3(169, 141, 91),
        float3(207, 174, 114), float3(249, 217, 154) };
    const float3 fire[5] = { float3(84, 33, 35), float3(157, 43, 27), float3(224, 71, 27),
        float3(251, 132, 36), float3(255, 220, 111) };
    float2 offset = (pixel - shape.anchor.xy) / shape.detail.z - 0.5;
    offset.y = -offset.y;
    float2 delta = shape.anchor.zw;
    float2 facing = delta / max(0.00001, length(delta));
    float2 world = delta + offset;
    float time = shape.state.y;
    float edge = shape.state.x - dot(offset, facing);
    clip(min(edge + 0.28, shape.state.z - edge));
    float cross = dot(world, float2(-facing.y, facing.x));
    float grain = sin(world.y * 2.7 + world.x * 1.4 - time * 12.0);
    float fold = sin(world.x * 3.2 - world.y * 2.1 + time * 17.0 + cross);
    if (edge > 1.35) clip(grain + fold + 0.9);
    float crest = saturate(1.0 - abs(edge - 0.46) / 1.3);
    float tail = saturate(1.0 - edge / shape.state.w);
    int index = (int)clamp(floor(1.25 + crest * 3.5 + grain * 0.90 + fold * 0.45), 0.0, 4.0);
    float alpha = saturate(crest * 0.55 + tail * lerp(0.61, 0.49, shape.detail.y) + fold * 0.075);
    return Paint(lerp(sand[index], fire[index], shape.detail.y) / 255.0, alpha * shape.detail.x);
}

float4 Pillar(float2 pixel, Shape shape)
{
    const float3 palette[8] = { float3(80, 32, 31), float3(157, 48, 36), float3(216, 64, 33),
        float3(247, 117, 34), float3(255, 166, 56), float3(255, 209, 112),
        float3(255, 236, 157), float3(255, 248, 218) };
    float2 offset = (pixel - shape.anchor.xy) / shape.detail.x;
    float above = -offset.y;
    float height = shape.anchor.w;
    clip(min(above, height - above));
    float width = shape.state.x;
    float top = saturate(1.0 - (height - above) / shape.state.y);
    float roof = 1.0 - top;
    float beat = shape.anchor.z;
    float flow = above * 2.72 - beat;
    float axis = (0.14 + 0.15 * saturate(above / 3.0)) * sin(flow * 0.49) +
        0.13 * sin(above * 0.91 + beat * 0.27);
    float shaft = width * (0.89 + 0.38 * exp(-above * 1.33) + 0.11 * sin(flow)) * lerp(1.0, 0.13, top * top);
    float horns = shape.state.z * top * (0.86 + 0.13 * sin(beat * 0.46));
    float hornWidth = max(0.04, width * (0.63 + 0.17 * sin(flow * 1.4)) * sqrt(roof));
    float across = offset.x - axis;
    float edge = min(abs(across) / shaft, abs(abs(across) - horns) / hornWidth + 0.12 * top);
    clip(1.0 - edge);
    float folds = sin(across * 5.2 + flow * 0.72) * cos(across * 3.3 - flow * 0.29);
    float threads = sin(across * 14.0 - flow * 2.1) * cos(flow * 1.35 + across * 3.8);
    float light = (1.0 - edge) * 5.7 + 0.48 + 0.88 * folds + 0.74 * threads * shape.detail.y +
        roof * 0.61 - shape.state.w;
    return Paint(palette[(int)clamp(floor(light), 0.0, 7.0)] / 255.0, 1.0);
}

float4 PillarGlow(float2 pixel, Shape shape)
{
    float2 offset = pixel - shape.anchor.xy;
    float2 ellipse = offset / shape.anchor.zw;
    float weight = 1.0 - dot(ellipse, ellipse);
    clip(weight);
    float flicker = 0.90 + 0.10 * sin(dot(offset, float2(2.9, -3.5)) / shape.detail.x - shape.state.y * 7.0);
    return Paint(float3(172, 76, 36) / 255.0, weight * shape.state.x * flicker * (104.0 / 255.0));
}
