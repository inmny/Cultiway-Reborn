using System;
using System.Linq;
using Cultiway.Content.ExternalPotions;
using NeoModLoader.General;
using UnityEngine;
using BeyonderRow = System.Collections.Generic.KeyValuePair<long, Cultiway.Content.ExternalPotions.Drinker>;
using Stock = Cultiway.Content.Compatibility.GodTools.PotionCensus.Stock;

namespace Cultiway.Content.Compatibility.GodTools;

/// <summary>通过现有天榜接口提供非凡者、途径和各阶特性的统计。</summary>
internal static partial class CultiwayRankings
{
    /// <summary>沿用寻找魔药主材的图标。</summary>
    private const string PotionIcon = "cultiway/icons/artifact_atoms/crystal";
    /// <summary>个人榜、途径榜和特性榜使用独立的筛选范围。</summary>
    private const string Beyonders = "cultiway:beyonders", Paths = "cultiway:potion_paths", Stocks = "cultiway:potion_stocks";

    /// <summary>沿用魔药页的途径和序列名称。</summary>
    private static string PotionName(Pathway path, string suffix = "") => LM.Get("Cultiway.Potion." + path + suffix);

    /// <summary>序列越接近零，默认排名越高，支柱单列。</summary>
    private static object Sequence(GodToolsRankingApi api, int rank, bool pillar = false) => pillar
        ? api.Choice("pillar", LM.Get(Locale + "pillar"), 10)
        : api.Choice(Key(rank), LM.Get(Locale + "sequence") + " " + rank, 9 - rank);

    /// <summary>只按当前世界重新解析非凡者，忽略死亡和失效的旧行。</summary>
    private static Actor FindBeyonder(string key) =>
        ParseKey(key, out long id) && PotionWorld.Book.People.ContainsKey(id) &&
        World.world.units.get(id) is { } actor && actor.isAlive() ? actor : null;

    /// <summary>登记个人榜，并让原有的人物榜使用同一套筛选项。</summary>
    private static void RegisterPotions(GodToolsRankingApi api)
    {
        // 两张榜共用魔药名册。暂时离开主世界的人仍占一份，按编号显示，不激活本人。
        api.Source<BeyonderRow>(Beyonders, () => PotionWorld.Book.People, row => Key(row.Key),
            row => World.world.units.get(row.Key)?.getName() ?? "#" + Key(row.Key),
            row => World.world.units.get(row.Key) is { } actor
                ? actor._last_colored_sprite ?? actor.asset.getSpriteIcon()
                : SpriteTextureLoader.getSprite(PotionIcon), key =>
            {
                if (FindBeyonder(key) is not { } actor) return;
                SelectedUnit.clear();
                SelectedUnit.select(actor);
                Cultiway.UI.WindowNewCreatureInfo.Show();
            }, key => FindBeyonder(key)?.current_tile);

        void Personal(string field, string kind, Func<Drinker, object> read)
        {
            object Read(Actor a) => PotionWorld.Get(a) is { } p ? read(p) : null;
            api.Field<BeyonderRow>(Beyonders, field, Locale + field, kind, row => read(row.Value));
            api.Field<Actor>(Actors, "cultiway:" + field, Locale + field, kind, Read);
        }
        Personal("sequence", "Ordinal", p => p.AuthorityOnly ? null : Sequence(api, p.Rank, p.Pillar));
        // 两种译名共用筛选编号，仅在读取个人名称时查找本人。
        void PersonalActor(string field, Func<Actor, Drinker, object> read, string kind = "Category")
        {
            api.Field<BeyonderRow>(Beyonders, field, Locale + field, kind,
                row => read(World.world.units.get(row.Key), row.Value));
            api.Field<Actor>(Actors, "cultiway:" + field, Locale + field, kind,
                actor => PotionWorld.Get(actor) is { } p ? read(actor, p) : null);
        }
        PersonalActor("pathway", (actor, p) => api.Choice(p.Path.ToString(), PotionNames.Text(actor, p.Path.ToString())));
        PersonalActor("potion_honor", (actor, p) =>
        {
            var title = PotionTitle.Read(actor?.id ?? 0, p);
            return title.Honor == PotionHonor.None ? null : api.Choice(title.Honor.ToString(), title.Name());
        });
        PersonalActor("potion_name", (actor, p) => p.AuthorityOnly
            ? api.Choice("authority_" + p.Path, PotionNames.Text(actor, p.Path + "0"))
            : p.Pillar
            ? api.Choice("pillar_" + Math.Min((int)p.Path, (int)p.Partner), PotionNames.Text(actor, p.Path + ".Pillar"))
            : api.Choice(p.Path.ToString() + p.Rank, PotionNames.Text(actor, p.Path.ToString() + p.Rank + ".Name")));
        Personal("digestion", "Integer", p => p.Wild ? null : api.Number(p.Digestion, p.Digestion + "%"));
        // 普通信徒也可在人物榜查看归属，非凡者榜共用同一份名册。
        void Membership(string field, string kind, Func<long, PotionSociety, object> read)
        {
            object Read(long id) => PotionWorld.Book.SocietyOf(id) is { } s ? read(id, s) : null;
            api.Field<BeyonderRow>(Beyonders, field, Locale + field, kind, row => Read(row.Key));
            api.Field<Actor>(Actors, "cultiway:" + field, Locale + field, kind, a => Read(a.id));
        }
        Membership("potion_group", "Category", (_, s) => api.Choice(Key(s.Founder), s.FounderName + " · " +
            LM.Get("Cultiway.Potion." + (s.Church ? "Church" : "Circle"))));
        Membership("potion_credit", "Integer", (id, s) => s.Church ? api.Number(s.Members[id]) : null);
        Membership("potion_anchors", "Integer", (id, s) => s.Role(id) == SocietyRole.Deity ? api.Number(s.Anchors) : null);
        PersonalActor("spirit", (actor, p) => api.Number((int)p.Balance(PotionWorld.TimeOf(actor))), "Integer");
        Personal("spirit_max", "Integer", p => api.Number(p.Capacity));
        Personal("reserves", "Integer", p => api.Number(p.Surplus));
        Personal("rite_progress", "Number", p => p.Active
            ? api.Number(100d * p.DisplayProgress / p.Goal, p.DisplayProgress + "/" + p.Goal) : null);
        api.Field<Actor>(Actors, "cultiway:aptitude", Locale + "aptitude", "Integer",
            a => a.asset.civ && !PotionWorld.Has(a) ? api.Number(PotionAffinity.Strength(a)) : null);
        api.Board(Beyonders, Locale + "beyonders", Group, 101, PotionIcon, "sequence", "pathway", "digestion");

        api.Source<PotionCensus>(Paths, () => PotionCensus.Read(PotionWorld.Book), row => Key((int)row.Path),
            row => PotionName(row.Path), _ => SpriteTextureLoader.getSprite(PotionIcon), key =>
            {
                if (!ParseKey(key, out long i) || i < 0 || i >= 6) return;
                var row = PotionCensus.Read(PotionWorld.Book)[i];
                string text = LM.Get(Locale + "authority") + " · " + Authority(row) + "\n" +
                    LM.Get(Locale + "beyonder_count") + " · " + row.People;
                foreach (var s in row.Ranks)
                    text += "\n" + s.Rank + "  " + PotionName(row.Path, s.Rank + ".Name") + "  ·  " + s.People;
                api.ShowDescription(PotionName(row.Path), text);
            });
        api.Field<PotionCensus>(Paths, "people", Locale + "beyonder_count", "Integer", row => api.Number(row.People));
        api.Field<PotionCensus>(Paths, "rituals", Locale + "rituals", "Integer", row => api.Number(row.Rituals));
        api.Field<PotionCensus>(Paths, "authority", Locale + "authority", "Text", row => api.Text(Authority(row)));
        api.Field<PotionCensus>(Paths, "bottles", Locale + "bottles", "Integer", row => api.Number(row.Ranks.Sum(s => s.Bottles)));
        api.Field<PotionCensus>(Paths, "reserves", Locale + "reserves", "Integer", row => api.Number(row.Ranks.Sum(s => s.Reserve)));
        api.Board(Paths, Locale + "potion_paths", Group, 102, PotionIcon, "people", "rituals", "authority");
        RegisterStocks(api);
    }

    /// <summary>两项神权可以指向同一支柱，人数只按人物的本途径计一次。</summary>
    private static string Authority(PotionCensus row)
    {
        string state = LM.Get(Locale + row.Authority);
        return row.Holder == 0 ? state : state + " · " + (World.world.units.get(row.Holder)?.data?.name ?? "#" + row.Holder);
    }

    /// <summary>序列零展示唯一性，各列互不重复。点开一行可同时核对全部去向。</summary>
    private static void RegisterStocks(GodToolsRankingApi api)
    {
        string Name(Stock s) => PotionName(s.Path, s.Rank == 0 ? "0" : s.Rank + ".Name");
        var counts = new (string label, Func<Stock, int> read)[]
        {
            ("quota", s => PotionLedger.Limit(s.Rank)), ("discoverable", s => s.Available),
            ("raw", s => s.Raw), ("bottles", s => s.Bottles), ("dropped", s => s.Ground),
            ("consumed", s => s.Consumed), ("reserves", s => s.Reserve), ("pledged", s => s.Locked)
        };
        api.Source<Stock>(Stocks, () => PotionCensus.Read(PotionWorld.Book).SelectMany(row => row.Ranks),
            s => Key((int)s.Path * 10 + s.Rank), Name, _ => SpriteTextureLoader.getSprite(PotionIcon), key =>
            {
                if (!ParseKey(key, out long i) || i < 0 || i >= 60) return;
                var s = PotionCensus.Read(PotionWorld.Book)[i / 10].Ranks[i % 10];
                string text = PotionName(s.Path) + " · " + LM.Get(Locale + "sequence") + " " + s.Rank;
                foreach (var count in counts) text += "\n" + LM.Get(Locale + count.label) + " · " + count.read(s);
                api.ShowDescription(Name(s), text);
            });
        api.Field<Stock>(Stocks, "sequence", Locale + "sequence", "Ordinal", s => Sequence(api, s.Rank));
        api.Field<Stock>(Stocks, "pathway", Locale + "pathway", "Category", s => api.Choice(s.Path.ToString(), PotionName(s.Path)));
        api.Field<Stock>(Stocks, "people", Locale + "beyonder_count", "Integer", s => api.Number(s.People));
        foreach (var count in counts)
            api.Field<Stock>(Stocks, count.label, Locale + count.label, "Integer", s => api.Number(count.read(s)));
        api.Board(Stocks, Locale + "potion_stocks", Group, 103, PotionIcon, "sequence", "pathway", "discoverable");
    }
}
