using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.WarmLanternDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨灯沿原来的送灯路线开成铜叶灯盏，分画地影、实体和翻开的灯芯。</summary>
internal sealed partial class WarmLanternCast
{
    /// <summary>两层画布共用像素格，竖向为飞行和竖起的灯芯留出高度。</summary>
    private const int GrandWidth = 448, GrandHeight = 704;
    /// <summary>即使自定义配方给出更大的倍率，也为铜脚与高焰保留完整画边。</summary>
    private const float GrandMaxScale = 38f;

    /// <summary>地上的灯影单独画在人物身后，高处灯身使用原术的前景层。</summary>
    private PixelWorldCanvas grandGround, grandBody;

    /// <summary>为巨灯建立同尺寸的地面与空中画层。</summary>
    private void CreateGrandDrawing()
    {
        grandGround = Own(new PixelWorldCanvas(Root, "温灯 · 铜叶地影", RenderSortingLayerNames.EffectsBack_3,
            1, GrandWidth, GrandHeight, Density));
        grandBody = Own(new PixelWorldCanvas(Root, "温灯 · 铜叶高盏", RenderSortingLayerNames.EffectsTop_5,
            1, GrandWidth, GrandHeight, Density));
    }

    /// <summary>按发端、运送、托灯和真实结果绘制大灯，暗收时闭合而不喷火。</summary>
    private void DrawGrandLantern()
    {
        float grow = Min(GrandMaxScale, appearance.At(time, appearance.Seconds));
        float gather = SmoothStep(0f, 1f, time / GatherTime);
        float fade = resolvedAt < 0f ? 0f :
            SmoothStep(0f, 1f, (time - resolvedAt) / (cleared ? FadeTime : EmptyTime));
        float alpha = gather * (1f - fade * fade);
        float open = cleared ? SmoothStep(0f, 1f, 5f * fade) * (1f - fade * fade) : 0f;
        float halfWidth = grow * (2.7f + 1.4f * gather) * (1f - .72f * fade * fade);
        float height = (Clamp(focus.z, .3f, 3f) * Density + grow * (1f + 1.25f * gather)) * (1f - .48f * fade);
        var groundPoint = new Vector2(focus.x, focus.y);
        var centre = new Vector2(Round(groundPoint.x * Density), Round(groundPoint.y * Density)) / Density;
        var foot = new Vector2(GrandWidth * .5f, GrandHeight * .5f) +
                   new Vector2(groundPoint.x - centre.x, centre.y - groundPoint.y) * Density;
        var bowl = foot + Vector2.down * height;
        grandGround.Place(centre, false);
        grandBody.Place(centre, false);
        grandGround.Clear();
        grandBody.Clear();

        DrawGrandGround(foot, bowl, halfWidth, alpha, open);
        DrawGrandBowl(bowl, halfWidth, alpha, open);
        grandGround.Publish();
        grandBody.Publish();
    }

    /// <summary>画随实际灯位移动的八边地影及方向相对的四对铜脚，脚印只表示灯位。</summary>
    /// <param name="point">灯在地面的投影中心。</param>
    /// <param name="bowl">灯在空中的中心。</param>
    /// <param name="radius">灯身半宽。</param>
    /// <param name="alpha">当前亮度。</param>
    /// <param name="open">解虚后灯芯的翻开幅度。</param>
    private void DrawGrandGround(Vector2 point, Vector2 bowl, float radius, float alpha, float open)
    {
        grandGround.Disc(point, radius, radius * .40f, Slot, .48f * alpha);
        Vector2 Foot(int index, float reach)
        {
            float angle = index * PI * .25f;
            return point + new Vector2(Cos(angle), .40f * Sin(angle)) * (radius * reach);
        }

        for (int index = 0; index < 8; index++)
        {
            Vector2 inner = Foot(index, .61f);
            Vector2 outer = Foot(index, 1.16f);
            grandGround.Bar(Foot(index, 1f), Foot(index + 1, 1f), 2f, Copper, alpha);
            grandGround.Bar(inner, outer, 1.5f, Gold, .85f * alpha);
            grandGround.Box(outer.x, outer.y, 4f, 3f, Amber, alpha);
            if (open > 0f)
                grandGround.Bar(Foot(index, 1.03f + open * .26f), Foot(index + 1, 1.03f + open * .26f),
                    1.5f, WarmLanternDrawing.Core, open * alpha);
        }

        // 细铜链把空中的灯盏接回地脚，翻芯时依次折回。
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 lip = bowl + new Vector2(side * .76f, .11f) * radius;
            Vector2 basePoint = point + new Vector2(side * .98f, .12f) * radius;
            Vector2 bend = Vector2.Lerp(lip, basePoint, .6f) + Vector2.right * (side * .16f * radius);
            grandBody.Bar(lip, bend, 1.5f, Slot, alpha);
            grandBody.Bar(bend, basePoint, 1f, Gold, .62f * alpha);
            grandBody.Box(bend.x, bend.y, 3f, 4f, Amber, alpha);
        }
    }

    /// <summary>两面铜叶包住薄盏的暗槽，真正解虚时翻开并露出向上跃起的灯芯。</summary>
    /// <param name="point">薄盏在空中的中心。</param>
    /// <param name="radius">灯身半宽。</param>
    /// <param name="alpha">当前亮度。</param>
    /// <param name="open">实际生效后的翻芯幅度。</param>
    private void DrawGrandBowl(Vector2 point, float radius, float alpha, float open)
    {
        Vector2 At(float right, float down) => point + new Vector2(right * side, down) * radius;
        grandBody.Poly(Slot, alpha, At(-1f, -.04f), At(-.56f, -.39f), At(.62f, -.39f), At(1f, -.05f),
            At(.63f, .34f), At(-.50f, .42f));
        grandBody.Poly(Copper, alpha, At(-.94f, -.02f), At(-.43f, .20f), At(.94f, -.02f), At(.60f, .29f), At(-.51f, .36f));
        grandBody.Poly(Amber, alpha, At(-.94f, -.06f), At(-.52f, -.33f), At(.60f, -.33f), At(.94f, -.06f), At(-.42f, .17f));
        grandBody.Poly(Slot, alpha, At(-.69f, -.08f), At(-.44f, -.23f), At(.55f, -.24f), At(.68f, -.09f), At(-.34f, .06f));

        int ribs = Clamp(RoundToInt(radius * .12f), 3, 16);
        for (int index = 0; index < ribs; index++)
        {
            float along = Lerp(-.70f, .74f, index / (ribs - 1f));
            grandBody.Bar(At(along, .06f), At(along * .70f, .29f), 1.5f, Gold, .74f * alpha);
            Vector2 rivet = At(along * .70f, .31f);
            grandBody.Box(rivet.x, rivet.y, 3f, 2f, Slot, alpha);
        }

        grandBody.Poly(Gold, alpha, At(-.78f, -.09f), At(-.56f, -.30f - open * .30f),
            At(-.28f, -.33f - open * .92f), At(-.24f, -.20f), At(-.52f, -.05f));
        grandBody.Poly(Amber, alpha, At(.78f, -.10f), At(.58f, -.33f - open * .60f),
            At(.26f, -.35f - open * 1.02f), At(.27f, -.19f), At(.54f, -.08f));
        if (open <= 0f) return;

        grandBody.Poly(restored > 0f ? Gold : Amber, alpha, At(-.26f, -.10f), At(-.18f, -.49f - open * .60f),
            At(.12f, -.39f - open * .95f), At(.32f, -.33f), At(.17f, -.04f));
        grandBody.Poly(WarmLanternDrawing.Core, alpha, At(-.10f, -.10f), At(.04f, -.35f - open * .82f),
            At(.16f, -.16f), At(.12f, -.05f));
        for (int index = 0; index < ribs; index++)
        {
            float along = Lerp(-.58f, .61f, index / (ribs - 1f));
            Vector2 fleck = At(along * open, -.22f - open * (.42f + .18f * (index % 3)));
            grandBody.Box(fleck.x, fleck.y, 3f, 5f, index % 3 == 0 ? WarmLanternDrawing.Core : Gold, open * alpha);
        }
    }
}
