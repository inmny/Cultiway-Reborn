using System.Collections.Generic;
using Cultiway.Content.ExternalPotions;

namespace Cultiway.Content.Compatibility.GodTools;

/// <summary>只在天榜请求时读取当前世界。人数按本人当前序列计，原件按各自的实际位置计。</summary>
internal sealed class PotionCensus(Pathway path)
{
    /// <summary>本行所属途径。</summary>
    internal readonly Pathway Path = path;
    /// <summary>从唯一性到序列九的十种原件。</summary>
    internal readonly Stock[] Ranks = new Stock[10];
    /// <summary>本途径人数、正在举行仪式的人数。</summary>
    internal int People, Rituals;
    /// <summary>握有神权或随身携带唯一性的人物编号。</summary>
    internal long Holder;
    /// <summary>唯一性当前状态，未出现或散落时没有持有人。</summary>
    internal string Authority = "unseen";

    /// <summary>同一种特性的各项统计。地面上的药瓶只计入掉落，避免重复。</summary>
    internal sealed class Stock(Pathway path, int rank)
    {
        /// <summary>特性途径。</summary>
        internal readonly Pathway Path = path;
        /// <summary>序列编号。</summary>
        internal readonly int Rank = rank;
        /// <summary>当前停留在这一阶的人数。</summary>
        internal int People;
        /// <summary>可发现、未调制、成品、地面、已服用、传承余份、仪式和神位锁定的数量。</summary>
        internal int Available, Raw, Bottles, Ground, Consumed, Reserve, Locked;
    }

    /// <summary>先分配各阶份额，再汇总人物、仓库、药袋和掉落。只读账本，不唤醒居民。</summary>
    internal static PotionCensus[] Read(PotionLedger book)
    {
        var paths = new PotionCensus[6];
        for (int i = 0; i < paths.Length; i++)
        {
            var row = paths[i] = new PotionCensus((Pathway)i);
            for (int r = 0; r < row.Ranks.Length; r++)
            {
                int key = i * 10 + r;
                book.Issued.TryGetValue(key, out int issued);
                book.Relics.TryGetValue(key, out var recycled);
                row.Ranks[r] = new Stock(row.Path, r)
                {
                    Available = PotionLedger.Limit(r) - issued + (recycled?.Count ?? 0)
                };
            }
            if (book.Issued.ContainsKey(i * 10)) row.Authority = "relic";
        }

        Stock At(int key) => paths[key / 10].Ranks[key % 10];
        foreach (var pair in book.People)
        {
            var p = pair.Value;
            var row = paths[(int)p.Path];
            row.People++;
            if (!p.AuthorityOnly) row.Ranks[p.Rank].People++;
            if (p.Active) row.Rituals++;
            for (int i = 0; i < p.Traits.Count; i++) row.Ranks[p.First - i].Consumed++;
            if (p.Wild) foreach (var item in p.Swallowed) At(item.Key).Consumed++;
            foreach (var item in p.Reserve) At(item.Key).Reserve++;
            foreach (var item in p.Pledged)
            {
                var stock = At(item.Key);
                stock.Locked++;
                if (stock.Rank != 0) continue;
                var office = paths[(int)stock.Path];
                office.Holder = pair.Key;
                office.Authority = p.Pillar ? "pillar" : p.Divine ? "god" : "ritual";
            }
        }
        foreach (var store in book.Stores.Values)
            foreach (var pair in store) At(pair.Key).Raw += pair.Value.Count;
        foreach (var shelf in book.Shelves.Values)
            foreach (var bottle in shelf) At(bottle.Key).Bottles++;
        foreach (var society in book.Societies.Values)
            foreach (var item in society.Vault)
                if (item.Bottled) At(item.Key).Bottles++;
                else At(item.Key).Raw++;
        foreach (var bag in book.Packs)
            foreach (var item in bag.Value)
            {
                var stock = At(item.Key);
                if (item.Bottled) stock.Bottles++;
                else stock.Raw++;
                if (stock.Rank != 0) continue;
                var row = paths[(int)stock.Path];
                row.Holder = bag.Key;
                row.Authority = "held";
            }
        foreach (var pile in book.Ground.Values)
            foreach (var item in pile) At(item.Key).Ground++;
        foreach (var field in book.LocalGround.Values)
            foreach (var pile in field.Values)
                foreach (var item in pile) At(item.Key).Ground++;
        return paths;
    }
}
