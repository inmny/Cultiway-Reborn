using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>接续可附在前招轮廓上的材质。法术形体和骑士兵器共用这些画法。</summary>
internal static partial class SpellV4Decorations
{
    /// <summary>毒沼公开的毒饰。</summary>
    internal const string Poison = "poison";
    /// <summary>炎柱公开的附焰。</summary>
    internal const string Fire = "fire";
    /// <summary>五种按后招元素选取的装饰名称。</summary>
    private const string Lightning = "lightning", Earth = "earth", Water = "water", Yin = "yin", Yang = "yang";
    /// <summary>沿用已有元素的装饰名称。</summary>
    private const string Metal = "metal", Wood = "wood", Chaos = "chaos";
    /// <summary>后招配方可以明确指定的装饰名称。</summary>
    internal const string Wind = "wind", Ice = "ice", Space = "space", Time = "time";
    /// <summary>让相邻碎片落在轮廓不同位置的角度间隔。</summary>
    private const float OrbitStep = 2.39996f;

    /// <summary>按装饰名称取得绘制方法。</summary>
    internal static IReadOnlyDictionary<string, SpellDecoration> Painters { get; } =
        new Dictionary<string, SpellDecoration>
        {
            [Poison] = DrawPoison, [Fire] = DrawFire, [Lightning] = DrawLightning,
            [Earth] = DrawEarth, [Water] = DrawWater, [Yin] = DrawYin, [Yang] = DrawYang,
            [Metal] = DrawMetal, [Wood] = DrawWood, [Wind] = DrawWind, [Ice] = DrawIce,
            [Chaos] = DrawChaos, [Space] = DrawSpace, [Time] = DrawTime,
        };

    /// <summary>装配时读后招已登记的元素。配方主动公开的装饰优先。</summary>
    /// <param name="definition">接续选择的基础术。</param>
    /// <param name="recipe">后招使用的配方。</param>
    internal static IReadOnlyList<string> ForFollow(BasicSpellDefinition definition, SpellRecipe recipe)
    {
        if (recipe.PublicDecorations.Count != 0) return recipe.PublicDecorations;
        var element = SpellV4Catalog.ResolveElement(definition.Id, definition.Icon);
        if (element == SkillSemantics.Element.Lightning) return [Lightning];
        if (element == SkillSemantics.Element.Earth) return [Earth];
        if (element == SkillSemantics.Element.Water) return [Water];
        if (element == SkillSemantics.Element.Neg) return [Yin];
        if (element == SkillSemantics.Element.Pos) return [Yang];
        if (element == SkillSemantics.Element.Iron) return [Metal];
        if (element == SkillSemantics.Element.Wood) return [Wood];
        if (element == SkillSemantics.Element.Wind) return [Wind];
        if (element == SkillSemantics.Element.Ice) return [Ice];
        if (element == SkillSemantics.Element.Entropy) return [Chaos];
        return [];
    }

    /// <summary>粗蓝折电贴着外缘跳动，折角和电叉比主干先暗下去。</summary>
    private static void DrawLightning(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 2; index++)
        {
            float beat = frame.Age * 9f + index * .47f;
            int tick = Mathf.FloorToInt(beat);
            float flash = Mathf.Lerp(1f, .72f, beat - tick);
            float angle = SeedAngle(frame) + index * Mathf.PI + tick * .71f;
            Vector3 start = volume.Rim(angle - .56f, -.26f, 1.24f);
            Vector3 bend = volume.Rim(angle - .20f, .43f, 1.56f);
            Vector3 elbow = volume.Rim(angle + .04f, -.02f, 1.16f);
            Vector3 tip = volume.Rim(angle + .49f, .48f, 1.49f);
            Vector3 fork = volume.Rim(angle + .32f, -.24f, 1.56f);
            brush.Line(start, bend, .24f, "#1b2052", .97f);
            brush.Line(bend, elbow, .28f, "#1b2052", .97f);
            brush.Line(elbow, tip, .22f, "#1b2052", .97f);
            brush.Line(elbow, fork, .16f, "#1b2052", .87f);
            brush.Line(start, bend, .15f, "#527fff", flash);
            brush.Line(bend, elbow, .18f, "#80aaff", flash);
            brush.Line(elbow, tip, .13f, "#527fff", flash);
            brush.Line(elbow, fork, .093f, "#82acff", flash * .88f);
            brush.Line(bend, elbow, .091f, "#eefaff", flash);
            brush.Disc(bend, new Vector2(.084f, .075f), "#c5eeff", flash);
        }
    }

    /// <summary>有棱角的深褐碎石从形体外抛落，赭色亮面随石块一起翻动。</summary>
    private static void DrawEarth(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 4; index++)
        {
            float beat = frame.Age * (1.8f + .16f * index) + index * .29f;
            float phase = Mathf.Repeat(beat, 1f);
            float lift = phase * (1f - phase) * 1.24f;
            float angle = SeedAngle(frame) + index * OrbitStep + Mathf.Floor(beat) * .61f - phase * .42f;
            float opacity = Mathf.Min(1f, (1f - phase) * 4.3f);
            Vector3 stone = volume.Rim(angle, -.19f, 1.38f + phase * .40f) + Vector3.forward * lift;
            Vector3 edge = new(Mathf.Cos(angle + phase * 3f), Mathf.Sin(angle + phase * 3f), 0f);
            float radius = (.145f + index * .018f) * (1f - phase * .23f);
            brush.Line(stone - edge * radius, stone + edge * radius, radius * 1.74f, "#3f2a26", opacity);
            Vector3 face = stone + Vector3.forward * .069f;
            brush.Line(face - edge * radius * .73f, face + edge * radius * .61f, radius * 1.18f, "#a77243", opacity);
            brush.Line(face - edge * radius * .22f, face + edge * radius * .68f + Vector3.forward * .055f,
                .094f, "#e8c38a", opacity);
            brush.Disc(volume.Rim(angle + .24f, -.54f, 1.48f + phase * .43f), new Vector2(.091f, .067f),
                "#795746", opacity * .90f);
        }
    }

    /// <summary>两束厚水舌掠过形体，蓝青水面卷起浅色的浪尖，随后甩出水滴。</summary>
    private static void DrawWater(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 2; index++)
        {
            float angle = SeedAngle(frame) + frame.Age * 3.7f + index * Mathf.PI;
            float swell = .5f + .5f * Mathf.Sin(frame.Age * 8f + index * 2.6f);
            Vector3 tail = volume.Rim(angle - 1.27f, -.43f, 1.25f);
            Vector3 fold = volume.Rim(angle - .74f, -.29f, 1.48f);
            Vector3 crest = volume.Rim(angle - .26f, .06f + swell * .26f, 1.58f);
            Vector3 tip = volume.Rim(angle + .18f, .30f + swell * .12f, 1.46f);
            brush.Line(tail, fold, .19f, "#17395b", .96f);
            brush.Line(fold, crest, .30f, "#17395b");
            brush.Line(crest, tip, .23f, "#17395b", .96f);
            brush.Line(tail, fold, .102f, "#2c90c8", .95f);
            brush.Line(fold, crest, .20f, "#32addd");
            brush.Line(crest, tip, .125f, "#c2f4ff");
            Vector3 drop = volume.Rim(angle + .46f, .09f + swell * .47f, 1.63f);
            brush.Disc(drop, new Vector2(.101f, .126f), "#205778", .98f);
            brush.Disc(drop + Vector3.forward * .035f, new Vector2(.058f, .075f), "#9ce9ff");
        }
    }

    /// <summary>厚暗纹像烟带一样卷过形体，冷紫的内缘只露出窄亮面。</summary>
    private static void DrawYin(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 3; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (1.65f + index * .17f) + index * .32f, 1f);
            float curl = Mathf.Sin(phase * Mathf.PI);
            float opacity = .56f + .44f * curl;
            float angle = SeedAngle(frame) - frame.Age * 2.7f + index * OrbitStep;
            Vector3 tail = volume.Rim(angle - .94f, -.47f, 1.30f + .46f * curl);
            Vector3 body = volume.Rim(angle - .35f, -.16f, 1.44f + .20f * curl);
            Vector3 hook = volume.Rim(angle + .12f, .28f + .26f * curl, 1.39f);
            Vector3 tip = volume.Rim(angle + .40f, .46f, 1.15f);
            brush.Line(tail, body, .19f, "#28203f", opacity);
            brush.Line(body, hook, .34f, "#20152f", opacity);
            brush.Line(hook, tip, .20f, "#291836", opacity);
            brush.Line(body + Vector3.forward * .056f, hook + Vector3.forward * .067f,
                .18f, "#864eac", opacity);
            brush.Line(hook + Vector3.forward * .071f, tip + Vector3.forward * .053f,
                .089f, "#d4a0e7", opacity);
        }
    }

    /// <summary>金边托住错时闪亮的白色棱芒，短横芒始终保留。</summary>
    private static void DrawYang(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 4; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (2f + .12f * index) + index * .24f, 1f);
            float flash = Mathf.Sin(phase * Mathf.PI);
            float opacity = .66f + .34f * flash;
            float angle = SeedAngle(frame) + frame.Age * 2.8f + index * OrbitStep;
            Vector3 centre = volume.Rim(angle, index % 2 == 0 ? .25f : -.24f, 1.52f + phase * .18f);
            Vector3 shine = Vector3.forward * (.21f + flash * .16f);
            Vector3 cross = (Vector3)frame.Side * (.16f + flash * .10f);
            brush.Line(centre - shine, centre + shine, .19f, "#644625", opacity);
            brush.Line(centre - cross, centre + cross, .17f, "#644625", opacity);
            brush.Line(centre - shine, centre + shine, .12f, "#ffcd62", opacity);
            brush.Line(centre - cross, centre + cross, .094f, "#ffebad", opacity);
            brush.Disc(centre, new Vector2(.105f, .12f) * (.75f + .25f * flash), "#fff9dd", opacity);
        }
    }

    /// <summary>不同法术分体从各自稳定的角度开始，换帧时保持自己的节拍。</summary>
    private static float SeedAngle(in SpellFrame frame) => (frame.Seed & 255) * .093f;

    /// <summary>深绿和黄绿组成贴着外缘滚动的团雾，雾在移远时鼓起、散开。</summary>
    private static void DrawPoison(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        int count = Mathf.Clamp(Mathf.CeilToInt(volume.Reach * 3f), 5, 10);
        for (int index = 0; index < count; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (1.1f + index % 4 * .17f) + index * .23f + SeedAngle(frame), 1f);
            float growth = Mathf.Sin(phase * Mathf.PI);
            float angle = SeedAngle(frame) + index * OrbitStep + frame.Age * 1.65f;
            Vector3 point = volume.Rim(angle, phase * 1.32f - .60f, 1.22f + phase * .40f);
            float opacity = .36f + .64f * growth;
            float radius = .15f + growth * .093f;
            var puff = new Vector2(radius, radius * .81f);
            brush.Disc(point, puff, "#183a2c", opacity);
            Vector3 front = volume.Rim(angle + .23f, phase * 1.32f - .47f, 1.25f + phase * .40f);
            brush.Disc(front, puff * .68f, "#6ab43d", opacity);
            brush.Disc(front + Vector3.forward * .044f, puff * .42f, "#c5e660", opacity);
        }
    }

    /// <summary>几朵深红火舌从形体边缘卷向外侧，橘红火面随火舌的伸缩起伏。</summary>
    private static void DrawFire(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 5; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (2.5f + index * .13f) + index * .37f + SeedAngle(frame), 1f);
            float rise = Mathf.Sin(phase * Mathf.PI);
            float opacity = .57f + .43f * rise;
            float angle = SeedAngle(frame) + index * OrbitStep - frame.Age * 3.2f;
            Vector3 root = volume.Rim(angle - .36f, -.40f, 1.20f);
            Vector3 fold = volume.Rim(angle + .06f, -.03f + .28f * rise, 1.46f);
            Vector3 tip = volume.Rim(angle + .40f, .29f + .36f * rise, 1.44f + .25f * rise);
            brush.Line(root, fold, .25f + .07f * rise, "#5c222f", opacity);
            brush.Line(fold, tip, .18f + .04f * rise, "#5c222f", opacity);
            brush.Line(root + Vector3.forward * .048f, fold, .19f, "#e84a32", opacity);
            brush.Line(fold, tip, .115f, "#ff7840", opacity);
            brush.Disc(fold + Vector3.forward * .043f, new Vector2(.082f, .061f), "#ffbc61", opacity);
        }
    }
}
