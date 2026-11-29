using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以暗粒的厚折面为主形，在实际飞行和扣灵位置外画出巨相。</summary>
internal sealed class SpiritErodeGrandDrawing : System.IDisposable
{
    /// <summary>贴地暗斑与高空晶片共用的像素密度。</summary>
    private const int Density = 10, Size = 416;

    /// <summary>按最大开裂宽度、倾斜和飞散距离为两张画布保留余量。</summary>
    internal const float MaxScale = 7.5f;

    /// <summary>从暗壳到确认扣灵后才展开的浅紫断面。</summary>
    private const string Shell = "#281633", Back = "#51315F", Face = "#8355A1",
        Fold = "#AC75C4", Fracture = "#D9ACED", Cut = "#F0D7F8";

    /// <summary>分别随实际地表投影和离地位置移动的两层画布。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>画布中心保持在真实暗粒或触点。</summary>
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>创建巨相占用的两个独立画层。</summary>
    /// <param name="root">本次施法的原版世界节点。</param>
    internal SpiritErodeGrandDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "蚀灵 · 暗晶地纹", RenderSortingLayerNames.Objects_4, -104,
            Size, Size, Density);
        air = new PixelWorldCanvas(root, "蚀灵 · 三重折晶", RenderSortingLayerNames.EffectsTop_5, 0,
            Size, Size, Density);
    }

    /// <summary>以聚拢、俯冲、折裂和散尽四个阶段更新折晶，不改变实际碰撞或扣灵范围。</summary>
    /// <param name="point">扫掠确认的暗粒位置、触点或挡点。</param>
    /// <param name="heading">当前飞行段的朝向。</param>
    /// <param name="size">本帧生长后的尺度。</param>
    /// <param name="gather">聚拢进度。</param>
    /// <param name="flight">飞行进度。</param>
    /// <param name="settled">本颗暗粒是否已停止扫掠。</param>
    /// <param name="fade">停止后的退场进度。</param>
    /// <param name="drained">实际扣除的灵力。</param>
    internal void Draw(Vector3 point, Vector2 heading, float size, float gather, float flight,
        bool settled, float fade, float drained)
    {
        ground.Place((Vector2)point, false);
        air.Place(new Vector2(point.x, point.y + point.z), false);
        ground.Clear();
        air.Clear();
        bool cracked = drained > 0f;
        float reach = Density * size;
        float bloom = settled && cracked ? PixelMotion.EaseOut(fade * 1.6f) : 0f;
        float opacity = settled ? 1f - SmoothStep(0f, 1f, fade) : SmoothStep(0f, 1f, gather * 1.8f);
        Vector2 axis = new(heading.x, -heading.y), side = new(-axis.y, axis.x);

        for (int index = -1; index <= 1; index++)
        {
            float close = SmoothStep(0f, 1f, InverseLerp((index + 1) * .14f, .85f + index * .05f, gather));
            float spread = Lerp(.45f, .30f, flight) + bloom * .66f;
            float depth = reach * (index == 0 ? 1.18f : .83f) * Lerp(.42f, 1f, close);
            Vector2 root = Centre + side * (index * reach * spread) - axis * (Abs(index) * reach * .17f);
            Vector2 tip = root + axis * depth;
            Vector2 heel = root - axis * depth * .82f;
            Vector2 farEdge = root - side * (reach * .21f);
            Vector2 nearEdge = root + side * (reach * .24f);
            ground.Poly(Shell, opacity * .66f, tip, farEdge, heel, nearEdge);
            ground.Poly(cracked ? Fold : Back, opacity * .66f, tip, heel, nearEdge);
            if (cracked)
            {
                Vector2 split = Vector2.Lerp(root, tip, .44f);
                ground.Bar(tip, split, Max(1f, reach * .025f), Fracture, opacity * .74f);
                ground.Bar(split, nearEdge, Max(1f, reach * .018f), Fracture, opacity * .62f);
                ground.Bar(split, Vector2.Lerp(heel, farEdge, .7f), Max(1f, reach * .016f),
                    Fold, opacity * .65f);
            }

            // 高处三片错开翻起，飞行时压低，命中时从真实触点向两翼翻裂。
            float height = reach * Lerp(.22f, index == 0 ? 1.06f : .79f, close) * Lerp(1f, .55f, flight);
            height *= settled && cracked ? 1f + Sin(fade * PI) * .46f - fade * .55f : 1f;
            Vector2 peak = root + Vector2.down * height + axis * (depth * .18f);
            Vector2 shoulder = Vector2.Lerp(farEdge, peak, .54f) - axis * (depth * .42f);
            Vector2 keel = Vector2.Lerp(nearEdge, peak, .41f) + axis * (depth * .22f);
            Vector2 baseEdge = Vector2.Lerp(root, tip, .38f);
            air.Poly(Shell, opacity, peak, keel, tip, baseEdge, heel, shoulder);
            air.Poly(Back, opacity, peak, baseEdge, heel, shoulder);
            air.Poly(cracked ? Fracture : Face, opacity, peak, keel, tip, baseEdge);
            air.Poly(cracked ? Cut : Fold, opacity, peak, keel, Vector2.Lerp(peak, baseEdge, .72f));
            Vector2 ridge = Vector2.Lerp(peak, baseEdge, .68f);
            Vector2 ledge = Vector2.Lerp(tip, keel, .38f);
            air.Poly(cracked ? Fold : Back, opacity, ridge, ledge, tip, Vector2.Lerp(baseEdge, tip, .54f));
            for (int layer = 1; layer <= 3; layer++)
            {
                float level = layer * .23f;
                Vector2 inner = Vector2.Lerp(peak, ridge, level);
                Vector2 outer = Vector2.Lerp(keel, ledge, level);
                Vector2 notch = Vector2.Lerp(inner, outer, .43f) + Vector2.up * (reach * .045f);
                air.Bar(inner, notch, Max(1f, reach * .014f), cracked ? Cut : Fold, opacity * .66f);
                air.Bar(notch, outer, Max(1f, reach * .011f), Back, opacity * .76f);
            }
            if (cracked && index != 0)
            {
                Vector2 chip = peak + side * (index * reach * fade * .26f) + Vector2.down * (height * .24f);
                air.Poly(Fold, opacity * Sin(fade * PI), chip, chip - side * (reach * .13f),
                    chip + Vector2.up * (reach * .17f));
            }
        }

        ground.Publish();
        air.Publish();
    }

    /// <summary>整招收尽、人物失效或切换世界时一并回收两层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
