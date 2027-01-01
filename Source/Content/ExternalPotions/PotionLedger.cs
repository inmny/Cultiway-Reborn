using System;
using System.Collections.Generic;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

/// <summary>存档编号固定，新增途径只在末尾追加。</summary>
internal enum Pathway { Life, Beast, Calamity, Demon, Chaos, Miracle }

/// <summary>实际入体的各阶特性、个人消化和灵性。</summary>
internal sealed partial class Drinker
{
    /// <summary>首瓶锁定的途径。</summary>
    public Pathway Path;
    /// <summary>从首次服用或出生继承的阶位开始逐阶记入原件编号。</summary>
    public List<int> Traits = new();
    /// <summary>现有阶位，序列零不通过普通服药取得。</summary>
    public int Rank => Divine ? 0 : Wild ? First : First + 1 - Traits.Count;
    /// <summary>天生继承者只从出生获得的阶位开始，不补发此前的特性。</summary>
    public int First = 9;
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
    public int Capacity => 100 + (9 - Rank) * 20 + ExtraSpirit;

    /// <summary>按经过的模拟时间恢复，查看面板不写入人物。</summary>
    internal double Balance(double now) => Math.Min(Capacity, Spirit + Math.Max(0, now - Updated) * 2);

    /// <summary>已完全消化的旧能力按满熟练度计算。</summary>
    internal int Mastery(int rank) => rank > Rank ? 100 : Digestion;
}

/// <summary>每个世界独有的魔药账本。每一阶独立编号，未取出的份数只记录上界。</summary>
internal sealed partial class PotionLedger
{
    /// <summary>序列一为最后一种可调制的魔药，零仅作为唯一性编号。</summary>
    internal const int Last = 1;
    /// <summary>各阶独立总量，零为神位。</summary>
    private static readonly int[] Limits = { 1, 3, 9, 27, 81, 243, 729, 2187, 6561, 19683 };
    /// <summary>各途径共用同一套数量上限，序列零对应唯一性。</summary>
    internal static int Limit(int rank) => Limits[rank];

    /// <summary>以永久人物编号查持有者。</summary>
    public Dictionary<long, Drinker> People = new();
    /// <summary>各途径各阶已经现世的最大编号。</summary>
    public Dictionary<int, int> Issued = new();
    /// <summary>死亡析出的原件，按途径和阶位分开。</summary>
    public Dictionary<int, List<int>> Relics = new();

    /// <summary>每条途径独立保存九个阶位。</summary>
    internal static int Key(Pathway path, int rank) => (int)path * 10 + rank;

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
    internal bool Discover(long city, Pathway path, int rank, long finder = 0)
    {
        if ((city <= 0 && finder <= 0) || !Valid(path, rank) || !Issue(path, rank, out int serial)) return false;
        // 身在异地或洞天的采获只归本人，回到本城后再按原有交仓规则处理。
        if (city <= 0) Bag(Packs, finder).Add(new PotionItem { Key = Key(path, rank), Serial = serial });
        else if (rank > 1 && SocietyOf(finder) is { } society)
        {
            var item = new PotionItem { Key = Key(path, rank), Serial = serial };
            if (society.Church) society.Collect(finder, item);
            else Bag(Packs, finder).Add(item);
        }
        else Bin(city, Key(path, rank)).Add(serial);
        return true;
    }

    /// <summary>只允许已开放途径和阶位的原件进入世界。</summary>
    private static bool Valid(Pathway path, int rank) => rank >= Last && rank <= 9 && (uint)path <= (uint)Pathway.Miracle;

    /// <summary>从无坐标的旧遗物或未出现份额中取一份，不从地图、城仓或背包远程抽取。</summary>
    private bool Issue(Pathway path, int rank, out int serial)
    {
        serial = 0;
        if (!Valid(path, rank) && !(rank == 0 && (uint)path <= 5)) return false;
        int key = Key(path, rank);
        if (Relics.TryGetValue(key, out var items) && items.Count > 0) serial = Take(items);
        else
        {
            Issued.TryGetValue(key, out int total);
            if (total >= Limits[rank]) return false;
            serial = Issued[key] = total + 1;
        }
        return true;
    }

    /// <summary>同一处缺货只接一单。从真实运单重建，索引不另存物品。</summary>
    private readonly HashSet<(long Target, int Key, bool Bottled)> incoming = new();

    /// <summary>切换存档时重建待交割的缺货记录。</summary>
    internal void IndexFreight()
    {
        incoming.Clear();
        foreach (var bag in Packs.Values)
            if (bag.Count == 1 && bag[0].Destination > 0)
                incoming.Add((bag[0].Destination, bag[0].Key, bag[0].Bottled));
    }

    private void EndTrip(PotionItem item)
    {
        if (item.Destination <= 0) return;
        incoming.Remove((item.Destination, item.Key, item.Bottled));
        item.Origin = item.Destination = 0;
    }

    /// <summary>一趟运一件，优先成品。出发时取原件，不能在抵达后才从远方取货。</summary>
    /// <param name="carrier">承运人的永久编号。</param>
    /// <param name="from">发货城。</param>
    /// <param name="to">收货城。</param>
    internal bool Dispatch(long carrier, long from, long to)
    {
        if (carrier <= 0 || from <= 0 || to <= 0 || from == to || Packs.ContainsKey(carrier) ||
            People.ContainsKey(carrier)) return false;
        void Load(PotionItem item)
        {
            incoming.Add((to, item.Key, item.Bottled));
            item.Origin = from;
            item.Destination = to;
            Bag(Packs, carrier).Add(item);
        }

        if (Shelves.TryGetValue(from, out var bottles) && bottles.Count >= 2)
        {
            var seen = new HashSet<int>();
            foreach (var item in bottles)
            {
                if (seen.Add(item.Key) || incoming.Contains((to, item.Key, true)) || Find(Shelves, to, item.Key, true) != null) continue;
                Remove(Shelves, from, item);
                Load(item);
                return true;
            }
        }
        if (!Stores.TryGetValue(from, out var store)) return false;
        foreach (var pair in store)
        {
            if (pair.Value.Count < 2 || incoming.Contains((to, pair.Key, false))) continue;
            if (Stores.TryGetValue(to, out var dest) && dest.TryGetValue(pair.Key, out var existing) &&
                existing.Count > 0) continue;
            Load(new PotionItem { Key = pair.Key, Serial = Take(pair.Value) });
            return true;
        }
        return false;
    }

    /// <summary>抵达后凭真实交货回执入库。空驶或中途撤销只能在原城退货。</summary>
    /// <param name="carrier">原承运人。</param>
    /// <param name="city">实际停站城市。</param>
    /// <param name="delivered">本次交易是否已经完成。</param>
    internal bool Receive(long carrier, long city, bool delivered)
    {
        if (city <= 0 || !Packs.TryGetValue(carrier, out var bag) || bag.Count != 1) return false;
        var item = bag[0];
        if (item.Origin <= 0 || (delivered ? item.Destination : item.Origin) != city) return false;
        StoreItem(carrier, city, item);
        return true;
    }

    /// <summary>撤城时药瓶与主材一起留在城址，旧存档中没有落点的材料才退回散落池。</summary>
    internal void Scatter(long city, int tile = -1)
    {
        if (Shelves.TryGetValue(city, out var bottles))
        {
            if (tile >= 0) Bag(Ground, tile).AddRange(bottles);
            else foreach (var item in bottles) Bin(0, item.Key).Add(item.Serial);
            Shelves.Remove(city);
        }
        if (!Stores.TryGetValue(city, out var store)) return;
        foreach (var pair in store)
        {
            if (pair.Value.Count == 0) continue;
            if (tile < 0) Bin(0, pair.Key).AddRange(pair.Value);
            else foreach (int serial in pair.Value)
                Bag(Ground, tile).Add(new PotionItem { Key = pair.Key, Serial = serial });
        }
        Stores.Remove(city);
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
            if (pair.Key < 0 || pair.Key > 59 || pair.Value < 1 || pair.Value > Limits[rank])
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
        ValidateItems(Check);
        ValidateSocieties(Check);
        foreach (var pair in People)
        {
            var p = pair.Value;
            if (pair.Key <= 0 || p?.Traits == null || p.Rank < 0 || p.Rank > 9 || p.First > 9 ||
                (p.Wild ? p.Traits.Count != 0 : p.First < 2 || p.Traits.Count == 0) || p.Traits.Count > p.First || (uint)p.Path > 5 ||
                p.Digestion < 0 || p.Digestion > 100 || !(p.Spirit >= 0 && p.Spirit <= p.Capacity) ||
                double.IsNaN(p.DayBias) || double.IsInfinity(p.DayBias) || p.Actions < 0 || p.Actions > Drinker.DailyLimit || p.Ready == null || p.AdaptedDay < -1 || p.DutyDay < -1 ||
                (uint)p.LastSource > (uint)DigestionSource.Patrol || p.LastGain is < 0 or > 100)
                throw new InvalidDataException("魔药人物记录异常");
            if (!(p.Updated >= 0 && p.Updated < double.MaxValue && p.Next >= 0 && p.Next < double.MaxValue))
                throw new InvalidDataException("魔药计时异常");
            ValidateAuthority(pair.Key, p);
            foreach (var entry in p.Ready)
                if ((p.Wild ? !p.HasKey(entry.Key) : (uint)entry.Key > 9 || !p.HasKey(Key(p.Path, entry.Key))) || !(entry.Value >= 0 && entry.Value < double.MaxValue))
                    throw new InvalidDataException("魔药冷却异常");
            for (int i = 0; i < p.Traits.Count; i++) Check(Key(p.Path, p.First - i), p.Traits[i]);
            ValidateOffice(p, Check);
            if (p.Wild) p.ValidateWild(Check);
        }
        if (total != seen.Count) throw new InvalidDataException("魔药特性缺失");
    }
}
