using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画两片青绿夹着的暖黄露芯，以及真实触脚后低低散开的水光。</summary>
internal sealed class NourishDewDrawing : IDisposable
{
    /// <summary>每格像素数、画布边长和像素中心。</summary>
    private const int Density = 16, Size = 32;
    /// <summary>巨穗在相同像素密度下的画布边长。</summary>
    private const int GrandSize = 768;
    private static readonly Vector2 Center = new(Size * .5f, Size * .5f);

    /// <summary>叶缘、叶背和迎光叶面。暖黄露芯单独保留实色。</summary>
    private const string Edge = "#23443B", LeafBack = "#347663", LeafFace = "#51A77D", LeafRib = "#98C98C",
        CoreEdge = "#867241", CoreBody = "#DDB46A", CoreLight = "#F9E5A2";

    /// <summary>水光的深色底、水色和短反光。</summary>
    private const string WetEdge = "#275D60", WetBody = "#529E9B", WetLight = "#ACDECA";

    /// <summary>脚底和人物身前分开绘制，种子只控制少量碎露。</summary>
    private readonly PixelWorldCanvas ground, front;
    private readonly int seed;

    /// <summary>建立由本次施放一起回收的两层画布。</summary>
    /// <param name="parent">当前世界的画布根。</param>
    /// <param name="seed">每次施放独立的碎露种子。</param>
    /// <param name="grand">是否为巨穗预留更宽的像素画布。</param>
    internal NourishDewDrawing(Transform parent, int seed, bool grand = false)
    {
        this.seed = seed;
        int canvas = grand ? GrandSize : Size;
        ground = new PixelWorldCanvas(parent, "谷露 · 脚边水光", RenderSortingLayerNames.Objects_4, -108,
            canvas, canvas, Density);
        front = new PixelWorldCanvas(parent, "谷露 · 凝露", RenderSortingLayerNames.EffectsTop_5, 1,
            canvas, canvas, Density);
    }

    internal void PlaceSize(Vector3 size)
    {
        ground.SetWorldScale(size.x, size.y);
        front.SetWorldScale(size.x, size.y);
    }

    /// <summary>用宽叶托起错落的露穗。接触时露芯沿穗梗落回脚点，地上留下短时叶槽。</summary>
    /// <param name="point">实际露芯的世界位置及高度。</param>
    /// <param name="offset">原版角色显示偏移。</param>
    /// <param name="direction">露芯的行进方向。</param>
    /// <param name="size">这一拍长成的大小。</param>
    /// <param name="travel">离手后的行进进度。</param>
    /// <param name="settle">结算后的余势进度。</param>
    /// <param name="fed">目标确实吃到谷露。</param>
    internal void DrawGrand(Vector3 point, Vector2 offset, Vector2 direction, float size, float travel,
        float settle, bool fed)
    {
        Vector2 foot = (Vector2)point + offset;
        Vector2 root = Vector2.one * (GrandSize * .5f);
        Vector2 heading = new(direction.x, -direction.y);
        Vector2 side = new(-heading.y, heading.x);
        float fold = SmoothStep(0f, 1f, settle);
        float alpha = 1f - InverseLerp(.30f, 1f, settle);
        float span = Lerp(23f, 288f, InverseLerp(1f, 12f, size));
        ground.Place(foot, false);
        front.Place(foot + Vector2.up * point.z, false);
        ground.Clear();
        front.Clear();

        for (int index = -3; index <= 3; index++)
        {
            float opening = InverseLerp(1f + Abs(index) * 2f, 5f + Abs(index) * 2f, size);
            if (opening <= 0f) continue;
            float distance = Abs(index) / 3f;
            float bend = SmoothStep(0f, 1f, InverseLerp(distance * .19f, 1f, settle));
            Vector2 reach = heading * (index * span * .30f * opening) +
                side * (span * (.10f + distance * distance * .42f) * (index % 2 == 0 ? 1f : -.72f));
            Vector2 bed = root + reach;
            if (fed)
            {
                float draining = InverseLerp(Abs(index) * .06f, 1f, settle);
                Vector2 tail = Vector2.Lerp(bed, root, draining);
                ground.Bar(root, tail, span * .052f * opening * (1f - draining), WetEdge, alpha);
                ground.Bar(Vector2.Lerp(root, tail, .28f), tail, span * .020f * opening, WetLight,
                    alpha * (1f - draining));
            }
            else
                ground.Bar(root, bed, Max(1f, span * .07f) * opening, WetEdge, .55f * alpha);
            float tower = span * (.48f + .24f * Sin(travel * PI)) * (1f - distance * .63f) * opening;
            Vector2 crest = bed + Vector2.down * (tower * (1f - bend));
            crest = Vector2.Lerp(crest, root, fed ? bend * .75f : fold);
            float length = (crest - root).magnitude;
            if (length < 1f) continue;
            Vector2 axis = (crest - root) / length;
            DrawLeaf(root, axis, length, Max(3f, span * .16f) * opening, alpha, index % 2 == 0);
            front.Bar(Vector2.Lerp(root, crest, .23f), Vector2.Lerp(root, crest, .84f),
                Max(1f, span / 26f), LeafRib, alpha * .77f);
            for (int grain = 1; grain <= 5; grain++)
            {
                float along = .30f + grain * .13f;
                Vector2 kernel = Vector2.Lerp(root, crest, along) + new Vector2(-axis.y, axis.x) *
                    ((grain % 2 == 0 ? 1f : -1f) * span * .045f * opening);
                DrawCore(kernel, axis, Lerp(.7f, 7.1f, opening), alpha);
            }
        }

        if (fed) DrawWaterMark(root, heading, span * .39f, settle);
        else DrawCore(root, heading, Lerp(1f, 6f, InverseLerp(1f, 12f, size)), alpha);
        ground.Publish();
        front.Publish();
    }

    /// <summary>聚拢两片叶，飞行时迎风翻面。空收时把叶与露芯一起收暗。</summary>
    /// <param name="point">凝露实际位置和离地高度。</param>
    /// <param name="offset">与原版人物贴合的显示偏移。</param>
    /// <param name="direction">从出手点指向实际脚位的来向。</param>
    /// <param name="gather">聚露进度。</param>
    /// <param name="travel">离手后的进度。</param>
    /// <param name="fade">没有营养增量时的收暗进度。</param>
    internal void DrawDew(Vector3 point, Vector2 offset, Vector2 direction, float gather, float travel, float fade)
    {
        Vector2 projected = (Vector2)point + offset + Vector2.up * point.z;
        front.Place(projected - Vector2.up * (.10f * fade), false);
        front.Clear();
        Vector2 heading = new(direction.x, -direction.y);
        Vector2 side = new(-heading.y, heading.x);
        float fold = Sin(travel * PI);
        float opening = Lerp(.37f, .66f, gather) + .25f * fold - .24f * fade;
        float scale = Lerp(.63f, 1f, gather) * Lerp(1f, .55f, fade);
        float alpha = Lerp(.78f, 1f, gather) * (1f - fade);
        Vector2 center = Center + Vector2.down * (.8f * Sin(gather * PI));
        DrawLeaf(center - heading, (-heading + side * opening).normalized, 5.7f * scale,
            (1.9f - .7f * fold) * scale, alpha, false);
        DrawLeaf(center + heading * .4f, (-heading - side * (opening + .28f)).normalized, 4.9f * scale,
            (1.3f + .65f * fold) * scale, alpha, true);
        DrawCore(center + heading * scale, heading, scale, alpha);
        front.Publish();
    }

    /// <summary>在确认有营养增量的触脚点压开叶片，水光和碎露错时退去。</summary>
    /// <param name="foot">结算帧中的真实脚位。</param>
    /// <param name="offset">结算帧中的步跳和抖动显示偏移。</param>
    /// <param name="direction">凝露抵达时的来向。</param>
    /// <param name="age">自确认增量开始的世界秒数。</param>
    /// <param name="progress">整段余势的进度。</param>
    /// <param name="restoredStamina">是否已经实际恢复体力。</param>
    internal void DrawContact(Vector3 foot, Vector2 offset, Vector2 direction, float age, float progress,
        bool restoredStamina)
    {
        Vector2 projected = (Vector2)foot + offset + Vector2.up * foot.z;
        ground.Place(projected, false);
        front.Place(projected, false);
        ground.Clear();
        front.Clear();
        Vector2 edge = new(direction.x, -direction.y * .42f);
        Vector2 touch = Center + new Vector2(0f, 1.6f);
        float spread = PixelMotion.EaseOut(progress);
        float leafAlpha = 1f - InverseLerp(.30f, .79f, progress);
        float drift = 1.3f + 3.8f * spread;
        DrawWaterMark(touch + edge * drift, Vector2.right, 3.8f, progress);
        DrawWaterMark(touch + new Vector2(-5.1f - 3.4f * spread, 2.7f), new Vector2(1f, -.22f), 2.9f,
            (progress - .12f) / .81f);
        DrawWaterMark(touch + new Vector2(5.7f + 3.2f * spread, 3.7f), new Vector2(1f, .15f), 3.2f,
            (progress - .19f) / .81f);

        if (leafAlpha > 0f)
        {
            float spreadFromCore = 1.1f + 4.1f * spread;
            float lean = Sign(direction.x + .001f);
            DrawLeaf(touch + Vector2.left * spreadFromCore, new(-.97f, -.23f * lean), 5f - 1.9f * spread,
                1.55f - .7f * spread, leafAlpha, false);
            DrawLeaf(touch + Vector2.right * (spreadFromCore - .45f), new(.98f, .19f * lean),
                4.4f - 1.8f * spread, 1.35f - .6f * spread, leafAlpha, true);
        }

        float core = 1f - InverseLerp(.06f, .34f, progress);
        if (core > 0f) DrawCore(touch, Vector2.right, Lerp(.62f, 1f, core), core);
        DrawBeads(touch, age);
        if (restoredStamina)
        {
            float rise = InverseLerp(.12f, .78f, progress);
            float alpha = InverseLerp(0f, .15f, rise) * (1f - rise);
            Vector2 ridge = touch + Vector2.down * (4f + 6f * rise);
            front.Bar(ridge + new Vector2(-4f, 2f), ridge, 1f, LeafRib, alpha);
            front.Bar(ridge, ridge + new Vector2(4f, 2f), 1f, CoreLight, alpha);
        }
        ground.Publish();
        front.Publish();
    }

    /// <summary>用暗边和实色迎光面画一枚略弯的小叶。</summary>
    /// <param name="root">叶根的像素位置。</param>
    /// <param name="axis">叶根朝叶尖的方向。</param>
    /// <param name="length">叶片长度。</param>
    /// <param name="width">叶片半宽。</param>
    /// <param name="alpha">叶面的可见程度。</param>
    /// <param name="lit">这一拍是否露出迎光面。</param>
    private void DrawLeaf(Vector2 root, Vector2 axis, float length, float width, float alpha, bool lit)
    {
        Vector2 rim = new(-axis.y, axis.x);
        Vector2 At(float along, float across) => root + axis * (along * length) + rim * (across * width);
        front.Poly(Edge, alpha, At(0f, 0f), At(.30f, -.90f), At(.63f, -1f), At(1f, -.19f),
            At(.69f, .76f), At(.31f, 1f));
        front.Poly(lit ? LeafFace : LeafBack, alpha, At(.12f, 0f), At(.42f, -.55f), At(.82f, -.32f),
            At(.62f, .42f), At(.32f, .55f));
        if (lit) front.Bar(At(.26f, .06f), At(.71f, -.11f), .48f, LeafRib, alpha);
    }

    /// <summary>露芯保留暖黄实心，只在中间放一小块浅黄亮面。</summary>
    /// <param name="center">露芯的像素中心。</param>
    /// <param name="axis">露芯的长向。</param>
    /// <param name="scale">露芯的显示大小。</param>
    /// <param name="alpha">露芯的可见程度。</param>
    private void DrawCore(Vector2 center, Vector2 axis, float scale, float alpha)
    {
        Vector2 side = new Vector2(-axis.y, axis.x) * scale;
        axis *= scale;
        front.Poly(CoreEdge, alpha, center - axis * 2.6f, center - axis - side * 1.6f,
            center + axis * 1.4f - side * 1.45f, center + axis * 2.3f, center + axis + side * 1.5f,
            center - axis * 1.4f + side * 1.15f);
        front.Disc(center, 1.65f * scale, 1.2f * scale, CoreBody, alpha);
        front.Box(center.x - .65f, center.y - .85f, Lerp(1f, 2f, scale), 1f, CoreLight, alpha);
    }

    /// <summary>铺一片断续短水光，暗边包住反光，后半拍逐渐变细。</summary>
    /// <param name="center">该片水光的像素位置。</param>
    /// <param name="axis">水光沿地块延伸的方向。</param>
    /// <param name="length">水光的初始半长。</param>
    /// <param name="progress">该片水光独立的退场进度。</param>
    private void DrawWaterMark(Vector2 center, Vector2 axis, float length, float progress)
    {
        if (progress < 0f || progress >= 1f) return;
        float alpha = 1f - InverseLerp(.23f, 1f, progress);
        Vector2 edge = axis * (length * Lerp(.70f, 1f, PixelMotion.EaseOut(progress)));
        ground.Bar(center - edge, center + edge, Lerp(1.18f, .52f, progress), WetEdge, alpha);
        ground.Bar(center - edge * .76f, center + edge * .64f, .62f, WetBody, alpha);
        ground.Bar(center - edge * .46f, center + edge * .28f, .51f, WetLight, alpha * (1f - progress));
    }

    /// <summary>几粒分开起落的小露点沿脚边短短跳开。</summary>
    /// <param name="touch">实际触脚位置的像素坐标。</param>
    /// <param name="age">从触脚经过的世界秒数。</param>
    private void DrawBeads(Vector2 touch, float age)
    {
        for (int index = 0; index < 4; index++)
        {
            float delay = index * .013f;
            float lifetime = .13f + .048f * PixelMotion.Noise(seed, index * 2);
            float step = (age - delay) / lifetime;
            if (step < 0f || step >= 1f) continue;
            float across = index % 2 == 0 ? -1f : 1f;
            float range = 4.1f + 4.1f * PixelMotion.Noise(seed, index * 2 + 1);
            Vector2 bead = touch + new Vector2(across * (1.1f + range * step),
                2f * step - (1.9f + .55f * index) * 4f * step * (1f - step));
            float alpha = 1f - InverseLerp(.55f, 1f, step);
            front.Box(bead.x - .5f, bead.y, 2f, 1f, WetEdge, alpha);
            front.Box(bead.x, bead.y - .5f, 1f, 1f, WetLight, alpha);
        }
    }

    /// <summary>结束时释放两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
