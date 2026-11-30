using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画一枚会翻面的叶梭，以及在受术者身前下方扣合的两块带叶树皮。</summary>
internal sealed class BarkShelterDrawing : IDisposable
{
    /// <summary>与原版人物对照使用的每格像素数、画布边长和中心点。</summary>
    private const int Density = 16, Size = 48;
    private readonly Vector2 Center;

    /// <summary>巨相留足根枝与高叶的可画空间。</summary>
    private const int GrandSize = 416;
    private readonly bool grand;

    /// <summary>树皮暗缘、树皮沟纹、暖木面、断层和断面内芯。</summary>
    private const string BarkEdge = "#39271E", BarkGroove = "#643E28", BarkFace = "#A6663D",
        BarkCut = "#DB9B5E", BarkCore = "#F4C489";

    /// <summary>深绿叶缘、叶背、受光叶面和短叶脉。</summary>
    private const string LeafEdge = "#203226", LeafBack = "#314B32", LeafFace = "#507244", LeafRib = "#91A85E";

    /// <summary>巨冠的嫩叶和迎光叶脊，帮助远景辨认叶面翻开。</summary>
    private const string BudFace = "#8EA850", BudSpine = "#D1D879";

    /// <summary>地块上的小片投影与人物前的实色材料分层绘制。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>建立随本次施放回收的两层原版画布。</summary>
    /// <param name="parent">当前世界的画布根。</param>
    /// <param name="grand">是否绘制向外生长的巨型叶冠。</param>
    internal BarkShelterDrawing(Transform parent, bool grand)
    {
        this.grand = grand;
        int size = grand ? GrandSize : Size;
        Center = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(parent, "荫护 · 投影", RenderSortingLayerNames.Objects_4, -108,
            size, size, Density);
        front = new PixelWorldCanvas(parent, "荫护 · 木叶", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
    }

    /// <summary>画掌前的一枚叶梭，离手先窄后翻开，空收时只让这枚梭落走。</summary>
    /// <param name="point">木梭当前真实地图位置和离地高度。</param>
    /// <param name="offset">插值得到的步跳、抖动显示偏移。</param>
    /// <param name="bearing">画面中的行进方向。</param>
    /// <param name="gather">掌前成形的进度。</param>
    /// <param name="travel">飞向受术者的进度。</param>
    /// <param name="miss">空收的进度，正常飞行时为零。</param>
    internal void DrawShuttle(Vector3 point, Vector2 offset, Vector2 bearing, float gather, float travel, float miss,
        Vector2? size = null)
    {
        float fall = SmoothStep(0f, 1f, miss);
        Vector2 slide = bearing * (.14f * fall);
        Place((Vector2)point + slide, (Vector2)point + slide + offset + Vector2.up * (point.z - .19f * fall));

        float alpha = Lerp(.78f, 1f, gather) * (1f - fall);
        float turn = Cos(travel * 4.65f + .35f);
        Vector2 direction = new(bearing.x, -bearing.y);
        Vector2 cross = new(-direction.y, direction.x);
        Vector2 axis = (direction + cross * (.32f * Sin(travel * 5.8f) + .55f * fall)).normalized;
        float length = Lerp(3.9f, 7.3f, gather) * Lerp(1f, .70f, fall);
        float width = Lerp(.8f, 2.35f, Abs(turn)) * Lerp(.72f, 1f, gather);
        ground.Bar(Center - axis * 2f, Center + axis * 2f, .65f, BarkEdge,
            alpha * Lerp(.25f, .09f, Clamp01(point.z)));
        float breadth = size?.x ?? 1f;
        float height = size?.y ?? 1f;
        DrawLeaf(Center, axis, length * breadth, width * height, alpha, turn >= 0f);
        if (grand || Max(breadth, height) > 1f)
        {
            float flare = gather * (1f - fall);
            DrawBark(Center - axis * (14f * flare * breadth), axis, 27f * flare * breadth, 3.6f * flare * height, 1f, alpha);
            for (int layer = 2; layer >= 0; layer--)
            {
                float spread = (layer + 1) * 5.2f * flare * height;
                Vector2 tail = Center - axis * ((layer + 1) * 8.6f * flare * breadth);
                DrawLeaf(tail + cross * spread, (axis - cross * .54f).normalized,
                    length * 2.3f * breadth, Max(2f, width * 1.45f) * height, alpha, true);
                DrawLeaf(tail - cross * spread, (axis + cross * .54f).normalized,
                    length * 2.3f * breadth, Max(2f, width * 1.45f) * height, alpha, false);
            }
        }
        Publish();
    }

    /// <summary>从真实前下触点起形，主体缩成两块挂住的材质，结束时以不同节拍拆开。</summary>
    /// <param name="foot">受术者真实脚点和离地高度。</param>
    /// <param name="landing">木梭实际抵达的身前位置和高度。</param>
    /// <param name="offset">原版人物的步跳和抖动显示偏移。</param>
    /// <param name="bodyHeight">受术者显示高度，用来限制遮挡。</param>
    /// <param name="side">叶梭抵达的左右一侧。</param>
    /// <param name="age">从真实生效算起的世界秒数，拆片时保留结束瞬间的形状。</param>
    /// <param name="split">真实状态结束后的拆片进度。</param>
    /// <param name="incoming">送梭实际方向，用来辨认叶冠的迎敌一面。</param>
    /// <param name="crown">当前叶冠的生长倍率。</param>
    internal void DrawShelter(Vector3 foot, Vector3 landing, Vector2 offset, float bodyHeight, float side,
        float age, float split, Vector2 incoming, float crown, Vector2? size = null)
    {
        Place(foot, (Vector2)foot + offset + Vector2.up * foot.z);
        float scale = bodyHeight * Density;
        Vector3 local = landing - foot;
        Vector2 touch = Center + new Vector2(local.x, -local.y - local.z) * Density;
        float pulse = 1f - SmoothStep(0f, 1f, InverseLerp(.09f, .31f, age));
        float firstFold = SmoothStep(0f, 1f, InverseLerp(0f, .12f, age));
        float secondFold = SmoothStep(0f, 1f, InverseLerp(.035f, .18f, age));
        float firstSplit = SmoothStep(0f, 1f, InverseLerp(.16f, 1f, split));
        float secondSplit = SmoothStep(0f, 1f, InverseLerp(0f, .86f, split));
        Vector2 shadow = Center + new Vector2(local.x, -local.y) * Density;
        ground.Bar(shadow - Vector2.right * scale * .25f, shadow + Vector2.right * scale * .25f,
            Max(.65f, scale * .045f), BarkEdge, .31f * (1f - split) * Lerp(1f, .30f, Clamp01(foot.z)));

        if (grand || size is { } dimensions && Max(dimensions.x, dimensions.y) > 1f)
            DrawCrown(touch, shadow, foot.z, incoming, size ?? Vector2.one * Min(crown, 12f), age, split);
        DrawPanel(touch, scale, -side, true, secondFold, pulse, secondSplit);
        DrawPanel(touch, scale, side, false, firstFold, pulse, firstSplit);
        Publish();
    }

    /// <summary>护片上方长出错开的木肋和成对巨叶。根影按地面画，叶脊另算离地高度。</summary>
    /// <param name="touch">受术者身前的实际触点。</param>
    /// <param name="shadow">触点向地面的垂直投影。</param>
    /// <param name="footHeight">受术者当前离地高度。</param>
    /// <param name="incoming">木梭的来向。</param>
    /// <param name="crown">当前叶冠倍率。</param>
    /// <param name="age">真正挂甲后经过的世界秒数。</param>
    /// <param name="split">解片进度。</param>
    private void DrawCrown(Vector2 touch, Vector2 shadow, float footHeight, Vector2 incoming,
        Vector2 crown, float age, float split)
    {
        Vector2 forward = new(incoming.x, -incoming.y);
        Vector2 across = new(-forward.y, forward.x);
        float extent = crown.x * Density;
        float summit = crown.y * Density;
        for (int rib = 4; rib >= 0; rib--)
        {
            float fan = (rib - 2) * .5f;
            float growth = SmoothStep(0f, 1f, InverseLerp(rib * .045f, .30f + rib * .045f, age));
            float shed = SmoothStep(0f, 1f, InverseLerp((4 - rib) * .045f, 1f, split));
            if (growth <= 0f || shed >= 1f) continue;

            float alpha = growth * (1f - shed);
            Vector2 reach = (forward * (.30f - .22f * Abs(fan)) + across * (fan * .58f)) * extent * growth;
            float lift = (.45f + .22f * (1f - Abs(fan))) * summit * growth * (1f - .85f * shed);
            Vector2 root = touch + reach * .13f;
            Vector2 joint = touch + reach * .58f + new Vector2(0f, -lift * .31f);
            Vector2 tip = touch + reach * (1f + shed * .24f) + new Vector2(0f, -lift);
            float thickness = Max(1f, extent * .037f * growth);

            if (footHeight < .25f)
            {
                Vector2 rootEnd = shadow + reach;
                ground.Bar(shadow, shadow + reach * .54f, thickness * .86f, BarkEdge, alpha * .72f);
                ground.Bar(shadow + reach * .54f, rootEnd + across * (extent * fan * .11f),
                    thickness * .43f, BarkGroove, alpha * .52f);
                ground.Bar(shadow + reach * .72f, rootEnd - forward * (extent * .12f),
                    thickness * .30f, BarkFace, alpha * .50f);
            }

            Vector2 lower = joint - root;
            Vector2 upper = tip - joint;
            DrawBark(root, lower.normalized, lower.magnitude, thickness, .5f, alpha);
            DrawBark(joint, upper.normalized, upper.magnitude, thickness * .76f, .32f, alpha);
            front.Bar(Vector2.Lerp(root, joint, .30f), joint, thickness * .25f, BarkCut, alpha);

            Vector2 spine = upper.normalized;
            Vector2 ribSide = new(-spine.y, spine.x);
            float leafLength = extent * .20f * growth;
            for (int level = 1; level <= 2; level++)
            {
                Vector2 fork = Vector2.Lerp(joint, tip, .30f * level);
                float length = leafLength * (1.25f - .19f * level);
                float width = length * .30f;
                Vector2 left = (spine * .48f + ribSide).normalized;
                Vector2 right = (spine * .59f - ribSide).normalized;
                DrawLeaf(fork + left * (length * .33f), left, length, width, alpha, true, true);
                DrawLeaf(fork + right * (length * .33f), right, length, width, alpha, false);
            }
            DrawLeaf(tip, spine, leafLength, leafLength * .34f, alpha, true, true);
        }
    }

    /// <summary>让两块不同的树皮各自翻开、咬合，从末次贴身的位置错时脱落。</summary>
    /// <param name="touch">实际触点投影后的像素位置。</param>
    /// <param name="scale">人物显示高度换算的像素长度。</param>
    /// <param name="side">这块木片张开的方向。</param>
    /// <param name="shortPanel">是否是晚一步扣上的短片。</param>
    /// <param name="fold">合拢进度。</param>
    /// <param name="pulse">初成形的短形变幅度。</param>
    /// <param name="split">本片真实退场进度。</param>
    private void DrawPanel(Vector2 touch, float scale, float side, bool shortPanel, float fold, float pulse, float split)
    {
        if ((shortPanel && fold <= 0f) || split >= 1f) return;
        float curl = Sin(fold * PI);
        Vector2 root = touch + new Vector2(side * (Lerp(.025f, .075f, fold) + curl * .18f + split * .25f),
            Lerp(.06f, .17f, fold) + split * split * .37f) * scale;
        Vector2 axis = new Vector2(side * Lerp(.91f, shortPanel ? .72f : .46f, fold),
            -Lerp(.25f, 1f, fold) + split * .56f).normalized;
        float length = Max(4f, scale * (shortPanel ? .36f : .49f)) *
            Lerp(.47f, .83f + .17f * pulse, fold) * Lerp(1f, .64f, split);
        float width = Max(1.55f, scale * (shortPanel ? .105f : .128f)) *
            Lerp(.60f, .86f + .14f * pulse, fold) * Lerp(1f, .70f, split);
        float alpha = 1f - InverseLerp(.48f, 1f, split);
        DrawBark(root, axis, length, width, pulse * (1f - split), alpha);

        Vector2 crown = root + axis * (length * .83f);
        Vector2 leafAxis = new Vector2(side * Lerp(.88f, .48f, fold), -.69f + split * .80f).normalized;
        DrawLeaf(crown, leafAxis, Max(3.2f, length * .73f), Max(.8f, width * .65f), alpha, !shortPanel);
    }

    /// <summary>用断层、实色木面与两段不连续的木纹画出树皮厚度。</summary>
    /// <param name="root">木片靠近脚边的一端。</param>
    /// <param name="axis">木片从底端到断面的方向。</param>
    /// <param name="length">木片长度，单位为像素。</param>
    /// <param name="width">木片半宽，单位为像素。</param>
    /// <param name="light">接合后短时间的断面亮度。</param>
    /// <param name="alpha">拆片后的可见程度。</param>
    private void DrawBark(Vector2 root, Vector2 axis, float length, float width, float light, float alpha)
    {
        Vector2 rim = new(-axis.y, axis.x);
        Vector2 At(float along, float across) => root + axis * (along * length) + rim * (across * width);

        front.Poly(BarkEdge, alpha, At(-.10f, -.52f), At(.22f, -1f), At(.69f, -.89f), At(.95f, -.62f),
            At(1.11f, .24f), At(.91f, .87f), At(.43f, 1f), At(.22f, .64f), At(.05f, .78f));
        front.Poly(BarkFace, alpha, At(.07f, -.43f), At(.26f, -.72f), At(.76f, -.66f),
            At(.93f, .10f), At(.79f, .67f), At(.43f, .68f), At(.24f, .35f), At(.10f, .48f));
        front.Poly(BarkCut, alpha, At(.72f, -.74f), At(.95f, -.52f), At(1.04f, .21f),
            At(.87f, .70f), At(.76f, .34f), At(.84f, -.13f));
        front.Bar(At(.30f, -.24f), At(.66f, -.37f), .58f, BarkGroove, alpha);
        if (length >= 5f)
            front.Bar(At(.43f, .43f), At(.62f, .35f), .49f, BarkGroove, alpha);
        if (light > 0f)
            front.Bar(At(.88f, -.27f), At(.95f, .18f), .62f, BarkCore, light * alpha);
    }

    /// <summary>画一枚有暗缘、斜折面和短叶脉的叶片，尾部露出一点木色。</summary>
    /// <param name="center">叶片中部的像素位置。</param>
    /// <param name="axis">从梗到叶尖的方向。</param>
    /// <param name="length">叶片总长。</param>
    /// <param name="width">翻转后仍可见的半宽。</param>
    /// <param name="alpha">当前可见程度。</param>
    /// <param name="lit">当前朝向的是否为受光的一面。</param>
    /// <param name="bud">是否绘制巨冠上迎光的嫩叶和较宽的叶脉。</param>
    private void DrawLeaf(Vector2 center, Vector2 axis, float length, float width, float alpha, bool lit, bool bud = false)
    {
        Vector2 rim = new Vector2(-axis.y, axis.x) * width;
        Vector2 root = center - axis * (length * .44f);
        Vector2 tip = center + axis * (length * .56f);
        Vector2 bend = center + axis * (length * .19f);
        front.Bar(root - axis * 1.4f, center - axis * .5f, .66f, BarkCut, alpha);
        front.Poly(LeafEdge, alpha, root, center - axis * .5f + rim, bend + rim * .74f,
            tip, bend - rim * .49f, center - rim * .88f);
        string face = bud ? BudFace : lit ? LeafFace : LeafBack;
        front.Poly(face, alpha, root + axis * .9f, center + rim * .68f,
            bend + rim * .46f, tip - axis * .65f, bend - rim * .11f);
        if (lit && width >= 1.25f)
            front.Bar(center - axis * .6f, bend, bud ? width * .16f : .45f, bud ? BudSpine : LeafRib, alpha);
    }

    /// <summary>把地面和人物前层贴到同样的原版像素间距，再清空上一帧。</summary>
    /// <param name="shadow">影子的真实地面位置。</param>
    /// <param name="body">前层在人物显示平面的位置。</param>
    private void Place(Vector2 shadow, Vector2 body)
    {
        ground.Place(new Vector2(Round(shadow.x * Density), Round(shadow.y * Density)) / Density, false);
        front.Place(new Vector2(Round(body.x * Density), Round(body.y * Density)) / Density, false);
        ground.Clear();
        front.Clear();
    }

    /// <summary>在游戏线程提交地面与人物前的当前像素。</summary>
    private void Publish()
    {
        ground.Publish();
        front.Publish();
    }

    /// <summary>随施放或换世界收回两层图片。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
