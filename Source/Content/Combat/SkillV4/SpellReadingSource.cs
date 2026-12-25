using System.Collections.Generic;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Core.Language;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>选取成品或本人实际使用的施法来源。出手方式、费用和行法分开，不把制作用料算作施展消耗。</summary>
internal sealed class SpellReadingSource
{
    internal readonly string Method, Effect, Detail;

    private SpellReadingSource(string method, ContentPlan use)
    {
        Method = method;
        Effect = use.Write(WritingStyle.Plain, Words.Current.Chinese ? 48 : 115).Text;
        Detail = use.Write(WritingStyle.Plain).Text;
    }

    /// <summary>同一术式可由本人、封存品和阵器提供。载体只补充自身的做法。</summary>
    private static SpellReadingSource From(SkillReading spell, string method, params object[] args) =>
        new(Phrase.Term("Cultiway.Language.Use." + method, args).Write(WritingStyle.Plain, false), spell.DescribeUse());

    /// <summary>本人实际用哪种资源由该技能容器决定。</summary>
    internal static SpellReadingSource Personal(SkillReading spell, string resource) =>
        From(spell, string.IsNullOrWhiteSpace(resource) ? "Cast" : spell.OnEffect ? "OnEffect" : "Self",
            spell.Name, spell.Cost, resource);

    /// <summary>已安装的阵器先读当前阵务。只有确实释放封存术时才借用原术效果。</summary>
    internal static SpellReadingSource Inscription(Entity item, SealedSpellDescription seal)
    {
        if (item.TryGetComponent(out InscribedDevice device))
        {
            if (device.Pattern is { } plan && (plan.Spells?.Length > 0 || device.Work is not (DeviceWork.Cast or DeviceWork.Cycle)))
            {
                string layout = ("Cultiway.Inspect.Layout." + plan.Layout).Localize();
                return new SpellReadingSource(Phrase.Term("Cultiway.Book.Intro.Array",
                    Words.Current.Count(device.Nodes.Length - 1), layout, plan.Radius).Write(WritingStyle.Plain, false),
                    ArrayReading.Describe(plan, device.Work));
            }
            if (WorkSpells.All.TryGetValue(device.Work, out var operation))
            {
                var work = SkillReading.Spell(operation.Id);
                return work == null ? null : From(work, "Array", work.Name);
            }
            if (device.Work is not (DeviceWork.Cast or DeviceWork.Cycle or DeviceWork.Lightning)) return null;
            if (seal.Reading is not { } mounted) return null;
            return From(mounted, device.Mobile ? "Mobile" : "Array", mounted.Name);
        }
        return seal.Reading is { } reading ?
            From(reading, item.HasComponent<MagicScroll>() ? "Scroll" : "Talisman", reading.Name) : null;
    }

    /// <summary>从已登记的投射配方读取实际发射的法术，多枚相同投射只说明一次。</summary>
    internal static IEnumerable<SpellReadingSource> Projections(ArtifactAbilitySet set)
    {
        var seen = new HashSet<string>();
        foreach (var ability in set.abilities ?? [])
        {
            var project = Libraries.Manager.ArtifactAbilityLibrary.get(ability.ability_id)?.active_use?.Projection;
            if (project == null) continue;
            foreach (var shot in project(ability) ?? [])
                if (seen.Add(shot.Id) && SkillReading.Projection(shot) is { } spell)
                    yield return From(spell, "Artifact", spell.Name, shot.Range);
        }
    }
}
