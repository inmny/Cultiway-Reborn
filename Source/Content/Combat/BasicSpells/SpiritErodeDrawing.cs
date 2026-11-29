using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以沉紫聚粒表现出手，只有灵力实际减少时才翻出浅紫断面。</summary>
internal sealed class SpiritErodeDrawing : IDisposable
{
    /// <summary>原版人物旁可读的像素密度和小幅透明画布。</summary>
    private const int Density = 12, Size = 44;

    /// <summary>暗边、沉紫背面、飞行实面和确认扣灵后才露出的新断面。</summary>
    private const string Ink = "#281633", Back = "#4c2b62", Plum = "#76518e",
        Face = "#a575bd", Lilac = "#c9a2df", Pale = "#ead0f4";

    /// <summary>画布中点，空中聚粒和贴地影子各自投影。</summary>
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>地面与人物背后共用下层，离地实体及剥落面经过人物前侧。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>这一簇的颗粒错时和翻面方向。</summary>
    private readonly int seed;

    /// <summary>建立两层透明画布。</summary>
    /// <param name="parent">本次施放所属的原版世界节点。</param>
    /// <param name="seed">本次施放的种子。</param>
    internal SpiritErodeDrawing(Transform parent, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(parent, "蚀灵 · 脚下暗影", RenderSortingLayerNames.Objects_4, -104,
            Size, Size, Density);
        front = new PixelWorldCanvas(parent, "蚀灵 · 聚粒与断面", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>暗粒分两拍收拢，实体的紫色棱面临离手才闭合。</summary>
    /// <param name="point">原版施术者身前的实际聚粒点。</param>
    /// <param name="direction">当前面向目标的方向。</param>
    /// <param name="progress">蓄势经过的比例。</param>
    internal void Gather(Vector3 point, Vector2 direction, float progress)
    {
        float projectedHeight = Place(point);
        Vector2 forward = Axis(direction), side = new(-forward.y, forward.x);
        float tight = SmoothStep(0f, 1f, progress);
        ground.Disc(Middle, Lerp(1.5f, 3.2f, tight), 1f, Ink, .25f * tight);
        for (int grain = 0; grain < 3; grain++)
        {
            float close = SmoothStep(0f, 1f, InverseLerp(grain * .11f, .9f + grain * .04f, progress));
            float turn = (grain - 1f) * 2.1f + (1f - close) * .85f + PixelMotion.Noise(seed, grain) * .6f;
            Vector2 radial = forward * Cos(turn) + side * Sin(turn);
            PixelWorldCanvas layer = radial.y < 0f ? ground : front;
            Vector2 centre = layer == ground ? Middle + Vector2.up * projectedHeight : Middle;
            Vector2 at = centre + radial * Lerp(6.4f - grain * .9f, 1.45f, close);
            Facet(layer, at, Rotate(forward, turn), Lerp(2.25f, 1.55f, close),
                Lerp(1.05f, 1.28f, close), grain == 1 ? Plum : Back, Lerp(.25f, 1f, tight));
        }
        Facet(front, Middle, forward, Lerp(1.25f, 2.85f, tight), Lerp(.55f, 2f, tight), Plum, tight);
        Publish();
    }

    /// <summary>聚粒拉成长短不一的三片，跨地时留下紧贴脚下地面的短影。</summary>
    /// <param name="point">实际经过扫掠的聚粒中心。</param>
    /// <param name="direction">离手时锁定的实际来向。</param>
    /// <param name="progress">已经走过的飞行比例。</param>
    internal void Fly(Vector3 point, Vector2 direction, float progress)
    {
        Place(point);
        Vector2 forward = Axis(direction), side = new(-forward.y, forward.x);
        float press = Sin(progress * PI);
        float turn = Sin(progress * PI * 1.6f) * .7f;
        ground.Bar(Middle - forward * Lerp(3f, 5.6f, press), Middle + forward * 1.8f,
            1.15f, Ink, .33f / (1f + point.z * .7f));
        Facet(front, Middle - forward * Lerp(2.7f, 4.9f, press) + side * Lerp(-1.7f, .6f, progress),
            Rotate(forward, turn - .5f), 2.15f, 1.02f, Back, .94f);
        Facet(front, Middle - forward * Lerp(1.2f, 2.7f, press) + side * (1.6f + turn),
            Rotate(forward, .45f - turn), 2.05f, 1.25f, Plum, 1f);
        Facet(front, Middle + forward * .27f, Rotate(forward, turn * .42f),
            Lerp(2.75f, 3.45f, press), Lerp(2.45f, 1.55f, press), Face, 1f);
        Publish();
    }

    /// <summary>以实际结果选择压暗收束或实色折裂，再逐片收短回暗。</summary>
    /// <param name="point">真实触点、挡面或聚粒当时的位置。</param>
    /// <param name="direction">聚粒的来向。</param>
    /// <param name="age">余势已过的比例。</param>
    /// <param name="amount">实际扣量，零值只画原聚粒消散。</param>
    internal void Settle(Vector3 point, Vector2 direction, float age, float amount)
    {
        Place(point);
        Vector2 forward = Axis(direction), side = new(-forward.y, forward.x);
        ground.Disc(Middle - forward * 1.3f, 2.8f, 1.26f, Ink, .33f * (1f - age));
        if (amount > 0f)
            Fracture(Middle, forward, side, age, amount / SpiritErodeCast.DrainLimit);
        else
        {
            float fade = 1f - SmoothStep(0f, 1f, age);
            Vector2 tuck = Middle - forward * Lerp(1.55f, 3.5f, age);
            Facet(front, tuck, Rotate(forward, .57f * age), Lerp(2.15f, .6f, age),
                Lerp(1.6f, .55f, age), Plum, fade);
            Facet(front, tuck - forward * 2.4f + side * Lerp(1f, 2f, age), forward, 1.5f * fade,
                .8f, Back, fade * .82f);
        }
        Publish();
    }

    /// <summary>浅紫实色先在触点压成左右两面，再分成朝两侧松散的几束短片。</summary>
    /// <param name="centre">真实触点投影到画布的位置。</param>
    /// <param name="forward">聚粒在屏幕上的来向。</param>
    /// <param name="side">屏幕上横过来向的方向。</param>
    /// <param name="age">扣灵后经过的余势比例。</param>
    /// <param name="proportion">由目标余额确认的扣量占上限的比例。</param>
    private void Fracture(Vector2 centre, Vector2 forward, Vector2 side, float age, float proportion)
    {
        float scale = Lerp(.75f, 1f, proportion);
        float spread = PixelMotion.EaseOut(age);
        float skin = 1f - SmoothStep(0f, 1f, InverseLerp(.12f, .48f, age));
        Vector2 crest = centre + forward * (.8f + spread * .7f);
        Vector2 upper = centre - forward * 1.7f - side * (2.25f + spread * 2.2f) * scale;
        Vector2 lower = centre - forward * .9f + side * (2.25f + spread * 2.8f) * scale;
        Vector2 cleft = centre - forward * 2.1f + side * .3f;
        front.Poly(Ink, skin, crest + forward, upper - side, cleft - forward * 1.75f, lower + side);
        front.Poly(Lilac, skin, crest - side * .5f, upper, cleft - side * .56f, centre - side * .26f);
        front.Poly(Face, skin, crest + side * .45f, centre + side * .65f, cleft, lower);
        front.Poly(Pale, skin, crest - side * .5f, upper, centre - forward * .6f - side * 1.4f);

        int count = 2 + CeilToInt(2f * proportion);
        for (int shard = 0; shard < count; shard++)
        {
            float shift = PixelMotion.Noise(seed, 8 + shard);
            float cycle = InverseLerp(shard * .06f, .74f + shift * .24f, age);
            float outwards = PixelMotion.EaseOut(cycle), sign = shard % 2 == 0 ? -1f : 1f;
            float opacity = SmoothStep(0f, 1f, InverseLerp(0f, .22f, cycle)) *
                (1f - SmoothStep(0f, 1f, InverseLerp(.45f, 1f, cycle)));
            if (opacity <= 0f) continue;
            Vector2 chip = centre + side * (sign * (1.4f + outwards * (3.9f + shift * 2.6f))) * scale +
                forward * (Lerp(.13f, 2.2f + shift * 2f, outwards) - shard * .9f) +
                Vector2.up * Sin(cycle * PI) * (1f + shift * 1.6f);
            Vector2 chipAxis = Rotate(forward, sign * Lerp(.4f, 1.45f + shift * .55f, outwards));
            float length = Lerp(3.25f, .8f, cycle) * scale;
            Facet(front, chip, chipAxis, length, Lerp(1.6f, .6f, cycle), cycle < .48f ? Lilac : Face, opacity);
            if (shard < 2)
                Facet(front, chip - chipAxis * (length + 1.9f), chipAxis, Lerp(1.55f, .6f, cycle), .8f,
                    Plum, opacity * .85f);
        }
    }

    /// <summary>一块厚片有暗底、侧面和受光折面，翻转时改变其宽窄和方向。</summary>
    /// <param name="layer">这块材质所属的遮挡层。</param>
    /// <param name="at">画布上的中心。</param>
    /// <param name="axis">厚片在画布上的长轴。</param>
    /// <param name="length">沿长轴的半长。</param>
    /// <param name="width">折面的半宽。</param>
    /// <param name="color">当前露出的实色折面。</param>
    /// <param name="alpha">当前可见度。</param>
    private static void Facet(PixelWorldCanvas layer, Vector2 at, Vector2 axis, float length, float width,
        string color, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        if (side.y > 0f) side = -side;
        Vector2 tip = at + axis * length, heel = at - axis * (length * .88f);
        Vector2 lip = at - axis * (length * .18f) + side * width;
        Vector2 baseEdge = at - side * (width * .79f), fold = at + side * (width * .12f);
        layer.Poly(Ink, alpha, tip + axis * .4f, lip + side * .5f, heel - axis * .36f, baseEdge - side * .46f);
        layer.Poly(Back, alpha, tip, fold, heel, baseEdge);
        layer.Poly(color, alpha, tip, lip, heel, fold);
    }

    /// <summary>分别对齐脚下暗影和离地材质，返回两层相差的像素数。</summary>
    /// <param name="point">聚粒或事件的世界位置及相对地表高度。</param>
    private float Place(Vector3 point)
    {
        Vector2 foot = new(Round(point.x * Density) / Density, Round(point.y * Density) / Density);
        Vector2 air = new(foot.x, Round((point.y + point.z) * Density) / Density);
        ground.Place(foot, false);
        front.Place(air, false);
        ground.Clear();
        front.Clear();
        return (air.y - foot.y) * Density;
    }

    /// <summary>将原版地图的朝向投到纵坐标向下的画布。</summary>
    /// <param name="direction">地图上的单位方向。</param>
    private static Vector2 Axis(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>在画布平面内让薄片翻向另一侧。</summary>
    /// <param name="axis">原来的长轴。</param>
    /// <param name="radians">本帧转动的弧度。</param>
    private static Vector2 Rotate(Vector2 axis, float radians) =>
        axis * Cos(radians) + new Vector2(-axis.y, axis.x) * Sin(radians);

    /// <summary>按原版层次发布实际画出的像素。</summary>
    private void Publish()
    {
        ground.Publish();
        front.Publish();
    }

    /// <summary>在本次施放结束时收回两个画层。</summary>
    public void Dispose()
    {
        front.Dispose();
        ground.Dispose();
    }
}
