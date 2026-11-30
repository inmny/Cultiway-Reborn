using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从真实脚点铺开双翼冰根，冰封成功后，近远两侧依次长成有缺口的冰脊。</summary>
internal sealed class IceLockGrandDrawing(Transform root, int seed, SpellAppearance appearance) : IDisposable
{
    /// <summary>碎脊断落到收尽的世界秒数。</summary>
    internal const float ShatterTime = .64f;

    /// <summary>远景冰棱保留厚像素，画布给最高冰尖和两翼碎屑留出边界。</summary>
    private const int Density = 10, Width = 168, Height = 184, FootRow = 116;

    /// <summary>冰脊最多伸到画布留出的边界以内，碎片还可向外飞落。</summary>
    private const float MaxSize = 5.5f;

    /// <summary>冰根暗缘、冰芯、暗折面、透光面与反光。</summary>
    private const string Edge = "#152c44", Deep = "#295478", Body = "#468cae", Face = "#92d3e4", Light = "#e2faff";

    /// <summary>根部沿两翼铺展，各道冰脊的脚、尖端外倾与高度分别变化。</summary>
    private static readonly (float X, float Y, float Lean, float Rise, float Breadth)[] Ribs =
    [
        (-.98f, -.48f, -.31f, .64f, .47f),
        (-.67f, -.51f, -.15f, 1f, .66f),
        (-.37f, -.43f, -.21f, .58f, .36f),
        (.36f, .35f, .14f, .53f, .40f),
        (.63f, .43f, .15f, .85f, .57f),
        (.94f, .24f, .36f, .65f, .46f)
    ];

    /// <summary>贴地冰根、身后冰脊与脚前冰脊使用独立画层。</summary>
    private readonly PixelWorldCanvas ground = new(root, "冰封 · 巨相霜根", RenderSortingLayerNames.Objects_4,
        -108, Width, Height, Density);
    private readonly PixelWorldCanvas back = new(root, "冰封 · 巨相后棱", RenderSortingLayerNames.Objects_4,
        -62, Width, Height, Density);
    private readonly PixelWorldCanvas front = new(root, "冰封 · 巨相前棱", RenderSortingLayerNames.EffectsTop_5,
        1, Width, Height, Density);

    /// <summary>足下暗霜先合拢，只有确认的冻结能举起冰脊，最后从各条脊的位置碎落。</summary>
    /// <param name="foot">被冻结人物的实际脚点。</param>
    /// <param name="origin">本阵位起手时的施术脚点。</param>
    /// <param name="bodyOffset">原版角色的跳跃和抖动显示偏移。</param>
    /// <param name="side">近翼横向朝向。</param>
    /// <param name="charge">蓄势的进度。</param>
    /// <param name="age">实际冻结经过的秒数，负值表示冻结尚未生效。</param>
    /// <param name="ending">收尾进度，负值表示未收尾。</param>
    internal void Draw(Vector3 foot, Vector2 origin, Vector2 bodyOffset, float side, float charge, float age, float ending,
        float? size = null)
    {
        Vector2 centre = (Vector2)foot + Vector2.up * ((FootRow - Height * .5f) / Density);
        ground.Place(centre, false);
        Vector2 bodyCentre = centre + bodyOffset + Vector2.up * foot.z;
        back.Place(bodyCentre, false);
        front.Place(bodyCentre, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        float target = size ?? Min(appearance.Target, MaxSize);
        float growth = size ?? Min(appearance.At(Max(0f, age), appearance.Seconds), MaxSize);
        float spread = age < 0f ? target * Lerp(.43f, .60f, charge) : Lerp(target * .60f, target, growth / target);
        float fade = 1f - SmoothStep(0f, 1f, Max(0f, ending));
        DrawApproach(origin - (Vector2)foot, charge, age, fade);
        for (int index = 0; index < Ribs.Length; index++)
        {
            var rib = Ribs[index];
            float phase = index * .039f;
            float lift = 1.12f * growth * rib.Rise * SmoothStep(0f, 1f, InverseLerp(phase - .02f, phase + .19f, age));
            float outer = InverseLerp(.66f, .94f, Abs(rib.X));
            float rootSpread = Lerp(.73f, .84f, outer);
            Vector2 basePoint = Point(rib.X * spread * rootSpread, rib.Y * spread * .53f, side);
            Vector2 heel = Point(rib.X * spread * .37f, rib.Y * spread * .39f, side);
            Vector2 wingtip = Point((rib.X + rib.Lean * .7f) * spread * Lerp(.90f, 1f, outer), rib.Y * spread * .86f, side);
            float width = Density * rib.Breadth * spread * .28f;
            Vector2 joint = Vector2.Lerp(heel, wingtip, .48f) + new Vector2(0f, width * .66f);
            float clarity = fade * Lerp(.72f, 1f, charge);
            ground.Poly(Edge, clarity, heel, basePoint - new Vector2(0f, width), wingtip, joint);
            ground.Poly(Deep, clarity, heel, basePoint, wingtip, joint);
            ground.Poly(Body, clarity * .88f, basePoint, wingtip, joint);
            ground.Bar(heel, Vector2.Lerp(heel, wingtip, .82f), 1.1f, Face, clarity);
            if (lift <= .04f) continue;

            PixelWorldCanvas layer = rib.Y < 0f ? back : front;
            Vector2 tip = basePoint + new Vector2(side * rib.Lean * growth * Density, -lift * Density);
            if (ending < 0f)
                DrawRib(layer, basePoint, tip, width, 1f - InverseLerp(phase + .09f, phase + .35f, age));
            else
                DrawChips(layer, basePoint, tip, width, ending, index, side * Sign(rib.X));
        }

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>几片厚霜沿实际施术脚点往目标脚下推进，再为立起的冰脊让出亮面。</summary>
    /// <param name="delta">从目标脚点指回本阵位起手脚点的位移。</param>
    /// <param name="charge">蓄势的进度。</param>
    /// <param name="age">实际冻结经过的秒数，尚未冻住时为负。</param>
    /// <param name="fade">当前收势剩余的可见程度。</param>
    private void DrawApproach(Vector2 delta, float charge, float age, float fade)
    {
        Vector2 foot = new(Width * .5f, FootRow);
        Vector2 source = foot + new Vector2(delta.x, -delta.y) * Density;
        Vector2 along = (foot - source).normalized;
        Vector2 across = new(-along.y, along.x);
        float strength = fade * (1f - InverseLerp(.03f, .32f, age));
        float reach = Lerp(.23f, 1f, charge);
        for (int index = 0; index < 4; index++)
        {
            float start = index * .25f;
            if (start >= reach) break;
            Vector2 root = Vector2.Lerp(source, foot, start);
            Vector2 tip = Vector2.Lerp(source, foot, Min(start + .23f, reach));
            float width = Lerp(3.4f, 6.5f, start) * (index % 2 == 0 ? 1f : -1f);
            Vector2 edge = Vector2.Lerp(root, tip, .56f) + across * width;
            Vector2 lower = Vector2.Lerp(root, tip, .24f) - across * (width * .48f);
            ground.Poly(Edge, strength, root, edge, tip, lower);
            ground.Poly(Body, strength, root, edge, tip);
            ground.Bar(edge, tip, 1.35f, Face, strength);
        }
    }

    /// <summary>长冰脊分成三块实色折面，裂口贴着原冰面的方向。</summary>
    /// <param name="layer">对应冰脊在人物前或后方的画层。</param>
    /// <param name="foot">冰脊与地面相接的像素位置。</param>
    /// <param name="tip">冰尖。</param>
    /// <param name="width">肩部宽度。</param>
    /// <param name="flash">新长出的尖端的反光。</param>
    private static void DrawRib(PixelWorldCanvas layer, Vector2 foot, Vector2 tip, float width, float flash)
    {
        Vector2 left = Vector2.Lerp(foot, tip, .39f) + Vector2.left * width;
        Vector2 right = Vector2.Lerp(foot, tip, .22f) + Vector2.right * width;
        Vector2 notch = Vector2.Lerp(foot, tip, .64f) + Vector2.right * width * .36f;
        Vector2 lip = Vector2.Lerp(foot, tip, .76f) + Vector2.right * width * .66f;
        Vector2 ridge = Vector2.Lerp(foot, tip, .29f) + Vector2.left * width * .18f;
        layer.Poly(Edge, .99f, foot, left + Vector2.left, tip, lip, notch, right);
        layer.Poly(Deep, .99f, foot, ridge, tip, lip, notch, right);
        layer.Poly(Body, .99f, foot, left, tip, ridge);
        layer.Poly(Face, .99f, left, Vector2.Lerp(left, tip, .48f), tip, ridge);
        layer.Bar(tip, Vector2.Lerp(tip, ridge, .72f), 1.05f, Light, .68f + .31f * flash);
        layer.Bar(Vector2.Lerp(left, ridge, .19f), notch, .8f, Edge, .87f);
    }

    /// <summary>三块有厚边的冰片离开各自的脊，翻面后按高度落回脚边。</summary>
    /// <param name="layer">这块冰的原画层。</param>
    /// <param name="foot">裂脊的真实像素脚点。</param>
    /// <param name="tip">冻结结束前的冰尖。</param>
    /// <param name="width">原冰面的宽度。</param>
    /// <param name="ending">碎裂经过的时间比例。</param>
    /// <param name="index">用来保持碎片大小和飞向稳定的脊编号。</param>
    /// <param name="side">碎屑离开原冰脊的方向。</param>
    private void DrawChips(PixelWorldCanvas layer, Vector2 foot, Vector2 tip, float width, float ending, int index, float side)
    {
        for (int chip = 0; chip < 3; chip++)
        {
            float roll = PixelMotion.Noise(seed, index * 3 + chip);
            float flight = InverseLerp(chip * .09f, Lerp(.66f, 1f, roll), ending);
            float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.53f, 1f, flight));
            float drop = flight * flight;
            Vector2 origin = Vector2.Lerp(foot, tip, .90f - chip * .28f);
            Vector2 point = Vector2.Lerp(origin, foot, drop) + new Vector2(side * (7f + 17f * roll) * flight, -flight * 5f);
            float size = width * Lerp(.48f, .90f, roll) * (1f - .36f * flight);
            Vector2 edge = new(Sin(flight * 5f + roll) * size, Cos(flight * 5f + roll) * size);
            Vector2 across = new(-edge.y * .62f, edge.x * .62f);
            layer.Poly(Edge, alpha, point - edge, point + across, point + edge, point - across);
            layer.Poly(chip == 0 ? Face : Body, alpha, point - edge, point + across * .83f, point + edge * .72f, point);
        }
    }

    /// <summary>以实际脚点为原点换算贴地坐标，横向按施术者所在侧翻转。</summary>
    /// <param name="x">横向距离。</param>
    /// <param name="y">朝屏幕下方的距离。</param>
    /// <param name="side">朝向。</param>
    private static Vector2 Point(float x, float y, float side) => new(Width * .5f + x * side * Density, FootRow + y * Density);

    /// <summary>随碎冰收尽归还三层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
