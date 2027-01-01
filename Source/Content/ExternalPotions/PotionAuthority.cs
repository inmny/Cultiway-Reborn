using System;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class Drinker
{
    /// <summary>容纳只保存进度，唯一性原件仍在本人药袋或本人的仪式中。</summary>
    public int AuthorityProgress;
    /// <summary>上次推进的世界日。负一表示从未开始容纳。</summary>
    public int AuthorityDay = -1;
    /// <summary>真神始终使用完整权柄。</summary>
    internal bool BoundAuthority => Divine || AuthorityProgress == 100;
    /// <summary>选择容纳后，须完成进度才能登神。</summary>
    internal bool Attuning => AuthorityDay >= 0 && !BoundAuthority;
    /// <summary>未登神时每三十秒额外增加两个百分点的失控风险。</summary>
    internal const double AuthorityRisk = .02;

    /// <summary>按已经经过的世界日推进，同一天重复轮询或读档不会重复增长。</summary>
    internal void AdvanceAuthority(int today)
    {
        if (!Attuning || today <= AuthorityDay) return;
        AuthorityProgress += Math.Min(100 - AuthorityProgress, today - AuthorityDay);
        AuthorityDay = today;
    }

    /// <summary>主途径和同一支柱的配对途径都要保留。</summary>
    internal bool Retains(int key) => key % 10 == 0 &&
        (key / 10 == (int)Path || key / 10 == (int)Partner);
}

internal sealed partial class PotionLedger
{
    /// <summary>序列一寻本途径，真神寻支柱所缺的一份特性和唯一性。</summary>
    internal int Needed(long id, Drinker p, int rank)
    {
        if (p == null || p.Wild || p.Rank > 1 || p.Active || p.Pillar || rank is < 0 or > 1) return 0;
        var path = p.Divine ? p.Partner : p.Path;
        return Math.Max(0, (rank == 0 || p.Divine ? 1 : 2) - Available(id, 0, path, rank));
    }

    /// <summary>从已获准调取或实际攻破的城仓取出所缺原件。已调制的药瓶保留原状。</summary>
    internal bool Requisition(long id, long city)
    {
        if (city <= 0 || !People.TryGetValue(id, out var p)) return false;
        var path = p.Divine ? p.Partner : p.Path;
        bool changed = false;
        for (int rank = 0; rank <= 1; rank++)
        {
            int key = Key(path, rank);
            for (int n = Needed(id, p, rank); n > 0; n--)
            {
                var item = Find(Shelves, city, key, true);
                if (item != null) Remove(Shelves, city, item);
                else if (Stock(city, path, rank) > 0)
                    item = new PotionItem { Key = key, Serial = Take(Stores[city][key]) };
                else break;
                Bag(Packs, id).Add(item);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>只允许容纳本人持有或已投入本人仪式的本途径唯一性。</summary>
    internal bool CanAttune(long id, Drinker p) => p != null && !p.BoundAuthority && !p.Attuning &&
        (p.Active || Held(id, p.Path, 0, false) != null);

    /// <summary>只有主动选择才开始，重复点击不重置进度。</summary>
    internal bool Attune(long id, int today)
    {
        if (today < 0 || !People.TryGetValue(id, out var p) || !CanAttune(id, p)) return false;
        p.AuthorityDay = today;
        return true;
    }

    /// <summary>读档时不允许进度脱离原件，防止凭空得到能力。</summary>
    private void ValidateAuthority(long id, Drinker p)
    {
        if (p.AuthorityDay < -1 || (uint)p.AuthorityProgress > 100 ||
            p.AuthorityDay < 0 && p.AuthorityProgress != 0 ||
            p.AuthorityDay >= 0 && !p.Active && !p.Divine && Held(id, p.Path, 0, false) == null)
            throw new InvalidDataException("唯一性容纳记录与持有者不符");
    }

    /// <summary>只出让无关的唯一性。对方用本人需要的权柄或一份非晋升所需的主材交换。</summary>
    internal (PotionItem give, PotionItem receive) AuthorityOffer(long seller, long buyer)
    {
        if (seller == buyer || !People.TryGetValue(seller, out var a) || !People.TryGetValue(buyer, out var b) ||
            a.Wild || b.Wild || !Packs.TryGetValue(seller, out var mine) ||
            !Packs.TryGetValue(buyer, out var theirs)) return default;
        var give = mine.Find(i => i.Key % 10 == 0 && !a.Retains(i.Key) && b.Retains(i.Key));
        if (give == null) return default;
        var receive = theirs.Find(i => i.Key % 10 == 0 && !b.Retains(i.Key) && a.Retains(i.Key));
        if (receive == null)
        {
            foreach (var item in theirs)
            {
                if (!PotionSociety.Transferable(item) || item.Key / 10 != (int)a.Path ||
                    item.Key == Key(b.Path, b.Rank - 1)) continue;
                if (receive == null || item.Key < receive.Key) receive = item;
            }
        }
        return receive == null ? default : (give, receive);
    }

    /// <summary>双方仍然持有页面列出的两件原物才成交，不能拿别的原件代替。</summary>
    internal bool ExchangeAuthority(long seller, long buyer, PotionItem give, PotionItem receive)
    {
        if (give == null || receive == null || AuthorityOffer(seller, buyer) != (give, receive)) return false;
        var mine = Packs[seller];
        var theirs = Packs[buyer];
        mine[mine.IndexOf(give)] = receive;
        theirs[theirs.IndexOf(receive)] = give;
        return true;
    }
}
