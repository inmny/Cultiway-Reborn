float4 SpellColor(float3 rgb, float alpha = 1.0)
{
    return Paint(rgb / 255.0, round(saturate(alpha) * 255.0) / 255.0);
}

bool SpellMaskAllows(uint start, uint cell)
{
    uint word = cell / 24u;
    float2 mask = _EffectsPoints[start + word / 2u];
    uint bits = (uint)((word & 1u) != 0u ? mask.y : mask.x);
    return (bits & (1u << (cell % 24u))) != 0u;
}

void CutSpellInk(float2 pixel, float4 cut)
{
    if (cut.w > 0.0)
    {
        float2 offset = (pixel - cut.xy) / cut.zw;
        clip(dot(offset, offset) > 1.0 ? 1.0 : -1.0);
    }
    else if (cut.w == -1.0)
    {
        int2 cell = int2(pixel);
        float along = dot(float2(cell) - 11.5, cut.xy);
        float facet = ((cell.x / 4 + cell.y / 5) % 3 - 1) * 1.25;
        clip(cut.z - along - facet);
    }
    else if (cut.w == -2.0)
    {
        uint first = (uint)cut.z;
        float2 grid = _EffectsPoints[first];
        float2 local = float2(pixel.x, grid.y - pixel.y) / grid.x;
        float2 edge = _EffectsPoints[first + 3u];
        float2 delta = local - _EffectsPoints[first + 5u];
        if (dot(delta, _EffectsPoints[first + 4u]) >= edge.y) discard;
        int2 cell = (int2)(floor(local + _EffectsPoints[first + 1u]) - _EffectsPoints[first + 2u]);
        uint index = (uint)(cell.x + cell.y * (int)edge.x);
        float2 tiles = _EffectsPoints[first + 6u + index / 2u];
        clip(((index & 1u) == 0u ? tiles.x : tiles.y) - 0.5);
    }
    else if (cut.w == -3.0)
    {
        float2 offset = pixel - cut.xy;
        clip(cut.z * cut.z - dot(offset, offset));
    }
    else if (cut.w == -4.0)
    {
        uint start = (uint)cut.z;
        float2 local = pixel - _EffectsPoints[start];
        float2 size = _EffectsPoints[start + 1u];
        if (all(local >= 0.0) && all(local < size))
        {
            uint cell = (uint)local.x + (uint)local.y * (uint)size.x;
            if (!SpellMaskAllows(start + 2u, cell)) discard;
        }
    }
    else
    {
        float2 delta = pixel - cut.xy;
        bool2 parallel = abs(delta) < 0.00001;
        float2 inverse = rcp(float2(parallel.x ? 1.0 : delta.x, parallel.y ? 1.0 : delta.y));
        uint count = (uint)(-4.0 - cut.w);
        for (uint index = 0; index < count; index++)
        {
            uint start = (uint)cut.z + 2u * index;
            float2 low = _EffectsPoints[start] - cut.xy;
            float2 high = _EffectsPoints[start + 1u] - cut.xy;
            if (any(parallel && (low > 0.0 || high < 0.0))) continue;
            float2 first = low * inverse, last = high * inverse;
            float2 enter = min(first, last), exitAt = max(first, last);
            float enterAt = max(0.0, max(parallel.x ? 0.0 : enter.x, parallel.y ? 0.0 : enter.y));
            float leaveAt = min(1.0, min(parallel.x ? 1.0 : exitAt.x, parallel.y ? 1.0 : exitAt.y));
            if (leaveAt > 0.0 && enterAt <= leaveAt) discard;
        }
    }
}

float4 PillarInk(int index)
{
    const float3 fire[8] = { float3(80, 32, 31), float3(157, 48, 36), float3(216, 64, 33),
        float3(247, 117, 34), float3(255, 166, 56), float3(255, 209, 112),
        float3(255, 236, 157), float3(255, 248, 218) };
    return SpellColor(fire[clamp(index, 0, 7)]);
}

float4 PillarFootInk(float2 pixel, Shape shape, bool warning)
{
    float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0);
    float distance = length(offset);
    float angle = atan2(offset.y, offset.x);
    float radius = shape.anchor.z;
    if (warning)
    {
        float arc = cos(angle * 5.0 + 0.6);
        clip(min(min(radius - distance, distance - radius + 1.7), arc + 0.72));
        return PillarInk(arc > 0.28 && distance < radius - 0.50 ? (shape.anchor.w < 0.50 ? 2 : 4) : 0);
    }
    distance /= radius;
    float spread = shape.anchor.w, age = shape.state.x, cooling = shape.state.z;
    float fold = 0.62 * sin(angle * 5.0 - age * 18.0) + 0.38 * cos(angle * 8.0 + distance * 12.0);
    clip(min(1.0, spread + fold * (0.07 + 0.08 * cooling)) - distance);
    if (distance > spread * 0.52) clip(fold - lerp(-1.0, 0.14, cooling));
    float heat = 1.0 - distance / spread + fold * 0.18;
    heat += 0.15 * sin(dot(offset, float2(0.54, 0.30)) - shape.state.w * 11.0);
    int index = (int)floor(heat * 4.5 + shape.state.y * 2.6 - cooling * 1.1);
    if (cooling > 0.50 && index < 2) clip(fold - 0.60);
    return PillarInk(index);
}

float4 PillarBodyInk(float2 pixel, Shape shape)
{
    float above = shape.anchor.y - pixel.y;
    float up = saturate(above / shape.anchor.z);
    float wave = above - shape.state.w * 54.0;
    float belly = 1.0 + 0.67 * (1.0 - saturate((above + 0.1) / 7.0))
        - 0.77 * saturate((up - 0.69) / 0.31);
    float axis = shape.anchor.x + shape.state.x * up + sin(wave * 0.34) * (up + 0.25);
    float offset = pixel.x - axis;
    float span = shape.anchor.w * belly *
        (offset < 0.0 ? 1.0 + 0.32 * sin(wave * 0.45 + 0.8) : 1.0 + 0.27 * cos(wave * 0.60 - 0.7));
    float edge = abs(offset) / span;
    clip(1.0 - edge);
    float fold = sin(wave * 0.47 + offset * 0.80) * cos(offset * 0.62 - wave * 0.19);
    if (shape.state.y > 0.30 && up > 0.47 && edge > 0.42) clip(fold + 0.39);
    float core = 1.0 - edge + fold * 0.29 + (offset < 0.0 ? 0.06 : -0.09);
    return PillarInk((int)floor(core * 5.5 + shape.state.z * 2.40 - shape.state.y * 1.8));
}

float4 CorruptionWashInk(float2 pixel, Shape shape)
{
    float size = shape.state.x;
    float2 sampleAt = float2(pixel.x, size - pixel.y);
    float2 position = shape.anchor.xy + sampleAt / size - 0.5;
    float2 axis = shape.anchor.zw;
    float along = dot(position, axis), across = dot(position, float2(-axis.y, axis.x));
    float crack = across - (0.07 * sin(15.0 * along) + 0.04 * sin(31.0 * along + 1.5));
    float fork = across + 0.19 - along * 0.39 + 0.05 * sin(19.0 * along);
    float edge = shape.state.y - along + 0.09 * sin(across * 11.0) - 0.045 * sin(across * 29.0);
    float grain = SeededNoise(93, (int)sampleAt.x + (int)sampleAt.y * (int)size);
    float ribbon = 0.33 * (1.0 - 0.46 * shape.state.w) + 0.05 * grain;
    float fade = shape.state.z;
    if (abs(crack) <= ribbon && edge >= -0.05 && edge <= 0.17 + 0.04 * grain)
    {
        if (edge < 0.038 && grain > 0.49 && abs(crack) < ribbon * 0.74)
            return SpellColor(float3(240, 231, 184), 0.91 * fade);
        if (edge < 0.10 && grain > 0.14) return SpellColor(float3(180, 203, 145), 0.75 * fade);
        return SpellColor(float3(124, 154, 101), 0.49 * fade);
    }
    float root = min(abs(crack), abs(fork) + 0.018);
    clip(min(0.068 + 0.07 * grain - root, along + 0.01));
    float left = (1.0 - smoothstep(0.025, 0.32, edge)) * fade;
    return root < 0.049 ? SpellColor(float3(54, 39, 54), 0.80 * left) :
        SpellColor(float3(111, 79, 84), 0.56 * left);
}

float4 FrostFilmInk(float2 pixel, Shape shape)
{
    float2 position = float2(pixel.x, shape.paint.x - pixel.y) - shape.anchor.xy;
    float along = dot(position, shape.anchor.zw);
    float across = dot(position, shape.state.xy);
    float distance = max(abs(along * 0.75 - shape.state.w * 1.1), abs(across) * 1.25) +
        min(abs(along), abs(across)) * 0.43 + 0.67 * sin(across * 1.32 + along * 0.72);
    clip(shape.state.z - distance);
    float edge = saturate(distance / shape.state.z);
    float vanish = 1.0 - smoothstep(0.73 - 0.33 * edge, 1.0, shape.paint.y);
    float crease = across + along * 0.32;
    float3 color = edge > 0.85 ? float3(24, 49, 75) :
        (crease < -0.8 || abs(crease - 2.4) < 0.62 ? float3(37, 77, 110) : float3(86, 140, 163));
    return SpellColor(color, vanish * lerp(0.84, 0.60, edge));
}

float4 LavaCrustInk(float2 pixel, Shape shape)
{
    float size = shape.anchor.z;
    float2 sampleAt = float2(pixel.x, size - pixel.y);
    float2 position = sampleAt / size - 0.5;
    float2 axis = shape.anchor.xy;
    float along = dot(position, axis) + 0.02;
    float across = dot(position, float2(-axis.y, axis.x));
    float grain = SeededNoise((int)shape.state.w, (int)sampleAt.x + (int)sampleAt.y * (int)size);
    float edge = max(abs(along) * 0.92, abs(across) * 0.98) + min(abs(along), abs(across)) * 0.46;
    clip(shape.anchor.w * (0.35 + grain * 0.064) - edge);
    float seam = min(abs(across - 0.42 * along + 0.055), abs(along + 0.48 * across - 0.09));
    if (grain > 0.25) clip(seam - 0.015);
    float3 color = seam < 0.052 || (edge > 0.29 && grain > 0.64) ? shape.paint.rgb : shape.state.rgb;
    return SpellColor(color, shape.paint.w * (164.0 + grain * 72.0) / 255.0);
}

float4 FlareCrackInk(float2 pixel, Shape shape)
{
    float2 position = (float2(pixel.x, 72.0 - pixel.y) - 36.0) / 12.0;
    float along = dot(position, shape.anchor.xy), across = dot(position, shape.anchor.zw);
    clip(min(min(along - shape.state.x, shape.state.y - along), shape.state.z - abs(across)));
    int seed = (int)shape.paint.w;
    float stepAt = along * 2.9;
    int joint = (int)floor(stepAt);
    float seam = lerp(SeededNoise(seed, joint), SeededNoise(seed, joint + 1), frac(stepAt)) * 0.19 - 0.095;
    float opening = abs(shape.paint.x);
    float side = (across - seam * (1.0 - 0.7 * opening)) * (shape.paint.x < 0.0 ? -1.0 : 1.0);
    float distance = abs(side), width = shape.state.w;
    clip(width - distance);
    float3 color = float3(61, 31, 32);
    if (opening < 0.14)
    {
        float facets = 0.5 + 0.5 * sin(along * 12.0 + seed * 0.61);
        if (distance < 0.051 && facets + shape.paint.y * 0.48 > 0.53) color = float3(117, 42, 38);
    }
    else if (distance < width * 0.77)
    {
        float warmth = 0.5 + 0.5 * sin(along * 9.0 + seed * 0.47);
        color = side > 0.0 ? float3(35, 19, 26) : float3(145, 60, 41);
        if (distance < width * (0.23 + 0.12 * warmth))
            color = opening > 0.65 ? (warmth > 0.71 ? float3(255, 171, 66) : float3(225, 99, 41)) : float3(176, 62, 39);
    }
    return SpellColor(color, shape.paint.z / 255.0);
}

float4 SparkRimInk(float2 pixel, Shape shape)
{
    float2 offset = float2(pixel.x, shape.state.z - pixel.y) - shape.anchor.xy;
    float inset = shape.anchor.z - length(offset);
    bool flashing = shape.state.y > 0.5;
    clip(min(inset, (flashing ? 2.6 : 1.7) - inset));
    float section = frac(atan2(offset.y, offset.x) * (5.0 / 6.283185307) + shape.anchor.w);
    float progress = shape.state.x;
    clip(min(section - 0.12 - (flashing ? progress * 0.21 : 0.0), 0.89 - section));
    if (flashing)
        return inset < 1.15 ? SpellColor(float3(158, 233, 255), floor(lerp(230.0, 112.0, progress)) / 255.0) :
            SpellColor(float3(56, 103, 206), floor(lerp(189.0, 74.0, progress)) / 255.0);
    return section > 0.62 && inset < 1.0 ?
        SpellColor(float3(122, 157, 201), floor(lerp(133.0, 172.0, progress)) / 255.0) :
        SpellColor(float3(30, 42, 81), floor(lerp(127.0, 167.0, progress)) / 255.0);
}

float4 SparkOrbInk(float2 pixel, Shape shape)
{
    float2 offset = pixel - shape.anchor.xy;
    float angle = atan2(offset.y, offset.x);
    float radius = shape.anchor.z, turn = shape.anchor.w;
    float edge = radius + 0.56 * sin(3.0 * angle - turn) + 0.37 * cos(5.0 * angle + turn);
    float depth = edge - length(offset);
    clip(depth);
    float light = length(offset - float2(-0.9 + 0.45 * sin(turn), -1.1));
    if (depth < 0.85) return SpellColor(float3(23, 29, 67));
    if (light < radius * (0.41 + 0.08 * shape.state.x)) return SpellColor(float3(244, 253, 255));
    if (light < radius * 0.69) return SpellColor(float3(162, 232, 255));
    return SpellColor(offset.y < 0.4 + 0.9 * sin(offset.x + turn) ? float3(69, 158, 239) : float3(49, 84, 172));
}

float4 SnowballInk(float2 pixel, Shape shape)
{
    float2 delta = (float2(pixel.x, shape.paint.z - pixel.y) - shape.anchor.xy) / shape.anchor.z;
    float2 axis = shape.state.xy;
    float along = dot(delta, axis);
    float2 skin = axis * (along / (1.0 - shape.state.z)) + (delta - along * axis) / (1.0 + 0.31 * shape.state.z);
    float px = skin.x, py = skin.y / 0.91;
    float edge = px * px + py * py;
    float roll = shape.anchor.w;
    float lumps = 0.065 * sin(px * 8.0 + py * 3.0 + roll) + 0.05 * cos(py * 9.0 - px * 2.0 - roll);
    clip(1.0 + lumps - edge);
    float capShift = shape.paint.x;
    float grain = SeededNoise((int)shape.paint.w, 31 * (int)floor(px * 7.0 + capShift * 10.0) + (int)floor(py * 7.0));
    clip((1.0 - edge) * 0.48 + grain * 0.52 - 1.26 * shape.state.w);
    float shade = py - 0.40 * px;
    float cap = py + shape.paint.y * px + 0.10 * cos((px - capShift) * 9.0);
    float hatWidth = abs(px - capShift);
    const float3 packedSnow = float3(184, 200, 207), snow = float3(222, 229, 224);
    if (cap > 0.43 && hatWidth < 0.69 && edge < 0.93) return SpellColor(grain < 0.12 ? snow : float3(249, 246, 230));
    if (cap > 0.23 && hatWidth < 0.85) return SpellColor(snow);
    if (edge > 0.80 && shade < 0.46) return SpellColor(float3(69, 84, 106));
    if (shade < -0.21) return SpellColor(float3(101, 123, 147));
    if (shade < 0.15 && (edge >= 0.72 || grain <= 0.85)) return SpellColor(float3(142, 164, 183));
    return SpellColor(packedSnow);
}

float4 StarRimInk(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0) / shape.anchor.z;
    float inset = shape.anchor.w - length(offset);
    float section = frac((atan2(offset.y, offset.x) + shape.state.x) * (4.0 / 6.283185307));
    clip(min(min(inset, 0.30 - inset), min(section - 0.12, 0.91 - section)));
    bool lit = inset > 0.09 && inset < 0.22 && section > 0.42 && section < 0.83;
    return Paint((lit ? float3(221, 137, 174) : float3(50, 27, 58)) / 255.0,
        floor(255.0 * shape.state.y) / 255.0);
}

float4 ChaosFoot(float2 offset, float distance, float angle, float at, float releaseAt)
{
    const float3 violet = float3(128, 68, 150), lilac = float3(209, 132, 192);
    if (at < releaseAt)
    {
        float brace = at / releaseAt;
        float seam = abs(distance - lerp(0.94, 0.30, brace) + 0.09 * sin(3.0 * angle));
        if (seam > 0.07 + 0.07 * brace || sin(5.0 * angle + brace * 1.2) < 0.20) return 0.0;
        return float4(brace < 0.6 ? violet : lilac, floor(lerp(82.0, 228.0, brace)));
    }
    float flash = 1.0 - saturate((at - releaseAt) / 0.073);
    float slope = abs(offset.x + 0.21 * offset.y) + 1.55 * abs(offset.y);
    float width = (0.57 + 0.14 * sin(4.0 * angle)) * flash;
    if (slope > width || flash <= 0.0) return 0.0;
    return slope < width * 0.52 && flash > 0.53 ? float4(255, 227, 224, 255) : float4(violet, floor(226.0 * flash));
}

float4 ChaosFront(float behind, float angle, float density, float front, float spread, int seed)
{
    float bulk = min(1.0, front * 1.4) * lerp(1.12, 0.54, spread);
    float sector = angle * (13.0 / 6.283185307) + 0.21 * sin(3.0 * angle + 9.0 * spread) +
        0.13 * sin(7.0 * angle - 8.0 * spread);
    int section = (int)floor(sector);
    float lane = frac(sector);
    float profile = SeededNoise(seed, (section % 13 + 13) % 13 + 3);
    float start = lerp(0.01, 0.19, profile) + spread * 0.10;
    float endAt = lerp(0.66, 0.99, profile) - spread * 0.10;
    float shard = saturate((lane - start) / (endAt - start));
    float ridge = min(shard * 3.6, (1.0 - shard) * 1.55);
    float lip = max(0.0, 0.31 * shard + 0.06 * profile - 0.12) * bulk;
    float width = ridge * (0.52 + 0.82 * profile) * bulk;
    if (behind >= lip && behind < lip + width)
    {
        float depth = (behind - lip) / width;
        if (depth < 0.26 && ridge > 0.30 && profile > 0.30)
            return spread < 0.44 && depth < 0.08 ? float4(255, 227, 224, 255) : float4(209, 132, 192, 255);
        return depth < 0.62 ? float4(128, 68, 150, 255) : float4(44, 28, 57, 255);
    }
    float fleck = frac(lane * 3.0 + profile);
    return behind <= 1.08 / density && ((shard > 0.08 && shard < 0.80) || fleck < 0.29) ?
        float4(115, 86, 133, 185) : 0.0;
}

float4 ChaosWake(float distance, float angle, float at, Shape shape, int seed)
{
    float slowRadius = shape.anchor.w;
    float passed = distance <= slowRadius ? lerp(shape.paint.x, shape.paint.y, distance / slowRadius) :
        lerp(shape.paint.y, shape.paint.z, (distance - slowRadius) / (shape.anchor.z - slowRadius));
    float age = saturate((at - passed) / (shape.paint.w - shape.paint.z));
    if (at < passed || age >= 1.0) return 0.0;
    float strand = angle * (27.0 / 6.283185307) + distance * 0.65;
    int strip = (int)floor(strand);
    float grain = SeededNoise(seed, (strip % 27 + 27) % 27 + 31);
    float across = abs(frac(strand) - 0.50);
    float along = abs(frac((distance + grain * 1.68 + frac(strand) * 0.47) / 0.94) * 0.94 - 0.47);
    if (across > lerp(0.29, 0.11, age) || along > lerp(0.16, 0.035, age)) return 0.0;
    return float4(age < 0.21 && grain > 0.63 ? float3(209, 132, 192) : float3(44, 28, 57), floor(lerp(150.0, 0.0, age)));
}

float4 ChaosRingInk(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xx) * float2(1.0, -1.0) / shape.anchor.y;
    float distance = length(offset), front = shape.state.y;
    clip(min(shape.anchor.z, max(front, 1.05)) - distance);
    float at = shape.state.x;
    float angle = atan2(offset.y, offset.x) + shape.state.z;
    int seed = (int)shape.state.w;
    float4 color = 0.0;
    if (distance <= front)
    {
        if (at >= shape.paint.x && at <= shape.paint.z)
            color = ChaosFront(front - distance, angle, shape.anchor.y, front,
                saturate((at - shape.paint.x) / (shape.paint.z - shape.paint.x)), seed);
        if (color.a == 0.0) color = ChaosWake(distance, angle, at, shape, seed);
    }
    if (color.a == 0.0 && distance <= 1.05) color = ChaosFoot(offset, distance, angle, at, shape.paint.x);
    return Paint(color.rgb / 255.0, color.a / 255.0);
}

float3 SpellRgb(float packed)
{
    uint rgb = (uint)packed;
    return float3(rgb & 255u, (rgb >> 8u) & 255u, (rgb >> 16u) & 255u);
}

float4 ThawTileInk(float2 pixel, Shape shape)
{
    float size = shape.anchor.z;
    float2 sampleAt = float2(pixel.x, size - pixel.y);
    float2 local = sampleAt / size - 0.5;
    float2 axis = shape.anchor.xy;
    float along = dot(local, axis), across = dot(local, float2(-axis.y, axis.x));
    float grain = SeededNoise((int)shape.anchor.w, (int)sampleAt.x + (int)sampleAt.y * (int)size);
    float edge = max(abs(local.x), abs(local.y)) + 0.28 * min(abs(local.x), abs(local.y));
    clip(0.49 - grain * 0.032 - edge);
    bool facet = abs(across + 0.29 * along - 0.13) < 0.020 || abs(along - 0.55 * across + 0.09) < 0.018;
    float3 glint = SpellRgb(shape.paint.z), coolEdge = SpellRgb(shape.paint.y);
    if (shape.state.w < 0.0)
    {
        clip(-0.31 + 0.16 * shape.state.x - along);
        if (!facet) clip(edge - 0.34);
        return SpellColor(facet ? glint : coolEdge, (0.28 + grain * 0.30) * shape.state.x);
    }
    float distance = length(local) - along * 0.15 + 0.042 * sin(across * 42.0 + along * 15.0);
    float seam = distance - shape.state.y + (grain - 0.5) * 0.032;
    float drying = shape.state.z;
    if (seam > 0.0)
    {
        float3 ice = seam < 0.045 ? glint : (facet || edge > 0.406 ? coolEdge : SpellRgb(shape.paint.x));
        return SpellColor(ice, drying * (0.76 + 0.19 * grain));
    }
    float edgeShine = seam > -0.040 ? 0.68 : 0.0;
    float reflection = grain > 0.86 && abs(across + 0.18 * along) < 0.27 ? 0.34 : 0.0;
    float sheen = max(edgeShine, reflection) * drying;
    float damp = (0.48 - edge * 0.38) * drying;
    float warmth = shape.state.w * saturate(1.0 - abs(across) * 9.0 - abs(along) * 4.0);
    float3 film = floor(lerp(SpellRgb(shape.paint.w), glint, sheen));
    return SpellColor(floor(lerp(film, float3(255, 225, 174), warmth)), damp + sheen * 0.48 + warmth * 0.34);
}

float4 EmberBedInk(float2 pixel, Shape shape)
{
    uint2 cell = (uint2)(pixel - shape.anchor.xy);
    uint start = (uint)shape.detail.y + 2u * cell.y;
    float2 row = _EffectsPoints[start + (cell.x >= 16u ? 1u : 0u)];
    uint packed = (uint)(cell.x >= 8u && cell.x < 16u ? row.y : row.x);
    uint index = (packed >> (3u * (cell.x & 7u))) & 7u;
    if (index == 0u) discard;
    float warm = shape.anchor.w;
    float3 ink;
    if (index == 1u) ink = float3(39, 35, 42);
    else if (index == 2u) ink = float3(66, 57, 63);
    else if (index == 3u) ink = float3(88, 77, 79);
    else if (index == 4u) ink = floor(lerp(float3(47, 32, 42), float3(144, 51, 42), warm));
    else ink = floor(lerp(float3(57, 33, 46), float3(203, 86, 46), warm));
    return SpellColor(ink, shape.anchor.z);
}

float4 MoonCrescentInk(float2 pixel, Shape shape)
{
    float size = shape.anchor.z;
    float2 sampleAt = float2(pixel.x, size - pixel.y);
    uint cell = (uint)sampleAt.x + (uint)sampleAt.y * (uint)size;
    if (!SpellMaskAllows((uint)shape.detail.y, cell)) discard;
    float2 offset = (sampleAt - size * 0.5) / shape.anchor.w;
    float2 axis = shape.anchor.xy;
    float along = atan2(dot(offset, float2(-axis.y, axis.x)), dot(offset, axis)) / shape.paint.w;
    float width = lerp(shape.paint.z, 0.06, along * along);
    float edge = 0.5 + (length(offset) - shape.paint.y) / (2.0 * width);
    clip(shape.state.z - edge);
    float rise = shape.paint.x < 0.0 ? smoothstep(-0.08, 0.13, abs(along) - shape.state.x) : 1.0;
    float bevel = 0.40 + 0.08 * along + 0.055 * sin(along * 15.0);
    float depth = edge / shape.state.y;
    bool shadow = depth > 1.0 || depth < 0.10;
    const float3 dark = float3(23, 17, 34), fold = float3(91, 76, 123), ridge = float3(129, 100, 110);
    float3 color = shadow ? dark : (depth < bevel ? float3(58, 46, 82) : (depth < 0.78 ? fold : float3(36, 28, 53)));
    if (abs(depth - bevel) < 0.085 && rise > 0.38)
        color = floor(lerp(fold, shape.paint.x < 0.0 ? ridge : floor(lerp(ridge, float3(167, 136, 128), 1.0 - abs(along))),
            shape.paint.x < 0.0 ? rise * 0.54 : shape.paint.x));
    float shade = shadow ? lerp(64.0, 174.0, rise) : lerp(58.0, 248.0, rise);
    return Paint(floor(lerp(dark, color, rise)) / 255.0, floor(shade * shape.state.w) / 255.0);
}

#include "BasicSpellWater.cginc"
#include "BasicSpellMist.cginc"
#include "WorldEffectVenom.cginc"
#include "BasicSpellLight.cginc"
#include "BasicSpellFlame.cginc"

float4 BasicSpellInk(float2 pixel, Shape shape)
{
    uint ink = (uint)shape.detail.x;
    if (ink < 2u) return PillarFootInk(pixel, shape, ink == 0u);
    if (ink == 2u) return PillarBodyInk(pixel, shape);
    if (ink == 3u) return CorruptionWashInk(pixel, shape);
    if (ink == 4u) return FrostFilmInk(pixel, shape);
    if (ink == 5u) return LavaCrustInk(pixel, shape);
    if (ink == 6u) return FlareCrackInk(pixel, shape);
    if (ink == 7u) return SparkRimInk(pixel, shape);
    if (ink == 8u) return SparkOrbInk(pixel, shape);
    if (ink == 9u) return SnowballInk(pixel, shape);
    if (ink == 10u) return StarRimInk(pixel, shape);
    if (ink == 11u) return ChaosRingInk(pixel, shape);
    if (ink == 12u) return ThawTileInk(pixel, shape);
    if (ink == 13u) return EmberBedInk(pixel, shape);
    if (ink == 14u) return WaterOrbInk(pixel, shape);
    if (ink == 15u) return WaterOrbRimInk(pixel, shape);
    if (ink == 16u) return WaterOrbLandingInk(pixel, shape);
    if (ink == 17u) return WaterLashInk(pixel, shape);
    if (ink == 18u) return GustPuffsInk(pixel, shape);
    if (ink == 19u) return VenomDropInk(pixel, shape);
    if (ink == 20u) return VenomSplashInk(pixel, shape);
    if (ink == 21u) return VenomMistInk(pixel, shape);
    if (ink == 22u) return VenomRollsInk(pixel, shape);
    if (ink == 23u) return MoonCrescentInk(pixel, shape);
    if (ink == 24u) return SeaSkimInk(pixel, shape);
    if (ink == 25u || ink == 26u) return SunbeamInk(pixel, shape, ink == 25u);
    if (ink == 27u) return WashCircleInk(pixel, shape);
    if (ink == 28u) return CrawlingBoltInk(pixel, shape);
    if (ink == 29u) return PrismRayInk(pixel, shape);
    if (ink == 30u) return PrismKnotInk(pixel, shape);
    if (ink == 31u) return RevealGleamInk(pixel, shape);
    if (ink == 32u) return WindCutInk(pixel, shape);
    if (ink == 33u) return FanEmberInk(pixel, shape);
    if (ink == 34u) return ChannelRippleInk(pixel, shape);
    if (ink == 35u) return ShoreRingInk(pixel, shape);
    if (ink == 36u) return Paint(shape.anchor.rgb / 255.0, shape.anchor.w / 255.0);
    if (ink == 37u) return LightningWarningInk(pixel, shape);
    if (ink == 38u) return LightningGroundInk(pixel, shape);
    if (ink == 39u) return LightningGroundArcInk(pixel, shape);
    return 0.0;
}
