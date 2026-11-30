using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VineSnapCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用贴地的根脚和影子定位一根会弯、会伸、会缩回土里的带叶藤蔓。</summary>
internal sealed class VineSnapDrawing : IDisposable
{
    /// <summary>按原版人物附近的像素粒度绘制，画布容纳任意朝向和挑起的高度。</summary>
    private const int Density = 8, CanvasSide = 80, GrandCanvasSide = 176, Segments = 16;

    /// <summary>土边与木质暗部撑起轮廓，青绿和嫩叶色只放在受光的一面。</summary>
    private const string Soil = "#372f26", Straw = "#bc9b65", Bark = "#725438",
        Outline = "#212d20", Dark = "#456232", Stem = "#779645", Leaf = "#a0ba58", Bud = "#d1d683";

    /// <summary>画布的屏幕像素中心与地图中心，及锁定后不动的根脚和两条方向轴。</summary>
    private readonly Vector2 canvasMiddle;
    private Vector2 centre, origin, root, forward, side;

    /// <summary>这次条带的前伸距离和半宽，与实际结算一致。</summary>
    private float reachLimit, halfWidth;

    /// <summary>收卷时段与逐步长成的外观。</summary>
    private float recoilDelay, finishDelay;
    private SpellAppearance appearance;
    private float heightScale = 1f;

    /// <summary>贴地的条带、根和影子在人物脚下，抬起的藤身才画到人物前面。</summary>
    private readonly PixelWorldCanvas ground, above;

    /// <summary>植株每一节的像素位置、实际允许的地块和已确认的扣血碎叶。</summary>
    private readonly Vector2[] stalk = new Vector2[Segments + 1];
    private readonly Func<Vector2, bool> allowed;
    private readonly List<(Vector2 Point, float Height, float Age)> hits = new();

    /// <summary>创建与地面方向对齐的两层像素画布。</summary>
    /// <param name="parent">本次施放的画层根节点。</param>
    /// <param name="origin">施术者起手时的地图位置。</param>
    /// <param name="forward">条带的长轴。</param>
    /// <param name="side">条带的横轴。</param>
    /// <param name="reachLimit">条带末端离施术者的距离。</param>
    /// <param name="halfWidth">条带的半宽。</param>
    /// <param name="recoilDelay">甩直后开始收卷的秒数。</param>
    /// <param name="finishDelay">甩直后收尽的秒数。</param>
    /// <param name="appearance">巨藤的目标倍率及长成所需的秒数。</param>
    /// <param name="allowed">地块是否属于本次实际作用区。</param>
    internal VineSnapDrawing(Transform parent, Vector2 origin, Vector2 forward, Vector2 side,
        float reachLimit, float halfWidth, float recoilDelay, float finishDelay,
        SpellAppearance appearance, Func<Vector2, bool> allowed)
    {
        this.recoilDelay = recoilDelay;
        this.finishDelay = finishDelay;
        this.appearance = appearance;
        this.allowed = allowed;
        int size = appearance.Target > 1f ? GrandCanvasSide : CanvasSide;
        canvasMiddle = Vector2.one * (.5f * size);
        ground = new PixelWorldCanvas(parent, "伏藤 · 地带与根脚", RenderSortingLayerNames.Objects_4, -108,
            size, size, Density);
        above = new PixelWorldCanvas(parent, "伏藤 · 枝叶", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
        Place(origin, forward, side, reachLimit, halfWidth);
    }

    private void Place(Vector3 point, Vector2 heading, Vector2 across, float reach, float width)
    {
        origin = point;
        forward = heading;
        side = across;
        reachLimit = reach;
        halfWidth = width;
        root = origin + forward * RootAt;
        centre = origin + forward * ((RootAt + reachLimit) * .5f);
        Vector2 projection = centre + Vector2.up * point.z;
        ground.Place(projection, false);
        above.Place(projection, false);
    }

    internal void Fit(Vector3 point, Vector2 heading, Vector2 across, float reach, float width,
        float height, float recoil, float finish)
    {
        Place(point, heading, across, reach, width);
        heightScale = height;
        recoilDelay = recoil;
        finishDelay = finish;
        appearance = new SpellAppearance(Mathf.Max(width / VineSnapCast.HalfWidth, height), 0f);
    }

    /// <summary>仅在实际扣血处留下短促的飞叶。</summary>
    /// <param name="point">实际接触的地面位置。</param>
    /// <param name="height">实际接触的离地高度。</param>
    /// <param name="age">扣血结果回来时，已过了多少世界秒。</param>
    internal void NoteHit(Vector2 point, float height, float age) => hits.Add((point, height, age));

    /// <summary>先铺地面，再画当拍的藤身与实际受击的碎叶，最后提交两层。</summary>
    /// <param name="warning">预警已经走过的比例。</param>
    /// <param name="lift">从起根到甩直的比例。</param>
    /// <param name="age">实际甩直后过去的世界秒数，负值表示尚未甩直。</param>
    /// <param name="raisedFor">从抬梢开始过去的世界秒数。</param>
    internal void Draw(float warning, float lift, float age, float raisedFor)
    {
        ground.Clear();
        above.Clear();
        float mark = age < 0f ? Lerp(.68f, 1f, warning) : 1f - InverseLerp(0f, .085f, age);
        if (mark > 0f) PaintBand(mark);

        float bunched = InverseLerp(.38f, 1f, warning);
        float recoil = SmoothStep(0f, 1f, InverseLerp(recoilDelay, finishDelay, age));
        float bend = Lerp(-.48f, .53f, lift * lift) * (1f - recoil) -
            .65f * Sin(recoil * PI);
        float tipTurn = -.52f * Sin(lift * PI) - .55f * Sin(recoil * PI);
        float reach = Lerp(Lerp(.36f, .74f, bunched), reachLimit - RootAt, Pow(lift, 1.55f));
        float arch = (Lerp(.06f, .83f, lift) + .77f * Sin(lift * PI)) * (1f - recoil);
        float tipHeight = (StrikeTipHeight + .66f * Sin(lift * PI) + .47f * Sin(recoil * PI)) * (1f - recoil);
        float visible = bunched * (1f - InverseLerp(.68f, 1f, recoil));
        if (visible > 0f)
        {
            float size = appearance.Target > 1f ? appearance.At(raisedFor, appearance.Seconds) : 1f;
            // 把枝翼的最大展幅限制在巨相画布内，保留像素尺寸与边缘余量。
            float crown = Clamp01(1f - 1f / size) * lift * (1f - recoil);
            PaintVine(Lerp(reach, .22f, recoil), bend, tipTurn, arch * heightScale + 4.6f * crown,
                tipHeight * heightScale, visible, crown);
        }

        foreach (var hit in hits)
        {
            bool grand = appearance.Target > 1f;
            float flight = (age - hit.Age) / (grand ? .29f : .14f);
            if (flight < 0f || flight >= 1f) continue;
            Vector2 mote = Project(hit.Point + (forward * .47f + side * .23f) * flight,
                hit.Height + .30f * Sin(flight * PI));
            Vector2 fleck = Project(hit.Point + (forward * .24f - side * .35f) * flight,
                hit.Height + .25f * Sin(flight * PI));
            above.Box(mote.x - 1f, mote.y - .5f, 2f, 1f, Bud, 1f - flight);
            above.Box(fleck.x - .5f, fleck.y - .5f, 1f, 1f, Leaf, 1f - flight);
            if (grand) PaintHitLeaves(hit.Point, hit.Height, flight);
        }

        ClipGround();
        ground.Publish();
        above.Publish();
    }

    /// <summary>只在已确认的伤处抛出醒目的叶片，随后沉回贴地的位置。</summary>
    /// <param name="point">实际受伤的地面位置。</param>
    /// <param name="height">实际接触的离地高度。</param>
    /// <param name="flight">碎叶飞散已经走过的比例。</param>
    private void PaintHitLeaves(Vector2 point, float height, float flight)
    {
        for (int leaf = -2; leaf <= 2; leaf++)
        {
            Vector2 drift = (forward * (.46f + .14f * Abs(leaf)) + side * (.37f * leaf)) * flight;
            Vector2 middle = Project(point + drift, height + Sin(flight * PI) * (.91f - .16f * Abs(leaf)));
            Vector2 diagonal = new(2.2f + leaf * .35f, 2f - leaf * .3f);
            Vector2 cross = new(-diagonal.y, diagonal.x);
            above.Poly(leaf % 2 == 0 ? Bud : Leaf, 1f - flight,
                middle - diagonal, middle + cross * .43f, middle + diagonal, middle - cross * .43f);
        }
    }

    /// <summary>在实际长宽内画一块浅土色条带，外缘用暗线托住浅色。</summary>
    /// <param name="opacity">本拍条带的可见程度。</param>
    private void PaintBand(float opacity)
    {
        Vector2 tip = origin + forward * reachLimit;
        Vector2 across = side * halfWidth;
        Vector2 startLeft = Project(root + across);
        Vector2 startRight = Project(root - across);
        Vector2 endLeft = Project(tip + across);
        Vector2 endRight = Project(tip - across);
        ground.Poly(Soil, opacity * .47f, startLeft, endLeft, endRight, startRight);

        Vector2 inset = side * (halfWidth - .10f);
        Vector2 edgeStart = root + forward * .09f;
        Vector2 edgeEnd = tip - forward * .09f;
        ground.Bar(Project(edgeStart + inset), Project(edgeEnd + inset), .60f, Straw, opacity * .81f);
        ground.Bar(Project(edgeStart - inset), Project(edgeEnd - inset), .60f, Straw, opacity * .81f);
        ground.Bar(Project(edgeStart + inset), Project(edgeStart - inset), .59f, Straw, opacity * .81f);
        ground.Bar(Project(edgeEnd + inset), Project(edgeEnd - inset), .59f, Straw, opacity * .81f);
    }

    /// <summary>先画固定的木根和投影，再用粗细不一的茎节和错落的叶片围出藤身。</summary>
    /// <param name="reach">根脚到藤梢的地面长度。</param>
    /// <param name="bend">藤身中段往横向弯曲的距离。</param>
    /// <param name="tipTurn">末梢的横向位置。</param>
    /// <param name="arch">中段隆起的最大高度。</param>
    /// <param name="tipHeight">藤梢离地高度。</param>
    /// <param name="visible">藤蔓已露出的程度。</param>
    /// <param name="crown">从伏地单藤长成多层藤架的进度。</param>
    private void PaintVine(float reach, float bend, float tipTurn, float arch, float tipHeight, float visible,
        float crown)
    {
        Vector2 foot = Project(root);
        Vector2 toe = Project(root + forward * (.41f * visible));
        Vector2 leftRoot = Project(root + (forward * .29f + side * .40f) * visible);
        Vector2 rightRoot = Project(root + (forward * .12f - side * .47f) * visible);
        ground.Disc(foot, 3.5f * visible, 2.4f * visible, Soil, .93f);
        ground.Poly(Soil, .99f, foot, leftRoot, toe, rightRoot);
        ground.Bar(foot, leftRoot, .83f * visible, Bark, .99f);
        ground.Bar(foot, rightRoot, .72f * visible, Bark, .94f);

        Vector2 lastShadow = foot;
        for (int index = 0; index <= Segments; index++)
        {
            float along = index / (float)Segments;
            float crook = Sin(PI * along);
            float distance = reach * along + .95f * tipTurn * Pow(along, 6f);
            Vector2 point = root + forward * distance + side * (crook * bend + along * along * tipTurn);
            float height = crook * arch + along * along * tipHeight;
            stalk[index] = Project(point, height);
            Vector2 shadow = Project(point);
            if (index > 0)
                ground.Bar(lastShadow, shadow, Lerp(1.25f, .60f, along) * visible,
                    Soil, visible * Lerp(.80f, .40f, Clamp01(height)));
            lastShadow = shadow;

            if (crown > 0f && index is >= 3 and <= 15 && index % 3 == 0)
                PaintBough(stalk[index], point, along, crown, visible, index / 3 % 2 == 0 ? 1f : -1f);
        }

        Vector2 outward = new(side.x, -side.y);
        for (int index = Segments; index > 0; index--)
        {
            Vector2 start = stalk[index - 1];
            Vector2 end = stalk[index];
            Vector2 axis = (end - start).normalized;
            Vector2 normal = axis == Vector2.zero ? outward : new Vector2(axis.y, -axis.x);
            if (normal.y > 0f) normal = -normal;
            float along = index / (float)Segments;
            float width = Lerp(2.65f, .67f, along) * visible * (1f + crown * 2.2f);
            above.Disc(start, width, width, Outline, 1f);
            above.Bar(start, end, width, Outline, 1f);
            above.Bar(start, end, width * .73f, index <= 3 ? Bark : Dark, 1f);
            if (index % 4 != 0 && index > 2)
                above.Bar(start + normal * (width * .24f), end + normal * (width * .24f),
                    width * .40f, index >= 13 ? Leaf : Stem, 1f);
        }

        for (int index = 3; index < Segments; index += 3)
        {
            Vector2 joint = stalk[index];
            Vector2 axis = (stalk[index + 1] - stalk[index - 1]).normalized;
            if (axis == Vector2.zero) continue;
            Vector2 normal = new(-axis.y, axis.x);
            float slope = index % 2 == 0 ? -1f : 1f;
            float size = Lerp(6f, 3.8f, index / (float)Segments) * visible * (halfWidth / HalfWidth) *
                Lerp(.55f, 1f, InverseLerp(.45f, 2.6f, reach));
            Vector2 heel = joint + normal * (size * .60f * slope) - axis * (size * .20f);
            Vector2 point = joint + normal * (size * slope) + axis * (size * .60f);
            Vector2 shoulder = joint + normal * (size * .26f * slope) + axis * (size * .61f);
            above.Poly(Outline, 1f, joint, heel, point, shoulder);
            above.Poly(Leaf, 1f, joint, Vector2.Lerp(heel, point, .40f), Vector2.Lerp(point, shoulder, .23f));
        }
    }

    /// <summary>边缘根须贴着实际条带，枝桠在藤身两侧长成拱翼，最后留下成对的大叶。</summary>
    /// <param name="joint">枝桠在画面中与主藤相连的位置。</param>
    /// <param name="point">枝桠发端的地面投影。</param>
    /// <param name="along">枝桠在整根藤上的前后位置。</param>
    /// <param name="crown">藤架长成的进度。</param>
    /// <param name="visible">收尾时可见的程度。</param>
    /// <param name="slope">较高的枝翼所在一侧。</param>
    private void PaintBough(Vector2 joint, Vector2 point, float along, float crown, float visible, float slope)
    {
        float spread = crown * SmoothStep(.5f, 1f, Sin(along * PI));
        for (int wing = 0; wing < 2; wing++)
        {
            float flank = wing == 0 ? -slope : slope;
            Vector2 edge = point + (side * (flank * (halfWidth + 2.15f)) -
                forward * (1.35f * (1f - along))) * spread;
            Vector2 ledge = Project(edge);
            ground.Bar(Project(point), ledge, 3.4f * spread, Bark, visible);
            ground.Disc(ledge, 5.2f * spread, 2.7f * spread, Soil, visible);

            float rise = (flank == slope ? 4.1f : 1.7f) * spread;
            Vector2 elbow = Project(Vector2.Lerp(point, edge, .72f) - forward * (.25f * spread), rise);
            Vector2 tip = Project(edge + forward * (1.30f * spread), rise + .82f * spread);
            above.Bar(joint, elbow, 5.1f * spread, Outline, visible);
            above.Bar(joint, elbow, 2.9f * spread, Dark, visible);
            above.Bar(elbow, tip, 2.9f * spread, Outline, visible);
            above.Bar(elbow, tip, 1.8f * spread, Stem, visible);

            Vector2 rib = tip - elbow;
            Vector2 leafWidth = new(-rib.y * .68f, rib.x * .68f);
            Vector2 shoulder = elbow + rib * .64f;
            above.Poly(Outline, visible, elbow, shoulder - leafWidth, tip + rib * .3f, shoulder + leafWidth);
            above.Poly(Stem, visible, elbow, shoulder + leafWidth * .81f, tip + rib * .22f, shoulder);
            above.Poly(Leaf, visible, elbow, shoulder - leafWidth * .81f, tip + rib * .22f, shoulder);
            above.Bar(elbow, tip, 1.25f * spread, Bud, visible);
        }
    }

    /// <summary>把地面画层裁回实际地图和任务许可。像素缓冲从底行开始。</summary>
    private void ClipGround()
    {
        if (allowed != null) ground.CutTiles(centre, allowed);
    }

    /// <summary>地面投影留在原坐标，离地高度只沿原版画面上方偏移。</summary>
    /// <param name="point">实际地面位置。</param>
    /// <param name="height">高出地面的距离。</param>
    private Vector2 Project(Vector2 point, float height = 0f) =>
        canvasMiddle + new Vector2(point.x - centre.x, centre.y - point.y - height) * Density;

    /// <summary>归还两层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        above.Dispose();
    }
}
