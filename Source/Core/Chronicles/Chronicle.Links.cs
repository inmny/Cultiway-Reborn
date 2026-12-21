using System;
using System.Collections.Generic;

namespace Cultiway.Core.Chronicles;

public sealed partial class Chronicle
{
    /// <summary>前事只在本册内向过去引用，避免环和越界。</summary>
    private static bool ValidLink(HistoryLink link, long last) =>
        link.Id > 0 && link.Id <= last && link.Relation <= HistoryRelation.Impact;

    /// <summary>一次提交先查完全部外部引用，再改索引。</summary>
    private void Validate(Fact value)
    {
        if (value == null || value.Cause < 0 || value.Cause > sequence) throw new ArgumentException("无效历史回执");
        for (int i = 0; i < value.Links.Count; i++)
            if (!ValidLink(value.Links[i], sequence)) throw new ArgumentException("无效历史关联");
    }

    /// <summary>只追溯有明确含义的对象。共同地点、同姓或相邻时间都不能证明关系。</summary>
    private IReadOnlyList<HistoryLink> ResolveLinks(Fact value)
    {
        List<HistoryLink> result = null;
        void Follow(string key, HistoryRelation relation, string role = null)
        {
            if ((result?.Count ?? value.Links.Count) >= 8 || !links.TryGetValue(key, out var list)) return;
            int remaining = 16;
            for (var node = list.Last; node != null && remaining-- > 0; node = node.Previous)
            {
                var prior = facts[node.Value];
                if (prior.At.Time > value.At.Time || role != null && prior.Role(role).Key != key) continue;
                if (prior.Id == value.Cause) return;
                var existing = result ?? value.Links;
                for (int i = 0; i < existing.Count; i++)
                    if (existing[i].Id == prior.Id) return;
                result ??= new List<HistoryLink>(value.Links);
                result.Add(new HistoryLink(prior.Id, relation));
                return;
            }
        }
        if (value.Process.Length != 0) Follow("@" + value.Process, HistoryRelation.Continuation);
        for (int i = 1; i < value.Parties.Count; i++)
        {
            var party = value.Parties[i];
            switch (party.Role)
            {
                case "item": Follow(party.Key, HistoryRelation.Continuation, "item"); break;
                case "original": Follow(party.Key, HistoryRelation.Source, "work"); break;
                case "ingredient": Follow(party.Key, HistoryRelation.Dependency, "output"); break;
            }
        }
        return result == null ? value.Links : result.AsReadOnly();
    }
}
