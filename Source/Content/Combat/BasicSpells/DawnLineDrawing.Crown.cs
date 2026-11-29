using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class DawnLineCast
{
    /// <summary>先在脚边拢起金面，再沿已走过的地面立起折棱，实收后从原触点翻开双翼。</summary>
    /// <param name="anchor">本拍画布依附的真实光沿或触点。</param>
    /// <param name="middle">画布中心。</param>
    private void DrawCrown(Vector3 anchor, Vector2 middle)
    {
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 Ground(Vector3 position) => middle + new Vector2(position.x - anchor.x, anchor.y - position.y) * Density;
        Vector2 Air(Vector3 position) => Ground(position) + Vector2.up * ((anchor.z - position.z) * Density);

        if (releasedAt < 0f)
        {
            float gathering = SmoothStep(0f, 1f, time / Windup);
            Vector2 foot = Ground(Along(StartReach));
            Vector2 rise = Vector2.down * (Density * (.4f + gathering * 2.9f));
            Vector2 spread = side * (Density * (.28f + gathering * 2.15f));
            Vector2 heel = foot - axis * (12f + gathering * 36f);
            Vector2 rim = foot + rise + axis * (gathering * 20f);
            ground.Poly(Dark, gathering * .84f, foot - spread, heel, foot + spread, foot + axis * 14f);
            ground.Poly(Bronze, gathering, foot - spread * .84f, heel, foot + spread * .62f, foot);
            back.Poly(Dark, gathering, foot - spread, rim - spread * .45f, rim + spread * .28f, foot);
            front.Poly(Gold, gathering, foot, rim + spread * .28f, foot + spread, foot + axis * 12f);
            front.Poly(Cream, gathering, foot, rim - spread * .13f, rim + spread * .26f, foot + spread * .24f);
            return;
        }

        float flight = (stoppedAt < 0f ? time : stoppedAt) - releasedAt;
        float age = stoppedAt < 0f ? 0f : time - stoppedAt;
        float fade = 1f - SmoothStep(0f, 1f, age / (restored > 0f ? CrownFade : EmptyFade));
        float extent = appearance.At(flight + age, appearance.Seconds);
        float travelled = SmoothStep(0f, 1f, reach / 3.5f);
        float ridgeSize = Lerp(1.8f, extent * 1.65f, travelled);
        for (int panel = 0; panel < 7; panel++)
        {
            // 折棱从本束光确实走过的位置生起，稍早经过的矮折先伏下。
            const float step = .65f;
            float start = StartReach + panel * step;
            float end = Min(reach, start + step);
            if (end <= start) break;
            float opening = SmoothStep(0f, 1f, (end - start) / step);
            float nearHead = 1f - Clamp01((reach - end) / 3.2f);
            float power = fade * opening * Lerp(.35f, 1f, nearHead);
            Vector2 toe = Ground(Along(start)), nose = Ground(Along(end));
            Vector2 tip = Air(Along(end));
            Vector2 spread = side * (Density * ridgeSize * Lerp(.26f, .49f, nearHead) * opening);
            Vector2 rise = Vector2.down * (Density * ridgeSize * Lerp(.34f, .78f, nearHead) * power);
            float bias = panel % 2 == 0 ? 1f : -1f;
            Vector2 ridge = tip + rise + spread * (bias * .26f) - axis * (10f * nearHead);
            ground.Poly(Dark, .70f * power, toe - spread * .58f, nose - spread, nose + spread, toe + spread * .58f);
            ground.Poly(Honey, .86f * power, toe - spread * .24f, nose - spread * .48f,
                nose + spread * .48f, toe + spread * .18f);
            back.Poly(Dark, power, toe - spread * .58f, ridge - spread * .37f, ridge, nose);
            back.Poly(Bronze, power, toe - spread * .40f, ridge - spread * .29f, ridge, nose);
            front.Poly(Gold, power, nose, ridge, ridge + spread * .53f, nose + spread + axis * 9f);
            front.Poly(Cream, power, nose, ridge, ridge + spread * .24f, nose + spread * .51f);
        }

        if (restored <= 0f) return;
        Vector2 root = Air(stop);
        Vector2 footAtContact = Ground(stop);
        float fanSize = Density * extent * 1.84f;
        Vector2 stem = Vector2.down * fanSize;
        // 两翼从实际触点翻开。外片晚于内片，同一折边先翻高再压落。
        for (int wing = -1; wing <= 1; wing += 2)
        for (int fold = 0; fold < 5; fold++)
        {
            float startAt = fold * .041f + (wing > 0 ? .025f : 0f);
            float unfold = SmoothStep(0f, 1f, (age - startAt) / .16f);
            if (unfold <= 0f) continue;
            float settle = SmoothStep(0f, 1f, InverseLerp(.43f + startAt, CrownFade, age));
            float alpha = 1f - settle;
            float span = (.23f + fold * .15f) * fanSize * unfold * Lerp(1f, .50f, settle);
            Vector2 across = side * (wing * span);
            Vector2 sweep = axis * (fanSize * (wing * .40f + .35f - fold * .18f) * unfold);
            Vector2 crest = root + across + sweep + stem * ((.98f - fold * .105f) * unfold * alpha);
            Vector2 heel = root + across * .77f + sweep - axis * (fanSize * .28f * unfold);
            Vector2 seam = Vector2.Lerp(root, crest, .64f) + axis * (fanSize * (fold % 2 == 0 ? .095f : -.07f) * unfold);
            Vector2 baseCorner = footAtContact + across * .68f + sweep - axis * (fanSize * .33f * unfold);
            var layer = wing < 0 ? back : front;
            ground.Poly(Dark, alpha * .64f, footAtContact, footAtContact + across + sweep, baseCorner);
            ground.Poly(Bronze, alpha * .76f, footAtContact, footAtContact + across * .91f + sweep,
                Vector2.Lerp(baseCorner, footAtContact, .19f));
            ground.Bar(footAtContact, Vector2.Lerp(baseCorner, footAtContact, .14f), 2.3f, Honey, alpha * .70f);
            layer.Poly(Dark, alpha, root, seam - axis * 9f, crest, heel);
            layer.Poly(fold % 2 == 0 ? Gold : Bronze, alpha, root, seam - axis * 6f, crest, heel);
            layer.Poly(fold % 2 == 0 ? Cream : Honey, alpha, root, seam, crest, Vector2.Lerp(heel, root, .38f));
            Vector2 lip = Vector2.Lerp(seam, crest, .65f);
            layer.Bar(lip, crest, 2.4f, White, alpha * (.97f - fold * .12f));
            layer.Bar(Vector2.Lerp(root, heel, .32f), Vector2.Lerp(heel, crest, .43f), 1.5f, Dark, alpha * .66f);
        }
    }
}
