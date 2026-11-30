using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把脚边气流画成有暗面、有厚度的一道短卷，出手后压低并沿切向拆开。</summary>
internal sealed class WindSpiralDrawing : IDisposable
{
    /// <summary>气流脱离后的可见时长，单位为世界秒。</summary>
    private const float ScatterDuration = .17f, GrandDuration = .86f;

    /// <summary>每格十六像素，画布覆盖低层范围及抬高的卷头。</summary>
    private const int Density = 16;
    private const float PeakAngle = .55f;
    private const float CrownSpread = 2.8f, CrownLift = 2.55f;
    private readonly float fullRadius;
    private readonly Vector2 centre;
    private readonly SpellAppearance appearance;
    private readonly bool grand;
    private float gatheringTime;

    /// <summary>离开施术者之后，普通和巨相风卷各自收完所需的时间。</summary>
    internal float Duration => grand ? GrandDuration : ScatterDuration;

    /// <summary>地图上的流影、厚带的暗面与本色，以及生效时才出现的亮芯。</summary>
    private const string Shade = "#243138", Underside = "#36555C", Surface = "#78A9A9",
        Fold = "#B6D8CB", Crest = "#EBF7DE";

    /// <summary>地面和背风面在人物下层，近侧只画需要盖住人物的窄片。</summary>
    private readonly PixelWorldCanvas back, front;

    /// <summary>绘图用的朝角微差和本次闪亮时的实际高度。</summary>
    private readonly float yaw;
    private float footHeight;
    private float footprintScale = 1f, liftScale = 1f;
    private bool cleared;

    /// <summary>安装随施放回收的前后层。</summary>
    /// <param name="root">共用世界效果根节点。</param>
    /// <param name="id">用来保持一次施放形状连续的编号。</param>
    /// <param name="radius">真实地面作用范围。</param>
    /// <param name="appearance">巨相的目标大小和生长时间。</param>
    internal WindSpiralDrawing(Transform root, long id, float radius, SpellAppearance appearance)
    {
        yaw = (id % 7) * .045f;
        this.appearance = appearance;
        grand = appearance.Target > 1f;
        fullRadius = radius * Density;
        int size = Max(88, CeilToInt(2f * Density * (grand
            ? radius + (CrownSpread + CrownLift) * appearance.Target + 3f
            : radius * 1.2f + .5f)));
        centre = Vector2.one * (size * .5f);
        back = new PixelWorldCanvas(root, "旋风 · 流影与后卷", RenderSortingLayerNames.Objects_4, -72, size, size, Density);
        front = new PixelWorldCanvas(root, "旋风 · 前卷", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    internal void FitSize(Vector3 size)
    {
        footprintScale = Max(size.x, size.y);
        liftScale = size.z / footprintScale;
        back.SetWorldScale(footprintScale);
        front.SetWorldScale(footprintScale);
    }

    /// <summary>起势从脚边窄薄的一段开始，卷腹向外打开，卷头才抬起来。</summary>
    /// <param name="foot">这一帧的真实脚点。</param>
    /// <param name="progress">出手前经过的时间比例。</param>
    internal void Gather(Vector3 foot, float progress)
    {
        Place(foot);
        if (grand)
        {
            gatheringTime = progress * WindSpiralCast.Windup;
            GrandCoil(progress, 0f);
            return;
        }
        float grown = SmoothStep(0f, 1f, progress);
        float length = Lerp(.37f, 1f, grown);
        float radius = fullRadius * Lerp(.57f, 1f, grown);
        float angle = PeakAngle + yaw - (1f - progress) * 2.7f;
        float lift = SmoothStep(0f, .88f, InverseLerp(.24f, 1f, progress));
        float opacity = Lerp(.46f, .94f, grown);
        back.Disc(centre, radius * .35f, radius * .19f, Shade, opacity * .27f);
        Ribbon(0f, length, angle, radius, lift, opacity, peak: false);
        Publish();
    }

    /// <summary>在真正提交受击的那一帧压亮近地弯处，同时露出后方的短卷头。</summary>
    /// <param name="foot">提交受击时锁定的实际脚点。</param>
    internal void Pulse(Vector3 foot)
    {
        Place(foot);
        if (grand)
        {
            gatheringTime = WindSpiralCast.Windup;
            GrandCoil(1f, 0f);
            return;
        }
        back.Disc(centre + new Vector2(-2f, 2f), fullRadius * .43f, fullRadius * .24f, Shade, .37f);
        Ribbon(0f, 1f, PeakAngle + yaw, fullRadius, .88f, 1f, peak: true);
        Publish();
    }

    /// <summary>卷影先退，各片气流沿原来切向错开，抬起的部分压回去。</summary>
    /// <param name="age">从实际出手起经过的世界秒数。</param>
    internal void Scatter(float age)
    {
        if (cleared) return;
        back.Clear();
        front.Clear();
        if (grand)
        {
            GrandCoil(1f, age);
            return;
        }
        float progress = Clamp01(age / ScatterDuration);
        cleared = progress >= 1f;
        if (!cleared)
        {
            for (int piece = 0; piece < 5; piece++)
            {
                float middle = .13f + piece * .18f;
                float width = Lerp(.073f, .031f, progress);
                float angle = PeakAngle + yaw + (.56f + piece * .16f) * progress;
                float radius = fullRadius * (1f + (.10f + piece * .027f) * progress);
                float lift = .88f * (1f - SmoothStep(0f, 1f, progress));
                float fade = .80f * (1f - SmoothStep(0f, 1f, progress + (4 - piece) * .047f));
                Ribbon(middle - width, middle + width, angle, radius, lift, fade, peak: false);
            }
        }
        Publish();
    }

    /// <summary>地面的三股风先收向根部，主风带绕空心翻高，末段分片降落。</summary>
    /// <param name="gather">出手前的聚风进度。</param>
    /// <param name="age">出手后在原地留下的时间。</param>
    private void GrandCoil(float gather, float age)
    {
        float size = appearance.At(gatheringTime + age, appearance.Seconds);
        float collapse = SmoothStep(0f, 1f, InverseLerp(.29f, GrandDuration, age));
        float alpha = Lerp(.48f, 1f, gather) * (1f - collapse);
        float turn = yaw + gather * 1.8f + age * 4.2f;
        float lift = Density * CrownLift * size * SmoothStep(.08f, 1f, gather) * (1f - collapse);
        float reach = fullRadius * Lerp(.44f, 1f, gather);
        float spread = Density * CrownSpread * (size - 1f) * (1f - .55f * collapse);

        // 平面用真实半径限制风脚，三股风之间露出原版地块。
        for (int stream = 0; stream < 3; stream++)
        {
            float bearing = turn + stream * (2f * PI / 3f);
            Vector2 last = centre + Direction(bearing) * reach * .25f;
            for (int index = 1; index <= 16; index++)
            {
                float progress = index / 16f;
                Vector2 point = centre + Direction(bearing + progress * 1.34f) *
                    reach * Lerp(.25f, .99f, progress);
                float width = Lerp(8.8f, 2.1f, progress) * (1f - collapse * .65f);
                back.Bar(last, point, width, Shade, alpha * .85f);
                back.Bar(last, point, width * .47f, Fold, alpha * .84f);
                last = point;
            }
        }

        // 空中的风冠向两侧翻开。亮暗面和裂纹都跟着同一片风弯折。
        const int segments = 96;
        for (int index = 0; index < segments; index++)
        {
            float from = index / (float)segments;
            float to = (index + 1f) / segments;
            if (collapse > .14f && (index % 9) / 8f < collapse * (.30f + .65f * from)) continue;
            var first = At(from);
            var second = At(to);
            PixelWorldCanvas layer = (first.Near + second.Near) * .5f > 0f ? front : back;
            Strip(layer, first.Point, second.Point, first.Edge, second.Edge, -1f, 1f, Shade, alpha);
            Strip(layer, first.Point, second.Point, first.Edge, second.Edge, -.78f, .85f, Underside, alpha);
            Strip(layer, first.Point, second.Point, first.Edge, second.Edge, -.39f, .79f, Surface, alpha);
            if (Sin(from * 44f - turn * .72f) > -.68f)
                Strip(layer, first.Point, second.Point, first.Edge, second.Edge, .17f, .69f,
                    gather >= 1f && from is > .42f and < .87f ? Crest : Fold, alpha * .94f);
            if (index % 12 is >= 2 and <= 7)
                Strip(layer, first.Point, second.Point, first.Edge, second.Edge, -.52f, -.43f, Fold, alpha * .62f);
        }
        Publish();

        (Vector2 Point, Vector2 Edge, float Near) At(float along)
        {
            float angle = turn + along * Lerp(7f, 16.4f, gather);
            Vector2 direction = Direction(angle);
            float flare = SmoothStep(0f, 1f, InverseLerp(.12f, .85f, along));
            float radius = reach * (.79f - .47f * along) +
                spread * flare * (.85f + .15f * Sin(angle * 2.1f + turn));
            float height = lift * along * (.79f + .11f * Sin(angle * 1.5f));
            var elliptical = new Vector2(direction.x, direction.y * .50f);
            Vector2 point = centre + elliptical * radius + Vector2.right * (lift * along * along * .24f)
                - Vector2.up * (height + footHeight * Density);
            float fold = .80f + .20f * Sin(angle * 2.4f);
            float width = (4f + (9f + 4.5f * size) * Sin(PI * along) * fold) *
                Lerp(.58f, 1.25f, gather) * Lerp(1f, .24f, collapse);
            Vector2 edge = Vector2.Lerp(direction, Vector2.down, .40f + .36f * along).normalized * width;
            return (point, edge, direction.y);
        }
    }

    /// <summary>由当前卷转角度取得平面上的向外方向。</summary>
    private static Vector2 Direction(float angle) => new(Cos(angle), Sin(angle));

    /// <summary>沿同一条螺线铺开暗面、主体和有间隔的亮面。</summary>
    /// <param name="start">这截风带的起点。</param>
    /// <param name="end">这截风带的终点。</param>
    /// <param name="angle">卷头的世界方向。</param>
    /// <param name="radius">低层外沿的像素半径。</param>
    /// <param name="lift">卷头离脚点的高度比例。</param>
    /// <param name="opacity">这一截的可见程度。</param>
    /// <param name="peak">是否处于实际生效的那一帧。</param>
    private void Ribbon(float start, float end, float angle, float radius, float lift, float opacity, bool peak)
    {
        int steps = CeilToInt((end - start) * 48f);
        var from = At(start);
        for (int index = 1; index <= steps; index++)
        {
            float along = Lerp(start, end, index / (float)steps);
            var to = At(along);
            float section = (index - .5f) / steps;
            bool near = (from.Ground.y + to.Ground.y) * .5f > centre.y;
            var layer = near ? front : back;
            float alpha = near ? opacity : opacity * .83f;
            Strip(layer, from.Point, to.Point, from.Edge, to.Edge, -1f, 1f, Shade, alpha);
            Strip(layer, from.Point, to.Point, from.Edge, to.Edge, -.68f, .86f, Underside, alpha);
            Strip(layer, from.Point, to.Point, from.Edge, to.Edge, -.15f, .79f, Surface, alpha);
            if (section > .14f && section < .88f && Sin(along * 19f + angle) > -.24f)
            {
                bool bright = peak && near && along is > .36f and < .68f;
                Strip(layer, from.Point, to.Point, from.Edge, to.Edge, .29f, .75f,
                    bright ? Crest : Fold, alpha * (bright ? 1f : .80f));
            }
            from = to;
        }

        (Vector2 Ground, Vector2 Point, Vector2 Edge) At(float along)
        {
            float turn = angle + (along - 1f) * 8.7f;
            var outward = new Vector2(Cos(turn), Sin(turn));
            float opening = SmoothStep(.27f, .85f, InverseLerp(0f, .53f, along));
            float fold = SmoothStep(0f, 1f, InverseLerp(.59f, 1f, along));
            Vector2 ground = centre + outward * (radius * (opening - .30f * fold));
            float rise = fold * lift * 1.29f * Density * liftScale;
            float belly = Sin(PI * InverseLerp(start, end, along));
            float width = Lerp(.35f, peak ? 5.3f : 4.25f, belly) * Min(1f, radius / fullRadius);
            Vector2 edge = Vector2.Lerp(outward, new Vector2(0f, -1f), fold * .69f).normalized * width;
            return (ground, ground - new Vector2(0f, rise + footHeight * Density), edge);
        }
    }

    /// <summary>用两个风带截面的边界填出一片实色。</summary>
    /// <param name="layer">前侧或后侧画层。</param>
    /// <param name="from">前一个截面的中心。</param>
    /// <param name="to">下一个截面的中心。</param>
    /// <param name="fromEdge">前一个截面的宽度和方向。</param>
    /// <param name="toEdge">下一个截面的宽度和方向。</param>
    /// <param name="inner">靠内的颜色边界。</param>
    /// <param name="outer">靠外的颜色边界。</param>
    /// <param name="color">该面的颜色。</param>
    /// <param name="alpha">该面的可见程度。</param>
    private static void Strip(PixelWorldCanvas layer, Vector2 from, Vector2 to, Vector2 fromEdge, Vector2 toEdge,
        float inner, float outer, string color, float alpha) =>
        layer.Poly(color, alpha, from + fromEdge * inner, to + toEdge * inner,
            to + toEdge * outer, from + fromEdge * outer);

    /// <summary>画布贴真实地图点，离地高度只推移气流的像素。</summary>
    /// <param name="foot">用于这帧绘图的实际脚点。</param>
    private void Place(Vector3 foot)
    {
        footHeight = foot.z / footprintScale;
        back.Place(foot, false);
        front.Place(foot, false);
        back.Clear();
        front.Clear();
    }

    /// <summary>把这帧像素交给原版相机。</summary>
    private void Publish()
    {
        back.Publish();
        front.Publish();
    }

    /// <summary>释放这次施放的两张原版画布。</summary>
    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }
}
