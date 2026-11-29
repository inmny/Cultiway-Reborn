using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿实际可达的枝线立起节节拱高的树脊，最前端仍落在真实的枝尖上。</summary>
internal sealed class ThornPierceGrandDrawing : IDisposable
{
    /// <summary>画布按远景所需的像素粒度铺开，预留树脊投影高度。</summary>
    private const int Density = 11;
    private const float HeightLimit = 11f;
    /// <summary>从背光树皮到新露出的断面用连续实色表现厚度。</summary>
    private const string Bark = "#422920", Shade = "#64412d", Skin = "#977147", Grain = "#d29958", Split = "#ffe3a3";
    /// <summary>画布、实际横纵轴、枝长和树皮脚印的半宽。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Vector2 forward, across;
    private readonly float reach, width, scatter;
    private readonly int size;
    /// <summary>巨相增长曲线和这一帧的投影中心。</summary>
    private readonly SpellAppearance look;
    private Vector2 centre, foot;

    /// <summary>枝尖实际触到人物或墙面的位置及对应时点。</summary>
    private readonly List<(Vector3 Point, float At)> touches = new(3);

    /// <summary>用实际枝身的尺寸来留画面空间。</summary>
    /// <param name="parent">当前施放的世界。</param>
    /// <param name="forward">出枝的地面方向。</param>
    /// <param name="across">枝身的地面横轴。</param>
    /// <param name="reach">没有障碍时的行程。</param>
    /// <param name="width">检查地形遮挡所用的枝身半宽。</param>
    /// <param name="scatter">木皮折落直至散尽的秒数。</param>
    /// <param name="look">本次巨相的增长曲线。</param>
    internal ThornPierceGrandDrawing(Transform parent, Vector2 forward, Vector2 across,
        float reach, float width, float scatter, SpellAppearance look)
    {
        this.forward = forward;
        this.across = across;
        this.reach = reach;
        this.width = width;
        this.look = look;
        this.scatter = scatter;
        size = 2 * CeilToInt((reach * .5f + HeightLimit * .5f + width + 2.4f) * Density);
        canvas = new PixelWorldCanvas(parent, "穿枝 · 连节树脊", RenderSortingLayerNames.Objects_4, -91,
            size, size, Density);
    }

    /// <summary>在已经确认的枝尖实际触点登记一处裂皮。</summary>
    /// <param name="point">枝尖实际接触面。</param>
    /// <param name="at">接触的施放时点。</param>
    internal void Touch(Vector3 point, float at) => touches.Add((point, at));

    /// <summary>先画贴地木皮，再从根到尖排树节。折断后树节往脚边压下，露出内部木茬。</summary>
    /// <param name="origin">真实枝根脚点。</param>
    /// <param name="front">地面上的实际前沿，已受障碍裁切。</param>
    /// <param name="time">本次施放已经过的世界秒数。</param>
    /// <param name="releasedAt">实际出枝时点。</param>
    /// <param name="brokenAt">实际折断时点。</param>
    /// <param name="blocked">前沿是否被障碍截住。</param>
    internal void Draw(Vector3 origin, float front, float time, float releasedAt, float brokenAt, bool blocked)
    {
        foot = origin;
        centre = foot + forward * (reach * .5f) + Vector2.up * (HeightLimit * .5f);
        canvas.Place(centre, false);
        canvas.Clear();
        const float root = ThornPierceCast.RootAt;
        if (releasedAt < 0f)
        {
            canvas.Poly(Bark, .84f, At(root, -width), At(root + 1.5f, -width * .6f),
                At(root + 2.1f, 0f), At(root + 1.2f, width), At(root, width));
            canvas.Bar(At(root, 0f), At(root + 1.7f, 0f), 2f, Grain, .9f);
        }
        else if (front > root + .035f)
        {
            float age = time - releasedAt;
            float collapse = brokenAt < 0f ? 0f : Clamp01((time - brokenAt) / scatter);
            float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.16f, 1f, collapse));
            float height = Clamp(look.At(age, look.Seconds) - 1f, 0f, HeightLimit);
            canvas.Poly(Bark, alpha * .82f, At(root, -width), At(front, -width * .8f),
                At(front, width * .8f), At(root, width));
            for (int edge = -1; edge <= 1; edge += 2)
                canvas.Bar(At(root, width * edge), At(front, width * .8f * edge), 1.6f, Grain, alpha * .9f);

            canvas.Poly(Grain, alpha, At(Max(root, front - 1.4f), -width * .68f),
                At(front, -width * .15f), At(front, width * .15f),
                At(Max(root, front - .7f), width * .62f));

            const int joints = 8;
            for (int layer = 0; layer < joints; layer++)
            {
                int index = forward.y > 0f ? joints - 1 - layer : layer;
                float from = Lerp(root, reach, index / (float)joints);
                if (front <= from + .035f) continue;
                float to = Min(front, Lerp(root, reach, (index + 1f) / joints));
                float fold = SmoothStep(0f, 1f, InverseLerp(index * .045f, .66f + index * .045f, collapse));
                float raised = height * Sin(PI * Mathf.Lerp(.18f, .92f, index / (float)(joints - 1))) *
                    SmoothStep(0f, 1f, InverseLerp(0f, 1.3f, front - from)) * (1f - fold);
                DrawJoint(from, to, raised, index, alpha, blocked && to >= front, fold);
            }
        }
        foreach (var touch in touches)
        {
            float progress = (time - touch.At) / .26f;
            if (progress < 0f || progress >= 1f) continue;
            Vector2 p = Project(touch.Point, touch.Point.z);
            Vector2 blade = new Vector2(forward.x, -forward.y) * Density;
            Vector2 side = new Vector2(across.x, -across.y) * Density;
            canvas.Poly(Split, 1f - progress, p + blade * .26f, p - blade * .85f + side * (.3f + progress * .7f),
                p - blade * .22f, p - blade * .7f - side * (.3f + progress * .7f));
        }
        canvas.Publish();
    }

    /// <summary>画出一节带倒刺的分层木皮，倒刺和断面都朝来路折回。</summary>
    /// <param name="from">这一节贴地的近端。</param>
    /// <param name="to">这一节贴地的末端。</param>
    /// <param name="rise">树皮拱起的高度。</param>
    /// <param name="index">用来交错鳞片和纹路的节号。</param>
    /// <param name="alpha">木皮当前的可见程度。</param>
    /// <param name="blunt">木头前端是否被挡面压钝。</param>
    /// <param name="collapse">折断后压低的进度。</param>
    private void DrawJoint(float from, float to, float rise, int index, float alpha, bool blunt, float collapse)
    {
        float crest = Lerp(from, to, .49f - .18f * collapse);
        float side = width * (index % 2 == 0 ? 1f : -1f);
        Vector2 heel = At(from, side * .85f), point = At(to, side * .5f, blunt ? rise * .17f : .12f);
        Vector2 crown = At(crest, side * .75f, rise * .82f);
        Vector2 barb = At(Lerp(from, to, .06f), side * .9f, rise);
        Vector2 back = At(Lerp(from, to, .35f), -side * .86f, rise * .5f);
        canvas.Poly(Bark, alpha, heel, back, barb, crown, point);
        canvas.Poly(Shade, alpha, heel, At(from, side, rise * .24f), crown, point);
        canvas.Poly(Skin, alpha, back, barb, crown, At(Lerp(from, to, .5f), side * .25f, rise * .34f));
        canvas.Poly(Grain, alpha, barb, crown, At(Lerp(from, to, .6f), side * .45f, rise * .53f),
            At(crest, side * .5f, rise * .66f));
        canvas.Bar(back, crown, 1.5f, Grain, alpha);
        canvas.Bar(At(crest, side * .8f, rise * .51f), point, .95f, Grain, alpha);
        for (int fiber = 1; fiber <= 3; fiber++)
        {
            float line = fiber * .16f;
            canvas.Bar(At(Lerp(from, to, line), -side * .5f, rise * (.36f + line * .47f)),
                At(Lerp(from, to, line + .26f), side * .70f, rise * (.19f + line * .42f)),
                .85f, fiber == 2 ? Grain : Shade, alpha);
        }
        if (blunt || collapse > 0f)
            canvas.Poly(Split, alpha, point, At(to, -side * .26f, rise * .16f),
                At(Lerp(from, to, .8f), side * .35f, rise * .36f));
    }

    /// <summary>以真实地面投影为基准，把高度抬到像素画布上。</summary>
    /// <param name="distance">沿枝线的地面距离。</param>
    /// <param name="side">沿地面横轴的偏移。</param>
    /// <param name="height">相对地面的离地高度。</param>
    private Vector2 At(float distance, float side, float height = 0f)
    {
        return Project(foot + forward * distance + across * side, height);
    }

    /// <summary>把接触点或树皮表面换算到同一像素画布。</summary>
    /// <param name="world">真实世界位置。</param>
    /// <param name="height">离地高度。</param>
    private Vector2 Project(Vector2 world, float height)
    {
        Vector2 point = world - centre;
        return new(size * .5f + point.x * Density, size * .5f - (point.y + height) * Density);
    }

    /// <summary>施放退场时归还专有树皮画层。</summary>
    public void Dispose() => canvas.Dispose();
}
