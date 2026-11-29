using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相的木壳张在真实种籽上方，压地的木纹只从确认的干地触点向外伸展。</summary>
/// <param name="root">施放结束时统一回收的画层根。</param>
internal sealed class BouncingSeedGrandDrawing(Transform root) : IDisposable
{
    /// <summary>画布边长、每格像素数和中心坐标。每边从中心留出 12.8 格。</summary>
    private const int Size = 256, Density = 10;
    private static readonly Vector2 Middle = Vector2.one * (Size / 2f);
    /// <summary>用色分开壳皮、木胚、地上的土沟和碎片亮边。</summary>
    private const string Bark = "#283a25", Husk = "#597340", Green = "#9daf55",
        Pith = "#e5c177", Pale = "#fff0ac", Soil = "#765333";
    /// <summary>跟随离地种心的木壳画层。</summary>
    private readonly PixelWorldCanvas shell = new(root, "跳籽 · 展壳", RenderSortingLayerNames.EffectsTop_5,
        -2, Size, Size, Density);
    /// <summary>留在已确认干地触点的压沟画层。</summary>
    private readonly PixelWorldCanvas ground = new(root, "跳籽 · 压地根纹", RenderSortingLayerNames.Objects_4,
        -107, Size, Size, Density);
    /// <summary>从真实压沟向低跳的来向撑起，随着各路收势依次折回。</summary>
    private readonly PixelWorldCanvas canopy = new(root, "跳籽 · 回弹木冠", RenderSortingLayerNames.Objects_4,
        -103, Size, Size, Density);

    /// <summary>离手前长出木壳。压地时矮下，弹起后裂缝张开，种胚露出。</summary>
    /// <param name="point">种心在地图上的实际投影。</param><param name="height">种心实际离地高度。</param>
    /// <param name="direction">实际来向。</param><param name="scale">增长到当前时刻的外观倍率。</param>
    /// <param name="time">施放经过的世界秒数。</param><param name="bounceAt">首次压地时刻。</param>
    /// <param name="wait">压地后距弹起还需等待的秒数。</param>
    internal void Flight(Vector2 point, float height, Vector2 direction, float scale, float time, float bounceAt,
        float wait)
    {
        shell.Place(point + Vector2.up * height, false);
        shell.Clear();
        float spread = Mathf.Max(0f, scale - 1f);
        float rebound = bounceAt < 0f ? 0f : Mathf.InverseLerp(.04f, .21f, time - bounceAt);
        float crouch = wait > 0f ? Mathf.Clamp01(wait / .06f) : 0f;
        Vector2 face = new(direction.x, -direction.y);
        Vector2 side = new(-face.y, face.x);
        float width = spread * (3.1f + crouch * 2.1f);
        float length = spread * 4.7f;
        float crown = Mathf.Min(83f, spread * (1.15f + height * 3.8f + rebound * 3.2f)) * (1f - crouch * .78f);
        Vector2 basePoint = Middle - face * length * .58f;
        Vector2 nose = Middle + face * length * .88f - Vector2.up * crown * .34f;
        Vector2 top = Middle - Vector2.up * crown;
        float opacity = Mathf.Clamp01(spread * .48f);

        for (int bank = -1; bank <= 1; bank += 2)
        {
            Vector2 flank = side * bank;
            Vector2 belly = Middle + flank * width * .62f;
            Vector2 rim = top + flank * (width * (.26f + rebound * .40f));
            Vector2 inner = Vector2.Lerp(top, rim, rebound * .74f);
            Vector2 shoulder = Vector2.Lerp(belly, rim, .48f) + flank * (spread * .8f);
            shell.Poly(Bark, opacity, basePoint, belly, nose, shoulder, rim + flank * 3f, inner,
                basePoint - Vector2.up * crown * .28f);
            shell.Poly(bank > 0 ? Husk : Green, opacity, basePoint, belly - flank * 2.5f, nose, rim, inner);
            shell.Poly(bank > 0 ? Green : Pith, opacity * .88f, shoulder, rim, Vector2.Lerp(rim, nose, .39f),
                Vector2.Lerp(shoulder, nose, .43f));
            shell.Poly(bank > 0 ? Soil : Husk, opacity, basePoint, belly, nose, Vector2.Lerp(Middle, rim, .4f));
            for (int ridge = 1; ridge <= 4; ridge++)
            {
                float along = ridge / 5f;
                Vector2 ribBase = Vector2.Lerp(belly, nose, along);
                Vector2 ribTop = Vector2.Lerp(rim, nose, along * .81f) - Vector2.up * (ridge % 2);
                Vector2 bend = Vector2.Lerp(ribBase, ribTop, .56f) - face * (3f + ridge);
                shell.Bar(ribBase, bend, 2.2f + spread * .19f, Bark, opacity);
                shell.Bar(bend, ribTop, 1.5f + spread * .17f, bank > 0 ? Green : Pith, opacity);
            }
        }
        if (rebound > 0f)
            shell.Poly(Pith, opacity, basePoint, Middle - face * length * .22f - Vector2.up * crown * .48f,
                top - Vector2.up * crown * .11f, nose, Middle + face * length * .18f);
        shell.Publish();
    }

    /// <summary>两侧根纹逐段追出主压沟，末梢最后退回干地。</summary>
    /// <param name="point">实际首次落地的位置。</param><param name="direction">实际来向。</param>
    /// <param name="scale">当前外观倍率。</param><param name="age">落地后的世界秒数。</param>
    internal void Press(Vector2 point, Vector2 direction, float scale, float age)
    {
        ground.Place(point, false);
        ground.Clear();
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, .9f, age));
        float spread = Mathf.Max(0f, scale - 1f);
        Vector2 axis = new(direction.x, -direction.y);
        Vector2 side = new(-axis.y, axis.x);
        float crush = PixelMotion.EaseOut(Mathf.InverseLerp(0f, .12f, age));
        Vector2 heel = Middle - axis * (spread * 2.8f * crush);
        Vector2 toe = Middle + axis * (spread * 3.7f * crush);
        ground.Poly(Bark, fade, heel, Middle - side * (spread * 1.6f), toe, Middle + side * (spread * 1.6f));
        ground.Bar(heel, toe, 1.8f, Pith, fade * .88f);
        for (int branch = -3; branch <= 3; branch++)
        {
            float step = PixelMotion.EaseOut(Mathf.InverseLerp(Mathf.Abs(branch) * .026f, .28f, age));
            Vector2 elbow = Middle + (axis * (1.9f + Mathf.Abs(branch) * .4f) + side * (branch * 1.55f)) * spread * step;
            Vector2 end = elbow + (axis * (2.2f - Mathf.Abs(branch) * .42f) + side * (branch * .73f)) * spread * step;
            ground.Poly(Soil, fade, Middle - axis * 6f, elbow - axis * 3.5f, end, elbow + axis * 5f,
                Middle + axis * 7f);
            ground.Bar(elbow, end, 2.3f, Pith, fade * .85f);
        }
        ground.Publish();
        RaiseCanopy(point, axis, spread, age);
    }

    /// <summary>压沟后从脚点向外撑起一株。弯茎先跨过低跳线，下叶和上叶逐层接住动势。</summary>
    /// <param name="point">实际压地触点。</param><param name="axis">画布中种籽低跳的来向。</param>
    /// <param name="spread">由当前外观倍率换算的体积。</param><param name="age">压地后的世界秒数。</param>
    private void RaiseCanopy(Vector2 point, Vector2 axis, float spread, float age)
    {
        canopy.Place(point, false);
        canopy.Clear();
        float rise = PixelMotion.EaseOut(Mathf.InverseLerp(.045f, .34f, age));
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, .97f, age));
        float reach = spread * rise * (1f - fold * .72f);
        float fade = 1f - fold;
        Vector2 stem = axis * (reach * 3.45f) - Vector2.up * (reach * 4.2f);
        Vector2 knee = Middle + axis * (reach * 1.45f) - Vector2.up * (reach * .85f);
        Vector2 crown = Middle + stem;
        Vector2 side = Vector2.right;
        canopy.Poly(Bark, fade, Middle - side * (reach * .36f), knee - side * (reach * .21f),
            crown, knee + side * (reach * .21f), Middle + side * (reach * .36f));
        canopy.Bar(knee, crown, reach * .07f, Pith, fade);

        for (int tier = 0; tier < 3; tier++)
        {
            float growth = PixelMotion.EaseOut(Mathf.InverseLerp(.09f + tier * .065f, .33f + tier * .055f, age));
            float size = reach * growth * (1f - tier * .15f);
            Vector2 joint = Vector2.Lerp(knee, crown, .18f + tier * .39f);
            for (int edge = -1; edge <= 1; edge += 2)
            {
                Vector2 outward = side * edge;
                Vector2 rim = joint + outward * (size * 1.5f) - Vector2.up * (size * .72f);
                Vector2 tip = joint + outward * (size * 2.1f) - Vector2.up * (size * 1.6f);
                Vector2 root = joint + outward * (size * .55f) + Vector2.up * (size * .24f);
                Vector2 vein = Vector2.Lerp(joint, tip, .66f);
                canopy.Poly(Bark, fade, joint, rim, tip, vein - Vector2.up * (size * .38f), root);
                canopy.Poly(tier == 2 ? Pith : Green, fade, joint, rim, tip, vein);
                canopy.Poly(Husk, fade, joint, rim, vein, root);
                canopy.Bar(joint, vein, 1.45f, Pith, fade * growth);
            }
        }
        canopy.Publish();
    }

    /// <summary>接触后，大片木壳先裂成尖片，再逐一落回触点。入水时只保留横向水波。</summary>
    /// <param name="point">实际结束接触的位置。</param><param name="height">触点离地高度。</param>
    /// <param name="direction">实际来向。</param><param name="scale">当前外观倍率。</param>
    /// <param name="age">接触后的世界秒数。</param><param name="duration">收尾的总秒数。</param>
    /// <param name="water">种籽是否碰到了水。</param>
    internal void Break(Vector2 point, float height, Vector2 direction, float scale, float age, float duration,
        bool water)
    {
        shell.Place(point + Vector2.up * height, false);
        shell.Clear();
        float progress = Mathf.Clamp01(age / duration);
        float fade = 1f - Mathf.SmoothStep(0f, 1f, progress);
        float width = Mathf.Max(0f, scale - 1f) * (3.2f + 2.8f * PixelMotion.EaseOut(progress));
        if (water)
        {
            shell.Disc(Middle, width, width * .24f, "#739ea9", fade * .62f);
            shell.Bar(Middle - Vector2.right * width, Middle + Vector2.right * width, 2f, "#c0d7cf", fade);
        }
        else
        {
            Vector2 axis = new(direction.x, -direction.y);
            Vector2 side = new(-axis.y, axis.x);
            for (int shard = -3; shard <= 3; shard++)
            {
                float fan = shard / 3f;
                float rise = (1f - progress) * (8f + Mathf.Abs(shard) * 5.4f) +
                    Mathf.Sin(progress * Mathf.PI) * (39f - Mathf.Abs(shard) * 5f);
                Vector2 head = Middle + axis * width * (1f - Mathf.Abs(fan) * .42f) +
                    side * (width * fan * .75f) - Vector2.up * rise;
                Vector2 tail = head - axis * (13f + Mathf.Abs(shard) * 3f) * fade;
                Vector2 lip = head + side * (7f * fade);
                shell.Poly(Bark, fade, tail, lip, head + axis * (8f * fade), head - side * 5f);
                shell.Poly(shard % 2 == 0 ? Green : Pith, fade, tail, lip, head + axis * (6f * fade));
                shell.Bar(lip, head + axis * (4f * fade), 2f, Pale, fade);
            }
        }
        shell.Publish();
    }

    /// <summary>释放飞壳、压沟和木冠画层。</summary>
    public void Dispose()
    {
        shell.Dispose();
        ground.Dispose();
        canopy.Dispose();
    }
}
