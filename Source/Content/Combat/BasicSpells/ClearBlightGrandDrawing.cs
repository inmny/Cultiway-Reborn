using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ClearBlightCast
{
    /// <summary>巨叶离地与地面投影各用一张画布，坐标仍跟随原术的叶心。</summary>
    private const int GrandCanvasSize = 256;
    private static readonly Vector2 GrandCenter = Vector2.one * (GrandCanvasSize * .5f);
    private PixelWorldCanvas grandGround, grandAir;

    /// <summary>在地面、人物前景分别建立巨叶画层。</summary>
    private void CreateGrandDrawing()
    {
        grandGround = Own(new PixelWorldCanvas(Root, "净疫巨相 · 投影",
            RenderSortingLayerNames.Objects_4, -106, GrandCanvasSize, GrandCanvasSize, Density));
        grandAir = Own(new PixelWorldCanvas(Root, "净疫巨相 · 白脉",
            RenderSortingLayerNames.EffectsTop_5, 1, GrandCanvasSize, GrandCanvasSize, Density));
    }

    /// <summary>巨叶沿原术路线拱起，从肩后翻到肩前。只有实际清除后才从触点掉落碎叶。</summary>
    /// <param name="elapsed">整招经过的世界秒数。</param>
    private void DrawGrand(float elapsed)
    {
        float gather = SmoothStep(.08f, 1f, InverseLerp(0f, ReleaseAt, poseAt));
        float flight = InverseLerp(ReleaseAt, ContactAt, poseAt);
        float turn = InverseLerp(TurnAt, ContactAt, poseAt);
        float growth = appearance.At(poseAt, appearance.Seconds);
        float settle = resolvedAt < 0f ? 0f : Clamp01((elapsed - resolvedAt) / SettleFor);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.30f, .95f, settle));
        float arch = Sin(PI * flight);
        float lift = leaf.z + .72f * (growth - 1f) * arch;
        float length = .65f * growth * gather * Lerp(1f, .13f, settle);
        float breadth = .37f * growth * gather * Lerp(1f, .10f, settle);
        float folded = Lerp(.28f, 1f, Abs(Cos(PI * turn)));
        float heading = LerpAngle(Atan2(direction.y, direction.x) * Rad2Deg,
            Atan2(facing.y, facing.x) * Rad2Deg, turn * .65f) * Deg2Rad;
        Vector2 axis = new(Cos(heading), Sin(heading));
        Vector2 cross = new(-axis.y, axis.x);
        Vector2 foot = leaf;

        grandGround.Clear();
        grandAir.Clear();
        grandGround.Place(foot, false);
        grandAir.Place(foot + Vector2.up * lift, false);

        Vector2 Shade(float along, float across) =>
            GrandCenter + (axis * (length * along) + cross * (breadth * across * folded)) * Density;
        if (length > .05f)
            grandGround.Poly("#183c35", opacity * Lerp(.60f, .31f, arch),
                Shade(-.95f, 0f), Shade(-.43f, -.91f), Shade(.32f, -.80f), Shade(1.05f, .04f),
                Shade(.31f, .85f), Shade(-.42f, .77f));

        if (!released || arch > .12f)
            PaintBud(axis, cross, growth, gather, arch, lift);
        PaintGrandLeaf(axis, cross, length, breadth, folded, growth, turn, arch, opacity);
        if (cleared) PaintGrandFall(axis, cross, growth, settle, leaf.z);
        grandGround.Publish();
        grandAir.Publish();
    }

    /// <summary>手边以两片合拢的托叶起势，主叶抬升后，托叶留在离手处合下。</summary>
    /// <param name="axis">主叶来向。</param>
    /// <param name="cross">来向两侧。</param>
    /// <param name="growth">本帧的增长倍率。</param>
    /// <param name="gather">蓄叶进度。</param>
    /// <param name="arch">离地抬升的相对高度。</param>
    /// <param name="lift">主叶画层相对地面的高度。</param>
    private void PaintBud(Vector2 axis, Vector2 cross, float growth, float gather, float arch, float lift)
    {
        Vector2 basePoint = GrandCenter + ((Vector2)(launch - leaf) + Vector2.up * (launch.z - lift)) * Density;
        float spread = (1.1f + .17f * growth) * gather * Density;
        float folding = released ? 1f - InverseLerp(ReleaseAt, TurnAt, poseAt) : 1f;
        float height = .95f * gather * folding;
        Vector2 crown = basePoint + (axis * .42f + Vector2.up * height) * spread;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outer = cross * (side * spread);
            grandAir.Poly("#285343", folding * .9f, basePoint, basePoint + outer * .87f,
                crown + outer * (.63f + arch * .32f), crown);
            grandAir.Poly("#9ad488", folding * .85f, basePoint + outer * .18f, crown + outer * .13f,
                crown + outer * .46f, basePoint + outer * .64f);
        }
    }

    /// <summary>从中央叶脉向两侧展开两片带折高的叶肉，翻肩时暗背逐步让出正面。</summary>
    /// <param name="axis">叶脉在地图上的方向。</param>
    /// <param name="cross">与叶脉垂直的横向。</param>
    /// <param name="length">叶尖在地面方向上的长度。</param>
    /// <param name="breadth">叶肉尚未翻折时的半宽。</param>
    /// <param name="folded">翻面时可见的横向宽度。</param>
    /// <param name="growth">本帧的增长倍率。</param>
    /// <param name="turn">翻过肩膀的进度。</param>
    /// <param name="arch">离地抬升的相对高度。</param>
    /// <param name="opacity">叶片退场时的可见度。</param>
    private void PaintGrandLeaf(Vector2 axis, Vector2 cross, float length, float breadth, float folded,
        float growth, float turn, float arch, float opacity)
    {
        if (opacity <= 0f) return;
        Vector2 Point(float along, float across)
        {
            float ridge = (1f - along * along) * (1f - Abs(across));
            float height = (ridge * (.34f + .43f * arch) + across * .47f * Sin(PI * turn)) * breadth;
            return GrandCenter + (axis * (length * along) + cross * (breadth * across * folded) +
                Vector2.up * height) * Density;
        }

        bool faceUp = turn > .54f;
        grandAir.Poly("#203f35", opacity, Point(-1f, 0f), Point(-.64f, -.66f), Point(-.23f, -1f),
            Point(.34f, -.83f), Point(.71f, -.45f), Point(1f, .03f), Point(.55f, .60f), Point(.10f, 1f),
            Point(-.37f, .91f), Point(-.74f, .44f));
        grandAir.Poly(faceUp ? "#78bd78" : "#467b59", opacity, Point(-.90f, -.02f), Point(-.56f, -.56f),
            Point(-.20f, -.89f), Point(.31f, -.72f), Point(.67f, -.37f), Point(.94f, .04f), Point(.10f, .15f));
        grandAir.Poly(faceUp ? "#c8ea98" : "#78ad71", opacity, Point(-.89f, .02f), Point(.10f, -.06f),
            Point(.94f, .04f), Point(.50f, .54f), Point(.08f, .89f), Point(-.37f, .79f), Point(-.64f, .37f));
        grandAir.Poly(faceUp ? "#e3f3b4" : "#9ecc88", opacity * .84f, Point(-.79f, .04f),
            Point(-.41f, .37f), Point(.14f, .48f), Point(.70f, .13f), Point(.17f, .11f), Point(-.24f, .14f));
        grandAir.Bar(Point(-.86f, .02f), Point(.90f, .05f), Lerp(.8f, 2.0f, InverseLerp(1f, 6f, growth)),
            faceUp ? "#efffdc" : "#abd58c", opacity);

        for (int rib = 0; rib < 6; rib++)
        {
            float unfold = InverseLerp(1f + rib * .55f, 2.4f + rib * .55f, growth);
            if (unfold <= 0f) continue;
            float along = -.57f + rib * .205f;
            float reach = (.65f - .37f * Abs(along)) * unfold;
            grandAir.Bar(Point(along, 0f), Point(along + .19f, reach), 1f, "#e1fac5", opacity * .88f);
            grandAir.Bar(Point(along, 0f), Point(along + .14f, -reach), 1f, "#a1d087", opacity * .74f);
        }
    }

    /// <summary>确认清除后，碎叶从真触点分层散开，最后在地面留下转瞬即逝的短瓣。</summary>
    /// <param name="axis">触点的来向。</param>
    /// <param name="cross">触点的横向。</param>
    /// <param name="growth">碎叶能落到的最大宽度。</param>
    /// <param name="settle">收势经过的比例。</param>
    /// <param name="touchHeight">触点相对地面的高度。</param>
    private void PaintGrandFall(Vector2 axis, Vector2 cross, float growth, float settle, float touchHeight)
    {
        for (int index = 0; index < 12; index++)
        {
            float life = InverseLerp((index % 3) * .08f, 1f, settle);
            float angle = index * 2.39996f;
            Vector2 heading = axis * Cos(angle) + cross * Sin(angle);
            Vector2 foot = heading * (.44f * growth * SmoothStep(0f, 1f, life));
            float height = touchHeight * (1f - life) + (.8f + (index % 3) * .46f) * Sin(PI * life);
            float grain = Lerp(8.5f, 2.2f, life);
            Vector2 grainSide = new(-heading.y, heading.x);
            Vector2 point = GrandCenter + (foot + Vector2.up * (height - touchHeight)) * Density;
            grandAir.Poly(index % 3 == 0 ? "#e6e1a4" : "#bbeb92", 1f - life,
                point + heading * grain, point + grainSide * (grain * .55f), point - heading * (grain * .62f),
                point - grainSide * (grain * .48f));
            float groundOpacity = Sin(PI * InverseLerp(.48f, 1f, life)) * .70f;
            if (groundOpacity > 0f)
                grandGround.Bar(GrandCenter + foot * Density, GrandCenter + foot * Density + heading * 6f,
                    2.4f, "#b9db87", groundOpacity);
        }
    }
}
