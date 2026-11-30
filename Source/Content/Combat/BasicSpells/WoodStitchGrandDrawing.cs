using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WoodStitchCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相把原有三段叶丝画成高拱，确认恢复后在真实脚点展开多层叶瓣。</summary>
internal sealed partial class WoodStitchDrawing
{
    /// <summary>分段取叶丝、花瓣与余散，只从实际接触处开花。</summary>
    private void DrawGrand()
    {
        float size = Min(appearance.At(time, appearance.Seconds), 22f);
        if (settledAt >= 0f)
        {
            if (restored > 0) DrawGrandBloom((time - settledAt) / GrandPetalSlowdown, size);
            else DrawScatter(time - settledAt);
            return;
        }

        if (releasedAt < 0f)
        {
            float gather = Clamp01(time / Windup);
            Vector2 start = PixelAt(hand);
            Vector3 handSide = new(-forward.y, forward.x, 0f);
            for (int leaf = -1; leaf <= 1; leaf++)
            {
                Vector3 point = hand + handSide * (leaf * size * .34f) +
                    Vector3.forward * ((1.3f - Abs(leaf) * .35f) * size * (.36f + .30f * gather));
                DrawLeaf(start, PixelAt(point), (leaf >= 0 ? 1f : -1f) * (3f + 2.2f * size), .9f, true);
            }
            return;
        }

        float head = Clamp01((time - releasedAt) / Travel);
        float tail = Max(0f, head - .76f);
        Vector3 side = new(-forward.y, forward.x, 0f);
        for (int section = 0; section < 16; section++)
        {
            float from = Max(tail, section / 16f);
            float to = Min(head, (section + 1) / 16f);
            if (to <= from) continue;
            Vector3 ridge = GrandThread(to, size, side);
            Vector2 root = PixelAt(GrandThread(from, size, side));
            Vector2 end = PixelAt(ridge);
            float weight = Lerp(.46f, 1f, 1f - Clamp01((head - to) / .76f));
            back.Bar(root, end, (2.2f + size * .69f) * weight, LeafEdge, weight);
            back.Bar(root, end, .85f + size * .20f, LeafLight, weight);
            float lean = section % 2 == 0 ? -1f : 1f;
            float spread = Sin(to * PI) * size * .34f;
            Vector3 leaf = ridge + side * (lean * spread) - new Vector3(forward.x, forward.y, -.22f) * spread;
            DrawLeaf(end, PixelAt(leaf), lean * (2.5f + .72f * size), weight, true);
        }
    }

    /// <summary>三段叶丝仍从掌前送到原脚点，途中交错横折并抬成叶拱。</summary>
    /// <param name="progress">原叶丝沿途的进度。</param>
    /// <param name="size">当前目标画法倍率。</param>
    /// <param name="side">垂直施放方向的地面向量。</param>
    private Vector3 GrandThread(float progress, float size, Vector3 side)
    {
        float arch = Sin(progress * PI);
        return ThreadPoint(progress) - (Vector3)(forward * (arch * size * .55f)) +
            side * (Sin(progress * 2f * PI) * size * .34f * arch) + Vector3.forward * (arch * size * .78f);
    }

    /// <summary>在真正疗伤的脚点交错展开外层地瓣与内层立瓣，沿叶脉逐片收拢。</summary>
    /// <param name="age">确认生命增加后经过的时间。</param>
    /// <param name="size">脚瓣的当前画法倍率。</param>
    private void DrawGrandBloom(float age, float size)
    {
        Vector2 origin = PixelAt(foot);
        for (int layer = 0; layer < 2; layer++)
        {
            int count = layer == 0 ? 10 : 6;
            for (int index = 0; index < count; index++)
            {
                float elapsed = age - layer * .028f - index * .004f;
                if (elapsed < 0f) continue;
                float unfold = PixelMotion.EaseOut(elapsed / .09f);
                float fold = InverseLerp(.10f, .22f, elapsed);
                float alpha = 1f - InverseLerp(.13f, .23f, elapsed);
                if (alpha <= 0f) continue;
                float angle = 2f * PI * (index + layer * .5f) / count;
                Vector2 direction = new(Cos(angle), Sin(angle));
                Vector2 across = new(-direction.y, direction.x);
                float length = size * (layer == 0 ? .88f : .43f) * unfold * Lerp(1f, .42f, fold);
                float lift = size * (layer == 0 ? .16f : .64f) * unfold * (1f - fold);
                Vector3 ground = foot + (Vector3)(direction * length);
                Vector3 shoulder = Vector3.Lerp(foot, ground, .55f) + Vector3.forward * (lift * .50f);
                Vector3 edge = (Vector3)(across * (length * .32f));
                Vector2 tip = PixelAt(ground + Vector3.forward * lift);
                Vector2 left = PixelAt(shoulder - edge);
                Vector2 right = PixelAt(shoulder + edge);
                Vector2 vein = PixelAt(shoulder + Vector3.forward * (lift * .20f));
                PixelWorldCanvas canvas = direction.y < 0f ? front : back;
                canvas.Poly(PetalEdge, alpha, origin, left, tip, right);
                canvas.Poly(PetalFace, alpha, origin, Vector2.Lerp(left, vein, .2f), tip, vein);
                canvas.Poly(PetalLight, alpha, origin, vein, tip, Vector2.Lerp(right, vein, .32f));
                canvas.Bar(Vector2.Lerp(origin, vein, .4f), Vector2.Lerp(vein, tip, .65f), 1f, PetalTip, alpha);
                for (int rib = 1; rib <= 3; rib++)
                {
                    float at = rib * .17f;
                    Vector2 joint = Vector2.Lerp(vein, tip, at + .13f);
                    canvas.Bar(joint, Vector2.Lerp(left, tip, at), .65f, PetalEdge, alpha * .62f);
                    canvas.Bar(joint, Vector2.Lerp(right, tip, at), .75f, PetalTip, alpha * .84f);
                }
            }
        }
    }
}
