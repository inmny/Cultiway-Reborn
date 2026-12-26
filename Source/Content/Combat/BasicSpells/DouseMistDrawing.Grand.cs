using System.Collections.Generic;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class DouseMistDrawing
{
    /// <summary>用相连的九片水面画出有折角的整道瀑墙。</summary>
    private const int Folds = 9;

    /// <summary>只有要求放大的阵位才进入高幕画法。</summary>
    internal bool IsGrand => appearance.Target > 1f;

    /// <summary>水幕初现时主水脊离地的高度。</summary>
    internal float CrownHeight => 2.5f + .9f * Min(appearance.Target, 4f);

    /// <summary>整道水脊先张开，水墙下缘先着地，背水面仍保持可见的高度。</summary>
    /// <param name="drop">从成形到拍地的进度。</param>
    private void DrawGrandFall(float drop)
    {
        float grown = appearance.At(drop * DouseMistCast.DropTime, appearance.Seconds);
        float unfold = InverseLerp(1f, appearance.Target, grown);
        float spread = radius * Lerp(.54f + .19f * unfold, .98f, drop);
        float bottom = CrownHeight * .52f * (1f - drop * drop);
        float top = CrownHeight * Lerp(1f, .63f, drop);
        DrawGrandWall(spread, bottom, top, drop, 1f);
    }

    /// <summary>先画深色落影和后折，再画逆光水脊、厚水面和下滑的水纹。</summary>
    /// <param name="spread">当前水墙的横向半宽。</param>
    /// <param name="bottom">当前墙脚离地高度。</param>
    /// <param name="top">当前水脊离地高度。</param>
    /// <param name="phase">驱动水折与水纹的连续进度。</param>
    /// <param name="opacity">水墙的可见程度。</param>
    private void DrawGrandWall(float spread, float bottom, float top, float phase, float opacity)
    {
        Vector2 shadow = PixelAt(new Vector2(0f, -.28f), 0f);
        ground.Disc(shadow, spread * Density, radius * .63f * Density, "#192e45", .79f * opacity);
        float depth = top - bottom;
        for (int fold = 0; fold < Folds; fold++)
        {
            float left = 2f * fold / Folds - 1f;
            float right = 2f * (fold + 1) / Folds - 1f;
            Vector2 a = GrandShoulder(spread, left, phase);
            Vector2 b = GrandShoulder(spread, right, phase);
            Vector2 crest = PixelAt(a, top - .55f * Abs(left));
            Vector2 lip = PixelAt(b, top - .55f * Abs(right));
            Vector2 back = PixelAt(a + new Vector2(0f, .68f + .19f * Sin(left * 8f)), top + depth * .14f);
            Vector2 backEnd = PixelAt(b + new Vector2(0f, .68f + .19f * Sin(right * 8f)), top + depth * .14f);
            Vector2 foot = PixelAt(a * 1.04f + new Vector2(0f, -.34f), bottom);
            Vector2 toe = PixelAt(b * 1.04f + new Vector2(0f, -.34f), bottom);
            sheet.Poly("#193148", opacity, back, backEnd, toe, foot);
            sheet.Poly(fold % 3 == 0 ? "#276887" : "#397e9a", opacity, crest, lip, toe, foot);
            sheet.Poly("#659fb4", .93f * opacity, crest, lip, Vector2.Lerp(lip, toe, .55f),
                Vector2.Lerp(crest, foot, .74f));
            sheet.Poly("#97d3dc", opacity, back, backEnd, lip, crest);
            air.Bar(back, backEnd, 2.9f, "#1e3d58", opacity);
            air.Bar(back + Vector2.down, backEnd + Vector2.down, 1.65f, "#ecfff3", opacity);
            float slip = Repeat(phase * 1.12f + fold * .31f, 1f);
            Vector2 strand = Vector2.Lerp(crest, lip, .18f);
            Vector2 exit = Vector2.Lerp(foot, toe, .35f);
            air.Bar(Vector2.Lerp(strand, exit, slip * .59f), Vector2.Lerp(strand, exit, .38f + slip * .62f),
                fold % 3 == 0 ? 2.9f : 1.7f, "#c5eff0", opacity * (.83f - slip * .33f));
        }
    }

    /// <summary>让水脊弯向火场，从边翼到中央保留有折角的深浅面。</summary>
    /// <param name="spread">水脊当前半宽。</param>
    /// <param name="across">水脊上的位置，取值为负一到一。</param>
    /// <param name="phase">水脊当前的运动进度。</param>
    private Vector2 GrandShoulder(float spread, float across, float phase) => new(spread * across,
        radius * (.40f * across * across - .26f) + .16f * Sin(across * 10f - phase * 4f));

    /// <summary>水墙压成向外滚的低雾，真实熄火的格子另爆出高蒸汽。</summary>
    /// <param name="after">拍地后经过的世界秒数。</param>
    /// <param name="extinguished">真正灭火的格子中心。</param>
    private void DrawGrandBreak(float after, IReadOnlyList<Vector2> extinguished)
    {
        if (after < .35f)
        {
            float settle = SmoothStep(0f, 1f, after / .35f);
            DrawGrandWall(radius * Lerp(.98f, 1.02f, settle), 0f,
                CrownHeight * .63f * (1f - settle), 1f + after, 1f - settle);
        }

        for (int patch = 0; patch < 11; patch++)
        {
            float noise = PixelMotion.Noise(seed, patch + 60);
            float age = (after - .08f - .10f * noise) / Lerp(.69f, .91f, noise);
            if (age < 0f || age >= 1f) continue;
            float heading = (patch + noise * .29f) * Turn / 11f;
            Vector2 offset = Radial(heading) * (radius * Lerp(.40f, .98f, PixelMotion.EaseOut(age)));
            Vector2 foot = PixelAt(offset, 0f);
            Vector2 puff = PixelAt(offset, Lerp(.42f, .06f, age));
            float fade = (1f - age) * SmoothStep(0f, 1f, age * 9f);
            float width = Density * Lerp(.53f, 1.01f, age);
            ground.Disc(foot, width * 1.12f, width * .38f, "#274555", .81f * fade);
            air.Disc(puff, width, width * Lerp(.39f, .17f, age), "#587f91", .93f * fade);
            air.Disc(puff + new Vector2(width * .14f, -2f), width * .79f, width * .20f, "#cae5e3", .91f * fade);
        }

        for (int index = 0; index < extinguished.Count; index++)
            DrawGrandSteam(extinguished[index] - centre, index, after);
    }

    /// <summary>从实灭地块炸开三个错时起升的蒸汽瓣，随后分散变薄。</summary>
    /// <param name="offset">实际灭火格相对水幕中心的位置。</param>
    /// <param name="index">本次熄火点的稳定次序。</param>
    /// <param name="after">拍地后经过的世界秒数。</param>
    private void DrawGrandSteam(Vector2 offset, int index, float after)
    {
        float noise = PixelMotion.Noise(seed, 90 + index);
        for (int lobe = 0; lobe < 3; lobe++)
        {
            float age = (after - lobe * .04f) / Lerp(.55f, .78f, noise);
            if (age < 0f || age >= 1f) continue;
            float rise = PixelMotion.EaseOut(age);
            float opacity = (1f - SmoothStep(0f, 1f, (age - .28f) / .72f)) * Lerp(.71f, 1f, rise);
            float lift = .20f + rise * (2.62f - .48f * lobe);
            float drift = (lobe - 1f + .44f * (noise - .5f)) * rise * .61f;
            Vector2 puff = PixelAt(offset + Vector2.right * drift, lift);
            float width = Density * Lerp(.25f, .73f, rise) * (1f - .14f * lobe);
            air.Disc(puff, width, width * .91f, "#36576b", .95f * opacity);
            air.Disc(puff + new Vector2(-width * .14f, -width * .24f), width * .83f, width * .69f,
                lobe == 0 ? "#f4fff3" : "#c6dfdf", opacity);
        }
    }
}
