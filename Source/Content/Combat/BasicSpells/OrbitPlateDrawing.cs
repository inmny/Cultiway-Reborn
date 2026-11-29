using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.OrbitPlateCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把真实钢片的两个宽面、厚侧和短亮棱投到原版俯视画面上。</summary>
internal sealed class OrbitPlateDrawing : IDisposable
{
    /// <summary>收片余屑的世界秒数，以及贴近原版人物的画布大小。</summary>
    internal const float Fade = .090f;
    private const int SmallCanvas = 80, GrandCanvas = 640, RingSteps = 24;
    private const float Density = 16f, SparkLife = .072f;

    /// <summary>地面和远侧在原版人物下，近侧叠在原版人物上。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly Vector3 foot;

    /// <summary>两层画布共用的像素宽高和实际绕身范围。</summary>
    private readonly int size;
    private readonly float radius, release, orbit, turnBack, catchAt, facing;

    /// <summary>当前这一轮的巨相与收势时长。</summary>
    private readonly SpellAppearance look;
    private bool IsGrand => look.Target > 1f;
    internal float Settle => IsGrand ? .39f : Fade;
    private readonly int seed;

    /// <summary>同一实体的前后两组顶点，以及投影后要涂的两个宽面。</summary>
    private readonly Vector3[] lower = new Vector3[Outline.Length], upper = new Vector3[Outline.Length];
    private readonly Vector2[] low = new Vector2[Outline.Length], high = new Vector2[Outline.Length];

    /// <summary>在原版人物脚下建立两张小画布。</summary>
    /// <param name="parent">本次施放的世界画布根。</param>
    /// <param name="foot">用于原版前后叠放的脚下位置。</param>
    /// <param name="seed">让每次施放的少量碎屑略有差别。</param>
    /// <param name="radius">钢片实际绕身半径。</param>
    /// <param name="release">放手的时点。</param>
    /// <param name="orbit">开始绕身的时点。</param>
    /// <param name="turnBack">开始回手的时点。</param>
    /// <param name="catchAt">收片的时点。</param>
    /// <param name="facing">原版人物面朝的一侧，也决定绕身方向。</param>
    /// <param name="scale">实际轨道大小，决定普通画布是否要留出外沿。</param>
    /// <param name="look">巨相倍率及增长秒数。</param>
    internal OrbitPlateDrawing(Transform parent, Vector3 foot, int seed, float radius,
        float release, float orbit, float turnBack, float catchAt, float facing, float scale, SpellAppearance look)
    {
        this.foot = foot;
        this.seed = seed;
        this.radius = radius;
        this.release = release;
        this.orbit = orbit;
        this.turnBack = turnBack;
        this.catchAt = catchAt;
        this.facing = facing;
        this.look = look;
        size = IsGrand ? GrandCanvas : Mathf.Max(SmallCanvas, Mathf.CeilToInt(SmallCanvas * scale));
        back = new PixelWorldCanvas(parent, "回甲 · 地影及背面", RenderSortingLayerNames.Objects_4, -96,
            size, size, Density);
        front = new PixelWorldCanvas(parent, "回甲 · 近面及金屑", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
        back.Place(foot, false);
        front.Place(foot, false);
    }

    /// <summary>每一拍只画当前这一片，再加真实触点或收片产生的短屑。</summary>
    /// <param name="plate">与接触计算共用的当前物体。</param>
    /// <param name="elapsed">真实施放秒数。</param>
    /// <param name="ending">真正收片或撞挡的位置与时点。</param>
    /// <param name="caught">是否已回到原版挂点。</param>
    /// <param name="sparks">确实排进受击队列的触点。</param>
    internal void Draw(in AbilityCapsule plate, float elapsed, Contact? ending, bool caught, List<Contact> sparks)
    {
        back.Clear();
        front.Clear();
        if (IsGrand) PaintGrand(plate, elapsed, ending);
        if (plate.Prism != null)
            PaintPlate(plate, Mathf.InverseLerp(.013f, .052f, elapsed));
        foreach (Contact spark in sparks)
            PaintSparks(spark, elapsed - spark.Time, false);
        if (ending is { } end)
            PaintSparks(end, elapsed - end.Time, caught);
        back.Publish();
        front.Publish();
    }

    /// <summary>先铺实际轨迹的断续钢槽，再让贴在真实钢片上的折页翻起、合回。</summary>
    /// <param name="plate">本拍的真钢片，结束后为空。</param>
    /// <param name="elapsed">施放经过的秒数。</param>
    /// <param name="ending">实际收势或受阻时点。</param>
    private void PaintGrand(in AbilityCapsule plate, float elapsed, Contact? ending)
    {
        float at = ending?.Time ?? elapsed;
        float fade = ending.HasValue ? 1f - Mathf.Clamp01((elapsed - at) / Settle) : 1f;
        float progress = Mathf.InverseLerp(orbit, turnBack, at);
        float prepare = Mathf.InverseLerp(0f, release, at);
        for (int index = 0; index < RingSteps; index++)
        {
            float step = (float)index / RingSteps;
            float lead = Mathf.Clamp01(1f - Mathf.Abs(step - progress) * 4f);
            float crossed = at < orbit ? 0f : Mathf.Clamp01((progress - step) * RingSteps + 1f);
            Vector3 hinge = Track(step);
            Vector3 next = Track((index + .84f) / RingSteps);
            float opening = (.48f + .35f * crossed) * prepare * fade;
            Vector2 start = Ground(hinge), finish = Ground(next);
            Vector2 inside = Ground(Vector3.Lerp(hinge, foot, opening));
            Vector2 endInside = Ground(Vector3.Lerp(next, foot, opening * .82f));
            float alpha = fade * Mathf.Sqrt(prepare) * Mathf.Lerp(.89f, 1f, crossed * lead);
            back.Poly("#263b4b", alpha, start, finish, endInside, inside);
            back.Poly(crossed > .5f ? "#87b5c3" : "#547a8a", alpha,
                start, finish, Vector2.Lerp(finish, endInside, .50f), Vector2.Lerp(start, inside, .70f));
            if (index % 3 == 0)
                back.Bar(Vector2.Lerp(start, inside, .18f), Vector2.Lerp(start, inside, .74f), 2.4f, "#e5f1ef", alpha);
        }

        if (plate.Prism == null) return;
        float grow = look.At(Mathf.Max(0f, at - release), look.Seconds) - 1f;
        float returning = Mathf.InverseLerp(turnBack, catchAt, at);
        float opened = Mathf.Clamp01((at - release) / (orbit - release));
        float height = Mathf.Min(grow, 9f) * opened * 1.27f;
        if (height <= .02f) return;

        // 后面的甲页从钢片走过的弧线上翻起，回手时各自朝原版持物点折合。
        for (int index = 5; index >= 0; index--)
        {
            float lag = index * .086f;
            float turn = Mathf.Max(0f, progress - lag);
            float rise = index == 0 ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - lag) * 9f));
            float close = 1f - Mathf.Pow(returning, 1.15f - index * .13f);
            float lift = height * rise * close * (1f - index * .077f);
            if (lift <= .04f) continue;
            Vector3 track = Track(turn);
            Vector3 radial = (track - foot).normalized;
            Vector3 tangent = Vector3.Cross(Vector3.forward, radial) * facing;
            track.z = plate.A.z;
            Vector3 root = index == 0 ? plate.A : Vector3.Lerp(track, plate.A, returning);
            PaintGrandPlate(root, radial, tangent, lift, index);
        }
    }

    /// <summary>画一块叠甲的正面、折脊、切边、铆点和脚下影子。</summary>
    /// <param name="root">该甲页与钢片轨迹相接的位置。</param>
    /// <param name="radial">朝轨迹外沿的方向。</param>
    /// <param name="tangent">钢片沿轨迹行进的方向。</param>
    /// <param name="lift">甲页立起的实际画面高度。</param>
    /// <param name="index">甲页离主刃的顺序。</param>
    private void PaintGrandPlate(Vector3 root, Vector3 radial, Vector3 tangent, float lift, int index)
    {
        PixelWorldCanvas layer = LayerAt(root);
        float width = (1.48f - index * .151f) * Mathf.Sqrt(lift);
        Vector3 heel = root - tangent * width * .67f;
        Vector3 toe = root + tangent * width * .57f;
        Vector3 shoulder = heel + Vector3.forward * (lift * .73f) - radial * (width * .72f);
        Vector3 outer = toe + radial * (width * .88f) + Vector3.forward * (lift * .42f);
        Vector3 crown = toe + Vector3.forward * lift - radial * (width * .30f);
        Vector3 flange = toe + radial * (width * .78f) + Vector3.forward * (lift * .22f);
        Vector3 rib = Vector3.Lerp(shoulder, crown, .55f) + radial * (width * .68f);
        Vector2 a = Project(heel), b = Project(shoulder), c = Project(crown), d = Project(toe),
            e = Project(rib), f = Project(flange), g = Project(outer);
        back.Bar(Ground(heel), Ground(toe), 4.8f, "#172834", .54f);
        // 外张的翼面给近乎侧转的刃留下厚度，也把明暗轮廓撑到场地两侧。
        layer.Poly("#172834", 1f, a, b, c, g, f, d);
        layer.Poly(index % 2 == 0 ? "#6e97a9" : "#4b7187", 1f, a, b, e, d);
        layer.Poly("#a8cbd0", 1f, d, e, c, g, f);
        layer.Poly("#577e92", 1f, d, e, Vector2.Lerp(e, g, .53f), f);
        layer.Bar(Vector2.Lerp(c, g, .19f), Vector2.Lerp(c, g, .87f), 2.35f, "#e1ece9", .97f);
        layer.Poly("#385669", 1f, Vector2.Lerp(a, b, .24f), Vector2.Lerp(a, b, .51f),
            Vector2.Lerp(d, e, .60f), Vector2.Lerp(d, e, .34f));
        layer.Bar(Vector2.Lerp(b, c, .13f), Vector2.Lerp(b, c, .94f), 2.6f, "#e6f5ef", .98f);
        layer.Bar(Vector2.Lerp(d, e, .14f), Vector2.Lerp(d, e, .84f), 1.6f, "#243f54", .96f);
        for (int bolt = 1; bolt <= 4; bolt++)
        {
            Vector2 point = Vector2.Lerp(a, b, bolt / 6f) + (d - a) * .21f;
            layer.Box(point.x, point.y, 2.35f, 2.35f, "#cee3dc", .94f);
        }
    }

    /// <summary>沿真实钢片绕身方向求地面投影，用于铺断续轨迹。</summary>
    /// <param name="turn">已转过一圈的比例。</param>
    private Vector3 Track(float turn) => foot + Quaternion.AngleAxis(turn * 360f * facing, Vector3.forward) *
        (Vector3.right * (radius * facing));

    /// <summary>先落地影，再依据实际翻面角度绘制可见的侧壁和宽面。</summary>
    /// <param name="plate">这拍实际的钢片轮廓。</param>
    /// <param name="opacity">起手凝成的可见程度。</param>
    private void PaintPlate(in AbilityCapsule plate, float opacity)
    {
        if (opacity <= 0f) return;
        var prism = plate.Prism.Pose;
        for (int index = 0; index < Outline.Length; index++)
        {
            lower[index] = prism.Vertex(index);
            upper[index] = prism.Vertex(index + Outline.Length);
            low[index] = Project(lower[index]);
            high[index] = Project(upper[index]);
        }

        Vector3 tail = (lower[0] + upper[0]) * .5f, nose = (lower[3] + upper[3]) * .5f;
        Vector2 shadeFrom = Ground(tail), shadeTo = Ground(nose);
        float shadow = Mathf.Lerp(.47f, .30f, Mathf.InverseLerp(.20f, .80f, plate.A.z - foot.z));
        back.Bar(shadeFrom, shadeTo, 1.55f, "#262b32", shadow * opacity);
        back.Bar(Vector2.Lerp(shadeFrom, shadeTo, .19f), Vector2.Lerp(shadeFrom, shadeTo, .81f), .72f,
            "#161d24", .60f * opacity);

        PixelWorldCanvas layer = LayerAt(plate.A);
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            Vector3 face = FaceNormal(lower[index], lower[next], upper[index], plate.A);
            if (!Visible(face)) continue;
            layer.Poly(face.z > .27f ? "#637889" : "#263541", opacity, low[index], low[next], high[next], high[index]);
            if (index == 2)
            {
                Vector2 first = Vector2.Lerp(low[index], high[index], .62f);
                Vector2 last = Vector2.Lerp(low[next], high[next], .62f);
                layer.Bar(Vector2.Lerp(first, last, .23f), Vector2.Lerp(first, last, .80f), .48f,
                    "#bdced7", opacity);
            }
        }

        Vector3 top = FaceNormal(upper[0], upper[1], upper[3], plate.A);
        if (Visible(top)) PaintFace(layer, high, top, true, opacity);
        if (Visible(-top)) PaintFace(layer, low, -top, false, opacity);
    }

    /// <summary>保留深色剪影，内面用斜亮棱和两种钢色区别正反。</summary>
    /// <param name="layer">由原版脚位决定的画层。</param>
    /// <param name="cap">本侧真实投影的棱角。</param>
    /// <param name="normal">当前宽面向外的方向。</param>
    /// <param name="obverse">是否为磨亮的那一面。</param>
    /// <param name="opacity">钢片当前的不透明度。</param>
    private static void PaintFace(PixelWorldCanvas layer, Vector2[] cap, Vector3 normal, bool obverse, float opacity)
    {
        layer.Poly("#1b252f", opacity, cap);
        Vector2 middle = (cap[0] + cap[3] + cap[5]) / 3f;
        Vector2 shoulder = Vector2.Lerp(cap[1], middle, .21f), end = Vector2.Lerp(cap[3], middle, .20f);
        Vector2 heel = Vector2.Lerp(cap[5], middle, .28f), bevel = Vector2.Lerp(cap[4], middle, .22f);
        layer.Poly(obverse ? "#475e70" : "#354552", opacity, shoulder, Vector2.Lerp(cap[2], middle, .20f),
            end, bevel, heel);
        Vector2 seam = Vector2.Lerp(shoulder, heel, .47f), edge = Vector2.Lerp(end, bevel, .53f);
        layer.Poly(obverse ? "#718899" : "#536774", opacity, seam, end, edge, heel);

        float glint = Mathf.Clamp01(Vector3.Dot(normal, new Vector3(-.40f, -.39f, .83f)));
        layer.Bar(Vector2.Lerp(seam, end, .56f), Vector2.Lerp(seam, end, .93f), .53f,
            obverse ? "#e5f4fb" : "#a9c0ca", opacity * Mathf.Lerp(.38f, 1f, glint));
    }

    /// <summary>收片时散开几颗暖金碎屑，普通擦碰只在真实触点跳出短冷屑。</summary>
    /// <param name="contact">实际触点、所在高度及钢片来向。</param>
    /// <param name="age">从这个触点发生以来的世界秒数。</param>
    /// <param name="caught">是否为回到手边时散出的碎屑。</param>
    private void PaintSparks(Contact contact, float age, bool caught)
    {
        float life = IsGrand ? caught ? Settle : .24f : caught ? Fade : SparkLife;
        if (age < 0f || age >= life) return;
        float part = age / life, opacity = 1f - part;
        int count = IsGrand ? 13 : caught ? 5 : 3;
        Vector2 across = new(-contact.Direction.y, contact.Direction.x);
        for (int index = 0; index < count; index++)
        {
            float side = PixelMotion.Noise(seed, (caught ? 7 : 17) + index) * 2f - 1f;
            float reach = Mathf.Lerp(.13f, .35f, PixelMotion.Noise(seed, index)) * (IsGrand ? 4f : 1f);
            Vector2 push = contact.Direction * (caught ? .43f : .8f) + across * side;
            Vector3 point = contact.Point + (Vector3)(push * reach * part);
            point.z += .26f * part * (1f - part) - .18f * part * part;
            Vector2 pixel = Project(point);
            PixelWorldCanvas layer = LayerAt(point);
            float width = IsGrand ? 2.65f : index == 0 && part < .35f ? 2f : 1f;
            layer.Box(pixel.x, pixel.y, width, 1f,
                caught ? (index == 0 ? "#fff0bf" : "#ba945d") : (index == 0 ? "#ecf8ff" : "#889fac"),
                opacity);
        }
    }

    /// <summary>根据原版俯视方向判断一个面是否可见。</summary>
    /// <param name="normal">实际表面向外的方向。</param>
    private static bool Visible(Vector3 normal) => normal.z > normal.y;

    /// <summary>从真实棱角求向外的面朝向。</summary>
    /// <param name="first">面上第一点。</param>
    /// <param name="second">面上第二点。</param>
    /// <param name="third">面上第三点。</param>
    /// <param name="center">钢片内部。</param>
    private static Vector3 FaceNormal(Vector3 first, Vector3 second, Vector3 third, Vector3 center)
    {
        Vector3 normal = Vector3.Cross(second - first, third - first).normalized;
        return Vector3.Dot(normal, first - center) < 0f ? -normal : normal;
    }

    /// <summary>让原版人物自己的不透明像素遮住远处钢片。</summary>
    /// <param name="point">这段材料的实际世界位置。</param>
    private PixelWorldCanvas LayerAt(Vector3 point) => point.y > foot.y ? back : front;

    /// <summary>将真实地图位置投到没有离地高度的地面画层。</summary>
    /// <param name="point">要投影的材料位置。</param>
    private Vector2 Ground(Vector3 point) => new(size * .5f + (point.x - foot.x) * Density,
        size * .5f - (point.y - foot.y) * Density);

    /// <summary>按原版规则把离地高度加到屏幕向上方向。</summary>
    /// <param name="point">实际材料位置及原版离地高度。</param>
    private Vector2 Project(Vector3 point) => Ground(point) - Vector2.up * (point.z * Density);

    /// <summary>在施放结束或换世界时一并收掉两层。</summary>
    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }
}
