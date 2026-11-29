using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相折锋。短签外侧立起叠合金页，地上留一道朝实际行进方向折拢的折痕。</summary>
internal sealed class DampenRayGrandDrawing(Transform parent) : IDisposable
{
    /// <summary>固定像素密度和画幅，供地面与竖起的折片共同使用。</summary>
    private const int Density = 10, Size = 336;

    /// <summary>保住画幅边缘内完整折页可承受的最大外形倍率。</summary>
    internal const float MaxSize = 12f;

    /// <summary>金页的剪影、背面、正面、折脊和新断口。</summary>
    private const string Rim = "#382011", Back = "#b15c25", Face = "#f3a832",
        Spine = "#ffc963", Break = "#fff1b7";

    /// <summary>施术者在画幅上的原点。</summary>
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>浅色折痕贴地，折页本体独立绘制在人物上层。</summary>
    private readonly PixelWorldCanvas ground = new(parent, "折锋巨相 · 地折",
            RenderSortingLayerNames.Objects_4, -104, Size, Size, Density),
        volume = new(parent, "折锋巨相 · 金页", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);

    /// <summary>从施术者身前亮出合页方向，最后合成短棱。</summary>
    /// <param name="launch">当前实际出光点。</param><param name="aim">当前点选人物的脚点。</param>
    /// <param name="heading">光签方向。</param><param name="size">当前外形大小。</param>
    /// <param name="progress">蓄势进度。</param>
    internal void Prepare(Vector3 launch, Vector2 aim, Vector2 heading, float size, float progress)
    {
        Open(launch);
        Vector3 lead = launch + (Vector3)heading * .42f;
        float lift = SmoothStep(0f, 1f, progress);
        GroundFolds(launch, Vector2.Lerp(launch, aim, lift), heading, size, .46f * lift);
        FoldPages(launch, launch - (Vector3)heading * .32f, lead, heading, size, .3f + lift * .32f,
            .84f * lift);
        Publish();
    }

    /// <summary>高页向实签前端折叠，在已经经过的位置画出短而连续的地纹折角。</summary>
    /// <param name="launch">离手点。</param><param name="tail">光签尾端。</param><param name="tip">实际签尖。</param>
    /// <param name="heading">光签方向。</param><param name="size">当前外形大小。</param>
    /// <param name="progress">飞行进度。</param>
    internal void Fly(Vector3 launch, Vector3 tail, Vector3 tip, Vector2 heading, float size, float progress)
    {
        Open(launch);
        GroundFolds(launch, tip, heading, size, .8f);
        FoldPages(launch, tail, tip, heading, size, .65f + .35f * Sin(progress * PI), 1f);
        Publish();
    }

    /// <summary>在真实截停处碎开、下降，成功才在触点立起断页，受阻的外壳向来路倒折。</summary>
    /// <param name="launch">离手点。</param><param name="stop">实际截停处。</param><param name="heading">来向。</param>
    /// <param name="size">当前外形大小。</param><param name="age">收光进度。</param>
    /// <param name="hit">是否确认施加衰弱。</param><param name="blocked">是否被实体挡住。</param>
    internal void Settle(Vector3 launch, Vector3 stop, Vector2 heading, float size, float age, bool hit, bool blocked)
    {
        Open(launch);
        float remain = 1f - SmoothStep(.18f, 1f, age);
        GroundFolds(launch, stop, heading, size, .84f * remain);
        if (hit)
        {
            DrawReturnCurl(launch, stop, heading, size, age, remain, -1);
            DrawReturnCurl(launch, stop, heading, size, age, remain, 1);
            Vector2 cut = Point(stop, launch);
            Vector2 offset = Screen(heading) * (Density * .32f * remain);
            volume.Bar(cut - offset, cut + offset, Density * .22f * remain, Break,
                1f - SmoothStep(0f, .30f, age));
        }
        else
        {
            Vector3 retreat = stop - (Vector3)heading * (age * (blocked ? 1.6f : .65f));
            FoldPages(launch, retreat - (Vector3)heading * .18f, retreat, heading,
                size * remain * .68f, .45f, remain);
        }
        Publish();
    }

    /// <summary>从确认的断口飞出两条反向卷折的金刃，断口前沿固定，折尾先升后压回地面。</summary>
    /// <param name="origin">画幅原点。</param><param name="stop">实际生效点。</param>
    /// <param name="heading">来向。</param><param name="size">巨相大小。</param>
    /// <param name="age">收势进度。</param><param name="remain">当前可见度。</param>
    /// <param name="side">向来路左侧或右侧折开。</param>
    private void DrawReturnCurl(Vector3 origin, Vector3 stop, Vector2 heading, float size, float age, float remain, int side)
    {
        float opening = SmoothStep(0f, 1f, InverseLerp(0f, .37f, age));
        float shelf = 1f - SmoothStep(0f, 1f, InverseLerp(.32f, 1f, age));
        float span = size * Lerp(.72f, 1.18f, opening) * Lerp(.42f, 1f, remain);
        Vector3 back = -(Vector3)heading * span;
        Vector3 cross = (Vector3)Side(heading) * side * span;
        Vector3 lift = Vector3.forward * span * shelf;
        Vector3 start = stop + cross * (.035f + opening * .06f);
        Vector3 crest = start + back * .25f + cross * .28f + lift * .42f;
        Vector3 turn = start + back * .69f + cross * (.26f + .08f * opening) + lift * .49f;
        Vector3 tip = start + back * .88f + cross * .06f + lift * .23f;
        Ribbon(start, crest, turn, tip, origin, span * Density * .139f * remain, remain);
    }

    /// <summary>地形上留分开的厚金折痕，最前一段只到当拍位置，随弧面一同收暗。</summary>
    /// <param name="origin">画幅原点。</param><param name="end">本拍最远接地点。</param>
    /// <param name="heading">来向。</param><param name="size">巨相大小。</param><param name="alpha">地纹亮度。</param>
    private void GroundFolds(Vector3 origin, Vector2 end, Vector2 heading, float size, float alpha)
    {
        Vector2 start = origin;
        Vector2 cross = Side(heading) * (size * .30f);
        Vector2 basePoint = start - heading * (size * .36f);
        for (int index = 1; index <= 3; index++)
        {
            float fraction = index / 3f;
            Vector2 point = Vector2.Lerp(start, end, fraction);
            Vector2 root = Vector2.Lerp(basePoint, point, .1f + .34f * fraction);
            Vector2 wing = cross * (.4f + .53f * fraction);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 elbow = root + wing * side;
                Vector2 outside = elbow - heading * (size * .09f);
                ground.Poly(Rim, alpha, Point(outside, origin), Point(elbow, origin),
                    Point(point, origin), Point(root, origin));
                ground.Poly(Back, alpha, Point(outside, origin), Point(elbow, origin), Point(point, origin));
                ground.Bar(Point(elbow, origin), Point(point, origin), size * Density * .031f, Face, alpha);
            }
        }
    }

    /// <summary>三道厚折刃从短签外侧向后高扬，弧脊错开，实签仍然停在三刃聚合的前方。</summary>
    /// <param name="origin">画幅原点。</param><param name="tail">实签后端。</param><param name="tip">实签前端。</param>
    /// <param name="heading">来向。</param><param name="size">当前外形大小。</param>
    /// <param name="lift">本拍立刃幅度。</param><param name="alpha">本拍可见度。</param>
    private void FoldPages(Vector3 origin, Vector3 tail, Vector3 tip, Vector2 heading, float size, float lift, float alpha)
    {
        Vector3 back = -(Vector3)heading * size;
        Vector3 cross = (Vector3)Side(heading) * size;
        Vector3 rise = Vector3.forward * (lift * size);
        for (int index = -1; index <= 1; index++)
        {
            float side = index;
            float edge = Abs(index);
            Vector3 bite = tip - (tip - tail) * (.25f * edge);
            Vector3 fold = bite + back * (.23f + .09f * edge) + cross * (.24f * side) + rise * (.38f + .11f * index);
            Vector3 arc = bite + back * (.58f + .13f * edge) + cross * (.49f * side) + rise * (.62f - .095f * edge);
            Vector3 heel = bite + back * (.92f + .12f * edge) + cross * (.33f * side) + rise * (.25f - .09f * index);
            Ribbon(bite, fold, arc, heel, origin, size * Density * (.12f - .014f * edge), alpha);
        }
    }

    /// <summary>以三段变宽再收尖的实色切面围住折脊，每节留下暗背和窄金刃。</summary>
    /// <param name="start">靠近实签的一端。</param><param name="fold">第一道折角。</param>
    /// <param name="arc">弧脊的第二折。</param><param name="tip">远端尖点。</param>
    /// <param name="origin">画幅原点。</param><param name="width">最宽断面的半宽像素数。</param>
    /// <param name="alpha">可见度。</param>
    private void Ribbon(Vector3 start, Vector3 fold, Vector3 arc, Vector3 tip, Vector2 origin, float width, float alpha)
    {
        Vector2 first = Point(start, origin), elbow = Point(fold, origin), crest = Point(arc, origin), last = Point(tip, origin);
        Vector2 waist = Side((crest - first).normalized) * width;
        Vector2 ridge = Side((last - elbow).normalized) * (width * .77f);
        Vector2 nearEdge = elbow + waist, farEdge = crest + ridge;
        Vector2 nearBack = elbow - waist * .83f, farBack = crest - ridge * .69f;
        volume.Poly(Rim, alpha, first, nearEdge, nearBack);
        volume.Poly(Rim, alpha, nearEdge, farEdge, farBack, nearBack);
        volume.Poly(Rim, alpha, farEdge, last, farBack);
        volume.Poly(Back, alpha, first, elbow, nearBack);
        volume.Poly(Back, alpha, elbow, crest, farBack, nearBack);
        volume.Poly(Back, alpha, crest, last, farBack);
        volume.Poly(Face, alpha, first, Vector2.Lerp(elbow, nearEdge, .91f), elbow);
        volume.Poly(Face, alpha, elbow, Vector2.Lerp(elbow, nearEdge, .91f),
            Vector2.Lerp(crest, farEdge, .89f), crest);
        volume.Poly(Face, alpha, crest, Vector2.Lerp(crest, farEdge, .89f), last);
        volume.Bar(elbow, crest, Max(1f, width * .12f), Spine, alpha);
    }

    /// <summary>将地面朝向换为画布方向。</summary>
    /// <param name="heading">来向。</param>
    private static Vector2 Screen(Vector2 heading) => new(heading.x, -heading.y);

    /// <summary>取得地面横向。</summary>
    /// <param name="heading">来向。</param>
    private static Vector2 Side(Vector2 heading) => new(-heading.y, heading.x);

    /// <summary>用原版俯视投影把地面坐标和真正离地高度放进同一个画幅。</summary>
    /// <param name="position">带高度的世界坐标。</param><param name="origin">画幅原点。</param>
    private static Vector2 Point(Vector3 position, Vector2 origin) =>
        Centre + new Vector2(position.x - origin.x, origin.y - position.y - position.z) * Density;

    /// <summary>在本次出光点下方对齐两层并开始新一帧。</summary>
    /// <param name="origin">本次出光点。</param>
    private void Open(Vector2 origin)
    {
        ground.Place(origin, false);
        volume.Place(origin, false);
        ground.Clear();
        volume.Clear();
    }

    /// <summary>交付本帧的地纹及立体金页。</summary>
    private void Publish()
    {
        ground.Publish();
        volume.Publish();
    }

    /// <summary>施放退出后归还两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        volume.Dispose();
    }
}
