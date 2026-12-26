using System;
using System.Collections.Generic;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

/// <summary>存档编号固定，新增途径只在末尾追加。</summary>
internal enum Pathway { Life, Beast, Calamity, Demon, Chaos, Miracle }

/// <summary>实际入体的各阶特性、个人消化和灵性。</summary>
internal sealed class Drinker
{
    /// <summary>首瓶锁定的途径。</summary>
    public Pathway Path;
    /// <summary>从序列九开始逐阶记入原件编号。</summary>
    public List<int> Traits = new();
    /// <summary>现有阶位，序列零不通过普通服药取得。</summary>
    public int Rank => 10 - Traits.Count;
    /// <summary>当前阶消化百分数。</summary>
    public int Digestion;
    /// <summary>当天有效扮演次数。</summary>
    public int Actions;
    /// <summary>上一次扮演所在的世界日。</summary>
    public int Day = -1;
    /// <summary>本人灵性。</summary>
    public double Spirit = 100;
    /// <summary>上次结算灵性的世界秒。</summary>
    public double Updated;
    /// <summary>各阶技能冷却结束时间。</summary>
    public Dictionary<int, double> Ready = new();
    /// <summary>下一次允许出手的时间，防止同帧连放。</summary>
    public double Next;
    /// <summary>每次晋升增加灵性上限。</summary>
    public int Capacity => 100 + (9 - Rank) * 20;

    /// <summary>只结算当前序列实际达成的行为，每日最多三次。</summary>
    internal void Performed(int rank, int day)
    {
        if (rank != Rank || Digestion >= 100) return;
        if (day != Day) { Actions = 0; Day = day; }
        if (Actions >= 3) return;
        Actions++;
        Digestion = Math.Min(100, Digestion + 20);
    }

    /// <summary>按经过的模拟时间恢复，查看面板不写入人物。</summary>
    internal double Balance(double now) => Math.Min(Capacity, Spirit + Math.Max(0, now - Updated) * 2);

    /// <summary>已完全消化的旧能力按满熟练度计算。</summary>
    internal int Mastery(int rank) => rank > Rank ? 100 : Digestion;
}

/// <summary>每个世界独有的魔药账本。每一阶独立编号，未取出的份数只记录上界。</summary>
internal sealed class PotionLedger
{
    /// <summary>首批开放到序列七。</summary>
    internal const int Last = 7;
    /// <summary>各阶独立总量，零为神位。</summary>
    private static readonly int[] Limits = { 0, 3, 9, 27, 81, 243, 729, 2187, 6561, 19683 };
    /// <summary>以永久人物编号查持有者。</summary>
    public Dictionary<long, Drinker> People = new();
    /// <summary>各途径各阶已经现世的最大编号。</summary>
    public Dictionary<int, int> Issued = new();
    /// <summary>死亡析出的原件，按途径和阶位分开。</summary>
    public Dictionary<int, List<int>> Relics = new();

    /// <summary>每条途径独立保存九个阶位。</summary>
    private static int Key(Pathway path, int rank) => (int)path * 10 + rank;

    /// <summary>城市编号对应本城收存的主材，和死亡后尚未被找到的遗物分开。</summary>
    public Dictionary<long, Dictionary<int, List<int>>> Stores = new();

    /// <summary>本城已经找到且未服用的数量。</summary>
    internal int Stock(long city, Pathway path, int rank) =>
        Stores.TryGetValue(city, out var store) && store.TryGetValue(Key(path, rank), out var items) ? items.Count : 0;

    /// <summary>只在有实物入库时建立记录。城外散失的原件保存在遗物中。</summary>
    private List<int> Bin(long city, int key)
    {
        var store = Relics;
        if (city > 0 && !Stores.TryGetValue(city, out store)) Stores.Add(city, store = new());
        if (!store.TryGetValue(key, out var items)) store.Add(key, items = new());
        return items;
    }

    /// <summary>取出最后一件原物，保留编号。</summary>
    private static int Take(List<int> items)
    {
        int last = items.Count - 1, serial = items[last];
        items.RemoveAt(last);
        return serial;
    }

    /// <summary>只有实际发现时才入库。先回收散落原件，再从未现世的该阶份额中取出。</summary>
    internal bool Discover(long city, Pathway path, int rank)
    {
        if (city <= 0 || rank < Last || rank > 9 || (uint)path > (uint)Pathway.Miracle) return false;
        int key = Key(path, rank);
        if (Relics.TryGetValue(key, out var items) && items.Count > 0)
            Bin(city, key).Add(Take(items));
        else
        {
            Issued.TryGetValue(key, out int total);
            if (total >= Limits[rank]) return false;
            Bin(city, key).Add(Issued[key] = total + 1);
        }
        return true;
    }

    /// <summary>一次贸易最多转交一份当地有结余、对方没有的主材。</summary>
    internal bool Trade(long from, long to)
    {
        if (from == to || to <= 0 || !Stores.TryGetValue(from, out var store)) return false;
        foreach (var pair in store)
        {
            if (pair.Value.Count < 2 || Stores.TryGetValue(to, out var dest) &&
                dest.TryGetValue(pair.Key, out var existing) && existing.Count > 0) continue;
            Bin(to, pair.Key).Add(Take(pair.Value));
            return true;
        }
        return false;
    }

    /// <summary>城镇消亡后主材重新散落，原编号不回退。</summary>
    internal void Scatter(long city)
    {
        if (!Stores.TryGetValue(city, out var store)) return;
        foreach (var pair in store)
            if (pair.Value.Count > 0) Bin(0, pair.Key).AddRange(pair.Value);
        Stores.Remove(city);
    }

    /// <summary>调制和赐药只能消费本城现货。所有资格核对完毕后才转移原件。</summary>
    internal bool Drink(long id, long city, Pathway path, int rank, double now)
    {
        if (id <= 0 || city <= 0 || rank < Last || rank > 9 || (uint)path > (uint)Pathway.Miracle ||
            Stock(city, path, rank) == 0) return false;
        if (!People.TryGetValue(id, out var person))
        {
            if (rank != 9) return false;
            People.Add(id, person = new Drinker { Path = path, Updated = now });
        }
        else if (person.Path != path || person.Digestion < 100 || person.Rank - 1 != rank) return false;
        person.Traits.Add(Take(Stores[city][Key(path, rank)]));
        person.Digestion = 0;
        return true;
    }

    /// <summary>真死时将各阶原件交给获胜方或散落。重复结算没有收益。</summary>
    internal void Release(long id, long city)
    {
        if (!People.TryGetValue(id, out var person)) return;
        People.Remove(id);
        for (int i = 0; i < person.Traits.Count; i++)
            Bin(city, Key(person.Path, 9 - i)).Add(person.Traits[i]);
    }

    /// <summary>读档时核对每件原件的编号、持有者与各阶余量。</summary>
    internal void Validate()
    {
        if (Issued == null || Relics == null || People == null || Stores == null) throw new InvalidDataException("魔药记录不完整");
        var seen = new HashSet<(int, int)>();
        int total = 0;
        foreach (var pair in Issued)
        {
            int rank = pair.Key % 10;
            if (pair.Key < 0 || pair.Key > 59 || rank < Last || pair.Value < 1 || pair.Value > Limits[rank])
                throw new InvalidDataException("魔药阶位或总量异常");
            total += pair.Value;
        }
        void Check(int key, int serial)
        {
            if (!Issued.TryGetValue(key, out int max) || serial < 1 || serial > max || !seen.Add((key, serial)))
                throw new InvalidDataException("魔药特性编号重复或越界");
        }
        foreach (var pair in Relics)
        {
            if (pair.Value == null || !Issued.ContainsKey(pair.Key)) throw new InvalidDataException("魔药遗物来源异常");
            foreach (int serial in pair.Value) Check(pair.Key, serial);
        }
        foreach (var city in Stores)
        {
            if (city.Key <= 0 || city.Value == null) throw new InvalidDataException("魔药主材归属异常");
            foreach (var pair in city.Value)
            {
                if (pair.Value == null || !Issued.ContainsKey(pair.Key)) throw new InvalidDataException("魔药主材来源异常");
                foreach (int serial in pair.Value) Check(pair.Key, serial);
            }
        }
        foreach (var pair in People)
        {
            var p = pair.Value;
            if (pair.Key <= 0 || p?.Traits == null || p.Rank < Last || p.Rank > 9 || (uint)p.Path > 5 ||
                p.Digestion < 0 || p.Digestion > 100 || !(p.Spirit >= 0 && p.Spirit <= p.Capacity) ||
                p.Actions < 0 || p.Actions > 3 || p.Ready == null)
                throw new InvalidDataException("魔药人物记录异常");
            if (!(p.Updated >= 0 && p.Updated < double.MaxValue && p.Next >= 0 && p.Next < double.MaxValue))
                throw new InvalidDataException("魔药计时异常");
            foreach (var entry in p.Ready)
                if (entry.Key < p.Rank || entry.Key > 9 || !(entry.Value >= 0 && entry.Value < double.MaxValue))
                    throw new InvalidDataException("魔药冷却异常");
            for (int i = 0; i < p.Traits.Count; i++) Check(Key(p.Path, 9 - i), p.Traits[i]);
        }
        if (total != seen.Count) throw new InvalidDataException("魔药特性缺失");
    }
}
