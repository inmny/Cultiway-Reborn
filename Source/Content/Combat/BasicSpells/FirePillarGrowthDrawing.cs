using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class FirePillarCast
{
    private PixelWorldSections growthAir, growthGlow;
    private float nextGrowthMark = 1f;

    /// <summary>按实际起焰长高，在既有的收势时间内让火冠落回柱脚。</summary>
    private void DrawGrowingColumn(float rise)
    {
        float elapsed = time - releaseAt;
        float life = RiseTime + hold + FinishAfter;
        float growthTime = Min(appearance.Seconds, life - .30f);
        float size = appearance.At(elapsed, growthTime);
        float collapse = SmoothStep(0f, 1f, InverseLerp(Max(RiseTime + hold, growthTime + .045f),
            life - .045f, elapsed));
        float height = PeakHeight * heightScale * size * SmoothStep(.075f, 1f, rise) * (1f - collapse);
        growthAir.Begin(Map.camera);
        growthGlow.Begin(Map.camera);
        if (height > .04f)
        {
            float width = scale * (.50f + .35f * Sqrt(size) + .48f * (size - 1f)) * (1f - .64f * collapse);
            float lightRadius = Max(Radius * scale, width * 1.48f);
            if (size >= nextGrowthMark)
            {
                Report("炎柱巨相生长", centre, time, direction, kind: EffectEventKind.Active,
                    height: height, strength: size);
                Report("炎柱巨相展幅", centre, time, direction, kind: EffectEventKind.Active, strength: lightRadius * 2f);
                nextGrowthMark = size >= appearance.Target ? float.PositiveInfinity : Min(appearance.Target, size * 1.85f);
            }
            float crown = Min(height * .34f, 2.3f + Sqrt(size) * 1.30f);
            float spread = width * 1.55f;
            float radius = spread + width * 2.1f + 1f;
            var bounds = Rect.MinMaxRect(centre.x - radius, centre.y - .12f, centre.x + radius, centre.y + height);
            growthAir.Paint(bounds, section => PaintGrowingColumn(section, height, width, crown, spread, collapse));
            Vector2 lightExtent = new(lightRadius, lightRadius * .79f);
            growthGlow.Paint(new Rect(centre - lightExtent, lightExtent * 2f),
                section => PaintPillarGlow(section, lightExtent, rise * (1f - collapse)));
        }
        growthAir.Publish();
        growthGlow.Publish();
    }

    /// <summary>柱身照亮周围的地面，柱脚预警仍单独描出实际作用圈。</summary>
    private void PaintPillarGlow(PixelWorldSections.Section section, Vector2 extent, float strength)
    {
        Vector2 at = section.Pixel(centre);
        section.Canvas.PillarGlow(new Vector4(at.x, at.y, extent.x * section.Density, extent.y * section.Density),
                strength, time);
    }

    /// <summary>按离地的实际距离生成火纹，同一段火纹跨画布时仍对齐。</summary>
    private void PaintGrowingColumn(PixelWorldSections.Section section, float height, float width, float crown,
        float spread, float collapse)
    {
        Vector2 at = section.Pixel(centre);
        float beat = time * 11.7f + (Seed & 31) * .31f;
        section.Canvas.Pillar(new Vector4(at.x, at.y, beat, height),
                new Vector4(width, crown, spread, collapse), new Vector4(section.Density, growthAir.Detail));
    }
}
