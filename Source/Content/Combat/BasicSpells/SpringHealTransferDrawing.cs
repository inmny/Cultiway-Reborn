using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpringHealLeaves;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SpringHealCast
{
    /// <summary>递叶画布围住五格内飞行的整束春叶。</summary>
    private const int FlightSize = 120;

    /// <summary>递叶离开施术者到触及友军之间的短暂画层。</summary>
    private PixelWorldCanvas leafFlight;

    /// <summary>春叶从衣摆收拢，沿短弧飞出；即将触及伤员时前叶压低，后叶仍留在来路上。</summary>
    /// <param name="gather">从起手到触及的进度。</param>
    private void DrawFlight(float gather)
    {
        Vector3 sourceFoot = SpatialActorPose.Foot(Source);
        float sourceHeight = Mathf.Clamp(SpatialActorPose.Height(Source) * .35f, .38f, .82f);
        Vector2 start = (Vector2)sourceFoot + Vector2.up * (sourceFoot.z + sourceHeight);
        Vector2 end = (Vector2)recipientFoot + Vector2.up * (recipientFoot.z + .08f);
        Vector2 centre = (start + end) * .5f;
        float fly = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, 1f, gather));
        float lift = 4f * fly * (1f - fly);
        Vector2 head = Vector2.Lerp(start, end, fly) + Vector2.up * (.65f * lift);
        Vector2 velocity = end - start + Vector2.up * (.65f * (4f - 8f * fly));
        Vector2 forward = velocity.sqrMagnitude > .0001f ? velocity.normalized : Vector2.up;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 pixel = Vector2.one * (FlightSize * .5f) + new Vector2(head.x - centre.x, centre.y - head.y) * Density;
        forward.y = -forward.y;
        side.y = -side.y;

        float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, .53f, fly));
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.74f, 1f, fly));
        float width = Mathf.Lerp(2f, 4.5f, open) * Mathf.Lerp(1f, .45f, fold);
        float trail = Mathf.Lerp(7f, 16f, open) * Mathf.Lerp(1f, .73f, fold);
        float opacity = Mathf.Lerp(.45f, 1f, Mathf.InverseLerp(0f, .20f, gather));

        leafFlight.Place(centre, false);
        leafFlight.Clear();
        PaintFold(leafFlight, pixel - forward * trail, pixel - forward * (trail * .62f) + side * (width * .64f),
            pixel - forward * (trail * .23f) + side * (width * 1.65f), width * .78f, opacity * .88f, 0f);
        PaintFold(leafFlight, pixel - forward * (trail * .75f) - side * (width * .25f),
            pixel - forward * (trail * .34f) - side * (width * .53f), pixel,
            width, opacity, 0f);
        leafFlight.Publish();
    }
}
