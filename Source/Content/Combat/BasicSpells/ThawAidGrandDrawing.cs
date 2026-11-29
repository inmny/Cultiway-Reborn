using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ThawAidCast
{
    /// <summary>让六道扇肋从掌前上拔，先显出即将送往脚边的折叠形状。</summary>
    /// <param name="gather">掌前聚火的进度。</param>
    private void DrawGrandGather(float gather)
    {
        float rise = SmoothStep(0f, 1f, gather);
        Vector2 hinge = At(hand, -.12f, 0f);
        for (int rib = 0; rib < 6; rib++)
        {
            float side = (rib - 2.5f) / 2.5f;
            float lifted = rise * (1.32f - .60f * Abs(side));
            float width = rise * side * 1.10f;
            Vector2 tip = At(hand, .42f * rise, width, lifted);
            Vector2 lower = At(hand, .68f * rise, width + .12f * rise, lifted * .56f);
            back.Poly(Copper, .92f * rise, hinge, lower, tip);
            back.Bar(hinge, tip, 1.25f, Gold, rise);
        }
    }

    /// <summary>暖扇从离手处逐折撑开，并在触脚前把高折面压回地上。</summary>
    /// <param name="travel">沿真实送息路线前进的比例。</param>
    private void DrawGrandBreath(float travel)
    {
        Vector3 head = BreathPoint(travel);
        Vector3 tail = BreathPoint(Max(0f, travel - .80f));
        float growth = appearance.At(time, appearance.Seconds);
        float opening = SmoothStep(0f, 1f, travel * 3.2f);
        float spread = (.24f + .87f * opening) * growth;
        float crest = (.16f + 1.04f * Sin(PI * travel)) * growth;
        Vector2 shadowRoot = At(tail, -.50f, 0f);
        Vector2 root = At(tail, -.49f, 0f, .13f);
        Vector2 Heel(float side) => At(head, .42f - 1.24f * Pow(Abs(side), 1.7f), spread * side, .06f);
        Vector2 Rib(float side) => At(head, .05f - 1.13f * Pow(Abs(side), 1.7f), spread * side,
            crest * (1f - .66f * Abs(side)));
        for (int fold = 0; fold < 6; fold++)
        {
            float left = (fold - 3f) / 3f;
            float right = (fold - 2f) / 3f;
            Vector2 baseLeft = Heel(left), baseRight = Heel(right);
            Vector2 upperLeft = Rib(left), upperRight = Rib(right);
            Vector2 seam = Vector2.Lerp(Vector2.Lerp(upperLeft, upperRight, .44f),
                Vector2.Lerp(baseLeft, baseRight, .44f), .37f);
            back.Poly("#593D31", .63f, shadowRoot, baseLeft, baseRight);
            back.Poly(Copper, .97f, root, baseLeft, upperLeft);
            back.Poly(Amber, .97f, root, upperLeft, upperRight, baseRight);
            back.Poly(Copper, .90f, baseLeft, upperLeft, upperRight, baseRight);
            back.Poly(Amber, .96f, baseLeft, seam, upperRight, baseRight);
            back.Poly(Gold, .95f, upperLeft, upperRight, seam);
            back.Poly(Wick, .86f, root, seam, Vector2.Lerp(root, upperRight, .83f));
            back.Bar(root, upperLeft, 1.65f, Gold, .93f);
            back.Bar(upperLeft, upperRight, 1.55f, Wick, .98f);
        }
    }

    /// <summary>确认解冻后，六片冰折面从实际触点向外落下并散尽。</summary>
    /// <param name="age">从真实解冻到当前的世界秒数。</param>
    private void DrawGrandMelt(float age)
    {
        float growth = appearance.At(time, appearance.Seconds);
        for (int shard = 0; shard < 6; shard++)
        {
            float progress = Clamp01((age - .016f * shard) / (MeltTime - .016f * shard));
            float angle = (shard + .25f) * PI / 3f;
            float along = Cos(angle), across = Sin(angle);
            float radius = growth * Lerp(.13f, .61f, progress);
            float lift = growth * .62f * Sin(PI * progress);
            float width = growth * .17f * (1f - progress);
            float alpha = .88f * (1f - progress);
            Vector2 heel = At(stop, radius * along, radius * across);
            Vector2 edge = At(stop, (radius + width) * along, radius * across + width);
            Vector2 tip = At(stop, (radius + width) * along, radius * across, lift + width);
            front.Poly(IceEdge, alpha, heel, edge, tip);
            front.Poly(IceLight, alpha, Vector2.Lerp(heel, tip, .45f), edge, tip);
        }
    }
}
