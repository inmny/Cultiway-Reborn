bool HazardTile(uint grid, int2 size, int2 cell)
{
    if (any(cell < 0) || any(cell >= size)) return false;
    return SpellMaskAllows(grid + 2u, (uint)(cell.x + cell.y * size.x));
}

float HazardEdge(uint grid, int2 size, int2 cell, float2 local)
{
    float edge = 1.0;
    if (!HazardTile(grid, size, cell + int2(-1, 0))) edge = min(edge, local.x);
    if (!HazardTile(grid, size, cell + int2(1, 0))) edge = min(edge, 1.0 - local.x);
    if (!HazardTile(grid, size, cell + int2(0, -1))) edge = min(edge, local.y);
    if (!HazardTile(grid, size, cell + int2(0, 1))) edge = min(edge, 1.0 - local.y);
    return saturate(edge * 3.7);
}

float4 HazardBed(float2 at, float2 pixel, Shape shape, float edge, float2 grid)
{
    float2 offset = at - shape.anchor.xy;
    float cross = dot(offset, shape.anchor.zw);
    float distance = sqrt(max(0.0, dot(offset, offset) + cross * cross * shape.paint.x));
    float reach = saturate((shape.state.y - distance) * 3.2 + 0.22);
    float age = shape.state.x, phase = shape.state.z, fire = shape.state.w;
    int index = (int)(grid.y - pixel.y) * (int)shape.paint.y + (int)pixel.x;
    int seed = asint((uint)shape.paint.z | ((uint)shape.paint.w << 16u));
    float grain = SeededNoise(seed, index);
    float bend = sin(offset.x * 3.1 + phase);
    float ribbon = sin(offset.y * 5.8 + offset.x * 1.9 + bend * 1.1 - age * 2.8);
    float gaps = sin(offset.x * 4.1 - offset.y * 2.2 - phase + age * 1.6);
    float bed = saturate((ribbon * 0.61 + gaps * 0.39 + grain * 0.13 - 0.53 + fire * 0.14) * 2.0);
    float2 light = _EffectsPoints[(uint)shape.detail.y];
    float warm = bed * (0.42 + 0.29 * fire + 0.29 * light.x);
    float3 color = lerp(float3(87, 33, 24), float3(216, 83, 31), warm);
    return SpellColor(floor(color), (62.0 + 46.0 * warm) * bed * edge * edge * reach * light.y / 255.0);
}

float4 HazardTongue(float2 at, Shape shape, float edge)
{
    float2 offset = at - shape.anchor.xy;
    float rise = shape.anchor.z, halfWidth = shape.anchor.w;
    float lean = shape.state.x, cycle = shape.state.y, flash = shape.state.z, opacity = shape.state.w;
    bool primary = shape.paint.x > 0.5;
    float bend = shape.paint.y;
    float release = saturate((cycle - 0.57) / 0.43);
    float lift = release * (0.77 - 0.39 * release);
    float pinch = sin(UNITY_PI * saturate((cycle - 0.28) / 0.70));
    float baseTop = lerp(1.0, 0.64, pinch);
    float fromFoot = offset.y / rise;
    bool shed = release > 0.0 && fromFoot >= baseTop + lift;
    if (release > 0.0 && !shed && fromFoot > baseTop) discard;
    float level = max(0.0, shed ? fromFoot - lift : fromFoot);
    clip(1.0 - level);
    float turn = level * 7.8 - cycle * 2.0 * UNITY_PI;
    float sway = sin(turn);
    float curve = primary
        ? bend * min(level * 1.05, (1.0 - level) * 0.66) +
          level * level * (lean * 0.48 - bend * 0.24 + sway * 0.21)
        : level * (lean * level + sway * 0.25);
    float spine = rise * curve;
    float taper = (1.0 - level) * (0.94 + 0.77 * level);
    float choke = saturate(1.0 - abs(level - 0.64) * 5.8) * pinch;
    float widthAtRow = halfWidth * taper * (1.0 - 0.66 * choke) * (0.92 + 0.18 * cos(turn));
    if (shed)
    {
        spine += lean * release * 0.58;
        widthAtRow *= 1.18 - 0.82 * release;
        opacity *= 1.0 - 0.94 * release;
    }
    else widthAtRow *= lerp(0.70, 1.0, smoothstep(-0.15, 0.19, fromFoot));
    float across = (offset.x - spine) / max(0.00001, widthAtRow);
    clip(1.0 - abs(across));
    float shade = 0.15 * saturate(1.0 - fromFoot * 5.5);
    float core = abs(across + (primary ? 0.08 : 0.18) * sway);
    float heat = primary ? 1.15 - shade - 0.91 * level - 0.56 * core + 0.07 * flash
        : min(0.81, 1.04 - shade - 0.73 * level - 0.58 * core + 0.06 * flash);
    if (shed) heat -= 0.23 * release;
    if (abs(across) > 0.86) heat = min(heat, 0.35);
    float3 color = heat > 0.86 ? float3(255, 230, 145) : heat > 0.68 ? float3(255, 194, 65)
        : heat > 0.50 ? float3(249, 132, 38) : heat > 0.32 ? float3(215, 76, 29) : float3(142, 45, 26);
    return SpellColor(color, (178.0 + 77.0 * saturate(heat)) * opacity * saturate(edge * 1.45) / 255.0);
}

float4 HazardArc(float2 at, Shape shape, float edge)
{
    float2 span = shape.anchor.zw - shape.anchor.xy, offset = at - shape.anchor.xy;
    float along = saturate(dot(offset, span) / max(0.0001, dot(span, span)));
    float halfWidth = lerp(shape.state.x, shape.state.y, along);
    float2 gap = offset - span * along;
    float distance = dot(gap, gap) / (halfWidth * halfWidth);
    clip(1.0 - distance);
    float light = shape.state.z;
    float3 color = distance < 0.35
        ? lerp(float3(116, 192, 234), float3(244, 254, 255), saturate((light - 0.43) / 0.53))
        : distance < 0.75 ? lerp(float3(44, 107, 184), float3(81, 173, 245), light) : float3(28, 48, 105);
    float alpha = distance < 0.35 ? lerp(205.0, 255.0, light)
        : distance < 0.75 ? lerp(183.0, 249.0, light) : lerp(149.0, 208.0, light);
    return SpellColor(floor(color), alpha * shape.state.w * saturate(edge * 2.1) / 255.0);
}

void CutGroundHazard(float2 pixel, uint grid, out float2 at, out float edge, out float2 density)
{
    int2 size = (int2)_EffectsPoints[grid];
    density = _EffectsPoints[grid + 1u];
    at = float2(pixel.x, density.y - pixel.y) / density.x;
    int2 cell = (int2)floor(at);
    if (!HazardTile(grid, size, cell)) discard;
    edge = HazardEdge(grid, size, cell, frac(at));
}

float4 GroundHazardInk(float2 pixel, Shape shape, float2 at, float edge, float2 density)
{
    uint ink = (uint)shape.detail.x;
    if (ink == 40u) return HazardBed(at, pixel, shape, edge, density);
    if (ink == 41u) return HazardTongue(at, shape, edge);
    if (ink == 42u) return SpellColor(shape.anchor.rgb, shape.anchor.a * saturate(edge * 1.45) / 255.0);
    return HazardArc(at, shape, edge);
}
