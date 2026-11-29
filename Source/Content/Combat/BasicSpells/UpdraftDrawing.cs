using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>脚下的暗影留在地面，风的亮芯从平伏收紧到空中，随后先行散开。</summary>
internal sealed class UpdraftDrawing : IDisposable
{
    /// <summary>以半格八个像素画短柱，画布中心就是实际脚点。</summary>
    private const int Size = 40, GrandWidth = 736, GrandHeight = 640, Density = 16;
    private const float MaxGrandScale = 28f;
    private readonly Vector2 center;

    /// <summary>巨相在同样的像素密度上另画宽风带。记录本次最大展开大小，供落地尘环使用。</summary>
    private readonly SpellAppearance appearance;
    private readonly bool grand;
    private float largestScale = 1f;

    /// <summary>风带的暗缘、冷色主体、透亮边以及落地浅尘。</summary>
    private const string Shadow = "#212C35", Deep = "#344D5C", Wind = "#699497",
        Lit = "#B1D8CC", Core = "#E1EEE1", DustDark = "#5D5B4E", DustLight = "#B6AE91";

    /// <summary>两层都在人后，人物整张贴图始终可见。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>建立两张随施放回收的原版透明画布。</summary>
    /// <param name="root">共用世界效果的根节点。</param>
    /// <param name="appearance">本阵位的外观大小和增长曲线。</param>
    internal UpdraftDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        grand = appearance.Target > 1f;
        int width = grand ? GrandWidth : Size;
        int height = grand ? GrandHeight : Size;
        center = new Vector2(width, height) * .5f;
        ground = new PixelWorldCanvas(root, "升风 · 脚下", RenderSortingLayerNames.Objects_4, -108, width, height, Density);
        air = new PixelWorldCanvas(root, "升风 · 风柱", RenderSortingLayerNames.Objects_4, -62, width, height, Density);
    }

    /// <summary>两股短气流沿地面错开合拢，逐步露出压扁的亮缘。</summary>
    /// <param name="foot">这帧被点选人物的真实脚点。</param>
    /// <param name="width">从原版体型取得的画面宽度。</param>
    /// <param name="progress">聚风进度。</param>
    /// <param name="elapsed">本阵位已经持续的世界秒数。</param>
    internal void Gather(Vector2 foot, float width, float progress, float elapsed)
    {
        Place(foot);
        if (grand)
        {
            float span = GrandSpan(width, elapsed);
            float alpha = SmoothStep(0f, 1f, progress);
            DrawGroundSpokes(span, progress * 3.4f, alpha, false);
            Publish();
            return;
        }

        float radius = width * Density * Lerp(1.10f, .80f, progress);
        float opacity = SmoothStep(0f, .90f, progress);
        ground.Disc(center, radius * .64f, radius * .27f, Shadow, opacity * .47f);
        Ribbon(ground, center - Vector2.up, radius, .36f, 2.9f + progress * 2.6f, 1.9f, 1.3f, opacity, Wind);
        Ribbon(ground, center + Vector2.up, radius * 1.12f, .27f, .21f + progress * 2.2f, 1.7f, 1.55f, opacity, Lit);
        Publish();
    }

    /// <summary>地面留下暗影，沿实际离地高度铺出窄腰和交替出光的短风带。</summary>
    /// <param name="foot">送力时固定的真实地面点。</param>
    /// <param name="width">从原版体型取得的画面宽度。</param>
    /// <param name="height">原版人物此刻真正离地的高度。</param>
    /// <param name="progress">本次共用起落的进度。</param>
    /// <param name="elapsed">本阵位已经持续的世界秒数。</param>
    internal void Flight(Vector2 foot, float width, float height, float progress, float elapsed)
    {
        Place(foot);
        if (grand)
        {
            DrawGrandFlight(GrandSpan(width, elapsed), height, progress);
            Publish();
            return;
        }

        float radius = width * Density * .78f;
        float rise = height * Density;
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.53f, .78f, progress));
        float shift = (Sin(progress * 11f + .4f) * .28f - .16f) * radius;
        ground.Disc(center, radius * Lerp(.74f, .62f, height * 2f), 1.45f, Shadow, Lerp(.62f, .42f, height * 2f));

        if (fade > 0f)
        {
            float spread = radius * Lerp(.80f, 1.02f, InverseLerp(0f, .28f, progress)) * Lerp(.62f, 1f, fade);
            Vector2 middle = center + new Vector2(shift * .35f, -rise * .37f);
            Vector2 top = center + new Vector2(shift, -rise * .67f);
            float spin = progress * 13f;
            Ribbon(air, top, spread, .29f, 3.4f + spin, 2.25f, 1.3f, fade * .78f, Wind);
            air.Poly(Deep, fade * .86f,
                center + new Vector2(-spread * .27f, 1f), middle + new Vector2(-spread * .54f, 0f),
                top + new Vector2(-spread * .83f, -.8f), top + new Vector2(spread * .64f, -1f),
                middle + new Vector2(spread * .46f, -.3f), center + new Vector2(spread * .32f, .8f));
            air.Poly(Wind, fade * .86f,
                center + new Vector2(-spread * .21f, .3f), middle + new Vector2(-spread * .42f, .1f),
                top + new Vector2(-spread * .72f, -.7f), top + new Vector2(spread * .43f, -.2f),
                middle + new Vector2(spread * .10f, .5f));
            Ribbon(air, middle, spread * .75f, .26f, spin + 1.5f, 1.85f, 1.45f, fade * .91f, Lit);
            Ribbon(air, top, spread * 1.05f, .21f, spin + .45f, 2.13f, 2.05f, fade,
                progress < .53f ? Core : Lit);
        }

        Publish();
    }

    /// <summary>接地后只从脚下擦出两道短尘，随即回暗。</summary>
    /// <param name="foot">已经观察到真实落地的脚点。</param>
    /// <param name="width">从原版体型取得的画面宽度。</param>
    /// <param name="progress">接地后短尘的进度。</param>
    internal void Dust(Vector2 foot, float width, float progress)
    {
        Place(foot);
        float fade = 1f - SmoothStep(0f, 1f, progress);
        if (grand)
        {
            float span = Max(.58f, width) * Density * largestScale * Lerp(.56f, 1.12f, progress);
            DrawGroundSpokes(span, -.4f + progress, fade, true);
            Publish();
            return;
        }

        float spread = width * Density * Lerp(.74f, 1.14f, SmoothStep(0f, 1f, progress));
        ground.Disc(center, spread * .82f, 1.45f, Shadow, fade * .59f);
        Ribbon(ground, center, spread, .29f, -.54f, 1.10f, 1.5f, fade * .83f, DustLight, DustDark);
        Ribbon(ground, center, spread * .87f, .32f, 2.55f, 1.18f, 1.25f, fade * .69f, DustLight, DustDark);
        Publish();
    }

    /// <summary>限制巨相的最大跨度，按原像素密度绘制并保留外甩风带的余量。</summary>
    /// <param name="width">本人物决定的原始风柱宽度。</param>
    /// <param name="elapsed">本阵位已经持续的世界秒数。</param>
    private float GrandSpan(float width, float elapsed)
    {
        float scale = Min(MaxGrandScale, appearance.At(elapsed, appearance.Seconds));
        largestScale = Max(scale, largestScale);
        return Max(.58f, width) * Density * scale;
    }

    /// <summary>用五条弯钩标出从地面卷向脚点的风。实际落地后由脚下反向散成薄尘。</summary>
    /// <param name="span">地面风带的像素半宽。</param>
    /// <param name="spin">地面风带的旋转角。</param>
    /// <param name="alpha">当前的风带亮度。</param>
    /// <param name="dust">是否已经观察到真实落地。</param>
    private void DrawGroundSpokes(float span, float spin, float alpha, bool dust)
    {
        ground.Disc(center, span * .50f, span * .14f, Shadow, alpha * .56f);
        for (int i = 0; i < 5; i++)
        {
            float angle = spin + i * (2f * PI / 5f);
            float width = span * (i % 2 == 0 ? 1f : .76f);
            Vector2 inner = center + GroundOffset(angle - .80f, width * .30f);
            Vector2 elbow = center + GroundOffset(angle - .30f, width * .65f);
            Vector2 shoulder = center + GroundOffset(angle, width * .88f);
            Vector2 tip = center + GroundOffset(angle + .53f, width);
            Vector2 rim = center + GroundOffset(angle + .36f, width * .70f);
            Vector2 root = center + GroundOffset(angle - .17f, width * .33f);
            ground.Poly(dust ? DustDark : Deep, alpha * .83f, inner, elbow, shoulder, tip, rim, root);
            ground.Poly(dust ? DustLight : Lit, alpha, elbow, shoulder, tip, rim);
        }
    }

    /// <summary>把平面弧线的前后深度压成俯视比例。</summary>
    /// <param name="angle">风带在平面上的角度。</param>
    /// <param name="distance">离脚点的像素距离。</param>
    private static Vector2 GroundOffset(float angle, float distance) =>
        new Vector2(Cos(angle), Sin(angle) * .39f) * distance;

    /// <summary>实测离地后，从暗根长出两股反相绕行的升风。收风时先断高处，脚下风带留到接地。</summary>
    /// <param name="span">巨相当前的像素半宽。</param>
    /// <param name="height">原版人物的实测脚高。</param>
    /// <param name="progress">本次起落进度。</param>
    private void DrawGrandFlight(float span, float height, float progress)
    {
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.53f, .93f, progress));
        float spin = progress * 12f;
        DrawGroundSpokes(span * Lerp(.55f, .86f, fade), spin * .46f, Lerp(.32f, .92f, fade), false);
        if (height <= 0f || fade <= 0f) return;

        float loft = SmoothStep(0f, 1f, InverseLerp(0f, .20f, height));
        float rise = (height * Density + span * .66f * loft) * fade;
        for (int strand = 0; strand < 2; strand++)
        {
            const int Segments = 14;
            float phase = spin + strand * PI;
            Vector2 previous = HelixPoint(span, rise, phase, 0f);
            for (int i = 1; i <= Segments; i++)
            {
                float level = i / (float)Segments;
                Vector2 next = HelixPoint(span, rise, phase, level);
                Vector2 run = next - previous;
                Vector2 across = new Vector2(run.y, -run.x).normalized;
                float thickness = Max(.75f, span * (.08f + .10f * Sin(PI * level)));
                bool turnsForward = Cos(phase + level * 10.6f) > 0f;
                Vector2 left = across * thickness;
                air.Poly(turnsForward ? Wind : Deep, fade * (turnsForward ? .96f : .78f),
                    previous - left, next - left * .52f, next + left * 1.13f, previous + left);
                if (turnsForward)
                {
                    air.Poly(level > .55f ? Core : Lit, fade * .90f, previous - left * .20f, next - left * .22f,
                        next + left * .65f, previous + left * .56f);
                    air.Poly(Shadow, fade * .68f, previous - left, next - left * .52f,
                        next - left * .24f, previous - left * .52f);
                }
                previous = next;
            }
        }

        // 高处的三条风舌逐一从旋风边缘甩出，低处仍可读出细腰和真实脚点。
        for (int i = 0; i < 3; i++)
        {
            float tier = .42f + .19f * i;
            Vector2 rim = center + new Vector2(Sin(spin + i) * span * .13f, -rise * tier);
            Ribbon(air, rim, span * (.58f + i * .14f) * loft, .14f,
                spin + 2.1f * i, 2.2f, Max(1f, span * .13f), fade * .91f, Lit);
        }
    }

    /// <summary>在风柱的细腰和外翻的冠部之间取两股旋升风带的像素坐标。</summary>
    /// <param name="span">巨相当前的像素半宽。</param>
    /// <param name="rise">离地风带的像素高度。</param>
    /// <param name="phase">本股气流从脚点出发的角度。</param>
    /// <param name="level">从脚下到柱顶的位置比例。</param>
    private Vector2 HelixPoint(float span, float rise, float phase, float level)
    {
        float radius = span * (.17f + .70f * level * level);
        Vector2 turn = GroundOffset(phase + level * 10.6f, radius);
        return center + new Vector2(turn.x + span * Sin(phase + level * 3.8f) * .14f * level,
            turn.y * .42f - rise * level);
    }

    /// <summary>在椭圆轨迹上画错宽的短带。内面保留暗色，亮块只占转过来的带头。</summary>
    /// <param name="layer">落笔所在的透明画布。</param>
    /// <param name="center">风带的像素中心。</param>
    /// <param name="radius">椭圆的像素半宽。</param>
    /// <param name="flatten">前后深度与半宽之比。</param>
    /// <param name="angle">带头的旋转角度。</param>
    /// <param name="sweep">带尾相对带头的延伸角度。</param>
    /// <param name="thickness">亮面最宽处占的像素数。</param>
    /// <param name="alpha">本段可见程度。</param>
    /// <param name="light">翻过来时露出的颜色。</param>
    /// <param name="dark">风带底色，也可换成落尘的颜色。</param>
    private static void Ribbon(PixelWorldCanvas layer, Vector2 center, float radius, float flatten,
        float angle, float sweep, float thickness, float alpha, string light, string dark = Deep)
    {
        Vector2 At(float fraction) => center + new Vector2(Cos(angle - fraction * sweep),
            Sin(angle - fraction * sweep) * flatten) * radius;

        Vector2 head = At(0f), bend = At(.34f), side = At(.69f), tail = At(1f);
        Vector2 depth = Vector2.up * thickness;
        layer.Poly(dark, alpha, head - depth * .36f, bend - depth * .61f, side - depth * .34f, tail,
            side + depth * .39f, bend + depth * .83f, head + depth * .48f);
        layer.Poly(light, alpha, head - depth * .29f, bend - depth * .48f, side - depth * .25f,
            bend + depth * .38f, head + depth * .22f);
    }

    /// <summary>两层从同一实际脚点出发，空气层的像素再按实际高度抬起。</summary>
    /// <param name="foot">当前用来作画的地面坐标。</param>
    private void Place(Vector2 foot)
    {
        ground.Place(foot, false);
        air.Place(foot, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>把本帧的暗影与风带提交给原版相机。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>回收本次两张原版画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
