namespace Cultiway.Content.ExternalPotions;

/// <summary>称号按位阶由低到高排列，同一次变化只公布最高称号。</summary>
internal enum PotionHonor { None, Demigod, Angel, AngelKing, God, Pillar }

/// <summary>从人物当前的序列和原件计算称号。只在展示和晋升前后读取，不另存一份状态。</summary>
internal readonly struct PotionTitle
{
    /// <summary>人物取得的最高称号。</summary>
    internal readonly PotionHonor Honor;
    /// <summary>保留变化前的序列，区分同一称号下的两次晋升。</summary>
    private readonly int rank;
    /// <summary>本人持有的主途径序列一份数。</summary>
    private readonly int firsts;
    /// <summary>本人是否持有主途径唯一性。</summary>
    private readonly bool unique;

    private PotionTitle(PotionHonor honor, int rank, int firsts = 0, bool unique = false)
    {
        Honor = honor;
        this.rank = rank;
        this.firsts = firsts;
        this.unique = unique;
    }

    /// <summary>仅序列一需要核对组合。城仓不属于个人，仪式锁定的原件仍属于本人。</summary>
    /// <param name="id">人物编号。</param>
    /// <param name="p">人物的魔药记录，尚未服药时可为空。</param>
    internal static PotionTitle Read(long id, Drinker p)
    {
        if (p == null || p.AuthorityOnly || p.Rank > 4) return default;
        int rank = p.Rank;
        if (p.Pillar) return new PotionTitle(PotionHonor.Pillar, rank);
        if (p.Divine) return new PotionTitle(PotionHonor.God, rank);
        if (rank >= 3) return new PotionTitle(PotionHonor.Demigod, rank);
        if (rank == 2) return new PotionTitle(PotionHonor.Angel, rank);

        // 居民已经服下的一份在晋升记录中，吞噬者的本体原件则全在吞噬清单中。
        int firsts = p.Wild ? 0 : 1;
        bool unique = false;
        int key = (int)p.Path * 10;
        void Count(PotionItem item)
        {
            if (item.Key == key + 1) firsts++;
            if (item.Key == key) unique = true;
        }
        if (p.Wild) foreach (var item in p.Swallowed) Count(item);
        foreach (var item in p.Pledged) Count(item);
        if (PotionWorld.Book.Packs.TryGetValue(id, out var bag))
            foreach (var item in bag) Count(item);
        var honor = firsts >= 2 || firsts == 1 && unique ? PotionHonor.AngelKing : PotionHonor.Angel;
        return new PotionTitle(honor, rank, firsts, unique);
    }

    /// <summary>称号名称，个人页额外显示序列一份数和唯一性。</summary>
    /// <param name="combination">是否显示个人组合。</param>
    internal string Name(bool combination = false)
    {
        if (Honor == PotionHonor.None) return string.Empty;
        string name = PotionNames.Text(null, "Title." + Honor);
        return combination && rank == 1 ? name + " " + firsts + (unique ? "+1" : "+0") : name;
    }

    /// <summary>只在序列提升或取得更高称号时写入世界历史，读档、重复拾取和原件移位不播报。</summary>
    /// <param name="actor">完成变化的单位。</param>
    /// <param name="before">变化前的称号。确定逐阶晋升成功时可以省略。</param>
    internal static void Announce(Actor actor, PotionTitle before = default)
    {
        if (ModClass.I.WorldSaves.Restoring) return;
        var p = PotionWorld.Get(actor);
        var after = Read(actor.id, p);
        if (after.Honor == PotionHonor.None || after.Honor < before.Honor ||
            after.Honor == before.Honor && after.rank >= before.rank) return;
        string value = p.Pillar
            ? after.Name() + " · " + PotionNames.Text(actor, p.Path + ".Pillar")
            : string.Format(PotionNames.Text(actor, "Promotion"), PotionNames.Text(actor, p.Path.ToString()),
                p.Rank, PotionNames.Text(actor, p.Path.ToString() + p.Rank + ".Name"), after.Name());
        var message = new WorldLogMessage(WorldLogs.LogPotionPromotion, actor.getName(), value)
        {
            unit = actor,
            location = actor.current_position
        };
        if (actor.kingdom != null) message.color_special1 = actor.kingdom.getColor().getColorText();
        message.add();
    }
}
