using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.IceMalletCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让厚冰在远景中长出有侧面、顶面和裂棱的外壳。</summary>
internal sealed partial class IceMalletDrawing
{
    /// <summary>沿真实路线建立巨槌外壳，接触后从真实触点裂散，落空时整体收低。</summary>
    /// <param name="age">从凝冰开始的世界秒数。</param>
    /// <param name="after">从停槌开始的世界秒数；活动中为负数。</param>
    private void DrawGrand(float age, float after)
    {
        float at = after < 0f ? age : stopAt;
        float growthTime = Min(ReleaseAt + flightTime, malletAppearance.Seconds);
        float growth = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseAt, at));
        float scale = Min(10f, malletAppearance.At(at, growthTime));
        Vector3 centre = stoppedShape.A;
        float fade = after < 0f ? 1f : 1f - SmoothStep(0f, 1f, after / debrisTime);
        DrawGrandRunner(centre, growth, fade);
        if (broken)
            DrawGrandCollapse(scale, after);
        if (broken && after >= .16f)
        {
            DrawGrandChips(scale, after - .16f);
            return;
        }

        float compression = broken ? SmoothStep(0f, 1f, after / .16f) : 0f;
        float wings = (.18f + .64f * scale) * growth * Lerp(.55f, 1f, fade);
        float crown = (.25f + .76f * scale) * growth * fade * Lerp(1f, .35f, compression);
        float depth = (.38f + .98f * scale) * growth;
        Vector2 At(float depth, float lateral, float z) =>
            Pixel(new Vector3(centre.x, centre.y, 0f) +
                (Vector3)(forward * depth + side * lateral) + Vector3.forward * z);

        Vector2 left = At(.39f, -wings, .30f);
        Vector2 right = At(.40f, wings, .26f);
        Vector2 backLeft = At(-depth, -.82f * wings, .30f);
        Vector2 backRight = At(-.91f * depth, .78f * wings, .36f);

        Vector2 leftShoulder = At(-.05f, -.89f * wings, .68f * crown);
        Vector2 rightShoulder = At(.05f, .86f * wings, .72f * crown);
        Vector2 ridgeLeft = At(-.27f * depth, -.77f * wings, .88f * crown);
        Vector2 ridgeRight = At(-.18f * depth, .72f * wings, .92f * crown);
        Vector2 backRidgeLeft = At(-.91f * depth, -.67f * wings, .91f * crown);
        Vector2 backRidgeRight = At(-.81f * depth, .60f * wings, crown);
        float opacity = .92f * growth * fade;
        ice.Poly(Deep, opacity, backLeft, left, leftShoulder, ridgeLeft, backRidgeLeft);
        ice.Poly(Dark, opacity, backRight, backLeft, backRidgeLeft, backRidgeRight);
        ice.Poly(Mid, opacity, left, right, rightShoulder, ridgeRight, ridgeLeft, leftShoulder);
        ice.Poly(Blue, opacity, backRidgeRight, ridgeRight, rightShoulder, right, backRight);
        ice.Poly(Top, opacity, backRidgeLeft, ridgeLeft, ridgeRight, backRidgeRight);
        ice.Poly(Bright, opacity * .78f, backRidgeLeft, Vector2.Lerp(backRidgeLeft, ridgeLeft, .72f),
            ridgeRight, Vector2.Lerp(backRidgeLeft, backRidgeRight, .63f));

        // 面内的冰棱高低错开，沿同一块槌头露出由暗到亮的剖面。
        for (int rib = 0; rib < 4; rib++)
        {
            float offset = -.71f + .43f * rib;
            float shoulderHeight = crown * (.49f + .09f * (rib % 3));
            Vector2 root = At(.42f, wings * offset, .32f);
            Vector2 bend = At(.23f, wings * (offset + .16f), shoulderHeight * .43f);
            Vector2 peak = At(-.09f, wings * (offset + .10f), shoulderHeight);
            ice.Poly(rib % 2 == 0 ? Blue : Deep, opacity, root, bend, peak);
            ice.Bar(bend, peak, 1.20f, Bright, opacity * .84f);
            Vector2 far = At(-.83f * depth, wings * (offset + .10f), crown * .91f);
            Vector2 seam = Vector2.Lerp(peak, far, .54f);
            ice.Bar(peak, seam, 1.45f, Deep, opacity * .78f);
            ice.Bar(seam, far, 1.10f, Bright, opacity * .66f);
        }
        if (broken)
            ice.Bar(Pixel(contact), Vector2.Lerp(ridgeLeft, ridgeRight, .57f), 1.6f, Rim, fade);
    }

    /// <summary>从实际接触位置向两侧铺出高低交错的崩冰，冰留在近地处回收。</summary>
    /// <param name="scale">停止时的外壳倍率。</param>
    /// <param name="after">从接触起算的世界秒数。</param>
    private void DrawGrandCollapse(float scale, float after)
    {
        float wave = SmoothStep(0f, 1f, after / .22f);
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.27f, debrisTime, after));
        Vector2 origin = contact;
        float span = Lerp(.38f, .67f * scale, wave);
        float reach = Lerp(.65f, .39f * scale, wave);
        Vector2 near = origin;
        Vector2 far = origin - forward * reach;
        Vector2 left = origin + side * span - forward * (.34f * reach);
        Vector2 right = origin - side * span - forward * (.42f * reach);
        ground.Poly(Deep, .78f * fade, Pixel(near), Pixel(left), Pixel(far), Pixel(right));
        for (int tooth = -4; tooth <= 4; tooth++)
        {
            float across = tooth / 4f;
            float height = scale * (.11f + .025f * ((tooth + 4) % 3)) * wave * fade;
            Vector2 root = origin + side * (across * span * .88f) - forward * (.29f * reach);
            Vector2 brim = root + side * (span * .11f) - forward * (.30f * reach);
            Vector2 back = root - forward * (.55f * reach);
            Vector2 crest = Pixel((Vector3)Vector2.Lerp(root, back, .52f) + Vector3.forward * height);
            ice.Poly(Blue, fade, Pixel(root), Pixel(brim), crest, Pixel(back));
            ice.Poly(Bright, .91f * fade, Pixel(root), Pixel(brim), crest);
        }
    }

    /// <summary>从施术脚点到当前槌底留下随出手铺开的两道冰面，停槌后一起收去。</summary>
    /// <param name="centre">冰槌当前的真实中心。</param>
    /// <param name="growth">凝冰进度。</param>
    /// <param name="fade">回收时的显隐量。</param>
    private void DrawGrandRunner(Vector3 centre, float growth, float fade)
    {
        Vector2 end = centre;
        float face = .50f * headWidthScale * growth;
        for (int rail = -1; rail <= 1; rail += 2)
        {
            Vector2 root = foot + side * (face * rail * .28f);
            Vector2 lower = end + side * (face * rail * .48f);
            Vector2 upper = end + side * (face * rail);
            Vector2 first = Pixel(root), innerLip = Pixel(lower), lip = Pixel(upper);
            ground.Poly(Deep, .76f * fade * growth, first, innerLip, lip);
            ground.Bar(Vector2.Lerp(first, lip, .24f), lip, 1.5f, Top, .89f * fade * growth);
        }
    }

    /// <summary>让大块硬棱从实际触点错时分离，越过脚点后逐块落净。</summary>
    /// <param name="scale">停止时巨槌的外壳倍率。</param>
    /// <param name="age">从外壳开始破裂起算的世界秒数。</param>
    private void DrawGrandChips(float scale, float age)
    {
        for (int index = 0; index < 7; index++)
        {
            float local = age - .022f * index;
            if (local < 0f) continue;
            float strength = 1f - SmoothStep(0f, 1f, InverseLerp(.15f, .43f, local));
            float angle = index - 3f;
            float span = (.20f + .20f * (index % 3)) * scale;
            Vector3 point = contact + (Vector3)(side * (angle * (span * .22f + local)) -
                forward * (local * (2f + .20f * index)));
            point.z += Max(0f, span * (.82f + local * 2.2f) - 10f * local * local);
            Vector3 edge = (Vector3)(side * .35f - forward * .19f) * span;
            Vector2 lower = Pixel(point), upper = Pixel(point + Vector3.forward * (span * .66f));
            Vector2 left = Pixel(point - edge + Vector3.forward * (span * .18f));
            Vector2 right = Pixel(point + edge);
            ice.Poly(Mid, strength, lower, right, upper, left);
            ice.Poly(Bright, strength, upper, left, lower);
        }
    }
}
