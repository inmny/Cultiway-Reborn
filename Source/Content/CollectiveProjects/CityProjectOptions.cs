using System;
using System.Collections.Generic;
using Cultiway.Core.Semantics;

namespace Cultiway.Content.CollectiveProjects;

/// <summary>本轮需要的作用和执行候选。按作用去重，允许同一人持有多个不同构造。</summary>
internal sealed class CityProjectOptions
{
    /// <summary>键同时表示本轮要检查的需求。</summary>
    private readonly Dictionary<SemanticAsset, List<MagicUtilitySpellOption>> groups = new();
    /// <summary>普通法术以容器为单位，构造还要区分执行者。</summary>
    private readonly HashSet<(SemanticAsset Effect, string Key, long Owner)> seen = new();

    /// <summary>本轮需要的效果。</summary>
    internal Dictionary<SemanticAsset, List<MagicUtilitySpellOption>>.KeyCollection Requested => groups.Keys;
    /// <summary>没有可用能力时直接结束，省去领土扫描。</summary>
    internal bool Empty => seen.Count == 0;

    /// <summary>登记一次待查效果。</summary>
    internal void Request(SemanticAsset effect) => groups.Add(effect, new List<MagicUtilitySpellOption>());

    /// <summary>按正式能力的来源区分候选。</summary>
    internal void Add(SemanticAsset effect, in MagicUtilitySpellOption option)
    {
        if (seen.Add((effect, option.Key, option.Construction == null ? 0 : option.Caster.Base.id)))
            groups[effect].Add(option);
    }

    /// <summary>未请求的效果没有候选。</summary>
    internal IReadOnlyList<MagicUtilitySpellOption> For(SemanticAsset effect) =>
        groups.TryGetValue(effect, out var options) ? options : Array.Empty<MagicUtilitySpellOption>();
}
