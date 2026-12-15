using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class FirePillarDrawing
{
    /// <summary>连续巨相使用的离地火柱和贴地映光。</summary>
    private PixelWorldSections growthAir, growthGlow;

    /// <summary>下次记录巨相增长的倍率。</summary>
    private float nextGrowthMark = 1f;

    /// <summary>按实际起焰长高，在既有的收势时间内让火冠落回柱脚。</summary>
    /// <param name="camera">用于确定可见区域的地图镜头。</param>
    /// <param name="rise">从起焰到峰值的进度。</param>
    /// <param name="elapsed">从起焰经过的秒数。</param>
    /// <param name="scale">地面覆盖倍率。</param>
    /// <param name="heightScale">柱身高度倍率。</param>
    /// <param name="hold">达到峰值后保持柱身的时间。</param>
    private void DrawGrowingColumn(Camera camera, float rise, float elapsed, float scale, float heightScale, float hold)
    {
        const float riseTime = FirePillarCast.RiseTime;
        float life = riseTime + hold + FinishAfter;
        float growthTime = Min(appearance.Seconds, life - .30f);
        float size = appearance.At(elapsed, growthTime);
        float collapse = SmoothStep(0f, 1f, InverseLerp(Max(riseTime + hold, growthTime + .045f),
            life - .045f, elapsed));
        float height = PeakHeight * heightScale * size * SmoothStep(.075f, 1f, rise) * (1f - collapse);
        growthAir.Begin(camera);
        growthGlow.Begin(camera);
        if (height > .04f)
        {
            float width = scale * (.50f + .35f * Sqrt(size) + .48f * (size - 1f)) * (1f - .64f * collapse);
            float lightRadius = Max(Radius * scale, width * 1.48f);
            if (size >= nextGrowthMark)
            {
                onGrowth?.Invoke(size, height, lightRadius * 2f);
                nextGrowthMark = size >= appearance.Target ? float.PositiveInfinity : Min(appearance.Target, size * 1.85f);
            }
            float crown = Min(height * .34f, 2.3f + Sqrt(size) * 1.30f);
            float spread = width * 1.55f;
            float radius = spread + width * 2.1f + 1f;
            var bounds = Rect.MinMaxRect(centre.x - radius, centre.y - width * .44f, centre.x + radius, centre.y + height + crown * .35f);
            growthAir.Paint(bounds, section => PaintGrowingColumn(section, height, width, crown, spread, collapse));
            Vector2 lightExtent = new(lightRadius, lightRadius * .79f);
            growthGlow.Paint(new Rect(centre - lightExtent, lightExtent * 2f),
                section => PaintPillarGlow(section, lightExtent, rise * (1f - collapse)));
        }
        growthAir.Publish();
        growthGlow.Publish();
    }

    /// <summary>柱身照亮周围的地面，柱脚预警仍单独描出实际作用圈。</summary>
    /// <param name="section">当前可见的地面画块。</param>
    /// <param name="extent">映光的横向和纵向范围。</param>
    /// <param name="strength">这一拍的亮度。</param>
    private void PaintPillarGlow(PixelWorldSections.Section section, Vector2 extent, float strength)
    {
        Vector2 at = section.Pixel(centre);
        section.Canvas.PillarGlow(new Vector4(at.x, at.y, extent.x * section.Density, extent.y * section.Density),
                strength, time);
    }

    /// <summary>按离地的实际距离生成火纹，同一段火纹跨画布时仍对齐。</summary>
    /// <param name="section">当前可见的离地画块。</param>
    /// <param name="height">当前火体高度。</param>
    /// <param name="width">当前火体宽度。</param>
    /// <param name="crown">火冠高度。</param>
    /// <param name="spread">火冠向外翻开的范围。</param>
    /// <param name="collapse">柱身已经收缩的程度。</param>
    private void PaintGrowingColumn(PixelWorldSections.Section section, float height, float width, float crown,
        float spread, float collapse)
    {
        Vector2 at = section.Pixel(centre);
        float beat = time * 11.7f + (seed & 31) * .31f;
        section.Canvas.Pillar(new Vector4(at.x, at.y, beat, height),
                new Vector4(width, crown, spread, collapse), new Vector4(section.Density, growthAir.Detail));
        // 火柱翻卷处脱离主焰的碎火按世界位置取样，跨画块时仍然连贯。
        float d = section.Density;
        float heat = 1f - collapse;
        int count = Clamp(CeilToInt(width * 6f), 6, 30);
        for (int i = 0; i < count; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float offset = PixelMotion.Noise(seed, 59 + i);
            float flight = Repeat(time * (1.1f + offset) + i * .382f, 1f);
            float lift = Sin(flight * PI);
            float x = side * width * (.62f + .68f * offset + .57f * lift);
            float y = Min(height * .88f, (1.2f + offset * 4.6f) * flight * Sqrt(width));
            var spark = section.Pixel(centre + new Vector2(x, y));
            if (flight < .53f && heat > .24f && height > .8f)
            {
                float length = Min(height * .38f, (.35f + offset) * Sqrt(width)) * heat * d;
                var root = section.Pixel(centre + new Vector2(x * .74f, -.22f * width * offset));
                Tongue(section.Canvas, root, length * .24f, length * (.6f + lift), side * length * .29f, offset > .35f);
            }
            float pixel = Max(1f, d * .075f);
            section.Canvas.Box(spark.x, spark.y, pixel, pixel * (1f + lift), flight < .5f ? Honey : Orange, lift * heat);
        }
    }
}
