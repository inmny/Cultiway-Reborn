using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FrostFanCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿实际霜锋分批抬起冰晶，高棱先裂出断面，再落下细屑。</summary>
internal sealed class FrostFanDrawing : IDisposable
{
    /// <summary>只为地表裁边保留一张画布，晶簇交给场地画笔。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly WorldSpellBrush brush;
    /// <summary>本拍可用的地格。</summary>
    private readonly Func<Vector2, bool> allowsGround;
    private readonly Dictionary<Vector2Int, bool> groundCells = new();
    /// <summary>实际出手点和扇形两轴。</summary>
    private readonly Vector2 origin, forward, side, centre;
    /// <summary>每一簇从本次种子和固定序号取形状。</summary>
    private readonly int seed;
    /// <summary>实际覆盖倍率、材质增量和晶簇寿命。</summary>
    private readonly float scale, growth, lifetime;
    /// <summary>画布半边长，单位为像素。</summary>
    private readonly int half;
    /// <summary>预告的暗缘、背光、扫过的地面和迎光。</summary>
    private const string Rim = "#20364e", Shade = "#365e7d", Track = "#69afcb", Warning = "#abdfeb";

    /// <summary>最后一批晶屑消失的世界时刻。</summary>
    internal float Finish => FrontUntil + lifetime;

    /// <summary>预告随脚点一同移动。</summary>
    /// <param name="offset">相对起势时的位移。</param>
    internal void Offset(Vector2 offset) => ground.Place(centre + offset, false);

    /// <summary>只给地面的预警与有效前缘留出画布空间。</summary>
    /// <param name="brush">所属场地画笔。</param>
    /// <param name="origin">扇形起点。</param>
    /// <param name="forward">推进方向。</param>
    /// <param name="side">横向。</param>
    /// <param name="seed">本次纹理种子。</param>
    /// <param name="allowsGround">地表许可。</param>
    /// <param name="scale">地面尺寸倍率。</param>
    /// <param name="detail">材质规模。</param>
    internal FrostFanDrawing(WorldSpellBrush brush, Vector2 origin, Vector2 forward, Vector2 side, int seed,
        Func<Vector2, bool> allowsGround, float scale, float detail)
    {
        this.brush = brush;
        this.origin = origin;
        this.forward = forward;
        this.side = side;
        this.seed = seed;
        this.allowsGround = allowsGround;
        this.scale = scale;
        growth = InkPatterns.Expansion(detail);
        lifetime = FinishAt - FrontUntil + .45f * growth;
        const float density = WorldSpellBrush.Density;
        Vector2 middle = (origin + forward * (FrostFanCast.Range * scale * .5f)) * density;
        centre = new Vector2(Round(middle.x), Round(middle.y)) / density;
        half = CeilToInt(FrostFanCast.Range * scale * density * .66f) + 4;
        ground = new PixelWorldCanvas(brush.Root, "霜棘 · 地面薄锋", RenderSortingLayerNames.Objects_4, -104,
            half * 2, half * 2, density);
        ground.Place(centre, false);
    }

    /// <summary>只在实际扫过的地面起晶。人物所处的地格由主线程检查。</summary>
    /// <param name="time">距受理经过的世界秒数。</param>
    internal void Draw(float time)
    {
        ground.Clear();
        groundCells.Clear();
        if (time < ReleaseAt) DrawWarning(time / ReleaseAt);
        else
        {
            if (time <= FrontUntil)
            {
                float depth = FrontAt(time);
                Ribbon(depth, depth - FrontWidth, Track, .58f);
                Ribbon(depth - .028f, depth - FrontWidth * .72f, Warning, .42f);
            }
            DrawClusters(time);
        }
        if (time >= ReleaseAt) ground.CutTiles(centre, IsGround);
        ground.Publish();
    }

    /// <summary>用固定主簇和错开的侧簇填充扇面，越靠外横向间隔越大。高度和间距分别增长。</summary>
    /// <param name="time">与实际锋缘共用的时间。</param>
    private void DrawClusters(float time)
    {
        var ink = SpellSkin.For(SpellV4Decorations.Ice).Color;
        for (int row = 0; row < 5; row++)
        {
            int main = row + 2;
            for (int i = 0; i < main * 2 - 1; i++)
            {
                bool extra = (i & 1) != 0;
                float size = extra ? growth * 1.27f : 1;
                if (size <= .01f) continue;
                int key = seed + row * 37 + i;
                float lane = (i + 1 + (PixelMotion.Noise(key, 0) - .5f) * .82f) / main - 1;
                float depth = .94f + .84f * row + (PixelMotion.Noise(key, 1) - .5f) * .68f;
                float born = Lerp(ReleaseAt, FrontUntil, InverseLerp(StartDepth, FrostFanCast.Range, depth));
                float phase = (time - born) / lifetime;
                if (phase < 0 || phase >= 1) continue;
                Vector2 foot = WorldAt(depth, lane);
                if (!IsGround(foot)) continue;
                float height = (.58f + .73f * PixelMotion.Noise(key, 2) + .10f * row) * (1 + 1.17f * growth) * size;
                Vector2 lean = forward * (.19f + .26f * PixelMotion.Noise(key, 4)) + side * (.28f * lane);
                Vector2 axis = new(lean.x + .43f * (PixelMotion.Noise(key, 3) - .5f),
                    WorldSpellBrush.HeightProjection + lean.y);
                Vector2 across = new Vector2(1, -.24f * axis.x) * ((.215f + .31f * growth) * size);
                if (!brush.Paint(InkPatterns.Outcrop, new(foot, across, axis * height, time - born, phase, scale, key),
                    ink, 1.1f, decoration: extra)) continue;
                // 裂纹贴在已扫过的冰土上，由地面画布裁掉水面和障碍。
                float length = Min(depth - StartDepth, .28f + .42f * PixelMotion.Noise(key, 5));
                Vector2 tail = WorldAt(depth - length, lane);
                float alpha = size * (1 - phase);
                ground.Poly(Shade, .62f * alpha, Pixel(tail), Pixel(foot + side * across.x),
                    Pixel(foot + forward * across.x), Pixel(foot - side * across.x));
                ground.Bar(Pixel(tail), Pixel(foot), .78f, Track, .86f * alpha);
            }
        }
    }

    /// <summary>以低亮边界交代出手方向和最大范围。</summary>
    /// <param name="progress">准备进度。</param>
    private void DrawWarning(float progress)
    {
        float reach = Lerp(StartDepth, FrostFanCast.Range, PixelMotion.EaseOut(progress));
        float alpha = SmoothStep(0f, 1f, progress);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            ground.Bar(Pixel(WorldAt(StartDepth, wing)), Pixel(WorldAt(reach, wing)), .67f, Rim, .65f * alpha);
            ground.Bar(Pixel(WorldAt(reach * .53f, wing * .985f)), Pixel(WorldAt(reach, wing * .985f)),
                .53f, Warning, .66f * alpha);
        }
        if (progress > .38f)
            Ribbon(FrostFanCast.Range, FrostFanCast.Range - .117f, Shade, InverseLerp(.38f, 1f, progress) * .6f);
    }

    /// <summary>取真实扫锋的外边与内边。</summary>
    /// <param name="outer">最前沿深度。</param>
    /// <param name="inner">内边深度。</param>
    /// <param name="colour">本色。</param>
    /// <param name="alpha">亮度。</param>
    private void Ribbon(float outer, float inner, string colour, float alpha) =>
        ground.Poly(colour, alpha, Pixel(WorldAt(outer, -1f)), Pixel(WorldAt(outer, 0f)), Pixel(WorldAt(outer, 1f)),
            Pixel(WorldAt(inner, 1f)), Pixel(WorldAt(inner, 0f)), Pixel(WorldAt(inner, -1f)));

    /// <summary>把实际霜锋上的深度和横向比例换到固定地图方向。</summary>
    /// <param name="depth">霜锋中央的推进距离。</param>
    /// <param name="lane">横向比例，两端各为正负一。</param>
    private Vector2 WorldAt(float depth, float lane)
    {
        Vector2 local = EdgeAt(depth, lane);
        return origin + (forward * local.x + side * local.y) * scale;
    }

    /// <summary>将地面位置转换为画布像素。</summary>
    /// <param name="point">地面坐标。</param>
    private Vector2 Pixel(Vector2 point) => new(half + (point.x - centre.x) * WorldSpellBrush.Density,
        half - (point.y - centre.y) * WorldSpellBrush.Density);

    /// <summary>同一帧每个真实地块只核对一次，供画层裁切和晶脚共用。</summary>
    /// <param name="point">该像素或晶脚所占的地面位置。</param>
    private bool IsGround(Vector2 point)
    {
        var cell = new Vector2Int(FloorToInt(point.x), FloorToInt(point.y));
        if (!groundCells.TryGetValue(cell, out bool allowed))
            groundCells[cell] = allowed = allowsGround(new Vector2(cell.x + .5f, cell.y + .5f));
        return allowed;
    }

    public void Dispose() => ground.Dispose();
}
