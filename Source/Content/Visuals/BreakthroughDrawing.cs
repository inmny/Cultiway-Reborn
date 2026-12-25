using Cultiway.Content.Const;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>四种突破各有一段成形和退场。进度取自正式突破状态，画面使用实例种子。</summary>
internal static class BreakthroughDrawing
{
    /// <summary>先铺脚下的灵印，再画境界主体，最后加短暂的雷云和离场残光。</summary>
    internal static void Draw(MapSpriteEffects drawing, Actor actor, BreakthroughVisualDefinition def,
        float t, int seed, float horizontalOffset, bool attached = false)
    {
        float settle = Rise(t, 0f, .15f) * (1f - Rise(t, .72f, 1f));
        float energy = Mathf.Clamp01(.72f + def.ExtraIntensity * .24f);
        float size = Mathf.Max(.32f, actor.actor_scale);
        float radius = def.Radius * size;
        Vector2 foot = (Vector2)actor.cur_transform_position + Vector2.right * horizontalOffset;
        float head = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * actor.actor_scale;
        Vector2 above = foot + Vector2.up * (head + .45f * radius + def.HeightOffset * size);
        Color primary = WithAlpha(def.PrimaryColor, settle * energy);
        Color secondary = WithAlpha(def.SecondaryColor, settle);
        float turn = t * 5f + PixelMotion.Noise(seed, 0) * 6.28f;

        drawing.Stamp(CultivationInk.RealmSeal(def.ToLevel), foot - Vector2.up * .13f,
            radius * Mathf.Lerp(2.2f, 1.3f, Rise(t, .08f, .46f)), WithAlpha(def.SecondaryColor, settle * .46f));
        if (!attached) switch (def.ToLevel)
            {
                case XianLevels.XianBase:
                    Foundation(drawing, foot, radius, t, turn, primary, secondary);
                    break;
                case XianLevels.Jindan:
                    Jindan(drawing, foot, above, radius, t, turn, primary, secondary, def.UseFunnel);
                    break;
                case XianLevels.Yuanying:
                    Yuanying(drawing, foot, above, radius, t, turn, primary, secondary);
                    break;
                default:
                    Huashen(drawing, foot, above, radius, t, turn, primary, secondary);
                    break;
            }

        float weather = PixelMotion.Noise(seed, 1);
        if (def.UseCloud && (def.ToLevel != XianLevels.Yuanying || weather < def.LightningChance + .3f))
            Clouds(drawing, above, radius, t, turn, primary);
        if (weather < def.LightningChance && def.ToLevel >= XianLevels.Yuanying)
        {
            float light = Rise(t, .435f, .465f) * (1f - Rise(t, .48f, .55f));
            drawing.Stamp(CultivationInk.Lightning, above + Vector2.up * (.65f * radius), radius * 1.07f,
                new Color(.75f, .91f, 1f, light));
        }

        float burst = Rise(t, .43f, .48f) * (1f - Rise(t, .65f, .95f));
        float spread = Rise(t, .47f, .94f);
        if (def.Shockwave || def.ToLevel == XianLevels.Jindan)
        {
            float pulse = burst * (1f - Rise(t, .58f, .75f));
            drawing.Stamp(CultivationInk.RealmSeal(def.ToLevel), foot, radius * (.7f + 2.3f * spread),
                WithAlpha(def.SecondaryColor, pulse * .8f));
        }
        int flecks = Mathf.Clamp(def.BaseParticleCount / 4, 4, 20);
        for (int i = 0; i < flecks; i++)
        {
            float angle = i * 2.39996f + PixelMotion.Noise(seed, i + 13) * .55f;
            float distance = radius * spread * (.5f + PixelMotion.Noise(seed, i + 39) * .85f);
            Vector2 origin = def.ToLevel == XianLevels.XianBase ? foot : Vector2.Lerp(above, foot, spread);
            Vector2 offset = CultivationInk.Orbit(angle, distance, .54f);
            offset.y += Mathf.Sin(spread * Mathf.PI) * radius * .42f;
            drawing.Stamp(i % 3 == 0 ? CultivationInk.Star : CultivationInk.Stream, origin + offset,
                radius * (.19f - .085f * spread), WithAlpha(i % 2 == 0 ? def.PrimaryColor : def.SecondaryColor, burst),
                angle * Mathf.Rad2Deg);
        }
    }

    /// <summary>筑基先把液态灵气收进两股旋流，闭合时在脚边滴落并溅开。</summary>
    private static void Foundation(MapSpriteEffects drawing, Vector2 foot, float r, float t, float turn,
        Color cold, Color warm)
    {
        float gather = Rise(t, .05f, .47f);
        Vector2 center = foot + Vector2.up * (r * Mathf.Lerp(.75f, .28f, gather));
        float reach = r * Mathf.Lerp(1.10f, .33f, gather);
        Color flow = WithAlpha(cold, cold.a * (1f - Rise(t, .50f, .76f)));
        CultivationInk.Arc(drawing, center, reach, .58f, turn, 2.6f, 9, r * .58f, flow);
        CultivationInk.Arc(drawing, center, reach, .58f, turn + Mathf.PI, 2.6f, 9, r * .50f, flow);
        for (int i = 0; i < 3; i++)
        {
            float drop = Rise(t, .37f + i * .055f, .58f + i * .055f);
            float alpha = Mathf.Sin(drop * Mathf.PI) * warm.a;
            Vector2 point = foot + new Vector2(r * (i - 1) * .32f, r * (.94f - drop));
            drawing.Stamp(CultivationInk.Element(2), point, r * (.26f - .05f * drop), WithAlpha(warm, alpha));
        }
    }

    /// <summary>结丹让高处的灵流在丹火周围收尖，收拢之后才能看到金丹反光。</summary>
    private static void Jindan(MapSpriteEffects drawing, Vector2 foot, Vector2 above, float r, float t, float turn,
        Color cold, Color gold, bool funnel)
    {
        float gather = Rise(t, .03f, .48f);
        Vector2 center = Vector2.Lerp(foot, above, .84f);
        if (funnel)
        {
            for (int row = 0; row < 3; row++)
            {
                Vector2 at = center + Vector2.up * (r * (.10f + .28f * row));
                float span = r * (.22f + .25f * row) * (1.15f - gather * .57f);
                CultivationInk.Arc(drawing, at, span, .41f, turn + row * 1.7f, 4.8f, 11, r * (.22f + .06f * row),
                    WithAlpha(cold, cold.a * (1f - Rise(t, .44f, .73f))));
            }
        }
        float formed = Rise(t, .30f, .50f);
        drawing.Stamp(CultivationInk.Pill, center, r * (.25f + .47f * formed), WithAlpha(gold, gold.a * formed));
        float flash = Rise(t, .42f, .48f) * (1f - Rise(t, .49f, .65f));
        drawing.Stamp(CultivationInk.Star, center + Vector2.one * (r * .20f), r * (.48f + flash * .7f),
            new Color(1f, .97f, .75f, flash));
    }

    /// <summary>丹壳先出现裂纹并向两侧飞散，中央升出盘坐元婴。</summary>
    private static void Yuanying(MapSpriteEffects drawing, Vector2 foot, Vector2 above, float r, float t, float turn,
        Color gold, Color violet)
    {
        float split = Rise(t, .36f, .63f);
        Vector2 center = Vector2.Lerp(foot, above, .73f);
        drawing.Stamp(t < .33f ? CultivationInk.Pill : CultivationInk.CrackedPill, center,
            r * (.56f + .36f * Rise(t, .05f, .35f)), WithAlpha(gold, gold.a * (1f - split)));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 fragment = center + new Vector2(side * split * r * .81f, split * r * .26f);
            drawing.Stamp(CultivationInk.Element(7), fragment, r * (.45f - .21f * split),
                WithAlpha(gold, gold.a * Mathf.Sin(split * Mathf.PI)), side * split * 122f);
        }
        float arise = Rise(t, .39f, .67f);
        Vector2 soul = Vector2.Lerp(center, above, arise);
        drawing.Stamp(CultivationInk.Soul, soul, r * (.45f + arise * .40f), WithAlpha(violet, violet.a * arise));
        CultivationInk.Arc(drawing, soul - Vector2.up * r * .38f, r * .62f, .28f, turn, 4.5f, 9, r * .34f,
            WithAlpha(violet, violet.a * arise));
    }

    /// <summary>化神先拉出一对上升气带，最高处成像，随后由外向内收回。</summary>
    private static void Huashen(MapSpriteEffects drawing, Vector2 foot, Vector2 above, float r, float t, float turn,
        Color light, Color violet)
    {
        float rise = Rise(t, .06f, .51f);
        float withdraw = Rise(t, .68f, 1f);
        Vector2 crown = Vector2.Lerp(foot, above + Vector2.up * r * .37f, rise - withdraw * .35f);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 8; i++)
            {
                float fraction = i / 7f;
                float lateral = Mathf.Sin((fraction * .9f + .09f) * Mathf.PI) * r * (1f - withdraw);
                Vector2 center = Vector2.Lerp(foot, crown, fraction);
                center.x += side * lateral * (.68f + .28f * Mathf.Cos(turn + fraction * 5f));
                center.y -= lateral * .22f;
                drawing.Stamp(CultivationInk.Stream, center, r * (.35f + .30f * fraction),
                    WithAlpha(i % 3 == 0 ? violet : light, light.a * rise * (.30f + .69f * fraction)),
                    90f - side * Mathf.Cos(fraction * Mathf.PI) * 62f);
            }
        }
        float form = Rise(t, .32f, .56f);
        Color figure = Color.Lerp(light, violet, .34f);
        drawing.Stamp(CultivationInk.RealmSeal(XianLevels.Huashen), crown, r * 2.1f, WithAlpha(violet, violet.a * form * .63f));
        drawing.Stamp(CultivationInk.Soul, crown, r * (1.05f + .34f * form), WithAlpha(figure, light.a * form));
        drawing.Stamp(CultivationInk.Star, crown + Vector2.up * r * .78f, r * .58f, WithAlpha(light, light.a * form));
    }

    /// <summary>高处云带的底色和亮面一起移动，留出中间及人物的轮廓。</summary>
    private static void Clouds(MapSpriteEffects drawing, Vector2 above, float r, float t, float turn, Color tint)
    {
        float alpha = tint.a * .56f * (1f - Rise(t, .56f, .9f));
        for (int i = 0; i < 3; i++)
        {
            float angle = turn * .65f + i * 2.09f;
            Vector2 point = above + Vector2.up * r * .71f + CultivationInk.Orbit(angle, r * 1.25f, .21f);
            drawing.Stamp(CultivationInk.Cloud, point, r * (1f + .34f * Mathf.Sin(angle)), WithAlpha(tint, alpha));
        }
    }

    /// <summary>在指定一段时间内从零平滑升到一。</summary>
    internal static float Rise(float time, float start, float end) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

    /// <summary>保持材质的本色，按当前阶段给出透明度。</summary>
    internal static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
}
