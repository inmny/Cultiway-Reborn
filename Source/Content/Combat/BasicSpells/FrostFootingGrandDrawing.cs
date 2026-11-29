using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在成冰格上铺桥面、抬起冰坡，化开时剥落桥缘。</summary>
internal sealed class FrostFootingGrandDrawing : IDisposable
{
    /// <summary>每格像素数和两层画布的共同原点。</summary>
    private const int Density = 12, Size = 896;
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);
    /// <summary>每格冰梁外观的上限，桥端、冰坡与碎冰都留在画布内。</summary>
    private const float MaxScale = 9f;

    /// <summary>冰底、背光面、冰梁上表面和向光晶边。</summary>
    private const string Water = "#132940", Shadow = "#284366", Face = "#4C8EA8", Ice = "#80BAC7", Rim = "#CFECED";

    /// <summary>贴水浮梁与竖起晶鳍分层，留出中央踏板。</summary>
    private readonly PixelWorldCanvas basin, fins;
    /// <summary>在画布内沿着施术者来向的轴和垂直方向。</summary>
    private readonly Vector2 axis, side;
    /// <summary>本阵位的外观倍率与长成所用时间。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>长成后的画面交付一次，化冰时再更新。</summary>
    private bool settled;

    /// <summary>把浮梁与晶鳍都钉在实际冰格。</summary>
    /// <param name="parent">施放所属世界画层。</param>
    /// <param name="centre">实际浅水格中心。</param>
    /// <param name="direction">从施术者指向冰格的方向。</param>
    /// <param name="appearance">浮梁伸长和晶鳍抬起的配置。</param>
    internal FrostFootingGrandDrawing(Transform parent, Vector2 centre, Vector2 direction, SpellAppearance appearance)
    {
        this.appearance = appearance;
        axis = direction == Vector2.zero ? Vector2.right : new Vector2(direction.x, -direction.y);
        side = new Vector2(-axis.y, axis.x);
        basin = new PixelWorldCanvas(parent, "渡冰巨相 · 浮梁", RenderSortingLayerNames.Objects_4, -97, Size, Size, Density);
        fins = new PixelWorldCanvas(parent, "渡冰巨相 · 晶鳍", RenderSortingLayerNames.EffectsTop_5, 0, Size, Size, Density);
        basin.Place(centre, false);
        fins.Place(centre, false);
    }

    /// <summary>浅水暗纹向将结冰的位置收拢。</summary>
    /// <param name="progress">聚寒经过的比例。</param>
    internal void DrawGather(float progress)
    {
        basin.Clear();
        float width = Min(appearance.Target, MaxScale) * Lerp(12f, 29f, progress);
        float distance = Lerp(30f, 13f, progress);
        for (int bank = -1; bank <= 1; bank += 2)
        {
            Vector2 edge = Middle + bank * side * distance;
            basin.Bar(edge - axis * width, edge + axis * width, 3.5f, Water, .81f * progress);
            basin.Bar(edge - axis * (width * .52f), edge + axis * (width * .77f), 2f, Ice, .76f * progress);
            Vector2 lead = edge + axis * (width * .84f);
            basin.Bar(lead - side * (bank * 10f), lead + axis * 13f, 2.4f, Rim, .81f * progress);
        }
        basin.Publish();
    }

    /// <summary>桥面横向接合，根脚上方撑起冰坡。化冰时桥缘先裂，再分块滑落。</summary>
    /// <param name="age">成冰后经过的世界秒数。</param>
    /// <param name="remaining">离复水的世界秒数。</param>
    internal void DrawIce(float age, float remaining)
    {
        float scale = Min(appearance.At(age, appearance.Seconds), MaxScale);
        float form = appearance.Seconds > 0f ? Clamp01(age / appearance.Seconds) : 1f;
        float thaw = SmoothStep(0f, 1f, InverseLerp(.86f, 0f, remaining));
        bool stable = form >= 1f && thaw == 0f;
        if (stable && settled) return;
        settled = stable;

        float span = (7f + 34f * (scale - 1f)) * Lerp(1f, .55f, thaw);
        float halfWidth = (5f + 8f * (scale - 1f)) * Lerp(1f, .62f, thaw);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.55f, 1f, thaw));
        Vector2 low = side.y < 0f ? -side : side;
        Vector2 edge = low * halfWidth;
        Vector2 across = axis * span;
        Vector2 nearLeft = Middle - across + edge * .9f;
        Vector2 nearRight = Middle + across * 1.33f + edge * .77f;
        Vector2 farLeft = Middle - across * .88f - edge * .72f;
        Vector2 farRight = Middle + across * 1.17f - edge;
        Vector2 frontRim = Vector2.up * (3.2f * scale * (1f - thaw));

        basin.Clear();
        fins.Clear();
        basin.Poly(Water, .84f * opacity, farLeft, farRight, nearRight + frontRim * 1.4f, nearLeft + frontRim * 1.65f);
        basin.Poly(Shadow, .97f * opacity, nearLeft, nearRight, nearRight + frontRim * .8f, nearLeft + frontRim);
        basin.Poly(Face, .95f * opacity, farLeft, farRight, nearRight, nearLeft);
        basin.Poly(Ice, .92f * opacity, farLeft, farRight, Middle + across * .76f + edge * .36f,
            Middle - across * .79f + edge * .58f);
        Vector2 pathStart = Vector2.Lerp(farLeft, nearLeft, .67f);
        Vector2 pathEnd = Vector2.Lerp(farRight, nearRight, .67f);
        basin.Bar(pathStart, pathEnd, 8.5f, Shadow, .83f * opacity);
        basin.Bar(pathStart, pathEnd, 4.4f, Ice, .98f * opacity);
        basin.Bar(nearLeft, nearRight, 2.8f, Rim, .91f * opacity);

        for (int panel = -3; panel <= 4; panel++)
        {
            Vector2 anchor = Middle + across * (.24f * panel);
            Vector2 seam = anchor + edge * .44f + axis * 2f;
            basin.Bar(anchor - edge * .64f - axis * 3f, seam, 1.55f + 1.6f * thaw, Shadow, .86f * opacity);
            basin.Bar(seam, anchor + edge * .88f - axis * 4f, 1.1f + 2.2f * thaw, Water, .86f * opacity);
        }

        float rise = (scale - 1f) * 23f * SmoothStep(0f, 1f, InverseLerp(.24f, .90f, form)) * (1f - thaw);
        if (rise > .8f)
        {
            Vector2 back = Middle - edge * .57f;
            DrawSlope(back - across * .68f, span * .26f, rise * .48f, opacity);
            DrawSlope(back - across * .19f, span * .29f, rise * .83f, opacity);
            DrawSlope(back + across * .36f, span * .31f, rise, opacity);
            DrawSlope(back + across * .92f, span * .23f, rise * .54f, opacity);
        }
        if (thaw > 0f && thaw < 1f)
            DrawChips(nearLeft, nearRight, span, thaw);
        basin.Publish();
        fins.Publish();
    }

    /// <summary>用宽坡面和厚暗坡撑起长冰脊，桥心保留可见的平台。</summary>
    /// <param name="root">坡脚所在的桥面位置。</param>
    /// <param name="width">冰坡沿桥面铺开的半宽。</param>
    /// <param name="rise">冰坡最高处的像素高度。</param>
    /// <param name="opacity">复水前的可见程度。</param>
    private void DrawSlope(Vector2 root, float width, float rise, float opacity)
    {
        Vector2 foot = root - axis * width;
        Vector2 toe = root + axis * width * 1.16f + Vector2.up * (rise * .1f);
        Vector2 shoulder = root - axis * (width * .5f) - Vector2.up * (rise * .55f);
        Vector2 ridge = root + axis * (width * .28f) - Vector2.up * rise;
        Vector2 ridgeEnd = root + axis * (width * .85f) - Vector2.up * (rise * .79f);
        Vector2 cleft = root + axis * (width * .12f) - Vector2.up * (rise * .36f);
        fins.Poly(Shadow, .98f * opacity, foot, shoulder, ridge, ridgeEnd, toe);
        fins.Poly(Ice, .94f * opacity, shoulder, ridge, ridgeEnd, cleft);
        fins.Poly(Face, .95f * opacity, foot, shoulder, cleft, toe);
        fins.Bar(shoulder, ridge, 1.65f, Rim, .98f * opacity);
        fins.Bar(ridge, ridgeEnd, 1.6f, Rim, .94f * opacity);
        fins.Bar(cleft, toe, 1.45f, Water, .88f * opacity);
    }

    /// <summary>让水边剥落的厚冰块分别向外滑开，再没入水面。</summary>
    /// <param name="from">桥缘左端。</param>
    /// <param name="to">桥缘右端。</param>
    /// <param name="span">桥面像素半长。</param>
    /// <param name="thaw">化冰进度。</param>
    private void DrawChips(Vector2 from, Vector2 to, float span, float thaw)
    {
        for (int index = 0; index < 5; index++)
        {
            float split = InverseLerp(.05f * index, .72f + .06f * index, thaw);
            float opacity = SmoothStep(0f, 1f, InverseLerp(0f, .18f, split)) * (1f - SmoothStep(0f, 1f, split));
            float size = span * (.15f - .012f * index);
            Vector2 chip = Vector2.Lerp(from, to, .12f + .18f * index) +
                Vector2.up * (5f + (.23f * span + 3f * (index % 2)) * split) + axis * ((index - 2f) * 3f * split);
            Vector2 left = chip - axis * size, right = chip + axis * (size * .78f);
            Vector2 cap = chip - Vector2.up * (size * .7f);
            Vector2 bottom = chip + Vector2.up * (size * .56f);
            fins.Poly(Shadow, opacity, left, cap, right, bottom);
            fins.Poly(Ice, .96f * opacity, left, cap, right, chip + Vector2.up * (size * .14f));
            fins.Bar(left, cap, 1.2f, Rim, opacity);
        }
    }

    /// <summary>随临时冰面释放两层画布。</summary>
    public void Dispose()
    {
        basin.Dispose();
        fins.Dispose();
    }
}
