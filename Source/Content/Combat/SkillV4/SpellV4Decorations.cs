using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>接续可附在前招轮廓上的材质。法术形体和骑士兵器共用这些画法。</summary>
internal static class SpellV4Decorations
{
    /// <summary>毒沼公开的毒饰。</summary>
    internal const string Poison = "poison";
    /// <summary>炎柱公开的附焰。</summary>
    internal const string Fire = "fire";
    /// <summary>五种按后招元素选取的装饰名称。</summary>
    private const string Lightning = "lightning", Earth = "earth", Water = "water", Yin = "yin", Yang = "yang";
    /// <summary>让相邻碎片落在轮廓不同位置的角度间隔。</summary>
    private const float OrbitStep = 2.39996f;

    /// <summary>按装饰名称取得绘制方法。</summary>
    internal static IReadOnlyDictionary<string, SpellDecoration> Painters { get; } =
        new Dictionary<string, SpellDecoration>
        {
            [Poison] = DrawPoison, [Fire] = DrawFire, [Lightning] = DrawLightning,
            [Earth] = DrawEarth, [Water] = DrawWater, [Yin] = DrawYin, [Yang] = DrawYang,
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
        return [];
    }

    /// <summary>短促的折线贴着轮廓放电，亮芯随错开的电拍跳动。</summary>
    private static void DrawLightning(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 2; index++)
        {
            float beat = frame.Age * 11f + index * .47f;
            int tick = Mathf.FloorToInt(beat);
            float flash = Mathf.Lerp(.95f, .45f, beat - tick);
            float angle = SeedAngle(frame) + index * Mathf.PI + tick * .71f;
            Vector3 start = volume.Rim(angle - .54f, -.23f, 1.16f);
            Vector3 bend = volume.Rim(angle - .15f, .38f, 1.38f);
            Vector3 elbow = volume.Rim(angle + .02f, .04f, 1.06f);
            Vector3 tip = volume.Rim(angle + .48f, .43f, 1.38f);
            Vector3 fork = volume.Rim(angle + .35f, -.22f, 1.46f);
            Arc(start, bend);
            Arc(bend, elbow);
            Arc(elbow, tip);
            brush.Line(elbow, fork, .055f, "#66aef5", flash);
            brush.Disc(bend, new Vector2(.066f, .05f), "#eefcff", flash);

            void Arc(Vector3 from, Vector3 to)
            {
                brush.Line(from, to, .13f, "#22254e", flash);
                brush.Line(from, to, .078f, "#649cff", flash);
                brush.Line(from, to, .034f, "#e2faff", flash);
            }
        }
    }

    /// <summary>碎石有暗底和亮面，在轮廓外短促抛起并下坠。</summary>
    private static void DrawEarth(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 4; index++)
        {
            float beat = frame.Age * (2f + .16f * index) + index * .29f;
            float phase = Mathf.Repeat(beat, 1f);
            float lift = phase * (1f - phase) * .9f;
            float angle = SeedAngle(frame) + index * OrbitStep + Mathf.Floor(beat) * .61f - phase * .42f;
            float opacity = Mathf.Min(1f, (1f - phase) * 2.9f);
            Vector3 stone = volume.Rim(angle, -.19f, 1.18f + phase * .35f) + Vector3.forward * lift;
            Vector3 edge = new(Mathf.Cos(angle + phase * 3f), Mathf.Sin(angle + phase * 3f), 0f);
            float radius = (.085f + index * .013f) * (1f - phase * .3f);
            brush.Line(stone - edge * radius, stone + edge * radius, radius * 1.56f, "#52302b", opacity);
            Vector3 face = stone + Vector3.forward * .045f;
            brush.Line(face - edge * radius * .72f, face + edge * radius * .57f, radius * .98f, "#b7763d", opacity);
            brush.Line(face, face + edge * radius * .63f + Vector3.forward * .045f, .054f, "#f2c17e", opacity);
            brush.Disc(volume.Rim(angle + .23f, -.52f, 1.16f + phase * .42f), new Vector2(.074f, .048f),
                "#a37155", opacity * .73f);
        }
    }

    /// <summary>两束窄水舌连续掠过轮廓，亮边在末端断成水滴。</summary>
    private static void DrawWater(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 2; index++)
        {
            float angle = SeedAngle(frame) + frame.Age * 4.2f + index * Mathf.PI;
            float swell = .5f + .5f * Mathf.Sin(frame.Age * 8f + index * 2.6f);
            Vector3 tail = volume.Rim(angle - 1.17f, -.44f, 1.18f);
            Vector3 fold = volume.Rim(angle - .72f, -.29f, 1.29f);
            Vector3 crest = volume.Rim(angle - .23f, .09f + swell * .2f, 1.35f);
            Vector3 tip = volume.Rim(angle + .2f, .32f, 1.36f);
            brush.Line(tail, fold, .092f, "#17475f", .82f);
            brush.Line(fold, crest, .175f, "#17475f", .91f);
            brush.Line(crest, tip, .105f, "#17475f", .78f);
            brush.Line(tail, fold, .039f, "#3f9fc5", .7f);
            brush.Line(fold, crest, .097f, "#58c8e4", .92f);
            brush.Line(crest, tip, .047f, "#c8f7f9", .98f);
            Vector3 drop = volume.Rim(angle + .43f, .1f + swell * .42f, 1.44f);
            brush.Disc(drop, new Vector2(.054f, .083f), "#aef1f8", .78f);
        }
    }

    /// <summary>暗纹像烟带一样向外拖长再收回，深色本体前留一点冷紫。</summary>
    private static void DrawYin(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 3; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (1.65f + index * .17f) + index * .32f, 1f);
            float curl = Mathf.Sin(phase * Mathf.PI);
            float angle = SeedAngle(frame) - frame.Age * 2.7f + index * OrbitStep;
            Vector3 tail = volume.Rim(angle - .76f, -.45f, 1.16f + .40f * curl);
            Vector3 body = volume.Rim(angle - .29f, -.14f, 1.24f + .2f * curl);
            Vector3 hook = volume.Rim(angle + .16f, .29f + .26f * curl, 1.24f);
            Vector3 tip = volume.Rim(angle + .34f, .44f, 1.1f);
            brush.Line(tail, body, .12f, "#27213d", .58f * curl);
            brush.Line(body, hook, .215f, "#211a35", .82f * curl);
            brush.Line(hook, tip, .10f, "#362246", .85f * curl);
            brush.Line(body + Vector3.forward * .05f, hook + Vector3.forward * .052f, .091f, "#775286", .88f * curl);
            brush.Line(hook + Vector3.forward * .052f, tip + Vector3.forward * .055f, .038f, "#c6a0ca", .72f * curl);
        }
    }

    /// <summary>金白棱光绕在形体外侧，依次亮起短小的光芒。</summary>
    private static void DrawYang(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 4; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (2.1f + .12f * index) + index * .24f, 1f);
            float flash = Mathf.Sin(phase * Mathf.PI);
            float angle = SeedAngle(frame) + frame.Age * 2.8f + index * OrbitStep;
            Vector3 centre = volume.Rim(angle, index % 2 == 0 ? .25f : -.22f, 1.35f + phase * .17f);
            Vector3 shine = Vector3.forward * (.13f + flash * .11f);
            Vector3 cross = (Vector3)frame.Side * (.09f + flash * .08f);
            brush.Line(centre - shine, centre + shine, .12f, "#73502e", .83f * flash);
            brush.Line(centre - cross, centre + cross, .09f, "#73502e", .72f * flash);
            brush.Line(centre - shine, centre + shine, .065f, "#ffc652", flash);
            brush.Line(centre - cross, centre + cross, .049f, "#ffe394", flash);
            brush.Disc(centre, new Vector2(.075f, .082f) * flash, "#fff5c8", flash);
        }
    }

    /// <summary>不同法术分体从各自稳定的角度开始，换帧时保持自己的节拍。</summary>
    private static float SeedAngle(in SpellFrame frame) => (frame.Seed & 255) * .093f;

    /// <summary>毒饰从任意形态的外缘取点，少量碎绿沿轮廓移动。</summary>
    private static void DrawPoison(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        int count = Mathf.Clamp(Mathf.CeilToInt(volume.Reach * 3f), 5, 14);
        for (int index = 0; index < count; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (1.1f + index % 4 * .17f) + index * .23f + frame.Seed * .37f, 1f);
            float angle = index * 2.39996f + frame.Age * 1.65f;
            Vector3 point = volume.Rim(angle, phase * 1.65f - .62f, 1.05f + phase * .18f);
            float intensity = Mathf.Pow(Mathf.Sin(phase * Mathf.PI), 1.6f);
            float radius = .055f + intensity * .035f;
            var mote = new Vector2(radius, radius * .77f);
            brush.Disc(point, mote * 1.65f, "#26462a", intensity * .47f);
            brush.Disc(point + Vector3.forward * .035f, mote, "#9eea52", intensity * .86f);
            if (index % 3 == 0)
                brush.Disc(point + new Vector3(-.025f, 0f, .06f), mote * .48f, "#e3ffad", intensity);
        }
    }

    /// <summary>附焰沿原形体的外沿移动，在高处留下几颗小火星。</summary>
    private static void DrawFire(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 6; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (3.4f + index * .17f) + index * .37f + frame.Seed * .13f, 1f);
            float intensity = Mathf.Sin(phase * Mathf.PI);
            Vector3 point = volume.Rim(index * 2.4f - frame.Age * 4f, phase * 1.7f - .8f);
            point.z += phase * .15f;
            brush.Disc(point, new Vector2(.075f, .105f) * intensity, "#b44224", intensity * .68f);
            brush.Disc(point + Vector3.forward * .028f, new Vector2(.041f, .070f) * intensity,
                phase < .55f ? "#ffe096" : "#ff8b36", intensity);
        }
    }

}
