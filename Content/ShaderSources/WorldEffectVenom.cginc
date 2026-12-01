// 毒滴、毒矢接触留下的毒斑共用这一套外形和明暗。
float VenomDropDepth(float2 offset, float2 axis, float pull, float bend, out float head, out float light)
{
    float along = dot(offset, axis), across = dot(offset, float2(-axis.y, axis.x));
    float2 headAt = (float2(along, across) - float2(0.22, 0.02)) / lerp(float2(0.83, 0.96), float2(0.78, 0.82), pull);
    float2 tailAt = (float2(along, across) + float2(lerp(0.22, 0.48, pull), -bend)) /
        lerp(float2(0.76, 0.69), float2(0.99, 0.50), pull);
    head = dot(headAt, headAt);
    light = dot(offset, float2(-0.48, 0.66)) + 0.12 * along;
    return min(head, dot(tailAt, tailAt));
}

float3 VenomDropColor(float depth, float head, float light)
{
    if (head < 0.68 && light > 0.41)
        return light > 0.62 && head < 0.53 ? float3(223, 234, 113) : float3(190, 211, 68);
    const float3 olive = float3(85, 104, 30);
    return depth > 0.79 ? (light > 0.51 ? olive : float3(28, 36, 15)) :
        (light < -0.24 ? float3(52, 62, 21) : (light < 0.14 ? olive : float3(133, 155, 40)));
}

float4 VenomDropInk(float2 pixel, Shape shape)
{
    float size = shape.state.x;
    bool hasPlacement = shape.paint.w > 0.5;
    float2 center = hasPlacement ? shape.paint.xy : size * 0.5;
    float2 offset = (float2(pixel.x, size - pixel.y) - center) / shape.anchor.z;
    float head, light;
    float depth = VenomDropDepth(offset, shape.anchor.xy, shape.anchor.w, shape.state.y, head, light);
    clip(1.0 - depth);
    return SpellColor(VenomDropColor(depth, head, light), hasPlacement ? shape.paint.z : 1.0);
}

// 把多块黏斑放在一块矩形里。斑点留在角色身上，只有轮廓随世界时间微动。
float4 PoisonStainsInk(float2 pixel, Shape shape)
{
    float2 position = pixel / shape.anchor.x - 0.5;
    int seed = (int)shape.anchor.y;
    float time = shape.anchor.z;
    float4 result = 0.0;
    for (int i = 0; i < 7; i++)
    {
        float2 center = float2((i % 3 - 1.0) * 0.23, (i / 3 - 1.0) * 0.16);
        center += (float2(SeededNoise(seed, 2 * i), SeededNoise(seed, 2 * i + 1)) - 0.5) * 0.12;
        float radius = 0.045 + SeededNoise(seed, i + 31) * 0.044;
        radius *= 0.92 + 0.08 * sin(time * 5.0 + i * 2.4);
        float2 offset = (position - center) / radius;
        if (max(abs(offset.x), abs(offset.y)) > 1.35) continue;
        float head, light;
        float depth = VenomDropDepth(offset, float2(i % 2 == 0 ? 1.0 : -1.0, 0.0), 0.34, 0.0, head, light);
        if (depth > 1.0) continue;
        float3 color = VenomDropColor(depth, head, light) / 255.0;
        float3 tint = lerp(color, shape.paint.rgb, 0.32 + 0.20 * saturate(light));
        result = Over(result, Paint(tint, shape.anchor.w * (i < 4 ? 0.72 : 0.92)));
    }
    clip(result.a - 0.001);
    return result;
}

float4 VenomSplashInk(float2 pixel, Shape shape)
{
    float size = shape.anchor.z;
    float2 sampleAt = float2(pixel.x, size - pixel.y);
    uint count = (uint)shape.state.w, start = (uint)shape.detail.y;
    uint cell = (uint)sampleAt.x + (uint)sampleAt.y * (uint)size;
    if (!SpellMaskAllows(start + 3u * count, cell)) discard;

    float retreat = shape.state.z;
    float2 offset = (sampleAt - size * 0.5) / shape.anchor.w;
    float2 core = (offset - 0.075 * shape.anchor.xy) / lerp(float2(0.43, 0.34), float2(0.23, 0.16), retreat);
    float depth = dot(core, core);
    for (uint index = 0u; index < count; index++, start += 3u)
    {
        float2 axis = _EffectsPoints[start];
        float2 delta = offset - _EffectsPoints[start + 1u];
        float2 local = float2(dot(delta, axis), dot(delta, float2(-axis.y, axis.x))) / _EffectsPoints[start + 2u];
        depth = min(depth, dot(local, local));
    }
    clip(1.0 - depth);
    float age = shape.state.x;
    float lit = dot(offset, float2(-0.42, 0.67)) + 0.12 * dot(offset, shape.anchor.xy);
    float3 color = depth > 0.77 ? float3(28, 36, 15) : (lit < -0.11 ? float3(52, 62, 21) : float3(85, 104, 30));
    if (depth < 0.73 && lit > -0.06 + 0.30 * shape.state.y) color = float3(133, 155, 40);
    if (depth < 0.56 && age < 0.105 && lit > 0.075 + 1.1 * age) color = float3(190, 211, 68);
    if (dot(offset, offset) < 0.065 && age < 0.048 && lit > 0.025 && depth < 0.52) color = float3(223, 234, 113);
    return Paint(color / 255.0, floor(255.0 * (1.0 - 0.93 * retreat)) / 255.0);
}
