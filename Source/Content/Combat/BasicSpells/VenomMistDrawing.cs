using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在人物脚下铺一层透底的毒雾，叠上只略高于地面的翻卷。</summary>
internal sealed partial class VenomMistDrawing : IDisposable
{
    /// <summary>普通雾底与巨相共用每格十个像素的细节。</summary>
    private const int Density = 10;

    /// <summary>触敌时局部卷亮的世界秒数。</summary>
    private const float TouchLife = .15f;

    /// <summary>贴地雾底和卷起的薄层，都在原版人物后面。</summary>
    private readonly PixelWorldCanvas ground, curls;

    /// <summary>当前雾心及本次连续形变的固定种子。</summary>
    private Vector2 centre;
    private readonly int seed;
    private readonly float radius;
    private readonly int side;
    private readonly List<Vector2> rollData = new();
    private readonly Vector2[] poolOutline = new Vector2[32];

    /// <summary>几股贴地向外翻的雾，各有方向、起步时点和散开的快慢。</summary>
    private readonly (Vector2 Direction, float Width, float Reach, float Delay, float Tear, float Turn)[] rolls =
        new (Vector2, float, float, float, float, float)[5];

    /// <summary>已经发生、还可以画出短反馈的接触。</summary>
    private readonly List<(Vector2 Point, Vector2 Outward, float At)> touches = new();

    /// <summary>创建两张整像素的浅雾画层。</summary>
    /// <param name="parent">施放的画层根。</param>
    /// <param name="centre">雾真正开始扩散的世界点。</param>
    /// <param name="seed">每次施放固定的种子。</param>
    /// <param name="radius">实际雾区的最终半径。</param>
    /// <param name="appearance">可选的巨相外观。</param>
    /// <param name="activeDuration">前缘仍在向外扩散的秒数。</param>
    internal VenomMistDrawing(Transform parent, Vector2 centre, int seed, float radius, SpellAppearance appearance,
        float activeDuration)
    {
        this.seed = seed;
        this.radius = radius;
        this.appearance = appearance;
        growthDuration = Min(appearance.Seconds, activeDuration);
        side = CeilToInt(2f * radius * Density) + 8;
        float phase = 2f * PI * PixelMotion.Noise(seed, 0);
        ground = new PixelWorldCanvas(parent, "蚀雾 · 地面薄雾", RenderSortingLayerNames.Objects_4, -106,
            side, side, Density);
        curls = new PixelWorldCanvas(parent, "蚀雾 · 低卷", RenderSortingLayerNames.Objects_4, -90,
            side, side, Density);
        MoveTo(centre);
        if (appearance.Target > 1f) growthLayers = CreateGrowthLayers(parent);
        for (int index = 0; index < rolls.Length; index++)
        {
            int grain = index * 5 + 1;
            float angle = phase + index * 2.4f + Lerp(-.17f, .17f, PixelMotion.Noise(seed, grain));
            float width = Lerp(.39f, .69f, PixelMotion.Noise(seed, grain + 1));
            float reach = Lerp(.68f, .96f, PixelMotion.Noise(seed, grain + 2));
            float delay = index * .075f + PixelMotion.Noise(seed, grain + 3) * .05f;
            float tear = Lerp(.07f, .43f, PixelMotion.Noise(seed, grain + 4));
            rolls[index] = (new Vector2(Cos(angle), Sin(angle)), width, reach, delay, tear, angle);
        }
    }

    /// <summary>随本份雾的轨迹移动画层，保留已经记下的世界触点。</summary>
    /// <param name="position">投影到画面上的雾心。</param>
    internal void MoveTo(Vector2 position)
    {
        centre = position;
        ground.Place(centre, false);
        curls.Place(centre, false);
    }

    /// <summary>薄雾在落点缩拢并变浓，为出手前留一拍。</summary>
    /// <param name="progress">短蓄已经完成的比例。</param>
    internal void Prepare(float progress)
    {
        Paint((progress - 1f) * .24f, Lerp(.64f, .18f, progress), 0f, Lerp(.62f, 1f, progress));
        if (growthLayers != null) PaintWarning(progress);
        ground.Publish();
        curls.Publish();
    }

    /// <summary>记下雾前缘碰到敌人的位置，以便只在脚边短促卷亮一次。</summary>
    /// <param name="point">脚下的实际接触点。</param>
    /// <param name="outward">雾在接触点的推进方向。</param>
    /// <param name="clock">出手到这次接触经过的世界秒数。</param>
    internal void Touch(Vector2 point, Vector2 outward, float clock) => touches.Add((point, outward, clock));

    /// <summary>画出真实范围内的两层雾，再在已发生的接触处略微抬亮。</summary>
    /// <param name="clock">出手后经过的世界秒数。</param>
    /// <param name="front">实际伤害前缘半径。</param>
    /// <param name="fade">散场已完成的比例。</param>
    /// <returns>本帧巨相的地面半径和最高雾层的高度。</returns>
    internal (float GroundRadius, float Height) Draw(float clock, float front, float fade)
    {
        float opacity = SmoothStep(.58f, 1f, InverseLerp(0f, .8f, front));
        float pixelsPerTile = Paint(clock, front, fade, opacity);
        PaintTouches(clock, fade, pixelsPerTile);
        ground.Publish();
        curls.Publish();
        return growthLayers == null ? default : PaintGrowth(clock, front, fade, opacity);
    }

    /// <summary>毒沼立即铺满实际范围，雾卷只在边界以内活动。</summary>
    /// <param name="area">施毒读取的实际地面椭圆。</param>
    /// <param name="clock">放出后的世界秒数。</param>
    /// <param name="fade">雾卷接近结束时的退场程度。</param>
    /// <param name="allows">施放受地图范围限制时用同一份许可裁边。</param>
    internal void DrawPool(in SpellVolume area, float clock, float fade, Func<Vector2, bool> allows)
    {
        MoveTo(area.Centre);
        float front = Min(area.Half.x, area.Half.y);
        float reach = Max(area.Half.x, area.Half.y);
        float pixelsPerTile = Paint(clock, front, fade, .88f, reach);
        for (int index = 0; index < poolOutline.Length; index++)
        {
            Vector2 edge = area.Rim(index * (2f * PI / poolOutline.Length), 0f, .982f);
            poolOutline[index] = PoolPixel(edge, pixelsPerTile);
        }
        ground.Poly("#495b35", Lerp(.29f, .19f, fade), poolOutline);
        for (int index = 0; index < poolOutline.Length; index++)
        {
            Vector2 from = poolOutline[index], to = poolOutline[(index + 1) % poolOutline.Length];
            ground.Bar(from, to, .73f, "#303e29", Lerp(.80f, .57f, fade));
            if ((index & 3) < 2)
                ground.Bar(from, to, .42f, "#b5ce6d", Lerp(.85f, .56f, fade));
        }
        // 两侧薄雾沿作用边缘流动，圈内的深雾继续按原来的节奏翻卷。
        for (int index = 0; index < 7; index++)
        {
            float phase = PixelMotion.Noise(seed, index + 75);
            float turn = (index * (2f * PI / 7f) + clock * .74f + phase * .42f);
            float span = Lerp(.20f, .42f, phase);
            float tint = Lerp(.55f, .25f, fade) * (.68f + .32f * Sin(clock * 3.4f + phase * 8f));
            Vector2 tail = PoolPixel(area.Rim(turn, 0f, .93f), pixelsPerTile);
            Vector2 bend = PoolPixel(area.Rim(turn + span * .58f, 0f, .858f), pixelsPerTile);
            Vector2 head = PoolPixel(area.Rim(turn + span, 0f, .90f), pixelsPerTile);
            ground.Bar(tail, bend, 1.12f, "#677d48", tint);
            ground.Bar(bend, head, .78f, "#b3ca70", tint);
        }
        PaintTouches(clock, 0f, pixelsPerTile);
        if (allows != null)
        {
            Vector2Int low = Vector2Int.FloorToInt(centre - Vector2.one * reach);
            Vector2Int high = Vector2Int.CeilToInt(centre + Vector2.one * reach);
            var bounds = new RectInt(low, high - low);
            ground.CutVisibility(bounds, allows);
            curls.CutVisibility(bounds, allows);
        }
        ground.Publish();
        curls.Publish();
    }

    /// <summary>把实际世界点换成毒沼画布的位置。</summary>
    private Vector2 PoolPixel(Vector2 point, float pixelsPerTile)
    {
        Vector2 delta = (point - centre) * pixelsPerTile;
        return new Vector2(side * .5f + delta.x, side * .5f - delta.y);
    }

    /// <summary>雾只在真正接触到人物的位置短促翻亮。</summary>
    private void PaintTouches(float clock, float fade, float pixelsPerTile)
    {
        for (int index = touches.Count - 1; index >= 0; index--)
        {
            var touch = touches[index];
            float age = clock - touch.At;
            if (age < 0f) continue;
            if (age >= TouchLife)
            {
                touches.RemoveAt(index);
                continue;
            }
            float flight = Clamp01(age / TouchLife);
            Vector2 point = touch.Point - centre + touch.Outward * Lerp(-.08f, .07f, flight);
            var pixel = new Vector2(side * .5f + point.x * pixelsPerTile, side * .5f - point.y * pixelsPerTile - 1f);
            curls.Disc(pixel, Lerp(1.75f, .72f, flight), 1.1f, "#bdcb78", .61f * (1f - flight) * (1f - fade));
        }
    }

    /// <summary>先铺出带空隙的暗底，在真实外缘交代范围，再放上错时向外走的卷面。</summary>
    /// <param name="clock">推动两层纹理的连续世界时间。</param>
    /// <param name="front">画面当前的外缘半径。</param>
    /// <param name="fade">扩散结束后逐渐消失的程度。</param>
    /// <param name="opacity">当前雾层成形的程度。</param>
    /// <param name="coverage">比雾卷更长的地面范围，用于留出绘制空间。</param>
    /// <returns>本帧画布的每格像素数。</returns>
    private float Paint(float clock, float front, float fade, float opacity, float coverage = 0f)
    {
        ground.Clear();
        curls.Clear();
        float remaining = Remaining(opacity, fade);
        if (front <= 0f) return Density;
        float pixelsPerTile = Min(Density, (side - 8f) / (2f * Max(coverage, front)));
        ground.SetWorldScale(Density / pixelsPerTile);
        curls.SetWorldScale(Density / pixelsPerTile);
        if (remaining <= 0f) return pixelsPerTile;
        float frontLife = 1f - SmoothStep(0f, 1f, InverseLerp(0f, .31f, fade));
        float gathered = .49f * (1f - InverseLerp(.13f, .84f, front));
        float spread = InverseLerp(.38f, 1.3f, front);
        Rect bounds = MistBounds(side, front * pixelsPerTile);
        ground.SpellInk(PixelSpellInk.VenomMist, bounds,
                new Vector4(side, pixelsPerTile, front, seed), new Vector4(clock, fade, remaining, frontLife),
                new Vector4(gathered, spread));
        PaintRolls(curls, new Vector2(side, pixelsPerTile), clock, front, fade, remaining);
        return pixelsPerTile;
    }

    /// <summary>各股低雾先向外走，再翻出会转向的缺口，散场时从缺口和尾部往里破开。</summary>
    /// <param name="canvas">承接这一层雾卷的画布。</param>
    /// <param name="grid">画布像素边长和每格像素数。</param>
    /// <param name="clock">出手后经过的世界秒数。</param>
    /// <param name="front">当前真实前缘半径。</param>
    /// <param name="fade">散场已完成的比例。</param>
    /// <param name="opacity">短蓄或最后余雾剩下的可见程度。</param>
    /// <param name="phase">巨相各层雾卷绕雾心错开的弧度。</param>
    private void PaintRolls(PixelWorldCanvas canvas, Vector2 grid, float clock, float front, float fade, float opacity,
        float phase = 0f)
    {
        rollData.Clear();
        for (int rollIndex = 0; rollIndex < rolls.Length; rollIndex++)
        {
            var roll = rolls[rollIndex];
            float age = clock - roll.Delay;
            if (age <= 0f) continue;

            float lift = SmoothStep(0f, 1f, InverseLerp(0f, .22f, age));
            float advance = SmoothStep(0f, 1f, InverseLerp(0f, .46f + roll.Delay, age));
            float tear = SmoothStep(0f, 1f, InverseLerp(roll.Tear, roll.Tear + .53f, fade));
            if (tear >= 1f) continue;

            float width = roll.Width * Lerp(.42f, 1f, lift) * Lerp(1f, .54f, tear);
            float length = (roll.Width + .31f) * Lerp(.39f, 1f, lift) * Lerp(1f, .61f, tear);
            float reach = front * roll.Reach * Lerp(.41f, 1f, advance) + .28f * tear;
            float angle = roll.Turn + phase;
            float turn = age * 7.3f + angle;
            float swing = Sin(turn);
            float hand = rollIndex % 2 == 0 ? 1f : -1f;
            Vector2 direction = phase == 0f ? roll.Direction : new Vector2(Cos(angle), Sin(angle));
            var sideways = new Vector2(-direction.y, direction.x) * hand;
            Vector2 head = direction * Max(0f, Min(front - length * (.78f - .12f * swing), reach)) +
                           sideways * (.14f * lift * swing);
            float biteAlong = .28f + .23f * Cos(turn);
            float biteAcross = .65f + .15f * swing;
            float bend = .44f + .17f * swing;
            float litWidth = Lerp(rollIndex % 3 == 1 ? .63f : 1.12f, .23f, tear);
            rollData.Add(head);
            rollData.Add(direction);
            rollData.Add(new Vector2(length, width * hand));
            rollData.Add(new Vector2(biteAlong, biteAcross));
            rollData.Add(new Vector2(bend, turn));
            rollData.Add(new Vector2(tear, litWidth));
            rollData.Add(new Vector2(lift, 0f));
        }
        if (rollData.Count > 0)
            canvas.SpellInk(PixelSpellInk.VenomRolls, MistBounds(grid.x, front * grid.y),
                new Vector4(grid.x, grid.y, front, opacity),
                default, data: rollData);
    }

    /// <summary>取得以画布中央为雾心、以当前半径为边长一半的像素范围。</summary>
    /// <param name="size">正方形画布的像素边长。</param>
    /// <param name="reach">雾的像素半径。</param>
    private static Rect MistBounds(float size, float reach) =>
        new(size * .5f - reach, size * .5f - reach, 2f * reach, 2f * reach);

    /// <summary>最后只留下局部雾屑，再让它们一并消去。</summary>
    /// <param name="opacity">当前成形程度。</param>
    /// <param name="fade">散场已完成的比例。</param>
    private static float Remaining(float opacity, float fade) =>
        opacity * (1f - SmoothStep(0f, 1f, InverseLerp(.77f, 1f, fade)));

    /// <summary>雾散后归还实际雾区与巨相的共享画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        curls.Dispose();
        if (growthLayers != null)
            foreach (PixelWorldCanvas layer in growthLayers) layer.Dispose();
    }
}
