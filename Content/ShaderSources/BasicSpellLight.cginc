float4 SunbeamInk(float2 pixel, Shape shape, bool floorPass)
{
    const float pixelSize = 1.0 / 12.0;
    float2 world = (pixel - 60.0) * float2(1.0, -1.0) * pixelSize;
    float2 axis = shape.anchor.xy;
    float fromStart = dot(world, axis) + shape.anchor.z * 0.5;
    float fromEnd = shape.anchor.z - fromStart;
    float across = dot(world, float2(-axis.y, axis.x));
    float absAcross = abs(across);
    clip(min(min(fromStart, fromEnd), shape.anchor.w - absAcross));

    float age = shape.state.x;
    const float3 ember = float3(239, 115, 47), gold = float3(255, 185, 75), straw = float3(255, 234, 161);
    if (age < 0.0)
    {
        if (floorPass)
        {
            if (absAcross < 0.41 && abs(fromStart - shape.state.z + absAcross * 0.8) < pixelSize)
                return SpellColor(gold, 161.0 / 255.0);
            if (min(fromStart, fromEnd) < pixelSize ||
                (absAcross >= shape.anchor.w - pixelSize && frac((fromStart + 0.10) / 1.7) * 1.7 < 0.44))
                return SpellColor(ember, 139.0 / 255.0);
            return SpellColor(float3(158, 95, 48), 39.0 / 255.0);
        }
        float gather = saturate((shape.state.y - 0.18) / 0.82);
        if (gather <= 0.0) discard;
        clip(lerp(0.10, 0.16, gather) - abs(fromStart - lerp(0.55, 0.30, gather)) -
            abs(absAcross - lerp(0.30, 0.02, gather)));
        return Paint(floor(lerp(ember, straw, gather)) / 255.0, floor(lerp(86.0, 239.0, gather)) / 255.0);
    }

    float spread = shape.paint.x;
    float heat = shape.paint.y * max(0.0, 1.0 - abs(fromStart - 0.34) / lerp(0.92, 1.38, spread) -
        absAcross / lerp(0.32, 0.48, spread));
    for (uint index = 0u; index < (uint)shape.detail.z && shape.paint.z > 0.0; index++)
    {
        float2 offset = abs(float2(fromStart, across) - _EffectsPoints[(uint)shape.detail.y + index]);
        float distance = offset.x / lerp(0.86, 1.22, spread) + offset.y / lerp(0.29, 0.48, spread);
        heat = max(heat, shape.paint.z * (1.0 - distance));
    }
    if (floorPass)
        return heat > 0.12 ? Paint(gold / 255.0, floor(108.0 * heat * heat) / 255.0) : 0.0;
    if (heat > 0.40)
        return SpellColor(floor(lerp(straw, float3(255, 255, 249), saturate((heat - 0.40) / 0.24))));

    float pinch = shape.state.w, phase = shape.paint.w;
    float rush = max(0.0, 1.0 - abs(frac((fromStart - age * 29.0 + phase) / 2.25) * 2.25 - 0.67));
    float distance = abs(across - (rush - 0.5) * 0.062 * (1.0 - pinch));
    float taper = min(saturate(fromEnd / (0.62 + 1.25 * pinch)), saturate((fromStart + 0.12) / 0.33));
    float width = (0.119 + 0.057 * rush) * (1.0 - pinch) * taper;
    if (distance < width)
    {
        float edge = distance / width;
        if (edge < 0.54) return SpellColor(floor(lerp(straw, gold, pinch)));
        return Paint(gold / 255.0, floor(lerp(238.0, 133.0, max(edge, pinch))) / 255.0);
    }

    float wake = saturate((age - 0.030) / 0.110);
    float streak = frac((fromStart - age * 17.0 + phase + (across < 0.0 ? 0.0 : 0.96)) / 2.4) * 2.4;
    float reach = lerp(0.96, 0.21, wake);
    float drift = lerp(0.094, 0.31, wake) + streak * 0.12;
    if (wake > 0.0 && fromEnd > 0.13 && streak < reach &&
        abs(absAcross - drift) < lerp(0.070, 0.044, wake) * saturate((reach - streak) * 6.0))
        return Paint(floor(lerp(gold, ember, wake)) / 255.0, floor(218.0 * (1.0 - wake)) / 255.0);
    return heat > 0.08 ? Paint(ember / 255.0, floor(460.0 * heat) / 255.0) : 0.0;
}

float4 CrawlingBoltColor(int index, float at, float edge, float2 knots, Shape shape)
{
    float time = shape.anchor.y, age = time - at;
    if (index == -1) return float4(137, 199, 250, round(lerp(55.0, 208.0, smoothstep(0.0, shape.anchor.w, time))));
    if (index < 0)
        return float4(index == -2 ? float3(237, 253, 255) : float3(115, 222, 251),
            round(244.0 * (1.0 - saturate(age / shape.state.y))));
    int seed = (int)shape.anchor.z;
    float part = saturate((at - knots.x) / (knots.y - knots.x));
    float life = lerp(0.134, shape.state.x, SeededNoise(seed ^ 629, index));
    if (age >= life) return 0.0;
    if (age > 0.074)
    {
        float old = saturate((age - 0.074) / (life - 0.074));
        bool main = (index & 1) == 0 ? part < 0.42 : part > 0.63;
        float pore = SeededNoise(seed ^ (index * 193), (int)floor(part * 11.0));
        if ((!main && pore < 0.66 + old * 0.33) || edge > lerp(0.56, 0.23, old)) return 0.0;
        return float4(79, 137, 217, round(170.0 * (1.0 - old)));
    }
    float heat = 1.0 - smoothstep(0.024, 0.087, age);
    float flicker = SeededNoise(seed ^ ((int)floor(time * 36.0) * 1619), index);
    float core = 0.25 + heat * (0.17 + flicker * 0.26);
    if (edge <= core && heat > 0.19) return float4(242, 253, 255, round(lerp(203.0, 255.0, heat)));
    if (edge < 0.69) return float4(100, 194, 252, round(lerp(144.0, 213.0, heat)));
    return float4(35, 54, 112, round(lerp(55.0, 150.0, heat)));
}

float4 CrawlingBoltInk(float2 pixel, Shape shape)
{
    float2 sampleAt = float2(pixel.x, shape.anchor.x - pixel.y);
    float4 brightest = 0.0;
    for (uint index = 0u; index < (uint)shape.detail.z; index += 7u)
    {
        uint start = (uint)shape.detail.y + index;
        float2 offset = sampleAt - _EffectsPoints[start];
        float2 direction = _EffectsPoints[start + 1u];
        float2 span = _EffectsPoints[start + 2u];
        float cross = abs(dot(offset, float2(direction.y, -direction.x)));
        float part = span.x > 0.0001 ? saturate((dot(offset, direction) + cross * span.y) / span.x) : 1.0;
        float2 widthAt = _EffectsPoints[start + 3u];
        float width = lerp(widthAt.x, widthAt.y, part);
        float distance = length(offset - direction * (span.x * part));
        if (distance > width || width <= 0.0) continue;
        float2 clock = _EffectsPoints[start + 4u];
        float4 color = CrawlingBoltColor((int)_EffectsPoints[start + 6u].x, lerp(clock.x, clock.y, part),
            distance / width, _EffectsPoints[start + 5u], shape);
        if (color.a > brightest.a) brightest = color;
    }
    return Paint(brightest.rgb / 255.0, brightest.a / 255.0);
}

float4 PrismRayInk(float2 pixel, Shape shape)
{
    const float3 lilac = float3(145, 121, 165), butter = float3(255, 224, 156), pearl = float3(255, 253, 238);
    float resolution = rcp(shape.paint.y);
    float2 offset = (pixel - shape.paint.xx * 0.5) * float2(1.0, -1.0) * resolution;
    float2 axis = shape.anchor.xy, side = float2(-axis.y, axis.x);
    float along = dot(offset, axis), across = dot(offset, side), reach = shape.anchor.z;
    clip(min(min(along, reach - along), shape.anchor.w - abs(across)));

    float age = shape.state.y, time = shape.state.x;
    if (age < 0.0)
    {
        float gather = saturate((time - 0.022) / (shape.state.w - 0.022));
        if (gather > 0.0 && gather < 1.0 && abs(across) <= resolution &&
            abs(along - lerp(reach * 0.48, 0.115, gather * (2.0 - gather))) < resolution)
            return Paint(butter / 255.0, floor(164.0 * (1.0 - gather * 0.38)) / 255.0);
        float ready = saturate((time - 0.17) / 0.15);
        if (ready > 0.0 && abs(along - reach * 0.77) < resolution * 1.22 && abs(across) < resolution * 0.84)
            return Paint(lilac / 255.0, floor(174.0 * ready) / 255.0);
        return 0.0;
    }
    for (uint index = 0u; index < (uint)shape.detail.z; index++)
    {
        float2 delta = offset - _EffectsPoints[(uint)shape.detail.y + index];
        if (abs(dot(delta, side)) + abs(dot(delta, axis)) * 0.70 < 0.12)
            return SpellColor(floor(lerp(pearl, butter, age / 0.069)));
    }
    if (age >= shape.paint.z) discard;
    float part = along / reach;
    float split = smoothstep(0.023, 0.104, age);
    bool head = part >= lerp(0.46, 0.75, split), heel = part >= lerp(0.038, 0.30, split) && part <= lerp(0.56, 0.47, split);
    float opacity = 1.0 - (head ? saturate((age - 0.102) / 0.074) : saturate((age - 0.065) / 0.067));
    if ((head || heel) && opacity > 0.0)
    {
        float shoulder = min(lerp(0.65, 1.0, saturate((part - 0.04) / 0.34)), lerp(1.0, 0.37, saturate((part - 0.73) / 0.27)));
        float width = shape.anchor.w * shoulder * lerp(0.95, 0.49, split);
        float distance = abs(across - (head ? -0.023 : 0.025));
        if (distance <= width)
        {
            float cool = saturate((age - 0.028) / 0.098);
            float3 color = distance > width - resolution * 0.67 && across < 0.0 ? float3(103, 85, 127) :
                (distance > width * 0.63 ? lerp(butter, lilac, cool) :
                (across > 0.025 ? lerp(pearl, float3(246, 183, 104), cool) : lerp(float3(255, 241, 193), lilac, cool)));
            return Paint(floor(color) / 255.0, floor(255.0 * opacity) / 255.0);
        }
    }
    float grain = shape.state.z;
    float born = lerp(0.082, 0.114, grain);
    float dust = saturate((age - born) / (shape.paint.z - born));
    float drift = lerp(0.50, lerp(0.80, 0.94, grain), dust * (2.0 - dust)) * reach;
    if (dust > 0.0 && abs(along - drift) < resolution * lerp(1.10, 0.47, dust) &&
        abs(across - lerp(-0.10, 0.10, grain)) < resolution * 0.57)
        return Paint(floor(lerp(butter, lilac, dust)) / 255.0, floor(200.0 * (1.0 - dust) * (1.0 - dust)) / 255.0);
    return 0.0;
}

float4 PrismKnotInk(float2 pixel, Shape shape)
{
    float2 sampleAt = float2(pixel.x, shape.state.x - pixel.y);
    uint2 cell = (uint2)(sampleAt - shape.anchor.xx);
    if (!SpellMaskAllows((uint)shape.detail.y, cell.x + cell.y * 8u)) discard;
    float2 offset = (sampleAt - shape.state.xx * 0.5) / shape.state.y;
    float edge = abs(offset.x + offset.y * 0.20) + abs(offset.y) * 1.22;
    float radius = shape.anchor.y;
    clip(radius - edge);
    float3 color = edge > radius * 0.70 && offset.y < 0.0 ? float3(103, 85, 127) :
        (edge > radius * 0.68 ? float3(255, 224, 156) :
        (offset.y < -0.025 && shape.anchor.z < 0.0 ? float3(246, 183, 104) : float3(255, 253, 238)));
    return Paint(color / 255.0, floor(255.0 * (1.0 - shape.anchor.w)) / 255.0);
}

float4 RevealGleamInk(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.zz * 0.5) * float2(1.0, -1.0) / shape.anchor.w;
    float distance = length(offset);
    clip(shape.state.x - distance);
    float4 color = 0.0;
    float gather = shape.state.z;
    if (gather < 1.0)
    {
        float inset = shape.paint.y - distance;
        if (abs(inset) < 0.105)
            color = inset >= 0.0 ? float4(250, 216, 149, floor(lerp(67.0, 110.0, gather))) :
                float4(113, 72, 56, floor(lerp(56.0, 87.0, gather)));
    }
    else if (shape.paint.x == 0.0)
    {
        float depth = shape.state.w - dot(offset, shape.anchor.xy);
        if (depth >= 0.0 && depth < shape.state.y)
            color = depth < 0.09 ? float4(250, 206, 130, 95) :
                float4(177, 115, 63, floor(lerp(80.0, 20.0, depth / shape.state.y)));
    }
    for (uint index = 0u; index < (uint)shape.detail.z; index += 2u)
    {
        uint start = (uint)shape.detail.y + index;
        float2 delta = abs(offset - _EffectsPoints[start]);
        float local = delta.x + 1.55 * delta.y;
        float2 gleam = _EffectsPoints[start + 1u];
        if (local > gleam.x) continue;
        color = local < gleam.x * 0.65 ? float4(255, 239, 165, floor(248.0 * gleam.y)) :
            float4(119, 69, 49, floor(215.0 * gleam.y));
    }
    return Paint(color.rgb / 255.0, color.a / 255.0);
}

float4 WindCutInk(float2 pixel, Shape shape)
{
    uint start = (uint)shape.detail.y;
    float2 settings = _EffectsPoints[start + 1u];
    float2 sampleAt = float2(pixel.x, settings.y - pixel.y);
    float2 axis = shape.anchor.zw;
    float2 offset = sampleAt - shape.anchor.xy;
    float along = saturate(dot(offset, axis) / max(0.0001, dot(axis, axis)));
    float2 cross = offset - axis * along;
    float facing = dot(cross, _EffectsPoints[start]);
    float fold = saturate((along - 0.10) / 0.39) * (1.0 - 0.46 * saturate((along - 0.76) / 0.24));
    float width = shape.state.x, closing = shape.state.y, pressure = shape.state.z;
    int segment = (int)shape.state.w;
    if (segment == 0)
        width *= saturate((along - 0.04 - 0.65 * closing) / (0.71 - 0.41 * closing));
    else if (segment == 1) width *= 0.73 + 0.27 * fold;
    else if (segment == 2)
        width *= 1.0 - saturate((along - 0.08) / (0.92 - 0.54 * closing));
    if (width <= 0.0 || dot(cross, cross) > width * width) discard;

    float2 grid = _EffectsPoints[start + 4u];
    int2 cell = (int2)(floor(_EffectsPoints[start + 2u] + sampleAt / grid.y) - _EffectsPoints[start + 3u]);
    uint index = (uint)(cell.x + cell.y * (int)grid.x);
    float2 open = _EffectsPoints[start + 5u + index / 2u];
    if (((index & 1u) == 0u ? open.x : open.y) < 0.5) discard;

    float packed = shape.paint.x;
    if (segment >= 0 && facing < -0.46 * width) packed = shape.paint.y;
    if (segment == 1 && along > 0.25 + 0.20 * closing && along < 0.90 && facing > (0.10 - 0.39 * fold) * width)
        packed = pressure > 0.30 && along > 0.55 && along < 0.80 && facing > 0.31 * width ? shape.paint.w : shape.paint.z;
    return Paint(SpellRgb(packed) / 255.0, settings.x / 255.0);
}

uint LightningMaterial(float2 pixel, uint start)
{
    float2 offset = pixel - _EffectsPoints[start + 1u];
    float2 surface = _EffectsPoints[start + 2u];
    if (dot(offset, offset) >= surface.x) return 0u;
    float2 world = _EffectsPoints[start] + offset * float2(1.0, -1.0) / surface.y;
    float2 cell = floor(world) - _EffectsPoints[start + 3u];
    float2 size = _EffectsPoints[start + 4u];
    if (any(cell < 0.0) || any(cell >= size)) return 0u;
    uint index = (uint)cell.y * (uint)size.x + (uint)cell.x;
    float2 material = _EffectsPoints[start + 5u + index / 2u];
    return (uint)((index & 1u) == 0u ? material.x : material.y);
}

float4 LightningWarningInk(float2 pixel, Shape shape)
{
    float distance = length((pixel - shape.anchor.xy) * shape.anchor.z);
    clip(1.0 - distance);
    int2 cell = (int2)pixel / 3;
    float patches = SeededNoise((int)shape.anchor.w, cell.x + cell.y * 191);
    float boundary = smoothstep(0.855, 0.95, distance) * (1.0 - smoothstep(0.974, 1.0, distance));
    float amount = shape.state.x * (boundary * (0.26 + patches * 0.32) + (1.0 - distance) * 0.09);
    return Paint(float3(136, 174, 213) / 255.0, floor(255.0 * amount) / 255.0);
}

float4 LightningGroundInk(float2 pixel, Shape shape)
{
    uint start = (uint)shape.detail.y;
    if (shape.detail.z < 5.0) discard;
    uint material = LightningMaterial(pixel, start);
    if (material == 0u) discard;
    float2 delta = pixel - shape.anchor.xy;
    float2 relative = delta * shape.anchor.z;
    float distance = dot(relative, relative);
    clip(1.0 - distance);
    float core = 1.0 - smoothstep(0.009, 0.32, dot(relative * relative, float2(1.0, 3.4)));
    int2 cell = (int2)pixel;
    int seed = (int)shape.anchor.w;
    float fleck = SeededNoise(seed, cell.x + cell.y * 541);
    float patches = SeededNoise(seed + 19, cell.x / 3 + cell.y / 3 * 277);
    float diffusion = 1.0 - smoothstep(0.63, 1.0, distance);
    float flash = shape.state.x, scatter = shape.state.y;
    float3 color;
    float amount;
    if (material == 3u)
    {
        float2 world = _EffectsPoints[start] * _EffectsPoints[start + 2u].y + delta * float2(1.0, -1.0);
        float drift = shape.state.z * 17.0;
        float ripple = sin(world.y * 1.48 + sin(world.x * 0.20 + drift * 0.26) * 0.90 - drift);
        float ribbon = sin(world.x * 0.43 - world.y * 0.20 + drift * 0.26);
        float gleam = smoothstep(0.23, 0.96, ripple) * lerp(0.25, 1.0, smoothstep(-0.62, 0.85, ribbon));
        amount = flash * (0.09 + core * 0.31) + scatter * gleam * (0.14 + core * 0.36);
        color = float3(167, 219, 255);
    }
    else if (material == 2u)
    {
        amount = flash * (0.14 + core * 0.57 + fleck * 0.07) + scatter * patches * 0.09;
        color = float3(182, 210, 255);
    }
    else
    {
        amount = flash * (0.09 + core * 0.50) * (0.48 + patches * 0.37 + fleck * 0.15);
        color = float3(181, 212, 250);
    }
    return Paint(color / 255.0, floor(255.0 * diffusion * amount) / 255.0);
}

float4 LightningGroundArcInk(float2 pixel, Shape shape)
{
    if (shape.detail.z < 5.0 || LightningMaterial(pixel, (uint)shape.detail.y) != (uint)shape.paint.z) discard;
    shape.detail.xy = shape.paint.xy;
    return Lightning(pixel, shape, shape.paint.w > 0.5);
}
