using System;
using System.Collections.Generic;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class Drinker
{
    /// <summary>额外吸收的同途径低阶原件。每阶至多一份。</summary>
    public List<PotionItem> Reserve = new();
    /// <summary>仪式、神位和支柱锁定的实物，直到本人死亡才析出。</summary>
    public List<PotionItem> Pledged = new();
    /// <summary>已完成仪式。</summary>
    public bool Divine;
    /// <summary>已容纳配对神权。</summary>
    public bool Pillar;
    /// <summary>仪式开始时间。</summary>
    public double Started;
    /// <summary>仪式中已经确认的目标。</summary>
    public int Progress;
    /// <summary>恶魔的猎杀记录，生命的出生记录。</summary>
    public HashSet<long> Witnesses = new();
    /// <summary>夺得的最大生命、伤害、速度、防御。</summary>
    public float[] Spoils = new float[4];
    /// <summary>本人当前兽形或借用的外形。</summary>
    public string Form;
    /// <summary>形态到期时间。</summary>
    public double FormUntil;
    /// <summary>临时冒用的身份。</summary>
    public long Mask;
    /// <summary>影遁、隐匿或时间庇护的结束时间。</summary>
    public double HiddenUntil;
    /// <summary>仪式是否正在举行。</summary>
    internal bool Active => !Divine && Pledged.Count != 0;
    /// <summary>本途径成神目标数。</summary>
    internal int Goal => Path is Pathway.Life or Pathway.Miracle ? 9999 : Path == Pathway.Demon ? 9 : 1;
    /// <summary>与本途径共享支柱的另一条途径。</summary>
    internal Pathway Partner => (Pathway)(Path switch
    {
        Pathway.Life => 1, Pathway.Beast => 0, Pathway.Calamity => 5,
        Pathway.Miracle => 2, Pathway.Demon => 4, _ => 3
    });
}

/// <summary>临时护卫和离场期限。</summary>
internal sealed class PotionGuard
{
    /// <summary>原版单位编号。</summary>
    public long Unit;
    /// <summary>到期世界秒。</summary>
    public double Until;
}

internal sealed partial class PotionLedger
{
    /// <summary>护卫按主人登记，读档不重复召唤。</summary>
    public Dictionary<long, PotionGuard> Guards = new();
    /// <summary>生命候选者的血脉标记，亲本死亡不会切断后代。</summary>
    public Dictionary<long, HashSet<long>> Lines = new();
    /// <summary>已登记的灭国最后一击，键为国家编号，值为候选人。</summary>
    public Dictionary<long, long> LastWars = new();

    /// <summary>仅补充本人确实拥有的低阶，每种给城市留一份。玩家留瓶不用于传承。</summary>
    internal void StoreExtra(long id, long city, Drinker p)
    {
        if (p.Rank > 6) return;
        for (int r = p.First; r > Math.Max(1, p.Rank); r--)
        {
            int key = Key(p.Path, r);
            if (p.Reserve.Exists(i => i.Key == key)) continue;
            var extra = Held(id, p.Path, r, false);
            if (extra != null) Remove(Packs, id, extra);
            else if (Stock(city, p.Path, r) > 1)
                extra = new PotionItem { Key = key, Serial = Take(Stores[city][key]) };
            else continue;
            p.Reserve.Add(extra);
            return;
        }
    }

    /// <summary>仅移交余份，孩子没有跳过的那些阶位，也不占它们的份额。</summary>
    internal bool Inherit(long child, Drinker parent, int index, double now)
    {
        if (child <= 0 || People.ContainsKey(child) || parent.Rank > 6 || (uint)index >= parent.Reserve.Count) return false;
        var item = parent.Reserve[index];
        int rank = item.Key % 10;
        if (rank <= parent.Rank || rank < 2 || rank > parent.First || item.Key / 10 != (int)parent.Path ||
            parent.Traits[parent.First - rank] == item.Serial) return false;
        parent.Reserve.RemoveAt(index);
        People.Add(child, new Drinker { First = rank, Path = parent.Path, Updated = now, Traits = new() { item.Serial } });
        return true;
    }

    /// <summary>唯一性只显现一次。若无坐标遗物已经回收，取回同一个编号。</summary>
    internal void Manifest(long id, Pathway path)
    {
        if (id > 0 && Issue(path, 0, out int serial))
            Bag(Packs, id).Add(new PotionItem { Key = Key(path, 0), Serial = serial });
    }

    /// <summary>仅允许本人药袋或本城已经入库的实物参与。手工保留的瓶子需先交仓。</summary>
    internal int Available(long id, long city, Pathway path, int rank)
    {
        int key = Key(path, rank);
        int count = Stock(city, path, rank);
        if (Packs.TryGetValue(id, out var bag))
            foreach (var i in bag) if (i.Key == key && !i.Keep) count++;
        if (Shelves.TryGetValue(city, out var shelf))
            foreach (var i in shelf) if (i.Key == key) count++;
        return count;
    }

    /// <summary>先核对全部投入。唯一性与序列一原件进入锁定区，不能同时出现在背包里。</summary>
    internal bool Pledge(long id, long city, double now)
    {
        if (!People.TryGetValue(id, out var p) || p.Wild || p.Active || p.Pillar ||
            !p.Divine && (p.Rank != 1 || p.Digestion < 100)) return false;
        var path = p.Divine ? p.Partner : p.Path;
        int need = p.Divine ? 1 : 2;
        if (Available(id, city, path, 0) != 1 || Available(id, city, path, 1) < need) return false;
        void Lock(int rank)
        {
            int key = Key(path, rank);
            PotionItem item = null;
            if (Packs.TryGetValue(id, out var bag)) item = bag.Find(i => i.Key == key && !i.Keep);
            if (item != null) Remove(Packs, id, item);
            else if ((item = Find(Shelves, city, key, true)) != null) Remove(Shelves, city, item);
            else item = new PotionItem { Key = key, Serial = Take(Stores[city][key]) };
            item.Bottled = false;
            p.Pledged.Add(item);
        }
        Lock(0);
        for (int i = 0; i < need; i++) Lock(1);
        if (p.Divine) p.Pillar = true;
        else p.Started = now;
        return true;
    }

    /// <summary>已确认目标才可结算，不再铸造序列零魔药。</summary>
    internal bool Ascend(long id)
    {
        if (!People.TryGetValue(id, out var p) || !p.Active || p.Progress < p.Goal) return false;
        p.Divine = true;
        p.Witnesses.Clear();
        Lines.Remove(id);
        return true;
    }

    /// <summary>读档时同时校验锁定物归属和全世界唯一编号。</summary>
    private static void ValidateOffice(Drinker p, Action<int,int> check)
    {
        if (p.Pledged == null || p.Reserve == null || p.Spoils?.Length != 4 || p.Witnesses == null ||
            p.Progress < 0 || p.Progress > p.Goal || p.Pillar && !p.Divine ||
            (p.Divine || p.Active) && (p.Traits.Count != p.First || p.Digestion != 100) ||
            p.Pledged.Count != (p.Pillar ? 5 : p.Divine || p.Active ? 3 : 0))
            throw new InvalidDataException("魔药仪式记录异常");
        for (int i = 0; i < p.Pledged.Count; i++)
        {
            var item = p.Pledged[i];
            if (item == null || item.Key != Key(i < 3 ? p.Path : p.Partner, i is 0 or 3 ? 0 : 1))
                throw new InvalidDataException("神权与途径不符");
            check(item.Key, item.Serial);
        }
        int seen = 0;
        foreach (var item in p.Reserve)
        {
            int r = item.Key % 10;
            if (r > p.First || r <= Math.Max(1, p.Rank) || item.Key / 10 != (int)p.Path || (seen & (1 << r)) != 0)
                throw new InvalidDataException("血脉余份异常");
            seen |= 1 << r;
            check(item.Key, item.Serial);
        }
    }
}
