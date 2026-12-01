float4 Mouth(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) / shape.detail.x;
    float u = dot(offset, shape.anchor.zw);
    float v = dot(offset, float2(-shape.anchor.w, shape.anchor.z));
    float age = shape.state.y;
    float grain;
    float split = MouthSplit(u, v, shape.state.x, age, shape.state.z, grain);
    clip(split + 0.42);
    float linger = 1.0 - smoothstep(0.17, 0.29, age);
    float flash = 1.0 - smoothstep(0.035, 0.145, age);
    float edge = smoothstep(-0.42, 0.13, split) * (1.0 - smoothstep(0.20, 0.62, split));
    float lick = smoothstep(0.25, 0.76, grain + (v > 0.0 ? 0.13 : 0.0));
    float alpha = shape.state.w * linger * edge * (0.24 + 0.72 * flash) * lick;
    return Paint(HeatColor(0.38 + flash * (0.19 + 0.36 * lick)), alpha);
}

float4 GroundFlash(float2 pixel, Shape shape)
{
    float2 offset = pixel - shape.anchor.xy;
    float width = shape.detail.y;
    float cross = dot(offset, float2(-shape.anchor.w, shape.anchor.z));
    float distance = sqrt(max(0.0, dot(offset, offset) + cross * cross * (rcp(width * width) - 1.0)));
    float radius = shape.state.x, area = shape.state.y, age = shape.state.z;
    float flash = shape.detail.z > 0.5 ? 1.0 - smoothstep(0.09, 0.36, age) :
        0.54 * (1.0 - smoothstep(0.035, 0.17, age));
    float hot = shape.detail.x;
    float heat = hot > age ? 0.16 * (1.0 - age / hot) : 0.0;
    float embers = heat > 0.0 ? min(area, radius) * 0.86 : 0.0;
    clip(max(flash > 0.005 ? area : 0.0, embers) - distance);
    float grain = FireNoise(float2(pixel.x * 0.23 + shape.state.w * 0.23, pixel.y * 0.25 - age));
    float roll = 1.0 - smoothstep(0.73, 1.0, distance / max(0.01, area));
    float glow = flash * roll * (0.16 + 0.29 * grain);
    if (embers > 0.01)
        glow += heat * (1.0 - smoothstep(0.68, 1.0, distance / embers)) * (0.48 + 0.52 * grain);
    return Paint(HeatColor(0.29 + 0.30 * flash + 0.16 * grain), glow);
}

float4 Impact(float2 pixel, Shape shape)
{
    float radius = shape.state.x, area = shape.state.y, age = shape.state.z, seed = shape.state.w;
    float2 offset = pixel - shape.anchor.xy;
    float force = 1.0 - smoothstep(0.092, 0.33, age);
    float first = 1.0 - smoothstep(0.019, 0.084, age);
    float rise = radius * shape.detail.x * smoothstep(0.018, 0.077, age);
    float spread = smoothstep(0.017, 0.15, age);
    float2 foot = offset + float2(0.0, rise * 0.63);
    float reach = length(offset) / area;
    clip(1.0 - min(reach, length(foot) / area));
    float fuse = 0.0;
    if (reach < 1.0)
    {
        float stripe = FireNoise(offset / radius * float2(9.8, 8.9) + float2(seed * 0.31, -3.0 * age));
        float driving = reach > 0.02 ? dot(offset, shape.anchor.zw) / (reach * area) : 0.0;
        float rim = 1.0 - smoothstep(0.085, 0.29, abs(reach - lerp(0.40, 0.78, spread)));
        fuse = smoothstep(0.28, 0.74, stripe + 0.23 * driving) * rim * (1.0 - smoothstep(0.86, 1.0, reach));
    }
    float forward = dot(foot, shape.anchor.zw) / area;
    float lateral = dot(foot, float2(-shape.anchor.w, shape.anchor.z)) / area;
    float curl = FireNoise(foot / radius * float2(4.7, 5.9) + float2(seed * 0.16, -12.0 * age));
    float grain = FireNoise(foot / radius * float2(10.6, 11.8) + float2(curl, seed * 0.12 - 14.0 * age));
    float lip = sqrt(forward * forward * 1.12 + lateral * lateral * 1.38) + 0.31 * (grain - 0.5);
    float trough = 1.0 - smoothstep(0.16, 0.60 + 0.17 * spread, lip);
    float splash = trough * smoothstep(0.35, 0.83, curl * 0.67 + grain * 0.33 + 0.24 * first);
    float alpha = force * max(splash, fuse * 0.88);
    clip(alpha - 0.028);
    return Paint(HeatColor(0.18 + 0.48 * splash + 0.19 * fuse + 0.22 * first + 0.16 * grain), alpha);
}

float4 Core(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) / shape.state.x;
    float u = dot(offset, shape.anchor.zw);
    float v = dot(offset, float2(-shape.anchor.w, shape.anchor.z));
    float stretch = shape.state.y, phase = shape.state.z * 8.3;
    float drift = shape.detail.x;
    float trail = shape.detail.y, wake = shape.detail.z;
    clip(min(min(u + wake, 1.17 * stretch - u), 1.25 - abs(v)));
    float curl = FireNoise(float2(u * 2.3 + phase, v * 2.0 + drift));
    float grain = FireNoise(float2(u * 4.6 + phase * 1.7 + curl, v * 5.1 + drift));
    float tilt = (curl - 0.5) * 0.29;
    float coreEdge = length(float2((u - 0.03) / stretch, (v + tilt * 0.7) / 0.91));
    float rim = coreEdge + (grain - 0.5) * 0.22 + (curl - 0.5) * 0.15;
    float body = 1.0 - smoothstep(0.76, 1.08, rim);
    float tail = 0.0;
    if (trail > 0.001 && u < -0.36)
    {
        float progress = saturate((-u - 0.36) / (wake - 0.36));
        float bent = tilt * (0.6 + progress * 1.8);
        float taper = lerp(0.82, 0.16, progress);
        float bands = FireNoise(float2(u * 2.8 + phase * 1.38, (v + bent) * 6.8 + drift));
        float sheet = 1.0 - smoothstep(taper * 0.38, taper, abs(v + bent) + 0.24 * (grain - 0.5));
        tail = sheet * smoothstep(0.23, 0.72, bands + 0.21 * curl) * (1.0 - progress) * 0.88 * min(1.0, trail);
    }
    float alpha = max(body, tail) * shape.state.w;
    clip(alpha - 0.028);
    float centreHeat = 1.0 - smoothstep(0.10, 0.96, coreEdge);
    float wrap = smoothstep(0.39, 0.72, curl + grain * 0.15);
    float temperature = body > tail ? 0.31 + 0.61 * centreHeat + 0.19 * wrap - 0.075 * v :
        0.23 + 0.52 * tail + 0.23 * wrap;
    return Paint(HeatColor(temperature), alpha);
}

float4 Ember(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) / shape.detail.x;
    clip(1.0 - length(offset / float2(0.71, 0.62)));
    float fade = shape.state.x, wave = shape.state.y, beat = shape.state.z;
    float4 color = Paint(float3(134, 47, 32) / 255.0, fade * 0.83);
    if (length(offset / float2(0.45, 0.40)) < 1.0)
        color = Over(color, Paint(float3(223, 83, 40) / 255.0, fade * (0.42 + wave * 0.34)));
    if (offset.x >= -0.36 && offset.x < 0.35 && abs(offset.y) < 0.10 + wave * 0.14)
        color = Over(color, Paint(float3(255, 160, 69) / 255.0, fade * (0.69 + 0.25 * saturate(1.0 - beat * 6.0))));
    return color;
}
