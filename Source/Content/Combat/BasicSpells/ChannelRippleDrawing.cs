using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版人物身后画出浅水浪头、合拢的暗潮和触点散沫。</summary>
internal sealed class ChannelRippleDrawing : IDisposable
{
    /// <summary>每格的像素数及正方形画布的像素边长。</summary>
    private const int Density = 16, Size = 88;

    /// <summary>暗潮托住青绿色的浪面，只有浪尖和触点附近的碎沫接近白色。</summary>
    private static readonly Rgba32 DarkWater = new(27, 83, 114, 222), Fold = new(35, 119, 145, 246),
        BackCrest = new(85, 184, 183, 242), WaterFace = new(96, 202, 195),
        FrontCrest = new(144, 230, 214), Glint = new(199, 249, 225), WhiteFoam = new(232, 255, 238);

    /// <summary>人物脚下的原版画层及用来逐像素裁边的同一条水路。</summary>
    private readonly PixelWorldCanvas canvas;
    private ChannelRipplePath path;
    private Vector2 bottomLeft;

    /// <summary>这次施放的脉纹起伏与碎沫种子。</summary>
    private readonly int seed;
    private readonly float phase;

    /// <summary>把画布固定在四格水路上，像素与原版世界坐标对齐。</summary>
    /// <param name="root">本次施放的画层根。</param>
    /// <param name="path">实际路线及浅水裁边。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    internal ChannelRippleDrawing(Transform root, ChannelRipplePath path, int seed)
    {
        this.seed = seed;
        phase = PixelMotion.Noise(seed, 0) * Mathf.PI * 2f;
        canvas = new PixelWorldCanvas(root, "水脉 · 贴水", RenderSortingLayerNames.EffectsBack_3, 1, Size, Size, Density);
        Place(path, 0f);
    }

    internal void Place(ChannelRipplePath next, float height)
    {
        path = next;
        Vector2 middle = path.At(ChannelRippleCast.Range * .5f);
        middle.Set(Mathf.Round(middle.x * Density) / Density, Mathf.Round(middle.y * Density) / Density);
        bottomLeft = middle - Vector2.one * (Size * .5f / Density);
        canvas.Place(middle + Vector2.up * height, false);
    }

    /// <summary>先画实际浪头和暗尾，再从触点向两侧压开一层薄水，最后散去碎沫。</summary>
    /// <param name="distance">浪头实际抵达的距离。</param>
    /// <param name="elapsed">水脉已经出手的世界时间。</param>
    /// <param name="after">从确认收束到现在的世界秒数，负数表示仍在走水。</param>
    /// <param name="stop">真实水边、接触脚点或最远端。</param>
    /// <param name="edge">是否由地块边缘截住。</param>
    /// <param name="hit">是否确实触到一个敌方脚点。</param>
    internal void Draw(float distance, float elapsed, float after, Vector2 stop, bool edge, bool hit)
    {
        canvas.Clear();
        float flatten = PixelMotion.EaseOut(Mathf.InverseLerp(0f, .19f, after));
        float opacity = 1f - Mathf.InverseLerp(.045f, .28f, after);
        if (opacity > 0f)
        {
            float tailLength = Mathf.Lerp(1.14f, .48f, flatten);
            float spread = Mathf.Lerp(.68f, 1f, Mathf.InverseLerp(0f, .40f, distance));
            bool pressing = (edge || hit) && after >= 0f && after < .20f;
            Vector2 contact = stop - path.Origin;
            float contactAlong = Vector2.Dot(contact, path.Direction);
            float contactSide = Vector2.Dot(contact, path.Side);
            Vector2 head = path.At(distance);
            Vector2 tail = path.At(Mathf.Max(0f, distance - tailLength));
            Vector2 lower = Vector2.Min(head, tail) - Vector2.one * .55f;
            Vector2 upper = Vector2.Max(head, tail) + Vector2.one * .55f;
            int firstColumn = Mathf.Max(0, Mathf.FloorToInt((lower.x - bottomLeft.x) * Density));
            int lastColumn = Mathf.Min(Size - 1, Mathf.FloorToInt((upper.x - bottomLeft.x) * Density));
            int firstRow = Mathf.Max(0, Mathf.FloorToInt((lower.y - bottomLeft.y) * Density));
            int lastRow = Mathf.Min(Size - 1, Mathf.FloorToInt((upper.y - bottomLeft.y) * Density));
            int top = Size - 1 - lastRow;
            var bounds = new RectInt(firstColumn, top, lastColumn - firstColumn + 1, lastRow - firstRow + 1);
            Vector2 offset = bottomLeft - path.Origin;
            canvas.SpellInk(PixelSpellInk.ChannelRipple, new Rect(bounds.x, bounds.y, bounds.width, bounds.height),
                new Vector4(offset.x, offset.y, path.Direction.x, path.Direction.y),
                new Vector4(distance, elapsed, flatten, tailLength), new Vector4(spread, opacity, phase, Size),
                new[] { new Vector2(contactAlong, contactSide), new Vector2(pressing ? after : -1f, edge ? 1f : 0f) });
            canvas.CutVisibility(bounds, pixel =>
            {
                Vector2 point = bottomLeft + new Vector2(pixel.x, Size - pixel.y) / Density;
                float along = Vector2.Dot(point - path.Origin, path.Direction);
                return along >= 0f && along <= distance && along >= distance - tailLength &&
                    Mathf.Abs(Vector2.Dot(point - path.Origin, path.Side)) <= .55f && path.IsConnected(point, along);
            });
        }

        if (after >= 0f)
            DrawFoam(stop, distance, after, edge ? 9 : hit ? 7 : 4, edge);
        else if (distance < .22f)
            DrawFoam(path.Origin, distance, elapsed + .055f, 3, false);
        canvas.Publish();
    }

    /// <summary>在真实止点把短白沫沿水面横向漫开，并把每粒裁进同一片浅水。</summary>
    /// <param name="point">真实边缘、脚点或传播尽头。</param>
    /// <param name="distance">真实浪头的最大已达距离。</param>
    /// <param name="age">从这个反馈开始算的秒数。</param>
    /// <param name="count">本次散开的碎沫数量。</param>
    /// <param name="edge">遇到边缘时让碎沫更多地沿边散开。</param>
    private void DrawFoam(Vector2 point, float distance, float age, int count, bool edge)
    {
        for (int index = 0; index < count; index++)
        {
            float flutter = PixelMotion.Noise(seed, index * 3 + 1);
            float time = age - .052f * flutter;
            float life = .15f + .14f * PixelMotion.Noise(seed, index * 3 + 2);
            if (time < 0f || time >= life) continue;

            float part = time / life;
            float drift = PixelMotion.EaseOut(part);
            float side = (.34f + .66f * PixelMotion.Noise(seed, index * 3 + 3)) * (index % 2 == 0 ? 1f : -1f);
            Vector2 position = point + path.Side * side * (.045f + drift * (edge ? .55f : .28f)) -
                path.Direction * (.05f + drift * ((edge ? .07f : .15f) + .23f * flutter));
            int column = Mathf.FloorToInt((position.x - bottomLeft.x) * Density);
            int row = Mathf.FloorToInt((position.y - bottomLeft.y) * Density);
            Rgba32 color = Shade(index % 3 == 0 ? WhiteFoam : FrontCrest, 1f - part);
            PutFoam(column, row, distance, color);
            if (index % 3 == 0 && part < .42f)
                PutFoam(column + (side >= 0f ? 1 : -1), row, distance, Shade(BackCrest, 1f - part));
        }
    }

    /// <summary>碎沫只盖住浪头已到一侧的实际水面。</summary>
    /// <param name="column">画布中的横像素。</param>
    /// <param name="row">画布中的纵像素。</param>
    /// <param name="distance">浪头真正到过的距离。</param>
    /// <param name="color">当前沫点颜色。</param>
    private void PutFoam(int column, int row, float distance, Rgba32 color)
    {
        if ((uint)column >= Size || (uint)row >= Size) return;
        Vector2 point = PointAt(column, row);
        float along = Vector2.Dot(point - path.Origin, path.Direction);
        if (along <= distance && path.IsConnected(point, along))
            canvas.Particle(column, Size - 1 - row, color.Packed);
    }

    /// <summary>按画布从底行起算的顺序取世界像素中心。</summary>
    /// <param name="column">本像素的列。</param>
    /// <param name="row">本像素的行。</param>
    private Vector2 PointAt(int column, int row) => bottomLeft + new Vector2(column + .5f, row + .5f) / Density;

    /// <summary>保留材质色，只让它在水纹边缘和散开时逐步见底。</summary>
    /// <param name="color">选定的色阶。</param>
    /// <param name="opacity">本像素的可见度。</param>
    private static Rgba32 Shade(Rgba32 color, float opacity) =>
        color.WithAlpha((byte)Mathf.RoundToInt(color.A * opacity));

    /// <summary>收走这一束水脉的画布。</summary>
    public void Dispose() => canvas.Dispose();
}
