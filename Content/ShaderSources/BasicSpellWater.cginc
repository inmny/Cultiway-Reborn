float4 WaterOrbInk(float2 pixel, Shape shape)
{
    float2 offset = float2(pixel.x, shape.paint.y - pixel.y) - shape.anchor.xy;
    float2 tail = shape.anchor.zw;
    float along = dot(offset, tail) / shape.state.y;
    clip(1.0 - abs(along));
    float flow = shape.paint.x;
    float girth = shape.state.x * (1.0 + 0.14 * sin(3.7 * along + flow) + 0.29 * shape.state.w * along);
    float across = (dot(offset, float2(tail.y, -tail.x)) - shape.state.z * (1.0 - along * along)) / girth;
    float depth = across * across + along * along;
    clip(1.0 - depth);

    float lit = 0.71 * (along - across);
    const float4 rimBright = float4(196, 248, 243, 247), rimBlue = float4(47, 147, 181, 224);
    float4 color;
    if (depth > 0.76)
        color = lit > 0.72 && depth < 0.97 ? rimBright :
            (lit > 0.34 || (along < -0.23 && across > 0.15) ? rimBlue : float4(19, 65, 88, 232));
    else if (lit > 0.68 && across < -0.27) color = float4(228, 255, 250, 250);
    else
    {
        float fold = along + 0.28 * across + 0.19 * sin(4.0 * across + flow);
        float flowLine = 0.03 + 0.34 * cos(flow);
        if (abs(fold - flowLine) < 0.13 && across > -0.69 && across < 0.64)
            color = across > -0.24 ? float4(100, 209, 220, 218) : rimBlue;
        else if (fold < -0.46 + 0.14 * across) color = float4(40, 142, 176, 228);
        else if (lit > 0.28 || fold < flowLine - 0.17) color = float4(30, 100, 150, 161);
        else color = float4(56, 156, 189, 103);
    }
    return Paint(color.rgb / 255.0, color.a / 255.0);
}

float4 WaterOrbRimInk(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xx) * float2(1.0, -1.0) / shape.anchor.y;
    float inset = shape.anchor.z - length(offset), width = shape.anchor.w;
    float segment = frac(atan2(offset.y, offset.x) * (5.0 / 6.283185307) + shape.state.x);
    clip(min(min(inset, width - inset), min(segment - 0.10, 0.91 - segment)));
    bool lit = segment > 0.48 && segment < 0.78 && inset < width * 0.58;
    return Paint((lit ? float3(126, 222, 225) : float3(21, 77, 93)) / 255.0, floor(255.0 * shape.state.y) / 255.0);
}

float4 WaterOrbLandingInk(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xx) * float2(1.0, -1.0);
    float distance = length(offset);
    clip(shape.anchor.y - distance);
    float2 flat = offset * float2(1.0, shape.state.x);
    float radius = length(flat), angle = atan2(flat.y, flat.x);
    float lobe = sin(3.0 * angle + shape.state.y);
    float notch = 0.5 + 0.5 * cos(5.0 * angle - shape.state.y + 0.7 * lobe);
    float ahead = dot(offset, shape.anchor.zw) / max(0.001, distance);
    float edge = shape.state.z * (0.93 + 0.11 * lobe + 0.12 * notch) + ahead * shape.state.w;
    float inset = edge - radius;
    clip(min(inset, radius - edge * shape.paint.x * lerp(0.70, 1.02, notch)));
    clip(1.19 - notch - shape.paint.y * 0.90);

    float2 core = offset - shape.anchor.zw * 0.7;
    float coreDepth = dot(core * core, float2(1.0 / 24.0, 1.0 / 5.0));
    float foam = lerp(4.9, 1.8, shape.paint.x) * (0.75 + 0.25 * lobe) + 0.85 * ahead;
    float flash = shape.paint.w;
    const float4 rimBright = float4(196, 248, 243, 247);
    float4 color = float4(56, 156, 189, 103);
    if (coreDepth < flash) color = coreDepth < flash * 0.57 ? float4(228, 255, 250, 250) : rimBright;
    else if (inset < 0.73 + 0.36 * notch) color = float4(19, 65, 88, 232);
    else if (inset < foam) color = inset < foam - 0.6 && lobe + ahead * 0.56 > -0.14 ? rimBright : float4(100, 209, 220, 218);
    else if (inset < foam + 1.65 || (flash > 0.35 && coreDepth < flash * 1.95)) color = float4(40, 142, 176, 228);
    return Paint(color.rgb / 255.0, floor(color.a * shape.paint.z) / 255.0);
}

float4 WaterLashInk(float2 pixel, Shape shape)
{
    float best = 1.0, along = 0.0, side = 0.0;
    for (uint index = 0u; index < (uint)shape.state.x; index++)
    {
        uint start = (uint)shape.detail.y + 3u * index;
        float2 offset = pixel - _EffectsPoints[start];
        float2 delta = _EffectsPoints[start + 1u];
        float2 span = _EffectsPoints[start + 2u];
        float part = span.x > 0.0001 ? saturate(dot(offset, delta) / span.x) : 0.0;
        float2 cross = offset - delta * part;
        float distance = dot(cross, cross) / (span.y * span.y);
        if (distance >= best) continue;
        best = distance;
        along = (index + part) / shape.state.y;
        side = (delta.x * offset.y - delta.y * offset.x < 0.0 ? -1.0 : 1.0) * sqrt(distance);
    }
    if (best >= 1.0) discard;

    float roll = shape.anchor.y * 1.27 - along * 0.84 + shape.anchor.x * 0.12;
    float ridge = sin(roll * 4.8) * 0.51;
    float face = abs(side - ridge);
    float folds = sin(along * 22.0 - shape.anchor.y * 17.0 + side * 2.1);
    float3 color = best > 0.75 ? float3(14, 49, 76) : (face > 0.61 ? float3(24, 114, 154) : float3(45, 166, 193));
    if (best <= 0.83 && face < 0.31 + folds * 0.10)
        color = folds > 0.34 && face < 0.22 && shape.anchor.z < 0.35 ? float3(188, 247, 236) : float3(113, 223, 226);
    return Paint(color / 255.0, floor(255.0 * shape.anchor.w) / 255.0);
}

float SkimmerWidth(uint profileAt, float back)
{
    float2 first = _EffectsPoints[profileAt];
    for (uint index = 1u; index <= 4u; index++)
    {
        float2 next = _EffectsPoints[profileAt + index];
        if (back <= next.x) return -lerp(first.y, next.y, saturate((back - first.x) / (next.x - first.x)));
        first = next;
    }
    return 0.0;
}

float4 SeaSkimInk(float2 pixel, Shape shape)
{
    uint start = (uint)shape.detail.y;
    float2 settings = _EffectsPoints[start];
    float fold = settings.x, height = shape.paint.z, flow = shape.paint.w;
    float2 viewAt = shape.anchor.xy + (pixel - shape.anchor.zz) * float2(1.0, -1.0) / shape.anchor.w;
    float2 axis = shape.state.zw, side = float2(-axis.y, axis.x);
    for (int slice = 3; slice >= -3; slice--)
    {
        float lift = slice * height / 3.0;
        float2 foot = viewAt - float2(0.0, lift);
        float2 offset = foot - shape.state.xy;
        float back = -dot(offset, axis) / shape.paint.x;
        if (back <= 0.0 || back >= 1.0) continue;
        float across = dot(offset, side) / shape.paint.y;
        float rim = abs(across) / max(0.00001, SkimmerWidth(start + 2u, back));
        float ripple = sin(back * 18.0 - across * 4.3 + flow);
        float crown = (0.60 + 0.40 * (1.0 - rim)) * (0.78 + 0.22 * ripple);
        if (rim > 1.0 || (slice > 0 && lift > height * crown)) continue;

        int2 tile = (int2)(floor(foot) - _EffectsPoints[start + 1u]);
        uint index = (uint)(tile.x + tile.y * (int)settings.y);
        float2 tiles = _EffectsPoints[start + 7u + index / 2u];
        if (((index & 1u) == 0u ? tiles.x : tiles.y) < 0.5) continue;

        float4 color = slice < 0 || rim > 0.84 ? float4(21, 77, 125, 102) : float4(49, 135, 185, 148);
        if (slice >= 0 && rim <= 0.84 && (back < 0.67 || ripple > 0.25)) color = float4(67, 156, 206, 220);
        float lip = 0.22 + 0.08 * sin(across * 4.5 + flow);
        if (slice > 0 && back < lip + 0.17 && rim < 0.92 && ripple > -0.32) color = float4(134, 210, 234, 240);
        if (slice > 0 && fold < 0.45 && abs(back - lip) < 0.085 && across > -0.46 && across < 0.58 && ripple > 0.10)
            color = float4(220, 245, 250, 255);
        return Paint(color.rgb / 255.0, floor(color.a * (1.0 - fold)) / 255.0);
    }
    return 0.0;
}

float4 WashCircleInk(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0) / shape.anchor.z;
    float radial = length(offset) / shape.anchor.w;
    clip(1.0 - radial);
    float angle = atan2(offset.y, offset.x) - shape.state.y;
    float time = shape.state.x;
    float swell = sin(angle * 3.0 + radial * 2.0) + 0.45 * cos(angle * 5.0 - radial * 3.0);
    float arrives = shape.state.z * radial * (0.65 + 0.35 * radial) + 0.125 * radial * (1.0 - radial) * swell;
    float age = time - arrives;
    clip(min(age, shape.state.w - age));

    const float4 lipInk = float4(163, 222, 212, 255), foldInk = float4(47, 114, 134, 255);
    float fold = sin(angle * 4.0 - radial * 8.0 + time * 6.0);
    float lip = 0.028 + 0.009 * fold, face = 0.063 + 0.011 * fold;
    float4 water = 0.0;
    if (age < lip) water = fold > 0.58 && age > lip * 0.5 && radial > 0.23 ? float4(206, 244, 226, 255) : lipInk;
    else if (age < face) water = float4(112, 190, 190, 255);
    else if (age < face + 0.035) water = foldInk;
    else
    {
        float drain = saturate((age - 0.09) / (shape.state.w - 0.09));
        float channels = fold + 0.45 * sin(angle * 9.0 + radial * 17.0 - time * 10.0);
        if (channels >= lerp(-1.5, 1.42, drain))
        {
            bool sheen = drain < 0.52 && channels > 0.6 && abs(age - 0.117 - 0.026 * fold) < 0.016;
            water = sheen ? foldInk : float4(29, 73, 99, 228);
            water.a = floor(water.a * (1.0 - drain));
        }
    }

    for (uint index = 0u; index < (uint)shape.detail.z; index += 3u)
    {
        uint start = (uint)shape.detail.y + index;
        float2 delta = offset - _EffectsPoints[start];
        if (dot(delta, delta) > 0.12) continue;
        float2 axis = _EffectsPoints[start + 1u];
        float along = dot(delta, axis);
        float side = abs(dot(delta, float2(-axis.y, axis.x)));
        float progress = _EffectsPoints[start + 2u].x;
        float opening = saturate(progress) * (2.0 - saturate(progress));
        float reach = lerp(0.10, 0.25, opening);
        if (along < -0.21 || along > reach) continue;
        float run = saturate((along + 0.21) / (reach + 0.21));
        float bend = 0.015 + 0.13 * smoothstep(0.0, 1.0, run) + 0.05 * opening * run;
        float width = lerp(0.087, 0.04, run) * (1.0 - 0.6 * progress);
        if (abs(side - bend) < width)
        {
            float4 branch = progress < 0.48 && run > 0.3 && run < 0.83 ? lipInk : foldInk;
            water = floor(lerp(water, branch, 1.0 - saturate(progress)));
        }
        else if (along > -0.07 && along < 0.12 && side < bend - width)
            water.a = floor(water.a * progress);
    }
    return Paint(water.rgb / 255.0, water.a / 255.0);
}

float4 ChannelRippleInk(float2 pixel, Shape shape)
{
    const float4 dark = float4(27, 83, 114, 222), fold = float4(35, 119, 145, 246);
    const float4 faceColor = float4(96, 202, 195, 255), crest = float4(144, 230, 214, 255), glint = float4(199, 249, 225, 255);
    float2 offset = shape.anchor.xy + float2(pixel.x, shape.paint.w - pixel.y) / 16.0;
    float2 axis = shape.anchor.zw;
    float along = dot(offset, axis), side = dot(offset, float2(-axis.y, axis.x));
    float behind = shape.state.x - along;
    float flatten = shape.state.z, tailLength = shape.state.w;
    clip(min(min(along, behind), min(tailLength - behind, 0.55 - abs(side))));

    float face = behind - 0.43 * abs(side);
    float taper = saturate((behind - 0.30) / (tailLength - 0.30));
    float curl = sin(shape.paint.z + shape.state.y * 13.0 - behind * 5.0);
    float width = lerp(0.46 * shape.paint.x, 0.035, taper);
    float inside = width - abs(side - 0.10 * taper * curl);
    float4 water = 0.0;
    if (face >= 0.0 && inside > 0.0)
    {
        float reflectAt = sin(side * 9.0 + shape.paint.z - shape.state.y * 17.0);
        float lip = lerp(0.106 + 0.025 * reflectAt, 0.042, flatten);
        float faceDepth = lip + lerp(0.11, 0.055, flatten);
        float alpha = shape.paint.y;
        if (inside < 0.035)
        {
            water = fold;
            alpha *= 0.68 - 0.35 * taper;
        }
        else if (face < lip)
            water = floor(lerp(reflectAt > 0.50 && face < 0.065 && abs(side) < 0.31 ? glint : crest, faceColor, flatten));
        else if (face < faceDepth) water = faceColor;
        else if (face < faceDepth + 0.080) water = fold;
        else
        {
            float backFold = lerp(0.53, 0.29, flatten) + side * 0.28 + 0.05 * curl;
            water = abs(behind - backFold) < 0.065 - 0.034 * flatten && reflectAt > -0.34 ? float4(85, 184, 183, 242) : dark;
            alpha *= 1.0 - 0.48 * taper;
        }
        water.a = floor(water.a * alpha);
    }

    uint start = (uint)shape.detail.y;
    float2 touch = _EffectsPoints[start], contact = _EffectsPoints[start + 1u];
    float age = contact.x;
    if (age >= 0.0)
    {
        bool edge = contact.y > 0.5;
        float part = saturate(age / 0.15);
        float retreat = saturate((age - 0.045) / 0.155);
        float reach = lerp(0.20, edge ? 0.54 : 0.37, part * (2.0 - part));
        float across = abs(side - touch.y);
        if (across < reach && across >= 0.13 * retreat)
        {
            float wing = across / reach;
            float pressedFace = touch.x - along - (0.018 + across * (edge ? 0.09 : 0.36) + retreat * 0.14);
            float thickness = lerp(0.19, 0.088, retreat) * (1.0 - 0.56 * wing);
            if (pressedFace >= 0.0 && pressedFace < thickness)
            {
                float4 pressed = pressedFace >= thickness * 0.57 ? faceColor : (retreat < 0.25 && wing < 0.53 ? glint : crest);
                pressed.a = floor(pressed.a * (1.0 - retreat));
                water.rgb = water.a <= 0.0 ? pressed.rgb : floor(lerp(water.rgb, pressed.rgb, pressed.a / 255.0));
                water.a = max(water.a, pressed.a);
            }
        }
    }
    return Paint(water.rgb / 255.0, water.a / 255.0);
}

float ShoreLimit(float2 axis, Shape shape)
{
    uint start = (uint)shape.detail.y;
    float radius = _EffectsPoints[start + 2u].x;
    float first = radius + 1.0;
    bool2 parallel = abs(axis) < 0.00001;
    float2 inverse = rcp(float2(parallel.x ? 1.0 : axis.x, parallel.y ? 1.0 : axis.y));
    for (uint index = 3u; index + 1u < (uint)shape.detail.z; index += 2u)
    {
        float2 low = _EffectsPoints[start + index], high = _EffectsPoints[start + index + 1u];
        if (any(parallel && (low > 0.0 || high < 0.0))) continue;
        float2 near = min(low * inverse, high * inverse), far = max(low * inverse, high * inverse);
        float enter = max(0.0, max(parallel.x ? 0.0 : near.x, parallel.y ? 0.0 : near.y));
        float exitAt = min(radius, min(parallel.x ? radius : far.x, parallel.y ? radius : far.y));
        if (enter <= exitAt) first = min(first, enter);
    }
    return first;
}

float4 ShoreWaveColor(float2 offset, float limit, int cell, int above, Shape shape)
{
    const float3 body = float3(28, 104, 129), face = float3(47, 148, 177), ice = float3(149, 217, 240);
    uint start = (uint)shape.detail.y;
    float2 pressAt = _EffectsPoints[start], travel = _EffectsPoints[start + 1u], range = _EffectsPoints[start + 2u];
    float radius = length(offset), front = shape.state.w;
    if (radius > front) return 0.0;
    float endAt = pressAt.y + travel.x * saturate((min(limit, range.x) - pressAt.x) / (range.x - pressAt.x));
    float recovery = saturate((shape.state.x - endAt) / travel.y);
    if (recovery >= 1.0) return 0.0;
    float angle = atan2(offset.y, offset.x), phase = shape.paint.y, progress = shape.state.z;
    float heave = sin(angle * 5.0 + phase - progress * 4.0);
    float fold = cos(angle * 9.0 - phase + progress * 6.0 + heave);
    float width = lerp(0.43, 0.71, progress) + 0.095 * heave + 0.055 * fold;
    float back = (min(front, limit) - radius) / (width * (1.0 - 0.73 * recovery));
    if (back >= 1.0) return 0.0;
    float grain = SeededNoise((int)shape.paint.z, cell + 1);
    float streak = sin(angle * 17.0 + back * 8.0 - progress * 6.0 + phase + 1.2 * fold);
    if ((back > 0.60 && grain < (back - 0.60) * 0.44 + recovery * 0.67) ||
        (recovery > 0.46 && grain + 0.21 * fold < recovery * 0.54)) return 0.0;

    float alpha = shape.paint.x * (1.0 - 0.88 * recovery) * lerp(1.0, 0.62, saturate((back - 0.61) / 0.39));
    float lipWidth = 0.22 + 0.065 * heave + 0.039 * streak;
    if (above == 0)
    {
        float3 color = back < 0.07 || back > 0.90 ? float3(13, 48, 61) :
            (back < lipWidth + 0.20 ? (streak > 0.31 ? face : body) :
            (back < 0.71 && streak > -0.35 ? body : float3(19, 72, 89)));
        return float4(color, floor(255.0 * alpha));
    }
    if (back < 0.075 || back >= lipWidth + 0.14) return 0.0;
    float roll = saturate(0.76 + 0.23 * heave + 0.18 * fold);
    float profile = saturate(1.0 - abs(back - lipWidth) / 0.19);
    float lift = lerp(0.12 * shape.state.y, range.y, sin(progress * 2.764601535)) * roll * profile * (1.0 - recovery);
    int raised = (int)round(lift * shape.anchor.z);
    if (above > raised) return 0.0;
    float3 water = above != raised ? (above == 1 ? body : face) :
        (roll > 0.83 && streak > 0.42 ? (grain > 0.60 ? float3(213, 245, 252) : ice) :
        (roll > 0.48 && back < lipWidth + 0.02 ? ice : float3(89, 182, 214)));
    return float4(water, floor(255.0 * alpha));
}

float4 ShoreRingInk(float2 pixel, Shape shape)
{
    uint start = (uint)shape.detail.y;
    float2 range = _EffectsPoints[start + 2u];
    float4 water = 0.0;
    int maxLift = (int)ceil(range.y * shape.anchor.z);
    int x = (int)pixel.x, size = (int)shape.anchor.w;
    for (int above = 0; above <= maxLift; above++)
    {
        float2 sampleAt = pixel + float2(0.0, above);
        float2 offset = (sampleAt - shape.anchor.xy) * float2(1.0, -1.0) / shape.anchor.z;
        float radius = length(offset);
        if (radius < shape.paint.w || radius > range.x || sampleAt.y >= size) break;
        float limit = ShoreLimit(offset / radius, shape);
        if (radius >= limit) break;
        int cell = (size - 1 - (int)sampleAt.y) * size + x;
        float4 candidate = ShoreWaveColor(offset, limit, cell, above, shape);
        if (candidate.a > 0.0) water = candidate;
    }
    return Paint(water.rgb / 255.0, water.a / 255.0);
}
