float4 FanEmberInk(float2 pixel, Shape shape)
{
    const float3 soot = float3(62, 22, 27), red = float3(120, 31, 26), copper = float3(190, 46, 17);
    const float3 flame = float3(243, 78, 16), gold = float3(255, 143, 24), honey = float3(255, 197, 53);
    const float3 core = float3(255, 244, 191);
    float2 offset = (pixel - shape.anchor.zz * 0.5) * float2(1.0, -1.0) / shape.anchor.w;
    float2 axis = shape.anchor.xy;
    float along = dot(offset, axis), across = dot(offset, float2(-axis.y, axis.x));
    float nearSide = shape.paint.x;
    if (shape.state.y <= 0.0)
    {
        float load = shape.state.x;
        float lengthAt = lerp(0.16, 0.58, smoothstep(0.0, 1.0, load));
        float fold = (along - 0.47) / lengthAt;
        clip(min(fold, 1.0 - fold));
        float turn = 0.05 + 0.13 * fold * fold + 0.04 * sin(load * 6.0) * fold;
        float width = lerp(0.10, 0.23, load) * (1.0 - 0.64 * abs(2.0 * fold - 0.82));
        float face = across * nearSide - turn;
        clip(min(width - face, face + 0.72 * width));
        if (face > 0.29 * width || fold < 0.26) return SpellColor(face > 0.65 * width || fold < 0.14 ? soot : red);
        if (fold > 0.79 || face < -0.52 * width) return SpellColor(flame);
        return SpellColor(fold > 0.42 && face < 0.0 && load < 0.86 ? core : honey);
    }
    float radial = length(offset);
    float lane = atan2(across, along) / shape.paint.z;
    float angle = (lane - shape.state.w * nearSide) / shape.state.z;
    if (abs(angle) >= 1.0 || radial < shape.paint.y) discard;
    int panel = min(3, (int)floor((angle + 1.0) * 2.0));
    uint start = (uint)shape.detail.y + 5u * (uint)panel;
    float2 tip = _EffectsPoints[start], bend = _EffectsPoints[start + 1u];
    float spur = _EffectsPoints[start + 2u].x;
    float2 foldAt = _EffectsPoints[start + 3u], heat = _EffectsPoints[start + 4u];
    float laneFold = frac((lane + 1.0) * 2.0);
    float lobe = min(laneFold / 0.72, (1.0 - laneFold) / 0.28);
    float farEdge = shape.paint.w - 0.27 * abs(lane + 0.14) - 0.40 * (1.0 - lobe);
    float reach = lerp(0.92, farEdge, foldAt.x);
    float distance = (radial - shape.paint.y) / (reach - shape.paint.y);
    float retreat = heat.y;
    if (distance > 1.0 || distance < 0.15 * retreat || retreat >= 1.0) discard;

    float fold = frac((angle + 1.0) * 2.0);
    float turn = tip.y - bend.x * (1.0 - distance) * (1.24 * distance + 0.27) + foldAt.y * (0.035 + 0.09 * distance);
    float face = (fold - turn) * sign(bend.x);
    float tongue = saturate(1.0 - abs(face) / bend.y);
    float shortTip = 1.0 - tip.y + (0.5 - distance) * bend.x * 0.46 - 0.09 * foldAt.y;
    float shortTongue = saturate(1.0 - abs(fold - shortTip) / 0.23);
    float seam = abs(2.0 * fold - 1.0);
    float baseEdge = 0.79 + 0.16 * seam - 0.11 * (1.0 - foldAt.x);
    float longEdge = baseEdge + (1.04 - baseEdge) * tongue * (0.87 + 0.13 * foldAt.y);
    float shortEdge = baseEdge + spur * shortTongue * (0.8 - 0.2 * foldAt.y);
    float nose = max(longEdge, shortEdge) - retreat * (0.56 + 0.19 * (1.0 - tongue));
    clip(nose - distance);

    float heel = 0.27 + 0.10 * angle * nearSide + 0.10 * seam - 0.09 * tongue + 0.06 * foldAt.y;
    if (distance < heel || abs(angle) > 0.975) return SpellColor(distance < heel * 0.62 || retreat > 0.45 ? soot : red);
    if (retreat > 0.46) return SpellColor(tongue > 0.48 && distance > heel + 0.04 ? copper : red);
    float mouth = saturate(1.0 - abs(distance - (0.72 + 0.10 * foldAt.y)) / (0.18 + 0.14 * tip.x));
    if (foldAt.x > 0.31 && abs(face - 0.105) < (0.08 + 0.15 * tip.x) * mouth)
    {
        if (panel == 0 || panel == 2 || mouth > 0.52) discard;
        return SpellColor(soot);
    }
    float crest = abs(face + 0.025 + 0.135 * mouth);
    float bright = heat.x * (1.0 - retreat);
    if (crest < bend.y * (0.22 + 0.25 * bright) && distance > heel + 0.06)
    {
        float flash = 0.56 + 0.16 * foldAt.y;
        if (bright > 0.52 && abs(distance - flash) < 0.07 + 0.14 * bright && crest < 0.08) return SpellColor(core);
        return SpellColor(bright > 0.35 ? honey : gold);
    }
    if (tongue > 0.17 || (shortTongue > 0.44 && distance > 0.59))
        return SpellColor(distance > nose - 0.10 || bright < 0.32 ? flame : gold);
    return SpellColor(distance > nose - 0.06 ? red : copper);
}
