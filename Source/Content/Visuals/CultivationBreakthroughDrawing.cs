using Cultiway.Content.Components;
using Cultiway.Core.Libraries;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.BreakthroughDrawing;

namespace Cultiway.Content.Visuals;

/// <summary>魔法、骑士、妖修与通用画法在同一时间线上聚拢、成形并消散。</summary>
internal static class CultivationBreakthroughDrawing
{
    /// <summary>先铺脚下的纹样，再按体系表演主体，在末尾用相应材质收势。</summary>
    internal static void Draw(MapSpriteEffects drawing, Actor actor, Entity entity, BaseCultisysAsset system,
        in CultivationBreakthroughCue cue, float time, float horizontalOffset, bool attached = false)
    {
        var profile = CultivationVisualProfile.For(system);
        int tier = CultivationVisualProfile.Tier(system, cue.Level);
        float growth = Rise(time, .02f, .42f);
        float release = Rise(time, .52f, .95f);
        float strength = Rise(time, 0f, .12f) * (1f - Rise(time, .65f, 1f));
        float radius = Mathf.Max(.32f, actor.actor_scale) * (3.2f + tier * .57f);
        Vector2 foot = (Vector2)actor.cur_transform_position + Vector2.right * horizontalOffset;
        float bodyHeight = Mathf.Max(5f, actor.getAnimationFrameData()?.size_unit.y ?? 8f) * actor.actor_scale;
        Vector2 above = foot + Vector2.up * (bodyHeight + radius * .42f);
        Color dark = WithAlpha(profile.Primary, strength * .80f);
        Color shine = WithAlpha(profile.Highlight, strength);
        drawing.Stamp(CultivationInk.RealmSeal(tier), foot - Vector2.up * .10f, radius * (1.5f + growth * .45f),
            WithAlpha(dark, strength * .68f));

        if (!attached) switch (profile.Drawing)
            {
                case CultivationVisualProfile.Form.Knight:
                    TemperVigor(drawing, foot, above, radius, growth, release, dark, shine);
                    break;
                case CultivationVisualProfile.Form.Yao:
                    RefineBody(drawing, entity, cue.Level, foot, above, radius, growth, release, dark, shine);
                    break;
                default:
                    AssembleSigil(drawing, profile.Emblem, foot, above, radius, growth, release, tier, time, dark, shine);
                    break;
            }

        // 让碎光在大形建立之后才飞出，速度、方位与出现先后固定在本次种子上。
        for (int i = 0; i < 5 + tier * 2; i++)
        {
            float age = Rise(time, .45f + PixelMotion.Noise(cue.Seed, i) * .16f, .96f);
            float angle = i * 2.39996f + PixelMotion.Noise(cue.Seed, i + 23) * .7f;
            Vector2 point = foot + CultivationInk.Orbit(angle, radius * (age * 1.5f + .30f));
            point.y += radius * Mathf.Sin(age * Mathf.PI) * (.6f + .3f * PixelMotion.Noise(cue.Seed, i + 36));
            Color tint = WithAlpha(i % 2 == 0 ? dark : shine, Mathf.Sin(age * Mathf.PI) * strength);
            drawing.Stamp(profile.Drawing == CultivationVisualProfile.Form.Knight ? CultivationInk.Element(0) : CultivationInk.Star,
                point, radius * (.24f - age * .09f), tint, angle * Mathf.Rad2Deg);
        }
    }

    /// <summary>魔法把星点分成上下两层，蓝紫咒纹收束成一枚立体符印。</summary>
    private static void AssembleSigil(MapSpriteEffects drawing, PixelImage emblem, Vector2 foot, Vector2 above,
        float radius, float growth, float release, int tier, float time, Color violet, Color blue)
    {
        Vector2 center = Vector2.Lerp(foot + Vector2.up * .30f, above + Vector2.up * radius * .44f, growth);
        float orbit = radius * (1.05f - growth * .32f + release * .39f);
        for (int row = 0; row < 2; row++)
        {
            Vector2 at = center + Vector2.up * (row * radius * .44f);
            int count = 4 + tier;
            for (int i = 0; i < count; i++)
            {
                float angle = time * (row == 0 ? 6.1f : -5.7f) + i * Mathf.PI * 2f / count + row;
                Vector2 location = at + CultivationInk.Orbit(angle, orbit * (1f - row * .22f), .38f);
                Color tint = row == 0 ? violet : blue;
                drawing.Stamp(i % 2 == row ? emblem : CultivationInk.Star, location,
                    radius * (.24f + growth * .07f), WithAlpha(tint, tint.a * (1f - release)));
            }
        }
        drawing.Stamp(emblem, center + Vector2.up * radius * .25f,
            radius * (.33f + growth * .73f - release * .22f), WithAlpha(blue, blue.a * growth));
    }

    /// <summary>骑士斗气沉脚后由两侧弹起，短促显露铜盾中脊和飞屑。</summary>
    private static void TemperVigor(MapSpriteEffects drawing, Vector2 foot, Vector2 above, float radius, float growth,
        float release, Color copper, Color light)
    {
        float range = radius * (.42f + .84f * growth + release * .2f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 at = foot + new Vector2(side * range * .45f, radius * growth * .39f);
            CultivationInk.Arc(drawing, at, range * .54f, .69f, side > 0 ? -.40f : 2.12f,
                1.8f, 7, radius * (.79f - release * .40f), WithAlpha(copper, copper.a * .88f));
            drawing.Stamp(CultivationInk.Stream, at + new Vector2(side * range * .28f, radius * growth * .32f),
                radius * (.64f - release * .28f), light, side > 0 ? 51f : 129f);
        }
        Vector2 crest = Vector2.Lerp(foot + Vector2.up * .15f, above, growth);
        drawing.Stamp(CultivationVisualProfile.Shield, crest, radius * (.4f + .76f * growth),
            WithAlpha(light, light.a * growth));
        drawing.Stamp(CultivationInk.Star, crest + new Vector2(radius * .34f, radius * .34f), radius * .48f,
            WithAlpha(light, light.a * Mathf.Sin(growth * Mathf.PI)));
    }

    /// <summary>炼血由下往上点亮，妖躯翻出爪痕，凝丹显示真实丹色，化形时两侧妖气分开。</summary>
    private static void RefineBody(MapSpriteEffects drawing, Entity entity, int level, Vector2 foot, Vector2 above,
        float radius, float growth, float release, Color jade, Color red)
    {
        if (level >= 3 && entity.TryGetComponent(out YaoCore core))
            jade = WithAlpha(CultivationVisualProfile.YaoCoreColor(core.CorePatternId), jade.a);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 5; i++)
            {
                float rise = growth * (i + 1) / 5f;
                float distance = radius * (.32f + .46f * Mathf.Sin(rise * Mathf.PI) + release * .22f);
                Vector2 point = foot + new Vector2(side * distance, (above.y - foot.y) * rise);
                Color tint = level == 1 || i % 3 == 0 ? red : jade;
                drawing.Stamp(level == 1 ? CultivationInk.Element(2) : CultivationInk.Stream,
                    point, radius * (.16f + .25f * rise), WithAlpha(tint, tint.a * growth), 90f - side * 32f);
            }
        }

        PixelImage emblem = level switch
        {
            1 => CultivationVisualProfile.Beast,
            2 => CultivationVisualProfile.Claw,
            3 => CultivationInk.Pill,
            _ => CultivationInk.Soul
        };
        Color ink = level == 1 ? red : jade;
        Vector2 apex = Vector2.Lerp(foot + Vector2.up * radius * .41f, above, growth);
        if (level == 2) apex.x += radius * .56f;
        if (level >= 4) apex.y += radius * .59f * growth;
        drawing.Stamp(emblem, apex, radius * (.39f + growth * .76f), WithAlpha(ink, ink.a * growth));
    }
}
