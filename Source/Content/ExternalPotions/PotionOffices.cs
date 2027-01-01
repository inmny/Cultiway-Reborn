using System;
using System.Collections.Generic;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class Drinker
{
    /// <summary>额外吸收的同途径低阶原件。每阶至多一份。</summary>
    public List<PotionItem> Reserve = new();
    /// <summary>仪式锁定三件，成神仅保留唯一性，支柱另锁定配对的唯一性与一份序列一。</summary>
    public List<PotionItem> Pledged = new();
    /// <summary>已完成仪式。</summary>
    public bool Divine;
    /// <summary>已容纳配对神权。</summary>
    public bool Pillar;
    /// <summary>仪式开始时间。</summary>
    public double Started;
    /// <summary>仪式开始的个人历日，旧档缺少时从原时刻换算。</summary>
    public double? StartedDay;
    /// <summary>仪式中已经确认的目标。</summary>
    public int Progress;
    /// <summary>生命仪式最近一次有新后代出生的世界年。</summary>
    public int BirthYear;
    /// <summary>这一年新登记的后代人数。旧档从首次新生开始统计。</summary>
    public int YearBirths;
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
    internal int Goal => Path switch
    {
        Pathway.Life or Pathway.Miracle => 999,
        Pathway.Demon => 9,
        _ => 1
    };
    /// <summary>旧档保留实际出生人数，仪式进度最多显示到当前目标。</summary>
    internal int DisplayProgress => Math.Min(Progress, Goal);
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
    /// <summary>生命候选者和真神的血脉。登神后只登记后代，供死亡时寻找新身体。</summary>
    public Dictionary<long, HashSet<long>> Lines = new();

    /// <summary>登神后不再需要已故后代的编号。下一代出生时已独立登记，移除父母不影响子孙。</summary>
    /// <param name="first">已确认死亡的首个编号。</param>
    /// <param name="count">连续死亡人数。</param>
    internal void RetireDescendants(long first, int count)
    {
        foreach (var pair in Lines)
        {
            if (!People.TryGetValue(pair.Key, out var founder) || !founder.Divine) continue;
            var line = pair.Value;
            if (count > line.Count)
                line.RemoveWhere(id => id >= first && id - first < count);
            else
                for (int i = 0; i < count; i++) line.Remove(first + i);
        }
    }

    /// <summary>仪式本人和各代后裔共享家庭意愿。仪式结束后继续登记血脉，停止加成。</summary>
    internal int FamilyBonus(long id)
    {
        foreach (var pair in Lines)
            if (pair.Value.Contains(id) && People.TryGetValue(pair.Key, out var founder) &&
                founder.Active && founder.Path == Pathway.Life)
                return pair.Key == id ? 12 : 4;
        return 0;
    }

    /// <summary>城册按父母和孩子的相同偏移配对。大批出生只查已知血脉，避免逐人展开整城人口。</summary>
    internal void RecordBirths(long first, long father, long mother, int count, int year)
    {
        if (count <= 0 || Lines.Count == 0) return;
        foreach (var pair in Lines)
        {
            if (!People.TryGetValue(pair.Key, out var founder) ||
                !founder.Divine && (!founder.Active || founder.Progress >= founder.Goal)) continue;
            var line = pair.Value;
            if (count <= line.Count)
            {
                for (int i = 0; i < count && (founder.Divine || founder.Progress < founder.Goal); i++)
                    RecordChild(pair.Key, line, founder, first + i, father + i, mother + i, year);
                continue;
            }
            List<long> offsets = null;
            foreach (long parent in line)
            {
                if (parent >= father && parent - father < count) (offsets ??= new()).Add(parent - father);
                if (parent >= mother && parent - mother < count) (offsets ??= new()).Add(parent - mother);
            }
            if (offsets == null) continue;
            offsets.Sort();
            foreach (long i in offsets)
                RecordChild(pair.Key, line, founder, first + i, father + i, mother + i, year);
        }
    }

    /// <summary>任意一方在血脉中即可传给下一代。只在真实出生时登记，已有后代及重复通知不补计。</summary>
    internal void RecordBirth(long child, long first, long second, int year)
    {
        foreach (var pair in Lines)
            if (People.TryGetValue(pair.Key, out var founder))
                RecordChild(pair.Key, pair.Value, founder, child, first, second, year);
    }

    /// <summary>在场与城册出生共用一次登记，新生儿立即能为下一代传递血脉。</summary>
    private static void RecordChild(long id, HashSet<long> line, Drinker founder, long child, long first, long second, int year)
    {
        if (child <= 0 || child == first || child == second || founder.Path != Pathway.Life ||
            !line.Contains(first) && !line.Contains(second)) return;
        if (founder.Divine)
        {
            line.Add(child);
            return;
        }
        if (!founder.Active || founder.Progress >= founder.Goal || !line.Add(child) || !founder.Witnesses.Add(child)) return;
        founder.Progress++;
        if (founder.Progress == founder.Goal) PotionSociety.Witness(id, "Fulfill", child);
        if (year > founder.BirthYear)
        {
            founder.BirthYear = year;
            founder.YearBirths = 0;
        }
        if (year == founder.BirthYear) founder.YearBirths++;
    }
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
        if (!People.TryGetValue(id, out var p) || p.Wild || p.Active || p.Pillar || p.Attuning ||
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
        else
        {
            p.Started = now;
            p.StartedDay = Core.WorldCalendar.DayAt(now) + p.DayBias;
        }
        return true;
    }

    /// <summary>已确认目标才可结算，不再铸造序列零魔药。</summary>
    internal bool Ascend(long id)
    {
        if (this != PotionWorld.Book || !People.TryGetValue(id, out var p) || !p.Active || p.Attuning ||
            p.Progress < p.Goal || Organizations.Registry.Person(id) is not { } actor || !PotionWorld.Present(actor)) return false;
        Bag(Packs, id).Add(p.Pledged[1]);
        Bag(Packs, id).Add(p.Pledged[2]);
        p.Pledged.RemoveRange(1, 2);
        p.Divine = true;
        p.Witnesses.Clear();
        if (p.Path != Pathway.Life) Lines.Remove(id);
        PotionCongregation.Found(actor);
        PotionSociety.Witness(id, "Ascension");
        return true;
    }

    /// <summary>读档时同时校验锁定物归属和全世界唯一编号。</summary>
    private static void ValidateOffice(Drinker p, Action<int,int> check)
    {
        // 旧版生命和奇迹仪式的目标均为 9999。保留已登神和正在举行仪式的历史计数。
        int maxRecorded = p.Path is Pathway.Life or Pathway.Miracle ? 9999 : p.Goal;
        if (p.Pledged == null || p.Reserve == null || p.Spoils?.Length != 4 || p.Witnesses == null ||
            p.BirthYear < 0 || p.YearBirths < 0 || p.YearBirths > p.Progress ||
            p.Progress < 0 || p.Progress > maxRecorded || p.Pillar && !p.Divine ||
            (p.Divine || p.Active) && (p.Traits.Count != p.First || p.Digestion != 100) ||
            p.Pledged.Count != (p.Pillar || p.Active ? 3 : p.Divine ? 1 : 0) ||
            !(p.CheckAt >= 0 && p.CheckAt < double.MaxValue && p.FrenzyUntil >= 0 && p.FrenzyUntil < double.MaxValue))
            throw new InvalidDataException("魔药仪式记录异常");
        for (int i = 0; i < p.Pledged.Count; i++)
        {
            var item = p.Pledged[i];
            bool partner = p.Pillar && i > 0;
            if (item == null || item.Key != Key(partner ? p.Partner : p.Path, i == 0 || partner && i == 1 ? 0 : 1))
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
