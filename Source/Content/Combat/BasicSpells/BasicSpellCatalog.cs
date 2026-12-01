using System;
using System.Collections.Generic;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>正式基础术的登记顺序。每招自己提供技能栏资料和专有规则。</summary>
internal static class BasicSpellCatalog
{
    /// <summary>供技能栏和施放入口按原编号查找。</summary>
    private static readonly Dictionary<string, BasicSpellDefinition> entries = new(StringComparer.Ordinal);

    internal static IReadOnlyDictionary<string, BasicSpellDefinition> Entries => entries;

    /// <summary>将配方检查通过的法术加入目录，供技能栏与施放入口查找。</summary>
    internal static void Add(BasicSpellDefinition spell) => entries.Add(spell.Id, spell);
}
