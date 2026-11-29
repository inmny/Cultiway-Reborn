using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

internal sealed partial class LightningDrawing
{
    /// <summary>把外观倍率换成有限的空间展开量，保留一倍的原画。</summary>
    private static float GrandAmount(float scale) => Clamp(Log(scale, 2f), 0f, 2.4f);

    /// <summary>成形时由外围刻出数条分岔前兆，各条只占已经锁定的作用圈。</summary>
    private void DrawGrandWarning(Vector2 foot, float span, float charge, float strength, float grand, int seed)
    {
        if (grand <= 0f) return;
        for (int arm = 0; arm < 6; arm++)
        {
            float open = Smooth(arm * .075f, .52f + arm * .075f, charge);
            if (open <= 0f) continue;
            float angle = arm * PI / 3f + Noise(seed, arm + 611) * .37f;
            Vector2 spoke = new(Cos(angle), Sin(angle));
            Vector2 outside = foot + spoke * (span * .91f);
            Vector2 bend = outside - spoke * (span * .23f * open) + new Vector2(-spoke.y, spoke.x) * (span * .09f * open);
            Vector2 inner = Vector2.Lerp(bend, foot, .81f * open);
            float light = Min(1f, grand) * strength * open;
            Trace(ground, outside, bend, 1.55f, light * .66f);
            Trace(ground, bend, inner, 1.20f, light * .51f);
        }
    }

    /// <summary>从实际云口分出高空雷脊，以交错的空隙拢向同一道主闪。</summary>
    private void DrawGrandCrown(Vector2 sky, Vector2 end, float age, float grand, int seed)
    {
        if (grand <= 0f) return;
        float length = end.y - sky.y;
        if (length <= 8f) return;
        float light = Min(1f, grand) * (1f - Smooth(.063f, .25f, age));
        float span = grand * Density * 2.7f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shoulder = sky + new Vector2(side * span, length * .24f);
            Vector2 hook = sky + new Vector2(side * span * .74f, length * .40f);
            int root = side > 0 ? 11 : 8;
            Vector2 join = joints[root];
            Vector2 notch = Vector2.Lerp(hook, join, .6f) + new Vector2(side * 6f, 0f);
            DrawArc(air, sky, shoulder, 2.2f, 3.5f, light * .88f, .32f * light);
            DrawArc(air, shoulder, hook, 3.5f, 1.65f, light, .50f * light);
            DrawArc(air, hook, notch, 1.65f, 2.45f, light * .88f);
            DrawArc(air, notch, join, 2.45f, 1.10f, light * .80f);
            for (int twig = 0; twig < 3; twig++)
            {
                float start = .20f + twig * .24f;
                Vector2 from = Vector2.Lerp(shoulder, hook, start);
                float stagger = Noise(seed, 640 + twig + side * 5);
                Vector2 elbow = from + new Vector2(side * span * .15f, length * (.042f + stagger * .038f));
                Vector2 tip = elbow + new Vector2(side * span * .035f, length * .064f);
                DrawArc(air, from, elbow, 1.65f, .96f, light * .58f);
                DrawArc(air, elbow, tip, .96f, .46f, light * .43f);
            }
        }
    }

    /// <summary>接地后的电根由真实触点向外长，按已采样地表剪去不通的一段。</summary>
    private void DrawGrandRoots(Vector2 foot, float span, float age, float impact, float grand, int seed)
    {
        if (grand <= 0f) return;
        SurfaceKind material = MaterialAt(foot.x, foot.y);
        if (material == SurfaceKind.Hidden || material == SurfaceKind.Water) return;
        float reach = span * Lerp(.26f, .96f, Smooth(0f, .105f, age));
        float light = Min(1f, grand) * impact * (1f - Smooth(.086f, .31f, age));
        for (int branch = 0; branch < 7; branch++)
        {
            float angle = branch * 2.399963f + Noise(seed, branch + 651) * .40f;
            Vector2 along = new(Cos(angle), Sin(angle));
            Vector2 side = new(-along.y, along.x);
            Vector2 split = foot + (along * .48f + side * .11f) * reach;
            Vector2 second = foot + (along * .72f - side * .07f) * reach;
            Vector2 end = foot + along * reach;
            Vector2 tip = foot + (along * .70f + side * .30f) * reach;
            Trace(ground, foot, split, 2.0f, light * .84f, light * .27f, material);
            Trace(ground, split, second, 1.55f, light, light * .38f, material);
            Trace(ground, second, end, .90f, light * .65f, material: material);
            Trace(ground, split, tip, .88f, light * .63f, material: material);
        }
    }
}
