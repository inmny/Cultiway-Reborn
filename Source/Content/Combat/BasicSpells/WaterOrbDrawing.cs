using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用真实地面投影和离地高度画出水团、压扁的水面和碎滴。</summary>
internal sealed partial class WaterOrbDrawing : IDisposable
{
    /// <summary>每地块的像素数，以及足够容纳落点、水团和影子的画布宽度。</summary>
    private const int Density = 10, GiantCanvasSize = 8192;

    /// <summary>各图层的承载宽度与像素中心。</summary>
    private readonly int groundSize, airSize;
    private readonly Vector2 groundCentre, airCentre, shadowCentre;

    /// <summary>影子、落点提示和碎滴用的色板。</summary>
    private const string Shade = "#152938", Ink = "#123E58", Blue = "#207898",
        Pale = "#98E5EB", Glint = "#DEFEFA";

    /// <summary>开招时锁定的落点。</summary>
    private Vector2 landing;

    /// <summary>地面覆盖读取真实伤害半径，空中的水体由巨相外观决定。</summary>
    private readonly float radius;
    private readonly SpellAppearance appearance;

    /// <summary>成阵时浪头沿落点弧的法线压向岸边。</summary>
    private readonly Vector2 waveDirection;

    /// <summary>巨相多留一拍，让水冠从贴地推开到翻卷落回都能看清。</summary>
    internal float SplashDurationScale => appearance.Target > 1f ? 2.2f : 1f;

    /// <summary>从落点到出手时地面投影的偏移，聚水时随人物更新。</summary>
    private Vector2 launchOffset;

    /// <summary>地面提示沿用水伤的地图和任务边界。</summary>
    private Func<Vector2, bool> allows;

    /// <summary>使同次施放的水花在相邻帧保持连续。</summary>
    private readonly int seed;

    /// <summary>落点和影子画在脚边，水团和离地碎滴画在人物前层。</summary>
    private readonly PixelWorldCanvas ground, shadow, air;

    /// <summary>为一次施放建立独立画层。</summary>
    /// <param name="root">原版世界中的共用画层父物件。</param>
    /// <param name="landing">游戏受理时锁定的实际落点。</param>
    /// <param name="seed">本次施放独有的碎滴种子。</param>
    /// <param name="allows">判断地面点是否允许本次水弹作用。</param>
    /// <param name="radius">实际溅水半径，单位为地块。</param>
    /// <param name="appearance">水团与水冠的大小和长成速度。</param>
    /// <param name="waveDirection">巨相推浪的地图方向。</param>
    internal WaterOrbDrawing(Transform root, Vector2 landing, int seed, Func<Vector2, bool> allows,
        float radius, SpellAppearance appearance, Vector2 waveDirection)
    {
        this.landing = landing;
        this.seed = seed;
        this.allows = allows;
        this.radius = radius;
        this.appearance = appearance;
        this.waveDirection = waveDirection;
        groundSize = 2 * CeilToInt(radius * Density) + 6;
        airSize = appearance.Target > 1f ? GiantCanvasSize : 56;
        int shadowSize = appearance.Target > 1f ? GiantCanvasSize : 24;
        groundCentre = Vector2.one * (groundSize * .5f);
        airCentre = Vector2.one * (airSize * .5f);
        shadowCentre = Vector2.one * (shadowSize * .5f);
        ground = new PixelWorldCanvas(root, "水弹 · 落点", RenderSortingLayerNames.Objects_4, -104,
            groundSize, groundSize, Density);
        shadow = new PixelWorldCanvas(root, "水弹 · 投影", RenderSortingLayerNames.Objects_4, -103,
            shadowSize, shadowSize, Density);
        air = new PixelWorldCanvas(root, "水弹 · 水团", RenderSortingLayerNames.EffectsTop_5, 1,
            airSize, airSize, Density);
        ground.Place(landing, false);
    }

    /// <summary>把落点、脚下投影和高处水团分开绘制。临落前把水团拉成长滴。</summary>
    /// <param name="foot">水团此时在地面上的实际投影。</param>
    /// <param name="height">水团底部离实际地面的高度。</param>
    /// <param name="direction">本次水团移动的地图方向。</param>
    /// <param name="gather">聚水进度。</param>
    /// <param name="flight">离手后飞行进度，聚水时为零，触地前小于一。</param>
    /// <param name="elapsed">从本阵位起手算起的世界秒数。</param>
    internal void Airborne(Vector2 foot, float height, Vector2 direction, float gather, float flight, float elapsed = 0f)
    {
        ground.Clear();
        shadow.Clear();
        air.Clear();

        DrawWarning(Lerp(.45f, .79f, gather) + .11f * flight);
        if (appearance.Target > 1f) DrawGrandWarning(gather, flight);
        ground.Disc(groundCentre, 1.6f, 1.2f, Ink, .55f);
        ground.Box(groundCentre.x, groundCentre.y, 1f, 1f, Pale, .84f);

        float size = Lerp(.26f, 1f, SmoothStep(0f, 1f, gather));
        float giant = VisualAt(elapsed);
        float breadth = size * Pow(giant, .93f);
        float high = InverseLerp(0f, 3.5f, height);
        shadow.Place(foot, false);
        shadow.Disc(shadowCentre, breadth * Lerp(5.5f, 7.6f, high), breadth * Lerp(2.3f, 3.9f, high),
            Shade, size * Lerp(.48f, .19f, high));
        shadow.Disc(shadowCentre, breadth * Lerp(3.9f, 4.8f, high), breadth * 1.55f,
            Shade, size * Lerp(.43f, .14f, high));

        float fall = SmoothStep(0f, 1f, InverseLerp(.59f, .94f, flight));
        float crest = Sin(PI * flight);
        float roll = Sin(2f * PI * flight);
        float width = Lerp(6.9f + crest + .55f * roll, 5.2f, fall) * breadth;
        float length = Lerp(6.1f - .85f * crest - .44f * roll, 11.7f, fall) * size * Pow(giant, .94f);
        float bend = direction.x * Lerp(1.7f * roll, -1.55f, fall) * breadth;
        Vector2 tip = foot + Vector2.up * height;
        if (flight == 0f) RememberLaunch(foot);
        Vector2 approach = launchOffset + Vector2.up * (height / (1f - flight));
        Vector2 tail = Vector2.Lerp(Vector2.up, approach.normalized, fall).normalized;
        air.Place(tip + tail * (length / Density), false);
        DrawOrb(width, length, tail, bend, fall, 1.6f * gather + 7f * flight);
        if (giant > 1f) DrawGrandBody(width, length, tail, 1.6f * gather + 7f * flight);

        ground.Publish();
        shadow.Publish();
        air.Publish();
    }

    /// <summary>在开始飞行时记下实际出手投影，供临落时的水滴朝向使用。</summary>
    /// <param name="foot">出手位置的地面投影。</param>
    internal void RememberLaunch(Vector2 foot) => launchOffset = foot - landing;

    /// <summary>将接地水花放在已经确认的触点。</summary>
    /// <param name="foot">水团触地的位置。</param>
    /// <param name="groundArea">触地时经过障碍裁剪的溅射范围。</param>
    internal void PlaceSplash(Vector2 foot, Cultiway.Core.Skills.Spells.SpellGroundFootprint? groundArea)
    {
        if (groundArea is { Cells: not null } area) allows = point => SkillV4.WorldSpellEffects.IncludesGround(area, point);
        landing = foot;
        ground.Place(foot, false);
    }

    /// <summary>沿滴尖到滴尾画水团，水流经过的水身会鼓起，下坠时滴尖收窄。</summary>
    /// <param name="width">水团像素半宽。</param>
    /// <param name="length">沿水滴长轴的像素半长。</param>
    /// <param name="tail">由实际滴尖指向滴尾的方向。</param>
    /// <param name="bend">水团腹部向侧面鼓出的像素数。</param>
    /// <param name="fall">临落前水滴拉长的程度。</param>
    /// <param name="flow">随施放进度变化的内层水流相位。</param>
    private void DrawOrb(float width, float length, Vector2 tail, float bend, float fall, float flow)
    {
        int reach = CeilToInt(length + width * 1.45f + Abs(bend));
        int first = airSize / 2 - reach;
        int last = airSize / 2 + reach;
        air.SpellInk(PixelSpellInk.WaterOrb, new Rect(first, first, last - first, last - first),
                new Vector4(airCentre.x, airCentre.y, tail.x, tail.y), new Vector4(width, length, bend, fall),
                new Vector4(flow, airSize));
    }

    /// <summary>沿真实作用范围勾出接地前的提示。</summary>
    /// <param name="opacity">提示当前的可见程度。</param>
    private void DrawWarning(float opacity)
    {
        float phase = PixelMotion.Noise(seed, 2);
        const float width = .21f;
        ground.SpellInk(PixelSpellInk.WaterOrbRim, new Rect(0, 0, groundSize, groundSize),
                new Vector4(groundCentre.x, Density, radius, width), new Vector4(phase, opacity));
        ground.CutTiles(landing, allows);
    }

    /// <summary>触地先压亮水片，随后让白沫贴地散开，最后只剩落下的碎滴。</summary>
    /// <param name="age">从实际触地算起的世界秒数。</param>
    /// <param name="direction">水团触地前的地图方向。</param>
    /// <param name="elapsed">从本阵位起手算起的世界秒数。</param>
    /// <returns>本帧水冠最高处的离地高度，单位为地块。</returns>
    internal float Landed(float age, Vector2 direction, float elapsed)
    {
        if (age == 0f)
        {
            shadow.Clear();
            shadow.Publish();
            air.Place(landing, false);
        }
        ground.Clear();
        air.Clear();

        float splashAge = age / SplashDurationScale;
        DrawSplashSheet(splashAge, direction);
        Vector2 forward = new(direction.x, -direction.y);
        float giant = VisualAt(elapsed);
        Vector2 crownForward = waveDirection == Vector2.zero ? forward : new(waveDirection.x, -waveDirection.y);
        float crown = giant > 1f ? DrawCrowns(splashAge, crownForward, giant) : 0f;
        int drops = appearance.Target > 1f ? 18 : 9;
        for (int index = 0; index < drops; index++)
            DrawDrop(splashAge, forward, index, drops);

        ground.CutTiles(landing, allows);
        ground.Publish();
        air.Publish();
        return crown;
    }

    /// <summary>水团撞上屏障后只在真实触点散成碎滴，清掉原落点的提示。</summary>
    /// <param name="point">挡面上的实际触点和离地高度。</param>
    /// <param name="direction">水团被挡下前的方向。</param>
    /// <param name="progress">碎水从撞上到散尽的进度。</param>
    internal void Blocked(Vector3 point, Vector2 direction, float progress)
    {
        ground.Clear();
        shadow.Clear();
        air.Clear();
        air.Place((Vector2)point + Vector2.up * point.z, false);
        float fade = 1f - progress;
        Vector2 away = new(-direction.x, direction.y);
        air.Disc(airCentre, 3.8f * fade, 4.7f * fade, Glint, .9f * fade);
        for (int index = 0; index < 7; index++)
        {
            float angle = 2f * PI * PixelMotion.Noise(seed, index + 120);
            Vector2 drift = new(Cos(angle), Sin(angle));
            Vector2 drop = airCentre + (away * .52f + drift) * (3.5f + 10f * progress);
            air.Disc(drop, 1.15f * fade, 1.4f * fade, index % 2 == 0 ? Pale : Blue, .92f * fade);
        }
        ground.Publish();
        shadow.Publish();
        air.Publish();
    }

    /// <summary>从接触处推出一层薄水。水片从内向外、分几处裂开，空的像素直接露出地面。</summary>
    /// <param name="age">触地以后经过的秒数。</param>
    /// <param name="direction">水团触地前的地图方向。</param>
    private void DrawSplashSheet(float age, Vector2 direction)
    {
        if (age >= .30f) return;
        float spread = PixelMotion.EaseOut(InverseLerp(0f, .20f, age));
        float opening = SmoothStep(0f, 1f, InverseLerp(.027f, .173f, age));
        float breakup = InverseLerp(.092f, .23f, age);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.13f, .30f, age));
        float flash = 1f - InverseLerp(0f, .061f, age);
        float flatten = Lerp(2.38f, 1.52f, spread);
        float phase = PixelMotion.Noise(seed, 29) * 2f * PI;
        float scale = radius / WaterOrbCast.Radius;
        float reach = Lerp(8.5f, 14.4f, spread) * scale;
        float limit = radius * Density;
        ground.SpellInk(PixelSpellInk.WaterOrbLanding, new Rect(0, 0, groundSize, groundSize),
                new Vector4(groundCentre.x, limit, direction.x, direction.y),
                new Vector4(flatten, phase, reach, Lerp(.9f, 2.5f, spread) * scale),
                new Vector4(opening, breakup, opacity, flash));
    }

    /// <summary>碎滴从白沫边缘飞出，随后随重力落回地面，只在脚点留下短促反光。</summary>
    /// <param name="age">触地以后经过的秒数。</param>
    /// <param name="forward">来向在画布上的投影。</param>
    /// <param name="index">碎滴在本次施放中的固定序号。</param>
    /// <param name="count">这次水弹飞出的碎滴总数。</param>
    private void DrawDrop(float age, Vector2 forward, int index, int count)
    {
        int key = 64 + index * 5;
        float delay = Lerp(.068f, .118f, PixelMotion.Noise(seed, key));
        float life = Lerp(.16f, .235f, PixelMotion.Noise(seed, key + 1));
        float progress = (age - delay) / life;
        if (progress < 0f || progress > 1.22f) return;

        float angle = (index + PixelMotion.Noise(seed, key + 2) * .72f) * (2f * PI / count);
        Vector2 outward = (new Vector2(Cos(angle), Sin(angle)) + forward * .27f).normalized;
        float scale = radius / WaterOrbCast.Radius;
        float reach = Lerp(11.8f * scale, (radius - .12f) * Density, PixelMotion.Noise(seed, key + 3));
        Vector2 end = outward * reach;
        if (!allows(landing + new Vector2(end.x, -end.y) / Density)) return;

        if (progress >= 1f)
        {
            Vector2 spot = groundCentre + end;
            float fade = 1f - InverseLerp(1f, 1.22f, progress);
            ground.Disc(spot, 1.25f, .80f, Ink, .67f * fade);
            ground.Box(spot.x, spot.y, 1f, 1f, Pale, .80f * fade);
            return;
        }

        Vector2 start = new Vector2(outward.x * 9.6f, outward.y * 6.3f) * scale;
        float peak = Lerp(3.2f, 6.9f, PixelMotion.Noise(seed, key + 4));
        float height = (1.15f + 4f * peak * progress) * (1f - progress);
        Vector2 bead = airCentre + Vector2.Lerp(start, end, progress) - Vector2.up * height;
        Vector2 velocity = end - start + Vector2.up * (1.15f + 4f * peak * (2f * progress - 1f));
        float size = (index % 3 == 0 ? 1.7f : 1.15f) * Lerp(1f, .65f, progress);
        air.Bar(bead - velocity.normalized * (1.75f * size), bead, size * .51f, Blue, .84f);
        air.Disc(bead, size, size * .83f, Ink, .95f);
        air.Box(bead.x - .6f, bead.y - .6f, size, 1f, progress < .65f ? Glint : Pale);
    }

    /// <summary>由本次施放统一回收画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        shadow.Dispose();
        air.Dispose();
    }
}
