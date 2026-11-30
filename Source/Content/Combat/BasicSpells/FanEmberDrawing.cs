using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>掌前聚火，四道火沿地面翻开，亮边卷过后回抽成炭屑。</summary>
internal sealed class FanEmberDrawing : IDisposable
{
    /// <summary>用接近原版人物的像素密度覆盖整个短扇。</summary>
    private const float Density = 8f;

    /// <summary>从暗根到火芯的实色色板，火屑沿用同一组颜色。</summary>
    private static readonly uint Soot = new Rgba32(62, 22, 27).Packed,
        Red = new Rgba32(120, 31, 26).Packed, Copper = new Rgba32(190, 46, 17).Packed,
        Flame = new Rgba32(243, 78, 16).Packed, Gold = new Rgba32(255, 143, 24).Packed,
        Honey = new Rgba32(255, 197, 53).Packed, Core = new Rgba32(255, 244, 191).Packed;

    /// <summary>四折各有自己的起拍、舌尖位置、卷曲方向、宽度和短舌长度。</summary>
    private static readonly (float Delay, float Tip, float Bend, float Width, float Spur)[] Shapes =
    {
        (.09f, .76f, .45f, .31f, .10f),
        (0f, .35f, -.62f, .40f, .06f),
        (.21f, .66f, .58f, .27f, .14f),
        (.37f, .24f, -.54f, .34f, .08f)
    };

    /// <summary>炭屑从长短不一的几段前缘脱落。</summary>
    private static readonly float[] EmberLanes = { -.87f, -.56f, -.16f, .36f, .73f };

    /// <summary>只在原版人物脚下铺像素，每一笔都沿用真实火路。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly FanEmberFootprint footprint;
    private readonly int seed, size;
    private float nearSide;

    /// <summary>每折当拍的伸展、卷动、火芯亮度和回抽量。</summary>
    private readonly (float Open, float Roll, float Heat, float Retreat)[] folds =
        new (float, float, float, float)[Shapes.Length];
    private readonly Vector2[] foldData = new Vector2[Shapes.Length * 5];
    private readonly List<Vector2Int> blockers = new();

    /// <summary>把画布固定在实际起脚点，原版人物完整显示在火扇上方。</summary>
    /// <param name="root">施放退出时会回收的图层根。</param>
    /// <param name="footprint">画面与结算共用的地面范围。</param>
    /// <param name="seed">每次施放的火屑变化。</param>
    internal FanEmberDrawing(Transform root, FanEmberFootprint footprint, int seed)
    {
        this.footprint = footprint;
        this.seed = seed;
        size = Mathf.Max(72, 2 * Mathf.CeilToInt((footprint.Reach + .5f) * Density));
        canvas = new PixelWorldCanvas(root, "扇焰 · 贴地折面", RenderSortingLayerNames.Objects_4, -99,
            size, size, Density);
        Place(0f);
    }

    internal void Place(float height)
    {
        nearSide = footprint.Forward.x >= 0f ? -1f : 1f;
        canvas.Place(footprint.Origin + Vector2.up * height, false);
    }

    /// <summary>先算各折的起落，再画贴地外形，最后放出离开前缘的炭屑。</summary>
    /// <param name="load">聚火进度。</param>
    /// <param name="travel">从掌前翻到完整宽扇的进度。</param>
    /// <param name="cool">完全展开后经过的收势比例。</param>
    internal void Draw(float load, float travel, float cool)
    {
        canvas.Clear();
        if (cool < 1f)
        {
            float spread = Mathf.SmoothStep(.30f, 1f, Mathf.InverseLerp(.04f, .88f, travel));
            float skew = -.16f * (1f - spread) / .70f;
            int extent = Mathf.CeilToInt((travel > 0f ? footprint.Reach : 1.2f) * Density);
            if (cool < .51f)
            {
                for (int panel = 0; panel < folds.Length; panel++)
                {
                    float delay = Shapes[panel].Delay;
                    float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(delay, .94f, travel));
                    float beat = (travel - delay) * (13f + 1.6f * panel) + cool * (12f - panel);
                    float roll = Mathf.Sin(beat);
                    float heat = .5f + .5f * Mathf.Sin(beat - 1.2f);
                    float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.03f + .16f * delay,
                        .40f + .28f * delay, cool));
                    folds[panel] = (open, roll, heat, retreat);
                }
                DrawSheetOnGpu(load, travel, spread, skew, extent);
            }
            if (travel >= 1f) DrawEmbers(cool);
        }
        canvas.Publish();
    }

    /// <summary>四折的时序由施放给出，火舌空口和明暗在显卡生成。</summary>
    private void DrawSheetOnGpu(float load, float travel, float spread, float skew, int extent)
    {
        for (int panel = 0; panel < folds.Length; panel++)
        {
            var shape = Shapes[panel];
            var fold = folds[panel];
            foldData[panel * 5] = new Vector2(shape.Delay, shape.Tip);
            foldData[panel * 5 + 1] = new Vector2(shape.Bend, shape.Width);
            foldData[panel * 5 + 2] = new Vector2(shape.Spur, 0f);
            foldData[panel * 5 + 3] = new Vector2(fold.Open, fold.Roll);
            foldData[panel * 5 + 4] = new Vector2(fold.Heat, fold.Retreat);
        }
        footprint.CopyBlockers(blockers);
        canvas.CutBehindWalls(footprint.Origin, blockers);
        canvas.SpellInk(PixelSpellInk.FanEmber, new Rect(size / 2 - extent, size / 2 - extent, extent * 2, extent * 2),
            new Vector4(footprint.Forward.x, footprint.Forward.y, size, Density),
            new Vector4(load, travel, spread, skew),
            new Vector4(nearSide, FanEmberFootprint.Inner, FanEmberFootprint.HalfAngle, footprint.Reach), foldData);
    }

    /// <summary>少量炭屑从前缘斜着回抽，迅速从橘亮退成深红。</summary>
    /// <param name="cool">火扇结算后经过的收势比例。</param>
    private void DrawEmbers(float cool)
    {
        for (int index = 0; index < EmberLanes.Length; index++)
        {
            float grain = PixelMotion.Noise(seed, index);
            float age = Mathf.InverseLerp(.08f + .18f * grain, .56f + .39f * grain, cool);
            if (age <= 0f || age >= 1f) continue;
            float lane = EmberLanes[index] + .06f * (grain - .5f);
            float angle = lane * FanEmberFootprint.HalfAngle;
            Vector2 axis = footprint.Forward * Mathf.Cos(angle) + footprint.Side * Mathf.Sin(angle);
            float edge = footprint.Edge(lane);
            edge *= Mathf.Min(1f, footprint.FirstStop(axis * edge));
            if (edge < 1.1f) continue;
            float recoil = Mathf.SmoothStep(0f, .31f + .45f * grain, age);
            Vector2 delta = axis * (edge - .16f - .21f * grain - recoil)
                + footprint.Side * ((index & 1) == 0 ? -.18f : .23f) * age;
            int col = Mathf.FloorToInt(size / 2 + delta.x * Density);
            int row = Mathf.FloorToInt(size / 2 + delta.y * Density);
            uint color = age < .21f ? Honey : age < .45f ? Flame : age < .72f ? Red : Soot;
            EmberPixel(col, row, color);
            if (grain > .44f && age < .57f)
                EmberPixel(col, row + (lane < 0f ? 1 : -1), age < .27f ? Copper : Red);
        }
    }

    /// <summary>用实际像素中心再次裁掉墙后碎屑。</summary>
    /// <param name="col">像素所在列。</param>
    /// <param name="row">像素所在行。</param>
    /// <param name="color">火屑此刻的颜色。</param>
    private void EmberPixel(int col, int row, uint color)
    {
        Vector2 centre = new((col + .5f - size / 2) / Density, (row + .5f - size / 2) / Density);
        float lane = footprint.Lane(centre);
        if (Mathf.Abs(lane) < 1f && centre.sqrMagnitude <= Mathf.Pow(footprint.Edge(lane), 2f) &&
            footprint.FirstStop(centre) > 1f)
        {
            canvas.Particle(col, size - 1 - row, color);
        }
    }

    /// <summary>收掉此次施放持有的纹理和画层。</summary>
    public void Dispose() => canvas.Dispose();
}
