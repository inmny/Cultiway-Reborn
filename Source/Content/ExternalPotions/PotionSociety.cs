using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Organizations;

namespace Cultiway.Content.ExternalPotions;

/// <summary>组织职务决定谁能交换、上交、兑换和赐予，独立于修仙宗门的门籍。</summary>
internal enum SocietyRole { Outsider, Convener, Participant, Deity, Believer }

/// <summary>密会只登记成员，教会另记贡献和公仓。物品沿用原来的编号。</summary>
internal sealed partial class PotionSociety : IRegister
{
    /// <summary>创立者的永久编号。</summary>
    public long Founder;
    /// <summary>创立时的人物姓名。更换主持人后保留原组织的来历。</summary>
    public string FounderName;
    /// <summary>密会现任主持人或教会真神。</summary>
    public long Leader;
    /// <summary>创立时的城市编号。</summary>
    public long HomeCity;
    /// <summary>创立时的世界时间。</summary>
    public double Founded;
    /// <summary>真神建立的教会才有信徒和公仓。</summary>
    public bool Church;
    /// <summary>成员编号和剩余贡献，包含现任主持人。</summary>
    public Dictionary<long, int> Members = new();
    /// <summary>信徒上交的物品及真神亲赐的序列一。</summary>
    public List<PotionItem> Vault = new();
    /// <summary>密会完成的交换次数，或教会累计兑换与赐予次数。</summary>
    public int Trades;
    /// <summary>每位信徒提供一点，真神本人不计。</summary>
    internal int Anchors => Church ? Math.Max(0, Members.Count - 1) : 0;

    /// <summary>从当前名册和主持人计算职务，不重复保存。</summary>
    internal SocietyRole Role(long id)
    {
        var rights = Registry.Current.Office(Group, id);
        if (rights == Right.None) return SocietyRole.Outsider;
        bool chief = (rights & Right.Govern) != 0;
        return Church ? chief ? SocietyRole.Deity : SocietyRole.Believer :
            chief ? SocietyRole.Convener : SocietyRole.Participant;
    }

    /// <summary>只有密会成员可以直接交换个人余货。</summary>
    internal bool CanBarter(long id) => !Church && (Registry.Current.Office(Group, id) & Right.Sign) != 0;

    /// <summary>个人留存瓶、待喝的入门瓶、序列一及唯一性均不自动移交。</summary>
    internal static bool Transferable(PotionItem item) => item.Origin == 0 && !item.Keep && !item.Pending && item.Key % 10 >= 2;

    /// <summary>序列九主材值一点，每高一阶加一点，成品另加一点。上交和兑换同价。</summary>
    internal static int Price(PotionItem item) => MaterialPrice(item.Key % 10) + (item.Bottled ? 1 : 0);

    /// <summary>兑换目标阶位至少要支付的贡献，神赐序列一免费。</summary>
    internal static int MaterialPrice(int rank) => rank == 1 ? 0 : 10 - rank;

    /// <summary>只接收刚采集或拾取的原件，兑换和自行调制不会再次入库。</summary>
    internal void Collect(long id, PotionItem item)
    {
        Vault.Add(item);
        Members[id] += Price(item);
        Report(id, "Contribute", item);
    }
}

internal sealed partial class PotionLedger
{
    /// <summary>按当前主持人保存组织，成员只属于一个组织。</summary>
    public Dictionary<long, PotionSociety> Societies = new();
    /// <summary>仅当前世界使用，读档从组织名册重建。</summary>
    private readonly Dictionary<long, PotionSociety> membership = new();

    /// <summary>读档时恢复成员查询，不增减贡献。</summary>
    internal void IndexSocieties()
    {
        membership.Clear();
        foreach (var s in Societies.Values)
            foreach (long id in s.Members.Keys) membership.Add(id, s);
    }

    /// <summary>普通信徒也可以按人物编号查询。</summary>
    internal PotionSociety SocietyOf(long id) => membership.TryGetValue(id, out var s) ? s : null;

    /// <summary>每三十秒失控概率。高阶压力和跨途径污染分别计算，信仰只缓解本教真神的压力。</summary>
    internal double Instability(long id, Drinker p)
    {
        double pressure = p.AuthorityOnly ? 0 : p.Rank switch
        {
            4 => .003, 3 => .006, 2 => .012, 1 => .024, 0 => p.Pillar ? .072 : .048, _ => 0
        };
        if (p.BoundAuthority && !p.Divine) pressure += Drinker.AuthorityRisk;
        if (p.Divine && Societies.TryGetValue(id, out var church)) pressure /= 1 + church.Anchors / 20d;
        return p.Wild ? 1 - (1 - pressure) * (1 - p.Risk) : pressure;
    }

    /// <summary>序列二起可以自立，成神后原有密会整体转为教会。</summary>
    internal bool Found(long id, string name, long city, double now)
    {
        if (this != PotionWorld.Book || !People.TryGetValue(id, out var p) || p.Wild || p.Rank > 2) return false;
        if (Societies.TryGetValue(id, out var existing))
        {
            if (existing.Church || !p.Divine) return false;
            existing.Church = true;
            Registry.Current.ReviseRoll(existing.Group, charter: existing.Rules, name: existing.Title);
            PotionRivalry.Reconcile(existing);
            return true;
        }
        var previous = SocietyOf(id);
        if (previous != null) Depart(id);
        var s = new PotionSociety { Founder = id, Leader = id, FounderName = name, HomeCity = city,
            Founded = now, Church = p.Divine };
        Societies.Add(id, s);
        s.Members.Add(id, 0);
        membership.Add(id, s);
        s.Register(false);
        return true;
    }

    /// <summary>密会只接纳非凡者，教会也接纳普通信徒。</summary>
    internal bool Join(long id, PotionSociety s)
    {
        if (this != PotionWorld.Book || s?.Group == null || !PotionWorld.Present(Registry.Person(id)) ||
            membership.ContainsKey(id) ||
            !Societies.TryGetValue(s.Leader, out var current) ||
            current != s || People.TryGetValue(id, out var p) && p.Wild ||
            !s.Church && (p == null || s.Members.Count >= 32)) return false;
        s.Members.Add(id, 0);
        membership.Add(id, s);
        Registry.Current.ReviseRoll(s.Group, joined: id);
        if (s.Church && p?.Rank == 1) PotionRivalry.Reconcile(s);
        return true;
    }

    /// <summary>主持人离开后由位阶最高的天使接任。真神死亡时解散教会，公仓并入死亡掉落。</summary>
    internal void Depart(long id)
    {
        var s = SocietyOf(id);
        if (s == null || s.Group is not { } group) return;
        s.ReportExit(id);
        membership.Remove(id);
        s.Members.Remove(id);
        if (s.Leader != id)
        {
            Registry.Current.ReviseRoll(group, departed: id);
            return;
        }
        Societies.Remove(id);
        if (!s.Church)
        {
            long heir = Registry.Successor(s.Members.Keys.Where(member =>
                People.TryGetValue(member, out var p) && !p.Wild && p.Rank <= 2),
                member => (false, 0, -People[member].Rank, 0L, member));
            if (heir > 0)
            {
                s.Leader = heir;
                Societies.Add(heir, s);
                Registry.Current.ReviseRoll(group, departed: id);
                return;
            }
        }
        Registry.Current.RetireRoll(group);
        foreach (long member in s.Members.Keys) membership.Remove(member);
        if (s.Vault.Count > 0) Bag(Packs, id).AddRange(s.Vault);
        s.Vault.Clear();
    }

    /// <summary>同一在世真神教会中的序列一互不攻击，密会不受保护。</summary>
    internal bool Protected(long a, long b)
    {
        var s = SocietyOf(a);
        return s?.Group is { Rule.Sworn: true } group && Registry.Current.Office(group, b) != Right.None &&
            People.TryGetValue(s.Leader, out var god) && god.Divine &&
            People.TryGetValue(a, out var one) && one.Rank == 1 &&
            People.TryGetValue(b, out var two) && two.Rank == 1;
    }

    /// <summary>真神每次亲赐一份本途径序列一，公仓不为此发放贡献。</summary>
    internal bool GrantChurch(long id, PotionItem item)
    {
        if (!PotionWorld.Present(Registry.Person(id)) || !Societies.TryGetValue(id, out var s) || s.Role(id) != SocietyRole.Deity || !People.TryGetValue(id, out var p) ||
            !p.Divine || item == null || item.Key != Key(p.Path, 1) || item.Keep || item.Bottled ||
            !Packs.TryGetValue(id, out var bag) || !bag.Contains(item)) return false;
        Remove(Packs, id, item);
        s.Vault.Add(item);
        s.Report(id, "Endow", item);
        return true;
    }

    /// <summary>只为已消化、未持有下一阶的成员匹配实物。神赐序列一只给同途径序列二。</summary>
    internal PotionItem Offer(long id)
    {
        var s = SocietyOf(id);
        if (s?.Role(id) != SocietyRole.Believer || (Registry.Current.Office(s.Group, id) & Right.Spend) == 0 || s.Vault.Count == 0) return null;
        if (People.TryGetValue(id, out var p) && (p.Rank < 2 || p.Digestion < 100)) return null;
        int rank = (p?.Rank ?? 10) - 1;
        var path = p?.Path ?? People[s.Leader].Path;
        if (Held(id, path, rank, false) != null || Held(id, path, rank, true) != null) return null;
        int key = Key(path, rank);
        PotionItem raw = null;
        foreach (var item in s.Vault)
        {
            if (item.Key != key) continue;
            if (rank == 1) return item;
            if (s.Members[id] < PotionSociety.Price(item)) continue;
            if (item.Bottled) return item;
            if (!item.Bottled) raw = item;
        }
        return raw;
    }

    /// <summary>按实际展示的原件交割。序列一是赐予，不扣贡献。</summary>
    internal bool Redeem(long id, PotionItem item)
    {
        if (item == null || Offer(id) != item || !PotionWorld.Present(Registry.Person(id))) return false;
        var s = SocietyOf(id);
        int cost = PotionSociety.Price(item);
        if (s.Members[id] < cost || !s.Vault.Remove(item)) return false;
        s.Members[id] -= cost;
        Bag(Packs, id).Add(item);
        s.Trades++;
        s.Report(id, "Redeem", item);
        return true;
    }

    /// <summary>密会双方各出一件余货。优先互补晋升所需，否则以同价或更贵的余货换取目标。</summary>
    internal (long Peer, PotionItem Pay, PotionItem Take) Match(long id)
    {
        var s = SocietyOf(id);
        if (s?.CanBarter(id) != true || !People.TryGetValue(id, out var p) || p.Rank < 3 ||
            !Packs.TryGetValue(id, out var mine)) return default;
        int want = Key(p.Path, p.Rank - 1);
        if (mine.Exists(i => i.Key == want)) return default;
        foreach (long peer in s.Members.Keys)
        {
            if (peer == id || !PotionCongregation.CanMeet(Registry.Person(id), Registry.Person(peer)) ||
                !Packs.TryGetValue(peer, out var theirs) || !People.TryGetValue(peer, out var other)) continue;
            int keep = Key(other.Path, other.Rank - 1);
            if (want == keep) continue;
            int take = theirs.FindIndex(i => i.Key == want && PotionSociety.Transferable(i));
            if (take < 0) continue;
            int pay = mine.FindIndex(i => i.Key == keep && PotionSociety.Transferable(i));
            if (pay < 0) pay = mine.FindIndex(i => PotionSociety.Transferable(i) &&
                PotionSociety.Price(i) >= PotionSociety.Price(theirs[take]));
            if (pay < 0) continue;
            return (peer, mine[pay], theirs[take]);
        }
        return default;
    }

    /// <summary>只交换已经核对的两件原物，物品被提前使用时不换其他物品。</summary>
    internal bool Barter(long id, (long Peer, PotionItem Pay, PotionItem Take)? shown = null)
    {
        var match = Match(id);
        if (match.Peer == 0 || shown.HasValue && match != shown.Value) return false;
        var mine = Packs[id];
        var theirs = Packs[match.Peer];
        mine[mine.IndexOf(match.Pay)] = match.Take;
        theirs[theirs.IndexOf(match.Take)] = match.Pay;
        SocietyOf(id).Trades++;
        SocietyOf(id).Report(id, "Barter", match.Take, match.Peer);
        return true;
    }

    /// <summary>读档时校验成员唯一、创立者资格和所有公仓原件的全世界编号。</summary>
    private void ValidateSocieties(Action<int,int> check)
    {
        if (Societies == null) throw new InvalidDataException("魔药组织名册缺失");
        var seen = new HashSet<long>();
        var owners = new HashSet<long>();
        foreach (var pair in Societies)
        {
            var s = pair.Value;
            if (s == null || s.Organization < 0 || s.Organization > 0 && !owners.Add(s.Organization) || s.Founder <= 0 || pair.Key != s.Leader || !People.TryGetValue(s.Leader, out var p) ||
                p == null || p.Wild || p.Rank > 2 || s.Church && !p.Divine || s.Members == null ||
                !s.Members.ContainsKey(s.Leader) || s.Vault == null || !s.Church && s.Vault.Count != 0)
                throw new InvalidDataException("魔药组织归属异常");
            foreach (var member in s.Members)
                if (member.Key <= 0 || member.Value < 0 || !seen.Add(member.Key) ||
                    !s.Church && !People.ContainsKey(member.Key)) throw new InvalidDataException("魔药成员重复或贡献异常");
            foreach (var item in s.Vault)
            {
                if (item == null || item.Keep || item.Pending || item.Key % 10 == 0 ||
                    item.Key % 10 == 1 && (item.Bottled || item.Key != Key(p.Path, 1)))
                    throw new InvalidDataException("教会物资异常");
                check(item.Key, item.Serial);
            }
        }
    }
}
