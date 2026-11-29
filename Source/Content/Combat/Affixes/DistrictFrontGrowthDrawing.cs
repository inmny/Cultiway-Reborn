using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.Affixes;

internal sealed partial class DistrictFrontCast
{
    private PixelWorldSections growthCrest;
    private float nextGrowthMark = 1f;

    /// <summary>从实际起浪时算起，在波头走到最远处之前长到目标高度。</summary>
    private float BeginGrowingSand(float elapsed)
    {
        growthCrest.Begin(Map.camera);
        float size = appearance.At(elapsed - opening, Min(appearance.Seconds, reach / 10.4f));
        if (size >= nextGrowthMark)
        {
            Report("砂展巨相生长", origin, elapsed, plan.Forward, kind: EffectEventKind.Active, strength: size);
            Report("砂展巨相展幅", origin, elapsed, plan.Forward, kind: EffectEventKind.Active,
                strength: GrowingSandDepth(size));
            nextGrowthMark = size >= appearance.Target ? float.PositiveInfinity : Min(appearance.Target, size * 1.85f);
        }
        return size;
    }

    /// <summary>扩大已扫过的可见浪身，在这一招的实际行进范围里收尾。</summary>
    private float GrowingSandDepth(float size) => Max(.4f, Min(reach, 4f + (size - 1f) * 1.7f));

    /// <summary>接好两块已经抵达的相邻浪头。高处跟着卷扬，地面仍沿原来的接触线。</summary>
    private void DrawGrowingSand(Cell cell, float passed, float elapsed, float size)
    {
        float lift = GrowingSandLift(cell, passed, elapsed, size);
        if (lift < .2f) return;
        Vector2 foot = Centre(cell.Tile);
        Vector2 forward = radial ? (foot - origin).normalized : plan.Forward;
        Vector2 lean = new(-forward.x * .42f, 1f - forward.y * .20f);
        Vector2 rim = foot + lean * lift;
        for (int index = 0; index < 2; index++)
        {
            Cell adjacent = At(cell.Tile + Neighbours[index]);
            if (adjacent?.Reached != true || Abs(adjacent.Arrival - cell.Arrival) > 1.40f) continue;
            float otherLift = GrowingSandLift(adjacent, front - adjacent.Arrival, elapsed, size);
            if (otherLift < .2f) continue;
            Vector2 otherFoot = Centre(adjacent.Tile);
            Vector2 otherRim = otherFoot + lean * otherLift;
            float cover = Clamp01(Min(lift, otherLift) * .91f);
            float side = Sign(lean.x);
            Vector2 fold = foot + lean * lift * .65f + Vector2.right * (side * .17f);
            Vector2 otherFold = otherFoot + lean * otherLift * .65f + Vector2.right * (side * .17f);
            float roll = Min(GrowingSandDepth(size) * .42f, Min(lift, otherLift) * .83f);
            Vector2 rear = rim - forward * roll - Vector2.up * (lift * .37f);
            Vector2 otherRear = otherRim - forward * roll - Vector2.up * (otherLift * .37f);
            Vector2 low = Vector2.Min(Vector2.Min(foot, otherFoot), Vector2.Min(rear, otherRear));
            low = Vector2.Min(low, Vector2.Min(rim, otherRim));
            Vector2 high = Vector2.Max(Vector2.Max(foot, otherFoot), Vector2.Max(rear, otherRear));
            high = Vector2.Max(high, Vector2.Max(rim, otherRim));
            var bounds = Rect.MinMaxRect(low.x - .6f, low.y - .35f, high.x + .6f, high.y + .4f);
            growthCrest.Paint(bounds, section =>
            {
                var canvas = section.Canvas;
                Vector2 heel = section.Pixel(foot);
                Vector2 otherHeel = section.Pixel(otherFoot);
                Vector2 top = section.Pixel(rim);
                Vector2 otherTop = section.Pixel(otherRim);
                Vector2 back = section.Pixel(rear);
                Vector2 otherBack = section.Pixel(otherRear);
                canvas.Poly("#967650", cover * .78f, back, top, otherTop, otherBack);
                canvas.Poly("#c09b67", cover * .79f, Vector2.Lerp(back, top, .62f), top, otherTop,
                    Vector2.Lerp(otherBack, otherTop, .62f));
                canvas.Poly("#806048", cover * .84f, heel, top, otherTop, otherHeel);
                canvas.Poly("#bd9665", cover * .91f, section.Pixel(fold), top, otherTop, section.Pixel(otherFold));
                DrawSandFolds(section, foot, otherFoot, lean, Min(lift, otherLift), elapsed, cover);
                canvas.Bar(top, otherTop, section.Density * .22f, "#ebc589", cover);
            });
        }

        float drift = Repeat(elapsed * 2.9f + cell.Tile.x * .61f + cell.Tile.y * .37f, 1f);
        float dust = Clamp01(lift) * Sin(drift * PI) * growthCrest.Detail;
        Vector2 spray = rim + lean * (drift * 1.5f) + Vector2.right * Sin(cell.Tile.y + elapsed * 10f) * drift * .48f;
        growthCrest.Paint(new Rect(rim - Vector2.one * 2.5f, Vector2.one * 5f), section =>
        {
            var canvas = section.Canvas;
            canvas.Disc(section.Pixel(rim), section.Density * .36f, section.Density * .19f, "#eac087", Clamp01(lift));
            if (dust > .03f)
                canvas.Disc(section.Pixel(spray), section.Density * .28f, section.Density * .13f, "#ecca99", dust * .83f);
        });
    }

    /// <summary>卷砂按世界距离分层，拉远后淡去细层，只留浪面的明暗。</summary>
    private void DrawSandFolds(PixelWorldSections.Section section, Vector2 foot, Vector2 otherFoot, Vector2 lean,
        float lift, float elapsed, float cover)
    {
        const float spacing = .86f;
        float low = Max(.22f, (section.World.yMin - Max(foot.y, otherFoot.y) - .4f) / lean.y);
        float high = Min(lift - .28f, (section.World.yMax - Min(foot.y, otherFoot.y) + .4f) / lean.y);
        int first = CeilToInt(low / spacing);
        int last = FloorToInt(high / spacing);
        for (int band = first; band <= last; band++)
        {
            float tilt = Sin(otherFoot.y * 2.7f + band * 1.4f - elapsed * 9f) * .22f;
            float strength = band % 3 == 0 ? .65f : .60f * growthCrest.Detail;
            Vector2 start = section.Pixel(foot + lean * (band * spacing));
            Vector2 end = section.Pixel(otherFoot + lean * (band * spacing + tilt));
            section.Canvas.Bar(start, end, section.Density * .095f, "#dfb580", cover * strength);
        }
    }

    private float GrowingSandLift(Cell cell, float passed, float elapsed, float size)
    {
        float swell = Clamp01(1f - Abs(passed - .77f) / 1.92f);
        float fold = .83f + .17f * Sin(cell.Tile.x * 1.7f + cell.Tile.y * 1.13f - elapsed * 14f);
        return (10f / Density) * size * swell * fold * (ByWall(cell) ? 1.22f : 1f);
    }

    /// <summary>浪面连好后再画明暗与细砂，接缝两侧从同一张世界坐标网取色。</summary>
    private void ShadeGrowingSand(PixelWorldSections.Section section, float elapsed)
    {
        float detail = growthCrest.Detail;
        Vector2 corner = section.World.min - origin;
        Vector2 forward = plan.Forward;
        Vector2 top = new(corner.x, section.World.yMax - origin.y);
        section.Canvas.SandTint(top, forward, section.Density, elapsed, detail);
    }
}
