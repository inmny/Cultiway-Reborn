float4 Copper(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0);
    int column = (int)floor(6.2 + dot(offset, shape.anchor.zw) / shape.state.z);
    int row = (int)floor(4.5 - dot(offset, shape.state.xy) / shape.state.w);
    clip(min(min(column, 10 - column), min(row, 8 - row)));
    float2 stamp = _EffectsPoints[(uint)shape.paint.x + (uint)row];
    uint bits = column < 6 ? (uint)stamp.x : (uint)stamp.y;
    const uint weights[6] = { 1u, 5u, 25u, 125u, 625u, 3125u };
    uint ink = (bits / weights[column % 6]) % 5u;
    clip((float)ink - 0.5);
    float3 dark = float3(48, 31, 28), side = float3(122, 65, 44), copper = float3(200, 112, 65);
    float3 color = ink == 1u ? dark : side;
    if (ink == 3u && !(shape.detail.y > 0.67 && row > 4)) color = copper;
    if (ink == 4u) color = shape.detail.y > 1.22 ? copper :
        lerp(float3(243, 177, 109), float3(251, 207, 150), shape.detail.x);
    return Paint(color / 255.0, shape.paint.y);
}

float4 Dune(float2 pixel, Shape shape)
{
    float2 offset = (pixel - shape.anchor.xy) * float2(1.0, -1.0) / shape.detail.x;
    float2 forward = shape.anchor.zw;
    float front = shape.state.x, progress = shape.state.y, settling = shape.state.z;
    float along = dot(offset, forward);
    clip(min(along, front - along));
    float lane = atan2(dot(offset, float2(-forward.y, forward.x)), along) / shape.detail.y;
    clip(1.0 - abs(lane));
    uint ray = (uint)round(saturate((lane + 1.0) * 0.5) * (shape.detail.z - 1.0));
    float2 stops = _EffectsPoints[(uint)shape.paint.x + ray / 2u];
    float limit = (ray & 1u) == 0u ? stops.x : stops.y;
    float distance = length(offset);
    clip(min(distance - shape.paint.z, limit - distance));
    int seed = (int)shape.state.w;
    float ripple = sin(lane * 13.0 + progress * 2.0 + SeededNoise(seed, 0) * 4.0);
    float bevel = 0.04 + 0.10 * (1.0 - ripple) + 0.13 * pow(abs(lane), 5.0);
    float behind = min(limit, front - bevel) - distance;
    float decay = max(settling, saturate((front - limit - 0.03) / 1.32));
    float depth = lerp(0.38, 1.70, progress) * (0.86 + 0.14 * ripple) *
        (1.0 - 0.46 * abs(lane)) * (1.0 - 0.73 * decay);
    clip(min(min(behind, depth - behind), 0.9999 - decay));
    float grit = SeededNoise(seed, (int)pixel.x + ((int)shape.paint.y - 1 - (int)pixel.y) * 72 + 512);
    float ridge = behind / depth;
    float seam = sin(lane * 24.0 - ridge * 4.8 + ripple);
    if (decay > 0.12) clip(grit + 0.12 * seam - decay * 0.98);
    if (ridge > 0.74) clip(grit - (ridge - 0.74) * 1.75);
    float crest = 0.29 + ripple * 0.06 + seam * 0.055;
    float3 color = float3(91, 48, 34);
    if (ridge < 0.095 || ridge > 0.96) color = float3(55, 31, 28);
    else if (ridge < crest) color = grit > 0.91 || seam > 0.83 ? float3(244, 197, 131) : float3(226, 163, 96);
    else if (ridge < 0.49) color = seam > 0.05 ? float3(193, 126, 69) : float3(154, 88, 48);
    else if (ridge < 0.63 && grit > 0.28) color = float3(154, 88, 48);
    float opacity = saturate(progress * 8.0) * (1.0 - decay * 0.64) *
        lerp(1.0, 0.65, saturate((ridge - 0.73) / 0.27));
    return Paint(color / 255.0, floor(255.0 * opacity) / 255.0);
}

float SunNoise(float2 coordinate)
{
    int2 cell = (int2)floor(coordinate);
    float2 part = frac(coordinate);
    float2 blend = part * part * (3.0 - 2.0 * part);
    int left = cell.x & 63, right = (cell.x + 1) & 63;
    int low = (cell.y & 63) * 64, high = ((cell.y + 1) & 63) * 64;
    return lerp(lerp(SeededNoise(27863, low + left), SeededNoise(27863, low + right), blend.x),
        lerp(SeededNoise(27863, high + left), SeededNoise(27863, high + right), blend.x), blend.y);
}

float3 SunColor(float heat)
{
    const float3 colors[6] = { float3(67, 19, 15), float3(150, 43, 26), float3(228, 87, 31),
        float3(255, 151, 60), float3(255, 218, 146), float3(255, 248, 222) };
    float value = floor(saturate(heat) * 255.0) * (5.0 / 255.0);
    int index = min(4, (int)value);
    return floor(lerp(colors[index], colors[index + 1], value - index)) / 255.0;
}

float4 SunGround(float2 pixel, Shape shape)
{
    float2 uv = (pixel - shape.anchor.xy) / shape.anchor.z;
    float distance = length(uv);
    clip(1.0 - distance);
    float detail = SunNoise(uv * 10.0 + float2(shape.anchor.w, -shape.state.z * 1.4));
    float rim = 1.0 - smoothstep(0.04, 0.21, abs(distance - 0.88));
    float edge = 1.0 - smoothstep(0.94, 1.0, distance);
    float reflected = smoothstep(0.37, 0.7, detail);
    float flash = shape.state.x * (0.09 + 0.13 * reflected + 0.28 * rim);
    float heat = shape.state.y * (1.0 - smoothstep(0.74, 0.86, distance)) * (0.06 + 0.08 * reflected);
    return Paint(SunColor(0.36 + rim * 0.23 + detail * 0.15), (flash + heat) * edge);
}

float4 SunVolume(float2 pixel, Shape shape)
{
    float2 uv = (pixel - shape.anchor.xy) / shape.anchor.z;
    float vertical = shape.state.x / shape.anchor.z;
    float age = shape.state.z, drift = shape.anchor.w;
    float flash = 1.0 - smoothstep(0.025, 0.13, age);
    float opening = smoothstep(0.05, 0.28, age);
    float start = 0.5 + (SunNoise(uv * 24.0 + float2(drift, 0.0)) - 0.5) * 0.73;
    float4 mix = 0.0;
    for (int layer = 9; layer >= 0 && mix.a < 0.97; layer--)
    {
        float z = (layer + start) * 0.10;
        float2 local = uv + float2(0.0, z * vertical);
        float distance = length(local);
        float reach = 1.0 - (0.26 + 0.17 * (1.0 - opening)) * z * z;
        if (distance >= reach) continue;
        float curl = SunNoise(local * 4.0 + float2(drift - z * 0.54, z * 1.2 - age * 3.8));
        float spread = rcp(1.0 + z * (0.52 + opening * 0.40));
        float roll = (curl - 0.44) * z * 0.89;
        float2 swirl = local * spread + float2(local.y, -local.x) * roll;
        float tongues = SunNoise(swirl * float2(12.3, 10.8) +
            float2(curl * 1.85 + z * 2.1, drift + z * 1.54 - age * 7.0));
        float streaks = SunNoise(swirl * float2(23.0, 20.0) + float2(curl * 3.0 + z * 0.91, -z * 2.8 - age * 11.0));
        float band = 1.0 - smoothstep(0.06, 0.55, abs(distance - lerp(0.33, 0.72, opening)));
        float density = curl * 0.35 + tongues * 0.49 + streaks * 0.16 + band * 0.14 - z * 0.17;
        float intensity = smoothstep(0.53, 0.82, density);
        float coverage = intensity * intensity * smoothstep(0.0, 0.21, reach - distance) * shape.state.y *
            (0.72 + flash * 0.22);
        if (coverage < 0.017) continue;
        float temperature = 0.20 + coverage * 0.39 + (1.0 - z) * 0.18 +
            smoothstep(0.48, 0.84, streaks) * 0.20 + (1.0 - distance) * flash * 0.36;
        float visible = coverage * (1.0 - mix.a);
        mix += float4(SunColor(temperature), 1.0) * visible;
    }
    clip(mix.a - 0.025);
    return Paint(mix.rgb / mix.a, mix.a);
}

float4 Scorch(float2 pixel, Shape shape)
{
    float side = shape.anchor.z;
    int seed = (int)shape.anchor.w;
    float2 sample = pixel - shape.anchor.xy;
    sample.y = side - sample.y;
    float2 uv = sample * (2.0 / side) - 1.0;
    int2 cell = (int2)sample;
    float clump = SeededNoise(seed, cell.x / 2 + cell.y / 2 * 17);
    float grain = SeededNoise(seed + 23, cell.x + cell.y * (int)side);
    uint neighbours = (uint)shape.state.w;
    bool joinedX = uv.x < 0.0 ? shape.state.y > 0.0 : shape.state.z > 0.0;
    bool joinedY = uv.y < 0.0 ? (neighbours & 1u) != 0u : (neighbours & 2u) != 0u;
    float contour = dot(uv * uv, float2(joinedX ? 0.47 : 1.0, joinedY ? 0.47 : 1.0)) +
        (clump - 0.5) * 0.53;
    float edge = 1.0 - smoothstep(0.22, 1.22, contour);
    float opacity = 1.0 - pow(1.0 - saturate(shape.state.x / 8.0), 1.46);
    float tone = saturate(0.42 * clump + 0.37 * grain + 0.22 * contour);
    float3 color = lerp(float3(33, 28, 24), float3(86, 72, 54), tone);
    return Paint(floor(color) / 255.0, opacity * edge * (0.78 + grain * 0.22));
}
