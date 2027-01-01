using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原版地图上的俯视气团，从掌前压紧、展开到贴地碎散。</summary>
internal sealed class GustPalmDrawing : IDisposable
{
    /// <summary>以每地块十二个像素画出短促实边。</summary>
    private const float Density = 12f;
    private readonly int size;
    private readonly float range;
    private readonly float halfAngle;
    private readonly SpellAppearance appearance;
    private readonly bool grand;
    /// <summary>巨相的弧面分段，先画连续暗底，再统一铺上亮面。</summary>
    private readonly (Vector2 From, Vector2 To, Vector2 Lift, float Noise)[] crestPanels = new (Vector2, Vector2, Vector2, float)[13];

    /// <summary>巨相保留足够时间让风墙折低并沿地散掉。</summary>
    internal float Duration => grand ? .68f : GustPalmCast.FinishAfter;

    /// <summary>低处的方向提示及散气，和会短暂遮到人物的厚气。</summary>
    private readonly PixelWorldCanvas ground, air;
    private readonly List<Vector2> groundPuffs = new(), airPuffs = new();
    private Rect groundBounds, airBounds;

    /// <summary>画布以固定出手点与地面朝向取样。</summary>
    private Vector2 origin, forward, side, centre;

    /// <summary>同一施放的碎气使用固定种子。接触点由实际出手回报。</summary>
    private readonly int seed;
    private readonly List<(Vector2 Point, float Height)> contacts = new();

    /// <summary>建立本次使用的两个原版画层。</summary>
    /// <param name="root">原版世界画布的父节点。</param>
    /// <param name="origin">施术者的实际脚下。</param>
    /// <param name="forward">实际施法方向。</param>
    /// <param name="seed">本次施放的独立种子。</param>
    /// <param name="scale">实际扇面的范围倍率。</param>
    /// <param name="appearance">巨相厚度和随时间展开的速度。</param>
    internal GustPalmDrawing(Transform root, Vector2 origin, Vector2 forward, int seed,
        float scale, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        range = GustPalmCast.Range * scale;
        halfAngle = GustPalmCast.FanHalfAngle(scale);
        grand = scale != 1f || appearance.Target > 1f;
        size = grand ? Mathf.CeilToInt((range * 2f + 16f) * Density) : 84;
        ground = new PixelWorldCanvas(root, "排空掌 · 地面", RenderSortingLayerNames.Objects_4, -96, size, size, Density);
        air = new PixelWorldCanvas(root, "排空掌 · 气团", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        Place(origin, forward);
    }

    internal void Place(Vector3 point, Vector2 direction)
    {
        origin = point;
        forward = direction;
        side = new Vector2(-forward.y, forward.x);
        centre = grand ? origin + Vector2.up * 1.5f : origin + forward * 2.2f + Vector2.up * .25f;
        Vector2 display = centre + Vector2.up * point.z;
        ground.Place(display, false);
        air.Place(display, false);
    }

    /// <summary>保存实际人气接触的平面位置与高度，供出手同拍压亮。</summary>
    /// <param name="point">目标接触时的脚下位置。</param>
    /// <param name="height">接触亮芯离地的高度。</param>
    internal void RecordContact(Vector2 point, float height) => contacts.Add((point, height));

    /// <summary>准备时显示短扇面，出手画出实气及确认接触，然后在低处拆成碎气。</summary>
    /// <param name="prepare">收掌进度。</param>
    /// <param name="after">实际出手后经过的世界秒数，准备时为负值。</param>
    internal void Draw(float prepare, float after)
    {
        ground.Clear();
        air.Clear();
        groundPuffs.Clear();
        airPuffs.Clear();
        if (grand)
        {
            DrawGrand(prepare, after);
        }
        else if (after < 0f)
        {
            DrawWarning(prepare);
            float load = Mathf.SmoothStep(0f, 1f, prepare);
            Puff(air, Point(GustPalmCast.PalmDepth + .12f * (1f - load), .03f), .24f + .10f * load, .21f + .08f * load,
                GustPalmCast.PalmHeight, .82f * load, 0f, 0f, true);
        }
        else
        {
            DrawWave(after);
            DrawDust(after);
            float flash = 1f - Mathf.InverseLerp(.042f, GustPalmCast.ContactTime, after);
            if (flash > 0f)
                foreach (var contact in contacts)
                    Puff(air, contact.Point - forward * .13f, .35f, .28f, contact.Height, flash, 1f, 2f, false);
        }
        // 指根到指梢依次离掌，沿真扇面内卷。
        if(after>=0 && after<.49f)
        {
            float t=Mathf.InverseLerp(0,.46f,after);
            for(int j=-2;j<=2;j++)
            {
                float lane=j*.43f;
                var edge=FanEdge(lane);
                var start=Canvas(Vector2.Lerp(origin,edge,.13f+.66f*t));
                var end=Canvas(Vector2.Lerp(origin,edge,Mathf.Min(1,.46f+after*4)));
                Brushwork.Tendril(air,start,end,3.6f,3.6f,t*8+j,Pigment.Spirit,1-t);
            }
        }
        SubmitPuffs(ground, groundPuffs, groundBounds, true);
        SubmitPuffs(air, airPuffs, airBounds, false);
        ground.Publish();
        air.Publish();
    }

    /// <summary>先在全扇面压出地纹，再使前弧从掌边张开，分段翻起厚气并留下散开的碎边。</summary>
    private void DrawGrand(float prepare, float after)
    {
        if (after < 0f)
        {
            float extension = Mathf.SmoothStep(.12f, 1f, prepare);
            for (int ray = -3; ray <= 3; ray++)
            {
                Vector2 edge = FanEdge(ray / 3f);
                Vector2 foot = Vector2.Lerp(origin, edge, .05f), tip = Vector2.Lerp(origin, edge, extension);
                ground.Bar(Canvas(foot), Canvas(tip), ray is -3 or 3 ? 4.5f : 2.5f, "#203e3e", .9f * prepare);
                ground.Bar(Canvas(foot), Canvas(tip), 1.4f, "#d6e4b0", .85f * prepare);
            }
            DrawWarning(prepare);
            Puff(air, Point(GustPalmCast.PalmDepth, 0f), .34f, .29f, GustPalmCast.PalmHeight, prepare, .4f, 0f, false);
            return;
        }

        float advance = Mathf.Lerp(.20f, 1f, PixelMotion.EaseOut(after / .16f));
        float fade = 1f - Mathf.InverseLerp(.24f, .55f, after);
        float fold = 1f - Mathf.InverseLerp(.21f, .48f, after);
        float growth = Mathf.Max(0f, appearance.At(after, appearance.Seconds) - 1f);
        float crest = (1.05f + 7.1f * growth / (2f + growth)) * fold;
        float wake = Mathf.InverseLerp(.17f, .31f, after) * (1f - Mathf.InverseLerp(.40f, .66f, after));
        int ribs = crestPanels.Length;
        for (int rib = 0; rib < ribs; rib++)
        {
            float fromLane = 2f * rib / ribs - 1f;
            float toLane = 2f * (rib + 1f) / ribs - 1f;
            float stagger = PixelMotion.Noise(seed, rib);
            float split = Mathf.InverseLerp(.26f + .08f * stagger, .50f, after);
            float separation = .18f+.59f*split;
            float depth=advance*(.85f+.15f*Mathf.Cos(fromLane*14f+after*9f));
            Vector2 from = Vector2.Lerp(origin, FanEdge(fromLane), depth);
            Vector2 to = Vector2.Lerp(origin, FanEdge(Mathf.Lerp(toLane, fromLane, separation)), depth);
            float peak = Mathf.Sin(Mathf.PI * (rib + .5f) / ribs);
            Vector2 lift = Vector2.up * (crest * (.45f + .55f * peak) * Mathf.Lerp(.8f, 1f, stagger));
            crestPanels[rib] = (from, to, lift, stagger);
            Vector2 footing = Vector2.Lerp(from, to, .42f);
            Vector2 tail = Vector2.Lerp(origin, footing, .22f + .37f * stagger + .16f * split);
            ground.Bar(Canvas(tail), Canvas(footing), 2f + 3f * peak * fold, "#305957", .24f * fade);
            ground.Bar(Canvas(from), Canvas(to), 3.1f, "#193b41", .51f * fade);
            ground.Bar(Canvas(from), Canvas(to), 4.4f, "#b2d3aa", fade);
            ground.Bar(Canvas(Vector2.Lerp(tail, footing, .54f)), Canvas(Vector2.Lerp(tail, footing, .87f)),
                2.4f + 2.2f * stagger, "#d8e9c9", .82f * wake);

            Vector2 crown = footing + lift - forward * (.95f * fold);
            air.Bar(Canvas(footing), Canvas(crown), 3f + 2f * peak, "#21414c", fade*.72f);
        }

        // 暗底先连起来，后画的风脊不会被相邻深色风块盖住。
        foreach (var panel in crestPanels)
        {
            Vector2 bend = -forward * (.95f * fold);
            Vector2 back = bend * (.8f + panel.Noise * .40f);
            Vector2 from = panel.From, to = panel.To, lift = panel.Lift;
            air.Bar(Canvas(from + lift * .41f + back * .32f), Canvas(to + lift * .45f + back * .35f),
                2.5f * fold + 1.1f, "#4e9295", .86f * fade);
            air.Bar(Canvas(from + lift * .72f + back * .68f), Canvas(to + lift * .76f + back * .73f),
                2.7f * fold + 1.2f, "#80c7bd", fade);
            air.Bar(Canvas(from + lift * .96f + back), Canvas(to + lift + back),
                2f * fold + 1f, "#bce7d2", fade);
            air.Bar(Canvas(Vector2.Lerp(from, to, .20f) + lift + back),
                Canvas(Vector2.Lerp(from, to, .65f + .24f * panel.Noise) + lift * 1.07f + back),
                2.1f * fold + 1f, "#f8f2cf", fade);
        }

        float spark = 1f - Mathf.InverseLerp(.06f, .18f, after);
        foreach (var contact in contacts)
            Puff(air, contact.Point, .72f, .48f, contact.Height, spark, .9f, 1f, false);
    }

    /// <summary>用短小的地面刻线提示正式作用的两边与外缘。</summary>
    /// <param name="prepare">已经完成的收掌比例。</param>
    private void DrawWarning(float prepare)
    {
        float alpha = .36f * Mathf.InverseLerp(.18f, .86f, prepare);
        if (alpha <= 0f) return;
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 edge = FanEdge(wing);
            ground.Bar(Canvas(Vector2.Lerp(origin, edge, .21f)), Canvas(Vector2.Lerp(origin, edge, .43f)), .62f, "#304949", alpha);
            ground.Bar(Canvas(Vector2.Lerp(origin, edge, .70f)), Canvas(edge), .62f, "#304949", alpha);
        }
        for (int mark = -2; mark <= 2; mark++)
        {
            Vector2 from = FanEdge(mark * .4f - .12f), to = FanEdge(mark * .4f + .12f);
            ground.Bar(Canvas(from), Canvas(to), .69f, "#c4d4a4", alpha);
        }
    }

    /// <summary>从掌心推出厚气，短促压亮后两翼先分，最后余下低处的小团。</summary>
    /// <param name="after">实际出手后经过的世界秒数。</param>
    private void DrawWave(float after)
    {
        if (after >= .25f) return;
        float open = PixelMotion.EaseOut(after / .083f);
        float apart = Mathf.InverseLerp(.035f, .25f, after);
        float held = 1f - Mathf.InverseLerp(.055f, .17f, after);
        float height = Mathf.Lerp(GustPalmCast.PalmHeight, .045f, apart);
        Puff(air, Point(1.45f + .55f * open, .04f), 1.05f - .47f * apart, .49f, height,
            .89f * held, .12f, -.1f, true);
        Puff(air, Point(2.39f + .28f * open, -.57f - .62f * apart), .82f - .37f * apart, .47f, height * .9f,
            1f - Mathf.InverseLerp(.063f, .205f, after), .14f, 1f, true);
        Puff(air, Point(2.58f + .24f * open, .53f + .59f * apart), .87f - .31f * apart, .50f, height * .8f,
            1f - Mathf.InverseLerp(.077f, .25f, after), .22f, 2.2f, true);
        Puff(air, Point(2.93f + .22f * open, -.04f + .12f * apart), .98f - .34f * apart, .64f - .19f * apart,
            height, 1f - Mathf.InverseLerp(.060f, .183f, after), .45f * held, .4f, true);
    }

    /// <summary>余气从低处先后散开、变扁，随施放一起收掉。</summary>
    /// <param name="after">实际出手后经过的世界秒数。</param>
    private void DrawDust(float after)
    {
        for (int index = 0; index < 7; index++)
        {
            float jitter = PixelMotion.Noise(seed, index);
            float birth = .076f + .075f * jitter;
            float fade = Mathf.InverseLerp(birth, .32f + .07f * jitter, after);
            float opacity = Mathf.InverseLerp(birth, birth + .036f, after) * (1f - fade);
            if (opacity <= 0f) continue;

            float lane = (index - 3) * .28f;
            Vector2 point = Point(2.08f + .95f * jitter + .64f * PixelMotion.EaseOut(fade), lane * (1f + .38f * fade));
            Puff(ground, point, .19f + .15f * jitter + .17f * fade, .09f + .09f * jitter,
                0f, opacity * .71f, 0f, index, true);
        }
    }

    /// <summary>用逐像素覆盖画圆钝、局部翻卷的气团，暗沿和亮面都由厚气本身构成。</summary>
    /// <param name="layer">当前气团所在画层。</param>
    /// <param name="position">气团中心的地面位置。</param>
    /// <param name="length">气团沿前进方向的半长。</param>
    /// <param name="width">气团横向半宽。</param>
    /// <param name="height">气团这拍离地的高度。</param>
    /// <param name="opacity">这块气团的整体能见度。</param>
    /// <param name="pressure">前缘高光的厚度与强度。</param>
    /// <param name="curl">局部翻卷的角度错位。</param>
    /// <param name="clipFan">主体与余气是否收在实际扇面内。</param>
    private void Puff(PixelWorldCanvas layer, Vector2 position, float length, float width, float height,
        float opacity, float pressure, float curl, bool clipFan)
    {
        if (opacity <= 0f) return;
        Vector2 lift = Vector2.up * height;
        Vector2 pivot = position + lift;
        Vector2 pixel = (pivot - centre) * Density + Vector2.one * (size * .5f);
        int extent = Mathf.CeilToInt(Mathf.Max(length, width) * 1.17f * Density);
        int left = Mathf.FloorToInt(pixel.x) - extent;
        int right = Mathf.CeilToInt(pixel.x) + extent + 1;
        int top = size - Mathf.CeilToInt(pixel.y) - extent - 1;
        int bottom = size - Mathf.FloorToInt(pixel.y) + extent;
        bool dust = layer == ground;
        List<Vector2> puffs = dust ? groundPuffs : airPuffs;
        ref Rect bounds = ref (dust ? ref groundBounds : ref airBounds);
        bounds = puffs.Count == 0 ? Rect.MinMaxRect(left, top, right, bottom) :
            Rect.MinMaxRect(Mathf.Min(left, bounds.xMin), Mathf.Min(top, bounds.yMin),
                Mathf.Max(right, bounds.xMax), Mathf.Max(bottom, bounds.yMax));
        puffs.Add(pixel);
        puffs.Add(new Vector2(length, width));
        puffs.Add(position - origin);
        puffs.Add(new Vector2(opacity, pressure));
        puffs.Add(new Vector2(curl, clipFan ? 1f : 0f));
    }

    /// <summary>一起提交同层气团，保留外沿受已有气团遮挡和逐层叠色的方式。</summary>
    private void SubmitPuffs(PixelWorldCanvas layer, List<Vector2> puffs, Rect bounds, bool dust)
    {
        if (puffs.Count == 0) return;
        layer.SpellInk(PixelSpellInk.GustPuffs, bounds,
            new Vector4(forward.x, forward.y, Density, size),
            new Vector4(GustPalmCast.InnerRange * GustPalmCast.InnerRange, range * range,
                Mathf.Tan(halfAngle * Mathf.Deg2Rad), dust ? 1f : 0f), data: puffs);
    }

    /// <summary>用实际方向将沿向和横向的距离变为地图位置。</summary>
    /// <param name="depth">沿施放方向的距离。</param>
    /// <param name="across">向左的横向距离。</param>
    private Vector2 Point(float depth, float across) => origin + forward * depth + side * across;

    /// <summary>从正式扇面取一个外缘位置。</summary>
    /// <param name="lane">左右边之间的比例，取负一至一。</param>
    private Vector2 FanEdge(float lane)
    {
        float angle = halfAngle * lane * Mathf.Deg2Rad;
        return Point(range * Mathf.Cos(angle), range * Mathf.Sin(angle));
    }

    /// <summary>把地图位置转成向下计行的原版画布坐标。</summary>
    /// <param name="point">实际地面位置。</param>
    private Vector2 Canvas(Vector2 point) => new(size * .5f + (point.x - centre.x) * Density,
        size * .5f - (point.y - centre.y) * Density);

    /// <summary>同次施放收回两个画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
