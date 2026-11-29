using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把裁枝的斜脊、暗腹和裂开的尾梢画成一整面逐段翻起的风刃。</summary>
internal sealed class WindPruneGrandDrawing : IDisposable
{
    /// <summary>已经完成接触后，画面还要留出风片折落和飞叶归地的时间。</summary>
    internal const float Recovery = .93f;
    /// <summary>画布宽高及每格像素量，容纳长风尾和最高卷边。</summary>
    private const int Size = 640, Density = 8;
    /// <summary>配方允许的风片尺度上限。画布须能容纳斜向的侧缘和高脊。</summary>
    private const float MaximumSpan = 24f;
    /// <summary>风片依次使用暗面、本色、迎风面和薄亮边。</summary>
    private const string Dark = "#244746", Body = "#568d7f", Face = "#a8d4bd", Edge = "#e3f0cb";
    /// <summary>原版树下的风押和露出树冠的风片。</summary>
    private readonly PixelWorldCanvas ground, air;
    /// <summary>每次施放得到不同的叶面翻转方向。</summary>
    private readonly int seed;

    /// <summary>分别铺开贴地痕影和立在其上的分叉风刃。</summary>
    /// <param name="parent">实际施放的画层根节点。</param>
    /// <param name="seed">单次施放的稳定编号。</param>
    internal WindPruneGrandDrawing(Transform parent, int seed)
    {
        this.seed = seed & 31;
        ground = new PixelWorldCanvas(parent, "裁枝巨相 · 贴地风押", RenderSortingLayerNames.EffectsBack_3,
            0, Size, Size, Density);
        air = new PixelWorldCanvas(parent, "裁枝巨相 · 折冠风脊", RenderSortingLayerNames.EffectsTop_5,
            0, Size, Size, Density);
    }

    /// <summary>沿实际刃尖展开轮廓，碰着枝冠后再从真实削血位置抖落飞叶。</summary>
    /// <param name="tip">刃尖的实际三维位置。</param>
    /// <param name="forward">刃尖的实际来向。</param>
    /// <param name="time">本段施放的世界秒数。</param>
    /// <param name="released">是否已经出手。</param>
    /// <param name="travelled">出手后已经走过的距离。</param>
    /// <param name="age">结束有效行程后经过的秒数，尚在飞行时为负。</param>
    /// <param name="contact">真正的接触点。</param>
    /// <param name="outward">实际接触面的朝外方向。</param>
    /// <param name="pruned">树是否已扣血。</param>
    /// <param name="blocked">是否被实际挡面截住。</param>
    /// <param name="scale">按世界时间增长的外观倍率。</param>
    internal void Draw(Vector3 tip, Vector2 forward, float time, bool released, float travelled, float age,
        Vector3 contact, Vector2 outward, bool pruned, bool blocked, float scale)
    {
        Vector3 head = pruned || blocked ? contact : tip;
        Vector2 side = new(-forward.y, forward.x);
        float span = Min(scale, MaximumSpan);
        float gather = SmoothStep(0f, 1f, InverseLerp(0f, .10f, time));
        float spread = released ? Lerp(.42f, 1f, InverseLerp(0f, 2.45f, travelled)) : .42f * gather;
        float size = span * spread;
        Vector2 centre = (Vector2)head - forward * (size * .66f) + Vector2.up * (size * .20f);
        ground.Place(centre, false);
        air.Place(centre, false);
        ground.Clear();
        air.Clear();
        float close = SmoothStep(0f, 1f, InverseLerp(pruned ? .06f : 0f, pruned ? .76f : .22f, age));
        float opacity = gather * (1f - close);

        if (opacity > 0f)
        {
            Vector2 point = Raster(centre, head);
            Vector2 shadow = Raster(centre, head, -head.z);
            Vector2 root = -forward * (size * Lerp(1.29f, .71f, close));
            Vector2 width = side * (size * Lerp(.57f, .31f, close));
            ground.Poly(Dark, opacity * .72f, shadow, Raster(centre, head, -head.z, root * .49f + width * .83f),
                Raster(centre, head, -head.z, root * .86f + width * .92f),
                Raster(centre, head, -head.z, root), Raster(centre, head, -head.z, root * .69f - width));
            // 每道风片从枝边往外翻开。内脊较高，外翼压低，邻片之间露出窄缝。
            for (int index = 0; index < 8; index++)
            {
                float lane = (index - 3.5f) / 3.5f;
                float edge = Abs(lane);
                float roll = Sin(2.2f * lane + 8.5f * time + 3f * close);
                float rollDown = InverseLerp(.04f + edge * .18f, .65f + edge * .10f, age);
                Vector2 knee = root * (.30f + .27f * edge) + width * (lane * .78f);
                Vector2 heel = root * (.73f + .25f * edge) + width * lane;
                float rise = size * (.62f - .22f * edge + .12f * roll) * (1f - rollDown);
                Vector2 crest = Raster(centre, head, rise, knee);
                Vector2 belly = Raster(centre, head, rise * .25f, knee - width * .09f);
                Vector2 tail = Raster(centre, head, rise * .09f, heel);
                Vector2 shoulder = Raster(centre, head, rise * .72f, Vector2.Lerp(knee, heel, .37f));
                Vector2 split = Raster(centre, head, rise * .38f, knee + width * .13f);
                air.Poly(Dark, opacity, point, crest, shoulder, tail, belly);
                air.Poly(index % 3 == 1 ? Face : Body, opacity * .94f, point, crest, shoulder, tail, split);
                air.Poly(Edge, opacity * .66f, crest, shoulder, Vector2.Lerp(shoulder, split, .28f),
                    Vector2.Lerp(crest, point, .34f));
                for (int seam = 1; seam <= 3; seam++)
                {
                    float start = .20f * seam + .035f * roll;
                    Vector2 rail = Vector2.Lerp(crest, tail, start);
                    Vector2 crease = Vector2.Lerp(shoulder, split, .17f * seam + .10f);
                    air.Bar(rail, crease, .8f + .28f * seam, seam == 2 ? Face : Dark, opacity * .61f);
                }
                ground.Bar(Raster(centre, head, -head.z, heel * .88f),
                    Raster(centre, head, -head.z, knee * .73f), 1.9f, Edge, opacity * .57f);
            }
        }

        if (pruned)
            Scatter(centre, contact, outward.sqrMagnitude > .001f ? outward : -forward, age, span);
        else if (blocked && age < .14f)
        {
            Vector2 impact = Raster(centre, contact);
            air.Bar(impact, Raster(centre, contact, .22f, outward * (.18f + age * 6f)), 2.1f,
                Edge, 1f - age / .14f);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>实触以后从树边抖开飞叶。外侧先舒展，高叶翻落回地面，暗面最后退净。</summary>
    /// <param name="centre">当前画布的地图中心。</param>
    /// <param name="contact">已确认扣血的枝边。</param>
    /// <param name="outward">飞叶离开枝边的方向。</param>
    /// <param name="age">实际接触后经过的秒数。</param>
    /// <param name="scale">本次画面的外观倍率。</param>
    private void Scatter(Vector2 centre, Vector3 contact, Vector2 outward, float age, float scale)
    {
        Vector2 side = new(-outward.y, outward.x);
        for (int index = 0; index < 30; index++)
        {
            float delay = index % 5 * .023f;
            if (age < delay) continue;
            float phase = Clamp01((age - delay) / (.61f + index % 4 * .073f));
            if (phase >= 1f) continue;
            float travel = 1f - (1f - phase) * (1f - phase);
            float lane = index / 29f * 2f - 1f;
            Vector2 offset = (outward * (.19f + index % 4 * .083f) + side * lane * .55f) * (scale * travel);
            float lift = Sin(PI * phase) * scale * (.20f + index % 3 * .09f) - contact.z * phase;
            Vector2 at = Raster(centre, contact, lift, offset);
            float turn = seed * .71f + index * 2.21f + phase * 6f;
            Vector2 stem = new Vector2(Cos(turn), Sin(turn)) * (3.4f + index % 4 * 1.3f);
            Vector2 edge = new Vector2(-stem.y, stem.x) * (.25f + .27f * Abs(Sin(turn)));
            float alpha = 1f - InverseLerp(.66f, 1f, phase);
            air.Poly("#385539", alpha, at - stem, at + edge, at + stem, at - edge);
            air.Bar(at, at + stem * .78f, .85f, Cos(turn) > 0f ? "#c7da81" : "#8cac62", alpha);
        }
    }

    /// <summary>贴地与升高的像素都取自同一点，离地高度只沿屏幕向上投影。</summary>
    /// <param name="centre">当前画布的地图中心。</param>
    /// <param name="point">地图坐标与离地高度。</param>
    /// <param name="lift">相对该点的升降量。</param>
    /// <param name="offset">相对该点的地面偏移。</param>
    private static Vector2 Raster(Vector2 centre, Vector3 point, float lift = 0f, Vector2 offset = default) =>
        Vector2.one * (Size * .5f) + new Vector2(point.x + offset.x - centre.x,
            centre.y - point.y - offset.y - point.z - lift) * Density;

    /// <summary>收势结束后释放两层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
