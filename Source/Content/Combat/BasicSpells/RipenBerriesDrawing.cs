using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一截卷叶贴着灌木边沿舒开，果子沿原版挂果的位置错时闪亮。</summary>
internal sealed class RipenBerriesDrawing : IDisposable
{
    /// <summary>到达、结果收势与落空回卷的长度，单位为世界秒。</summary>
    internal const float ContactTime = .38f, SettleTime = .34f, FoldTime = .16f;

    /// <summary>画布随枝尖走动，果子亮点也用同一张画布。</summary>
    private const int Width = 56, Height = 40;
    private const float Density = 16f;
    private static readonly Vector2 Centre = new(Width * .5f, Height * .5f);
    private readonly PixelWorldCanvas canvas;

    /// <summary>原版两款果灌木贴图中多出果实的实色像素，以左下角为原点。</summary>
    private static readonly Vector2[][] FruitPixels =
    [
        [new(2.5f, 2.5f), new(5.5f, 4.5f), new(5.5f, 1.5f), new(7.5f, 2.5f)],
        [new(3.5f, 3.5f), new(5.5f, 1.5f), new(7.5f, 2.5f)]
    ];

    /// <summary>枝尖的起点、终点和卷叶翻开的朝向。</summary>
    private readonly Vector2 start, contact;
    private readonly float side;
    internal Vector2 Direction { get; }

    /// <summary>创建只覆盖小范围的透明前景。</summary>
    /// <param name="root">本次施放所在的画层根节点。</param>
    /// <param name="start">原版人物手边的出手点。</param>
    /// <param name="contact">原株枝缘的触点。</param>
    /// <param name="side">入枝时来自画面左边或右边。</param>
    internal RipenBerriesDrawing(Transform root, Vector2 start, Vector2 contact, float side)
    {
        this.start = start;
        this.contact = contact;
        this.side = side;
        Direction = (contact - start).normalized;
        canvas = new PixelWorldCanvas(root, "催实 · 卷叶和珠光", RenderSortingLayerNames.EffectsTop_5, 1,
            Width, Height, Density, LibraryMaterials.instance.mat_world_object);
    }

    /// <summary>枝尖从手边抬起，沿短弧贴到枝缘。</summary>
    /// <param name="time">飞行阶段已经经过的世界秒数。</param>
    internal Vector2 BranchPoint(float time)
    {
        float flight = InverseLerp(.035f, ContactTime, time);
        return Vector2.LerpUnclamped(start, contact, flight * (.66f + .34f * flight)) +
               Vector2.up * (Sin(PI * flight) * .28f);
    }

    /// <summary>按实际结算时间画出舒叶或回卷，并只给还挂着的果子添亮。</summary>
    /// <param name="elapsed">从受理起经过的时间。</param>
    /// <param name="resolvedAt">实际结算时点，尚在飞行时为负值。</param>
    /// <param name="ripened">是否确实催出了果实。</param>
    /// <param name="bearingBush">仍有果实的原株，已被采下或移除时为空。</param>
    /// <param name="healed">仍在原位的枝干是否确实得到了修复。</param>
    internal void Draw(float elapsed, float resolvedAt, bool ripened, Building bearingBush, bool healed)
        => DrawAt(null, elapsed, resolvedAt, ripened, bearingBush, healed);

    internal void SetSize(Vector3 size) => canvas.SetWorldScale(size.x, size.y);

    internal void DrawAt(Vector2? position, float elapsed, float resolvedAt, bool ripened, Building bearingBush, bool healed)
    {
        float after = resolvedAt < 0f ? 0f : elapsed - resolvedAt;
        bool folding = resolvedAt >= 0f && !ripened;
        float flight = folding ? Max(0f, resolvedAt - after * .46f) : elapsed;
        Vector2 point = position ?? BranchPoint(flight);
        canvas.Place(point, false);
        canvas.Clear();
        if (MapBox.isRenderGameplay() && World.world.quality_changer.shouldRenderBuildings())
        {
            float open = SmoothStep(0f, .61f, InverseLerp(.10f, ContactTime, flight));
            float alpha = SmoothStep(0f, 1f, InverseLerp(.015f, .088f, flight));
            float size = Lerp(.40f, 1f, Clamp01(flight / .21f));
            if (folding)
            {
                float retract = SmoothStep(0f, 1f, after / FoldTime);
                open *= 1f - retract;
                alpha *= 1f - retract;
                size *= 1f - retract * .6f;
            }
            if (ripened)
            {
                open = SmoothStep(.61f, 1f, after / .07f);
                alpha *= 1f - SmoothStep(0f, 1f, InverseLerp(.10f, .24f, after));
                size *= Lerp(1f, .57f, InverseLerp(.065f, .24f, after));
            }

            if (alpha > 0f) DrawBranch(open, size, alpha);
            if (healed) DrawTending(after);
            if (bearingBush != null) DrawFruit(bearingBush, point, after);
        }
        canvas.Publish();
    }

    /// <summary>实际补枝后，亮纹从枝缘向根部短促收拢。</summary>
    /// <param name="age">距离实补的世界秒数。</param>
    private void DrawTending(float age)
    {
        float travel = SmoothStep(0f, 1f, age / .15f);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.11f, .27f, age));
        Vector2 split = Centre + new Vector2(-side * 2.5f, -2.8f) * travel;
        Vector2 root = split + new Vector2(-side * 2.5f, -4.5f) * travel;
        canvas.Bar(Centre, split, 1.65f, "#385337", opacity);
        canvas.Bar(split, root, 1.5f, "#385337", opacity);
        canvas.Bar(Centre, split, .68f, "#cae394", opacity);
        canvas.Bar(split, root, .64f, "#a9ca70", opacity);
    }

    /// <summary>用暗色折枝撑住剪影，两枚卷叶先后展开，翻开的叶面露出浅绿。</summary>
    /// <param name="open">卷叶打开的程度。</param>
    /// <param name="size">枝叶当前的长短。</param>
    /// <param name="alpha">收势时的可见程度。</param>
    private void DrawBranch(float open, float size, float alpha)
    {
        Vector2 axis = new Vector2(-Direction.x, Direction.y);
        if (axis.sqrMagnitude < .01f) axis = new Vector2(side, 0f);
        Vector2 cross = new Vector2(-axis.y, axis.x) * side;
        Vector2 bend = Centre + axis * (4.3f * size) + cross * (1.1f * size);
        Vector2 heel = bend + axis * (7f * size) - cross * (1.5f * size);

        canvas.Bar(Centre, bend, 1.05f * size, "#273d24", alpha);
        canvas.Bar(bend, heel, .89f * size, "#304526", alpha);
        canvas.Bar(Centre - cross * .35f, bend - cross * .4f, .41f * size, "#829454", alpha);
        DrawLeaf(bend, axis, cross, open, size, alpha, false);
        DrawLeaf(Vector2.Lerp(bend, heel, .47f), axis, -cross, Clamp01(open * 1.42f - .42f),
            size * .79f, alpha, true);
    }

    /// <summary>从回钩的暗缘向外翻开叶尖，再露出叶脉一侧的亮面。</summary>
    /// <param name="basePoint">叶柄所在的画布像素。</param>
    /// <param name="axis">枝尾的方向。</param>
    /// <param name="cross">这枚叶片翻开的方向。</param>
    /// <param name="open">这枚卷叶打开的程度。</param>
    /// <param name="size">叶片当前的长度比例。</param>
    /// <param name="alpha">该阶段的可见程度。</param>
    /// <param name="small">是否为背后较小的一枚叶。</param>
    private void DrawLeaf(Vector2 basePoint, Vector2 axis, Vector2 cross, float open, float size, float alpha, bool small)
    {
        Vector2 shoulder = basePoint + (axis * -1.1f + cross * Lerp(2.5f, 4.7f, open)) * size;
        Vector2 tip = basePoint + (axis * Lerp(-4f, -6.6f, open) + cross * Lerp(.45f, 6.8f, open)) * size;
        Vector2 fold = basePoint + (axis * Lerp(-2.2f, -4.8f, open) + cross * Lerp(.07f, 2f, open)) * size;
        canvas.Poly("#2c4328", alpha, basePoint, shoulder, tip, fold);
        Vector2 midrib = Vector2.Lerp(basePoint, tip, .57f) + cross * (.6f * size);
        canvas.Poly(small ? "#6f914c" : "#88a752", alpha, basePoint, Vector2.Lerp(shoulder, fold, .26f),
            tip, midrib);
        if (open > .22f)
            canvas.Bar(midrib, Vector2.Lerp(midrib, tip, .72f), .68f * size, "#c5d485", alpha * open);
    }

    /// <summary>按原版贴图的支点、缩放、转动及翻转贴住实有果子，保留下层原版果色。</summary>
    /// <param name="bush">本次催实后仍有果的原株。</param>
    /// <param name="point">枝尖画布的世界坐标。</param>
    /// <param name="age">真实结果后的世界秒数。</param>
    private void DrawFruit(Building bush, Vector2 point, float age)
    {
        int variant = bush.animData_index;
        if (variant < 0 || variant >= FruitPixels.Length) return;
        Sprite sprite = bush.calculateMainSprite();
        if (sprite == null || sprite.rect.width != 10f || sprite.rect.height != 6f) return;

        Vector2[] pixels = FruitPixels[variant];
        Vector3 scale = bush.getCurrentScale();
        if (bush.flip_x) scale.x = -scale.x;
        Quaternion rotation = Quaternion.Euler(bush.current_rotation);
        bool backward = (side > 0f) != bush.flip_x;
        for (int index = 0; index < pixels.Length; index++)
        {
            float time = age - .022f - index * .040f;
            float flash = SmoothStep(0f, 1f, time / .032f) *
                          (1f - SmoothStep(0f, 1f, InverseLerp(.055f, .15f, time)));
            if (flash <= 0f) continue;

            Vector2 pixel = pixels[backward ? pixels.Length - 1 - index : index];
            Vector3 local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
            Vector2 world = bush.cur_transform_position + rotation * Vector3.Scale(local, scale);
            Vector2 offset = world - point;
            Vector2 centre = Centre + new Vector2(offset.x, -offset.y) * Density;
            float radius = Abs(scale.x) * Density / sprite.pixelsPerUnit * .46f;
            canvas.Disc(centre, radius, radius, "#e7aa41", flash * .85f);
            canvas.Disc(centre - Vector2.one * (.25f * radius), radius * .53f, radius * .53f,
                "#fff19c", flash * .92f);
        }
    }

    /// <summary>结束施放时回收本次透明画布。</summary>
    public void Dispose() => canvas.Dispose();
}
