using System;
using System.Linq;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>起势取决于真实阵列、接法和供力。无固定部件的单式沿用自己原术的画法。</summary>
    private static string CommonFigure(SpellV4Design design, string key)
    {
        if (design.IsKnight || design.Swarm == null && design.Cadence == null &&
            design.Arrangement == null && design.Stages == null && design.Follow == null) return null;
        // 群阵的阵位、波次和去路都写在谱里。放大、吸纳或分化不换掉出手时的排布。
        // 分化后旧成员已离阵，子锋只按自己的受力位置画，不占母阵的格子。
        bool flexible = design.Swarm != null;
        bool Fixed(string word) => !A.IsExertion(word) && !(flexible && A.IsBodyChange(word));
        if (design.Affixes.All(Fixed)) return key;
        var structural = design.CopyForEdit();
        structural.Affixes = design.Affixes.Where(Fixed).ToArray();
        return structural.Identity();
    }

    /// <summary>只存固定卷册的画稿索引。数篇同阵同接法时不得拿其中一篇冒充另一篇。</summary>
    private static void RememberFigure(string key, SpellV4Design design)
    {
        if (CommonFigure(design, key) is not { } shape) return;
        if (Illustrations.Bodies.TryGetValue(shape, out var earlier) && earlier != key)
            Illustrations.Bodies[shape] = null;
        else Illustrations.Bodies[shape] = key;
    }

    /// <summary>按当前世界真正登记的成品查一次。改阵、改路、改实伤与收脚条件都不会复用旧势。</summary>
    internal static string FindFigure(CompiledSpellV4 result)
    {
        if (lessons.ContainsKey(result.Id) || CommonFigure(result.Design, result.Id) is not { } shape) return null;
        return Illustrations.Bodies.TryGetValue(shape, out var original) ? original : null;
    }

    /// <summary>同阵改作按本人的修为借形。阵中实际成员、力量、消耗、术名和所学始终归改作。</summary>
    internal static string FigureFor(string key, Actor caster)
    {
        if (caster?.data == null || SpellV4Creations.Find(key) is not { FigureSource: { } original } spell)
            return key;
        return Admitted(original, Level(caster.GetExtend(), ArtRoot.For(spell.Recipe))) ? original : key;
    }
}
