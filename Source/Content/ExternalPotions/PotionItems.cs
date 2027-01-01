using System;
using System.Collections.Generic;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

/// <summary>一件随身或地面物品。主材装入药瓶后沿用原来的途径、序列与编号。</summary>
internal sealed class PotionItem
{
    /// <summary>十位代表途径，个位代表序列。</summary>
    public int Key;
    /// <summary>该途径、该阶的原件编号。</summary>
    public int Serial;
    /// <summary>是否已用辅料调成药剂。</summary>
    public bool Bottled;
    /// <summary>只有装运中的原件带有发货城和收货城，货物本身始终只在承运人的药袋里。</summary>
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public long Origin;
    /// <summary>交付和撤回都要核对本次行程的城市编号。</summary>
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public long Destination;
    /// <summary>由玩家留在本人手中的药瓶不自动服用。</summary>
    public bool Keep;
    /// <summary>仅本人自行调制、尚未服用的入门药瓶在读档时恢复待办，拾来的瓶子不会替人选路。</summary>
    public bool Pending;
    /// <summary>本次落地的连续游戏日。旧档没有记录时从首次检查起算。</summary>
    public double GroundDay = -1;
    /// <summary>上次向感应者移动的游戏日，移动不重置落地日。</summary>
    public double DriftDay = -1;
    /// <summary>十个游戏年，每年十二个月，每月三十天。</summary>
    internal const int AwakeningDays = 3600;
    /// <summary>原件单独计时，合堆不会提前活化。</summary>
    internal bool Mature(double day) => GroundDay >= 0 && day - GroundDay >= AwakeningDays;
    /// <summary>满一年后每季度最多移动一格。</summary>
    internal bool CanDrift(double day) => GroundDay >= 0 && day - GroundDay >= 360 &&
        day - DriftDay >= 90 && !Mature(day);
}

/// <summary>物品在背包、城仓、地面和体内间移动，每次先检查原归属。</summary>
internal sealed partial class PotionLedger
{
    /// <summary>个人药袋，特殊生物也用它携带主材。</summary>
    public Dictionary<long, List<PotionItem>> Packs = new();
    /// <summary>已入库的成品瓶，主材仍使用原有分仓。</summary>
    public Dictionary<long, List<PotionItem>> Shelves = new();
    /// <summary>主世界地块编号对应一处可拾取的遗物。</summary>
    public Dictionary<int, List<PotionItem>> Ground = new();
    /// <summary>洞天用独立的格号表，只有遗物落地后才创建。原件校验仍跨全档。</summary>
    public Dictionary<long, Dictionary<int, List<PotionItem>>> LocalGround = new();

    /// <summary>洞天收回时，未拾取原件退回全档散落池。</summary>
    internal void ReleaseGround(long space)
    {
        if (!LocalGround.TryGetValue(space, out var field)) return;
        foreach (var pile in field.Values)
            foreach (var item in pile) Bin(0, item.Key).Add(item.Serial);
        LocalGround.Remove(space);
    }

    /// <summary>只在收到实物时建袋。</summary>
    private static List<PotionItem> Bag<T>(Dictionary<T, List<PotionItem>> bags, T owner)
    {
        if (!bags.TryGetValue(owner, out var list)) bags.Add(owner, list = new());
        return list;
    }

    /// <summary>移交整件物品，清除空袋。</summary>
    private static void Remove(Dictionary<long, List<PotionItem>> bags, long owner, PotionItem item)
    {
        var bag = bags[owner];
        bag.Remove(item);
        if (bag.Count == 0) bags.Remove(owner);
    }

    /// <summary>寻找一份指定的材料或成药，不取得他人背包里的物品。</summary>
    private static PotionItem Find(Dictionary<long, List<PotionItem>> bags, long owner, int key, bool bottle)
    {
        if (bags.TryGetValue(owner, out var bag))
            foreach (var item in bag)
                if (item.Origin == 0 && item.Key == key && item.Bottled == bottle) return item;
        return null;
    }

    /// <summary>本人携带的实物。</summary>
    internal PotionItem Held(long id, Pathway path, int rank, bool bottle) =>
        Find(Packs, id, Key(path, rank), bottle);

    /// <summary>优先服用本人药瓶，其次取本城成品。</summary>
    internal PotionItem Ready(long id, long city, Pathway path, int rank) =>
        Held(id, path, rank, true) ?? Find(Shelves, city, Key(path, rank), true);

    /// <summary>先从本人药袋中取材，再考虑城仓。</summary>
    internal bool HasMaterial(long id, long city, Pathway path, int rank) =>
        Held(id, path, rank, false) != null || Stock(city, path, rank) > 0;

    /// <summary>随生物首次出现的原件与采集共用份额，不在死亡时补发。</summary>
    internal bool Carry(long id, Pathway path, int rank)
    {
        if (id <= 0 || !Valid(path, rank) || Packs.ContainsKey(id) || People.ContainsKey(id) || !Issue(path, rank, out int serial)) return false;
        Bag(Packs, id).Add(new PotionItem { Key = Key(path, rank), Serial = serial });
        return true;
    }

    /// <summary>成功后只改变实物形态，不授予能力，也不锁定途径。</summary>
    internal bool Brew(long id, long city, Pathway path, int rank, bool keep)
    {
        if (id <= 0 || city <= 0 || !Valid(path, rank) || Held(id, path, rank, true) != null) return false;
        var item = Held(id, path, rank, false);
        if (item == null)
        {
            if (Stock(city, path, rank) == 0) return false;
            int key = Key(path, rank);
            item = new PotionItem { Key = key, Serial = Take(Stores[city][key]) };
            Bag(Packs, id).Add(item);
        }
        item.Bottled = true;
        item.Keep = keep;
        item.Pending = !keep && rank == 9;
        return true;
    }

    /// <summary>只认已经存在的成品，复核逐阶晋升，重复请求不会扣第二瓶。</summary>
    internal bool Drink(long id, long city, Pathway path, int rank, double now)
    {
        if (id <= 0 || !Valid(path, rank)) return false;
        var bottle = Ready(id, city, path, rank);
        if (bottle == null) return false;
        if (!People.TryGetValue(id, out var person))
        {
            if (rank != 9) return false;
            People.Add(id, person = new Drinker { Path = path, Updated = now });
        }
        else if (person.Wild || person.Path != path || person.Digestion < 100 || person.Rank - 1 != rank) return false;
        if (Held(id, path, rank, true) == bottle) Remove(Packs, id, bottle);
        else Remove(Shelves, city, bottle);
        if (rank == 9 && Packs.TryGetValue(id, out var others))
            foreach (var item in others) item.Pending = false;
        person.Traits.Add(bottle.Serial);
        person.BeginDigestion();
        return true;
    }

    /// <summary>把一件随身物品交给本城，允许其他合格居民领用。</summary>
    internal bool Deposit(long id, long city, PotionItem item)
    {
        if (city <= 0 || item == null || item.Origin != 0 || item.Key % 10 == 0 || !Packs.TryGetValue(id, out var bag) || !bag.Contains(item)) return false;
        StoreItem(id, city, item);
        return true;
    }

    /// <summary>本人交仓和承运交割都在原记录上撤销在途标记与留瓶意愿。</summary>
    private void StoreItem(long id, long city, PotionItem item)
    {
        Remove(Packs, id, item);
        EndTrip(item);
        item.Keep = item.Pending = false;
        if (item.Bottled) Bag(Shelves, city).Add(item);
        else Bin(city, item.Key).Add(item.Serial);
    }

    /// <summary>死亡时原地留下随身物品和每阶特性。没有主世界落点的原件进入散落池。</summary>
    internal void Drop(long id, int tile, long killer = 0, long space = 0)
    {
        People.TryGetValue(id, out var person);
        People.TryGetValue(killer, out var winner);
        bool rival = killer != id && winner?.Rank == 1 && person?.Rank == 1 && person.Path == winner.Path;
        void Place(PotionItem item)
        {
            EndTrip(item);
            item.GroundDay = item.DriftDay = -1;
            item.Keep = item.Pending = false;
            // 直接移动本次死亡的原件，远程击杀也不会被旁人先取走。
            if (rival && item.Key == Key(winner.Path, 1))
            {
                if (winner.Wild) Absorb(killer, item, winner.Updated);
                else Bag(Packs, killer).Add(item);
                return;
            }
            if (killer != id && winner != null && item.Key % 10 == 0 && (!winner.Wild || winner.Draws(item.Key)))
            {
                Bag(Packs, killer).Add(item);
                return;
            }
            if (tile >= 0)
            {
                var field = Ground;
                if (space > 0 && !LocalGround.TryGetValue(space, out field)) LocalGround.Add(space, field = new());
                Bag(field, tile).Add(item);
            }
            else Bin(0, item.Key).Add(item.Serial);
        }
        if (Packs.TryGetValue(id, out var pack))
        {
            Packs.Remove(id);
            foreach (var item in pack) Place(item);
        }
        if (person == null) return;
        if (rival && !winner.Wild) PotionSociety.Witness(killer, "ClaimRelic", id);
        People.Remove(id);
        if (person.Wild) foreach (var item in person.Swallowed) Place(item);
        for (int i = 0; i < person.Traits.Count; i++)
            Place(new PotionItem { Key = Key(person.Path, person.First - i), Serial = person.Traits[i] });
        foreach (var item in person.Reserve) Place(item);
        foreach (var item in person.Pledged) Place(item);
    }

    /// <summary>按本人途径逐件取走原物，混合堆里的其他物品留给下一人。</summary>
    internal bool PickUp(long id, int tile) => CollectAt(id, tile, Ground);

    /// <summary>地面和洞天共用原件筛选与领取，调用者提供已核对的本地存放处。</summary>
    internal bool CollectAt(long id, int tile, Dictionary<int, List<PotionItem>> field)
    {
        if (!People.TryGetValue(id, out var p) || p.Wild || !field.TryGetValue(tile, out var pile)) return false;
        var society = SocietyOf(id);
        int keep = 0;
        for (int i = 0; i < pile.Count; i++)
        {
            var item = pile[i];
            if (!p.Draws(item.Key)) pile[keep++] = item;
            else
            {
                item.GroundDay = item.DriftDay = -1;
                if (society?.Church == true && PotionSociety.Transferable(item)) society.Collect(id, item);
                else Bag(Packs, id).Add(item);
            }
        }
        if (keep == pile.Count) return false;
        pile.RemoveRange(keep, pile.Count - keep);
        if (keep == 0) field.Remove(tile);
        return true;
    }

    /// <summary>所有随身、仓储和地面实物必须通过同一份原件唯一性检查。</summary>
    private void ValidateItems(Action<int, int> check)
    {
        if (Packs == null || Shelves == null || Ground == null) throw new InvalidDataException("魔药物品记录缺失");
        var shipments = new HashSet<(long Target, int Key, bool Bottled)>();
        void Inspect(long owner, List<PotionItem> bag, bool shelf, bool personal)
        {
            if (owner <= 0 || bag == null || bag.Count == 0) throw new InvalidDataException("魔药物品归属异常");
            foreach (var item in bag)
            {
                if (item == null || (item.Origin != 0 || item.Destination != 0) &&
                    (!personal || item.Origin <= 0 || item.Destination <= 0 || item.Origin == item.Destination ||
                     bag.Count != 1 || item.Keep || item.Pending || item.Key % 10 == 0 ||
                     !shipments.Add((item.Destination, item.Key, item.Bottled))) ||
                    item.Bottled && item.Key % 10 == 0 || shelf && !item.Bottled ||
                    (item.Keep || item.Pending) && (!personal || !item.Bottled) ||
                    item.Pending && (item.Keep || item.Key % 10 != 9))
                    throw new InvalidDataException("魔药形态异常");
                check(item.Key, item.Serial);
            }
        }
        foreach (var pair in Packs) Inspect(pair.Key, pair.Value, false, true);
        foreach (var pair in Shelves) Inspect(pair.Key, pair.Value, true, false);
        if (LocalGround == null) throw new InvalidDataException("洞天遗物缺失");
        foreach (var location in LocalGround)
        {
            if (location.Key <= 0 || location.Value == null) throw new InvalidDataException("洞天遗物归属异常");
            foreach (var pair in location.Value) Inspect((long)pair.Key + 1, pair.Value, false, false);
        }
        foreach (var pair in Ground) Inspect((long)pair.Key + 1, pair.Value, false, false);
    }
}
