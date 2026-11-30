using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>暖褐的低砂片及错时落下的粗砂，只读取施放时点和地面遮挡。</summary>
internal sealed class SandSprayDrawing : IDisposable
{
    /// <summary>每格像素数。</summary>
    private const int Density = 12;

    /// <summary>独立地面影和砂片的暗缘、本色、受光面。</summary>
    private const string Shadow = "#3A2920", Rim = "#64402A", Sand = "#A86D3D", Glint = "#C38A52", Light = "#DAA366";

    /// <summary>砂片展开的早晚、方向、最远处、宽度和前后厚度各有差别。</summary>
    private static readonly (float Angle, float Delay, float Reach, float Width, float Depth)[] Sheets =
    [
        (-28f, .18f, 3.74f, 9f, 1.36f),
        (-15f, .07f, 3.89f, 13f, 2.32f),
        (0f, 0f, 4f, 12f, 1.98f),
        (14f, .20f, 3.84f, 11f, 2.14f),
        (27f, .30f, 3.69f, 10f, 1.71f)
    ];

    /// <summary>固定地图支点、朝向、横向和世界像素对齐后的画布中心。</summary>
    private Vector2 origin, forward, across, centre;

    /// <summary>本次出手固定的细节种子。</summary>
    private readonly int seed;

    /// <summary>砂片和粗砂共用的张角、落距与画布尺寸。</summary>
    private readonly float spread, reachScale;
    private readonly int size;

    /// <summary>只用于巨相卷砂的增长曲线。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>原版人物下的低影和脚前材料分开提交。</summary>
    private readonly PixelWorldCanvas ground, material;

    /// <summary>离地砂脊单独成层，按砂脊脚点判断墙挡。</summary>
    private readonly PixelWorldCanvas crest;

    /// <summary>为一发扬砂准备原版两层画布。</summary>
    /// <param name="root">本次施放所属的原版画层根。</param>
    /// <param name="origin">施术者脚下固定点。</param>
    /// <param name="forward">已经锁定的抛砂方向。</param>
    /// <param name="seed">只影响画面的单次施放种子。</param>
    /// <param name="spread">相对原版砂扇的张角倍率。</param>
    /// <param name="reachScale">相对原版砂扇的落距倍率。</param>
    /// <param name="appearance">卷砂巨相的高度和增长时间。</param>
    internal SandSprayDrawing(Transform root, Vector2 origin, Vector2 forward, int seed, float spread, float reachScale,
        SpellAppearance appearance)
    {
        this.seed = seed;
        this.spread = spread;
        this.reachScale = reachScale;
        this.appearance = new SpellAppearance(Mathf.Min(appearance.Target, 4.2f), appearance.Seconds);
        float footprint = spread > 1f ? 84f : 72f * reachScale;
        size = Mathf.CeilToInt(footprint + 48f * Mathf.Max(0f, this.appearance.Target - 1f));
        ground = new PixelWorldCanvas(root, "扬砂 · 低影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        material = new PixelWorldCanvas(root, "扬砂 · 砂扇", RenderSortingLayerNames.EffectsTop_5, 0, size, size, Density);
        if (appearance.Target > 1f)
            crest = new PixelWorldCanvas(root, "扬砂 · 卷砂脊", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        Place(origin, forward);
    }

    internal void Place(Vector3 point, Vector2 direction)
    {
        origin = point;
        forward = direction;
        across = new Vector2(-forward.y, forward.x);
        Vector2 anchor = (origin + forward * (2f * reachScale)) * Density;
        centre = new Vector2(Mathf.Round(anchor.x), Mathf.Round(anchor.y)) / Density;
        Vector2 display = centre + Vector2.up * point.z;
        ground.Place(display, false);
        material.Place(display, false);
        crest?.Place(display, false);
    }

    /// <summary>画出仍成片的砂层，再补上已脱离主体的粗砂和短弧，最后按实墙裁掉遮住的部分。</summary>
    /// <param name="travel">从出手到主层到达的进度。</param>
    /// <param name="after">到达后经过的世界秒数，负值表示仍在展开。</param>
    /// <param name="walls">本次实际参与遮挡的地图格。</param>
    /// <param name="exposed">卷起的砂下方是否仍处于墙前。</param>
    internal void Draw(float travel, float after, IReadOnlyList<Vector2Int> walls, Func<Vector2, bool> exposed)
    {
        ground.Clear();
        material.Clear();
        for (int index = 0; index < Sheets.Length; index++) DrawSheet(index, travel, after);
        for (int index = 0; index < 24; index++) DrawGrain(index, travel, after);
        if (walls.Count != 0)
        {
            ground.CutBehindWalls(origin, walls);
            material.CutBehindWalls(origin, walls);
        }
        ground.Publish();
        material.Publish();
        if (crest == null) return;
        crest.Clear();
        for (int index = 0; index < 16; index++)
            DrawCrest(index, travel, after, exposed);
        crest.Publish();
    }

    /// <summary>沿贴地砂扇的前缘逐段卷起深色厚面，顶部折回再分成重砂落下。</summary>
    /// <param name="index">从一侧数起的砂脊段。</param>
    /// <param name="travel">离地砂扇向前推进的比例。</param>
    /// <param name="after">主层到达后的时间。</param>
    /// <param name="exposed">检查这段砂脊脚下是否被墙挡。</param>
    private void DrawCrest(int index, float travel, float after, Func<Vector2, bool> exposed)
    {
        float angle = -32f + index * (64f / 15f);
        float rise = Mathf.InverseLerp(.12f + .20f * Mathf.Abs(angle) / 32f, 1f, travel);
        float collapse = Mathf.Clamp01(after / Mathf.Lerp(.31f, .46f, Noise(index + 90)));
        if (rise <= 0f || collapse >= 1f) return;

        float reach = Mathf.Lerp(.65f, Mathf.Lerp(3.62f, 3.96f, Noise(index + 96)), rise * (2f - rise));
        if (!exposed(Foot(reach, angle - 2.2f)) || !exposed(Foot(reach, angle + 2.2f))) return;

        float growth = appearance.At(SandSprayCast.CrestTravel * travel + Mathf.Max(0f, after), appearance.Seconds);
        float height = Density * (growth - 1f) * Mathf.Lerp(1.7f, 2.3f, Noise(index + 120)) *
            rise * (1f - collapse * collapse);
        float opacity = Mathf.Clamp01(5f * rise) * (1f - collapse);
        Vector2 left = Mark(reach - .42f, angle - 2.7f);
        Vector2 right = Mark(reach, angle + 2.7f);
        Vector2 curl = Mark(reach - .91f - .82f * collapse, angle) + Vector2.down * height;
        Vector2 shoulder = Mark(reach - .42f, angle + 2.6f) + Vector2.down * (.72f * height);
        Vector2 root = Mark(Mathf.Max(.35f, reach - 1.6f), angle);

        crest.Poly(Rim, opacity, root, left, Mark(reach - .10f, angle - 2.2f) + Vector2.down * (.48f * height),
            curl, shoulder, right);
        crest.Poly(Sand, opacity, Vector2.Lerp(left, curl, .18f), curl, shoulder,
            Vector2.Lerp(right, shoulder, .28f));
        crest.Poly(index % 3 == 0 ? Light : Glint, opacity,
            Vector2.Lerp(left, curl, .68f), curl, shoulder, Vector2.Lerp(right, shoulder, .74f));
        crest.Poly(Glint, .82f * opacity,
            Vector2.Lerp(root, curl, .23f), Vector2.Lerp(root, curl, .65f),
            Vector2.Lerp(right, shoulder, .61f), Vector2.Lerp(right, shoulder, .46f));
        for (int rib = 1; rib <= 4; rib++)
        {
            float level = .19f * rib;
            Vector2 from = Vector2.Lerp(left, curl, level);
            Vector2 to = Vector2.Lerp(right, shoulder, level + .08f);
            Vector2 bend = Vector2.Lerp(from, to, .42f) + Vector2.down * (height * .06f);
            crest.Bar(from, bend, 1.4f, Rim, .62f * opacity);
            crest.Bar(bend, to, 1.4f, Sand, .81f * opacity);
        }

        for (int grain = 0; grain < 3; grain++)
        {
            int sample = 150 + 3 * index + grain;
            float fall = Mathf.Clamp01(collapse - .14f * grain);
            if (fall <= 0f) continue;
            Vector2 grit = Mark(reach - .22f + fall * .15f, angle + Mathf.Lerp(-2.8f, 2.8f, Noise(sample))) +
                Vector2.down * (height * (1f - fall * fall) * (.72f + .14f * grain));
            crest.Box(grit.x, grit.y, grain == 0 ? 3f : 2f, 2f, grain == 0 ? Rim : Sand, opacity);
        }
    }

    /// <summary>砂片沿不同方向张开，暗缘包住断开的暖色亮面，末段从根部收短。</summary>
    /// <param name="index">从左缘到右缘的砂片编号。</param>
    /// <param name="travel">主体前进的进度。</param>
    /// <param name="after">主层到达后经过的世界秒数。</param>
    private void DrawSheet(int index, float travel, float after)
    {
        var sheet = Sheets[index];
        float run = Mathf.InverseLerp(sheet.Delay, 1f, travel);
        if (run <= 0f) return;
        float crumbling = Mathf.Clamp01(after / (.095f + .044f * Noise(index)));
        if (crumbling >= 1f) return;

        float front = Mathf.Lerp(.53f, sheet.Reach, run * (1.75f - .75f * run));
        float depth = Mathf.Lerp(.32f, sheet.Depth, run) * (1f - .73f * crumbling);
        float back = Mathf.Max(.26f, front - depth);
        float span = front - back;
        float width = sheet.Width * Mathf.Lerp(.35f, 1f, run) * (1f - .45f * crumbling);
        float angle = sheet.Angle * Mathf.Lerp(.54f, 1f, run) + Mathf.Sign(sheet.Angle) * crumbling * 2f;
        float tilt = (Noise(index + 7) - .5f) * .64f;
        float notch = Mathf.Lerp(.14f, .31f, Noise(index + 14));
        float height = (.08f + .23f * Mathf.Sin(Mathf.PI * (.14f + .72f * run))) * (1f - .65f * crumbling);
        float opacity = Mathf.Clamp01(run * 6f) * (1f - crumbling * crumbling);

        var outline = new[]
        {
            Mark(back, angle - .19f * width), Mark(front - .65f * span, angle - .84f * width),
            Mark(front - .27f * span, angle - width), Mark(front - .08f * span, angle - .62f * width),
            Mark(front - notch * span, angle + (tilt - .23f) * width), Mark(front, angle + tilt * width),
            Mark(front - .10f * span, angle + (tilt + .31f) * width), Mark(front - .29f * span, angle + .76f * width),
            Mark(front - .54f * span, angle + .63f * width), Mark(back + .16f * span, angle + .32f * width)
        };
        ground.Poly(Shadow, .28f * opacity, outline);
        Vector2 lift = Vector2.down * (height * Density);
        for (int vertex = 0; vertex < outline.Length; vertex++) outline[vertex] += lift;
        material.Poly(Rim, opacity, outline);

        material.Poly(Sand, opacity, Mark(back + .17f * span, angle - .10f * width) + lift,
            Mark(front - .48f * span, angle - .68f * width) + lift, Mark(front - .15f * span, angle - .49f * width) + lift,
            Mark(front - (notch + .04f) * span, angle + (tilt - .23f) * width) + lift,
            Mark(front - .08f * span, angle + tilt * width) + lift, Mark(front - .28f * span, angle + .53f * width) + lift,
            Mark(front - .55f * span, angle + .39f * width) + lift);

        material.Poly(index is 0 or 4 ? Glint : Light, opacity, Mark(front - .66f * span, angle - .32f * width) + lift,
            Mark(front - .42f * span, angle - .57f * width) + lift,
            Mark(front - (notch + .14f) * span, angle + (tilt - .12f) * width) + lift,
            Mark(front - .49f * span, angle + .21f * width) + lift, Mark(front - .59f * span, angle - .12f * width) + lift);
        Vector2 brightGrit = Mark(front - .19f * span, angle + (tilt + .25f) * width) + lift;
        if (run > .55f && crumbling < .67f) material.Box(brightGrit.x, brightGrit.y, 1f, 1f, Glint, opacity);
    }

    /// <summary>少量粗砂先脱离砂片，随后有一拨从宽边往外落下。</summary>
    /// <param name="index">为每粒粗砂固定形状和轨迹的编号。</param>
    /// <param name="travel">主体前进的进度。</param>
    /// <param name="after">主层到达后经过的世界秒数。</param>
    private void DrawGrain(int index, float travel, float after)
    {
        int sample = 30 + index * 7;
        bool scatter = index >= 12;
        float sinceRelease = SandSprayCast.Travel * travel + Mathf.Max(0f, after);
        float age = scatter ? after - .047f * Noise(sample) : sinceRelease - Mathf.Lerp(.045f, .12f, Noise(sample));
        float flight = Mathf.Lerp(.13f, .24f, Noise(sample + 1));
        if (age < 0f || age >= flight) return;
        float run = age / flight;
        float drift = Noise(sample + 2) * 2f - 1f;
        float angle = drift * Mathf.Lerp(scatter ? 29f : 19f, 35f, run);
        float start = scatter ? Mathf.Lerp(2.66f, 3.38f, Noise(sample + 3)) : Mathf.Lerp(.66f, 1.51f, Noise(sample + 3));
        float reach = Mathf.Lerp(scatter ? 3.51f : 2.68f, 3.98f, Noise(sample + 4));
        float height = Mathf.Lerp(.15f, .39f, Noise(sample + 5)) * 4f * run * (1f - run);
        float distance = Mathf.Lerp(start, reach, run * (1.65f - .65f * run));
        Vector2 foot = Mark(distance, angle);
        Vector2 crest = foot + Vector2.down * (height * Density);
        float opacity = 1f - Mathf.InverseLerp(.70f, 1f, run);
        float size = index % 3 == 0 && run < .76f ? 2f : 1f;

        if (index % 5 == 0 && run is > .18f and < .72f)
        {
            Vector2 tail = Mark(distance - .18f, angle - drift * 2f) + Vector2.down * (height * Density * .85f);
            material.Bar(tail, crest, .56f, Sand, .66f * opacity);
        }
        ground.Box(foot.x, foot.y, size, 1f, Shadow, .30f * opacity);
        material.Box(crest.x, crest.y, size + 1f, size, Rim, opacity);
        material.Box(crest.x, crest.y - 1f, size, 1f, index % 3 == 0 ? Light : Sand, opacity);
    }

    /// <summary>把距脚下的距离和偏角转成原版画布坐标。</summary>
    /// <param name="distance">到施术者脚下的地图距离。</param>
    /// <param name="angle">相对出手方向的偏角。</param>
    private Vector2 Mark(float distance, float angle)
    {
        Vector2 delta = (Foot(distance, angle) - centre) * Density;
        return new Vector2(size * .5f + delta.x, size * .5f - delta.y);
    }

    /// <summary>从实际出手方向得到砂片下方的地图位置。</summary>
    /// <param name="distance">未应用落距倍率前到脚下的距离。</param>
    /// <param name="angle">未应用张角倍率前相对出手方向的偏角。</param>
    private Vector2 Foot(float distance, float angle)
    {
        float radians = angle * spread * Mathf.Deg2Rad;
        Vector2 radial = forward * Mathf.Cos(radians) + across * Mathf.Sin(radians);
        return origin + distance * reachScale * radial;
    }

    /// <summary>从固定种子取可重放的画面变化。</summary>
    /// <param name="sample">独立变化的序号。</param>
    private float Noise(int sample) => PixelMotion.Noise(seed, sample);

    /// <summary>回收本次地影和砂片的两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        material.Dispose();
        crest?.Dispose();
    }
}
