using System;
using System.Collections.Generic;
using System.IO;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class Drinker
{
    /// <summary>非智慧生物实际吞下的原件。居民沿用逐阶记录，始终为空引用。</summary>
    public List<PotionItem> Swallowed;
    /// <summary>下次判定发狂的世界秒。</summary>
    public double CheckAt;
    /// <summary>本轮发狂结束的世界秒。</summary>
    public double FrenzyUntil;
    /// <summary>仅用于清理发狂时指定的目标。</summary>
    public long FrenzyTarget;
    /// <summary>首份特性锁定主途径，异途径份数决定风险。</summary>
    internal bool Wild => Swallowed != null;
    /// <summary>只有唯一性、没有主途径序列原件的活化生物，不能占据神位。</summary>
    internal bool AuthorityOnly => Wild && First == 0;
    /// <summary>半神及以上可飞行。提前飞行只认实际获得的寻风者或天空恶魔能力。</summary>
    internal bool CanFly => !AuthorityOnly && (Rank <= 4 ||
        HasKey((int)Pathway.Calamity * 10 + 8) || HasKey((int)Pathway.Demon * 10 + 8));
    internal int Foreign
    {
        get
        {
            int count = 0;
            foreach (var item in Swallowed) if (item.Key / 10 != (int)Path) count++;
            return count;
        }
    }
    /// <summary>每份异途径原件独立增加一次发狂机会。</summary>
    internal double Risk => 1 - Math.Pow(.92, Foreign);

    /// <summary>按实物检查能力，不为直接获得高阶的生物补发低阶技能。</summary>
    internal bool HasKey(int key)
    {
        if (key == (int)Path * 10) return BoundAuthority;
        if (!Wild) return key / 10 == (int)Path && key % 10 >= Rank && key % 10 <= First;
        foreach (var item in Swallowed) if (item.Key == key) return true;
        return false;
    }

    /// <summary>非凡者受本途径吸引，真神沿用配对神权争夺。吞噬者能感应仍在体内的各途径。</summary>
    internal bool Draws(int key)
    {
        var path = (Pathway)(key / 10);
        if (!Wild) return path == Path || Divine && !Pillar && path == Partner && key % 10 <= 1;
        if (key % 10 == 0) return path == Path;
        if (path == Path) return true;
        foreach (var item in Swallowed) if (item.Key / 10 == (int)path) return true;
        return false;
    }

    /// <summary>异途径全可传出，主途径每个技能至少保留一份。</summary>
    internal int Surplus
    {
        get
        {
            if (!Wild) return Reserve.Count;
            int extra = Swallowed.Count;
            foreach (int key in Skills()) if (key % 10 != 0 && key / 10 == (int)Path) extra--;
            return extra;
        }
    }

    /// <summary>同一能力只列一次，原件仍逐份保存。</summary>
    internal IEnumerable<int> Skills()
    {
        if (BoundAuthority && !Divine) yield return (int)Path * 10;
        if (!Wild)
        {
            for (int r = Rank; r <= First; r++) yield return (int)Path * 10 + r;
            yield break;
        }
        ulong seen = 0;
        foreach (var item in Swallowed)
        {
            ulong bit = 1UL << item.Key;
            if ((seen & bit) != 0) continue;
            seen |= bit;
            yield return item.Key;
        }
    }

    /// <summary>读档时用实物反查最高阶以及全部编号。</summary>
    internal void ValidateWild(Action<int,int> check)
    {
        int best = 10;
        if (Active || Divine || Reserve.Count != 0 || Digestion != 100 ||
            !(CheckAt >= 0 && CheckAt < double.MaxValue && FrenzyUntil >= 0 && FrenzyUntil < double.MaxValue))
            throw new InvalidDataException("吞噬状态异常");
        foreach (var item in Swallowed)
        {
            if (item == null || item.Bottled || item.Pending || item.Keep || item.Key % 10 == 0)
                throw new InvalidDataException("吞噬原件异常");
            check(item.Key, item.Serial);
            if (item.Key / 10 == (int)Path) best = Math.Min(best, item.Key % 10);
        }
        if (AuthorityOnly ? !BoundAuthority || best != 10 : First != best)
            throw new InvalidDataException("主途径序列不符");
    }
}

internal sealed partial class PotionLedger
{
    /// <summary>主途径唯一性随身保管，不能直接吞噬。击杀时不取走此前已在该格的物品。</summary>
    internal bool Devour(long id, int tile, double now, int start = 0, bool attractedOnly = false) =>
        DevourAt(id, tile, now, start, attractedOnly, Ground);

    /// <summary>按生物所在空间的实际格号吞噬。</summary>
    internal bool DevourAt(long id, int tile, double now, int start, bool attractedOnly,
        Dictionary<int, List<PotionItem>> field)
    {
        if (id <= 0 || !field.TryGetValue(tile, out var pile) || start < 0 || start >= pile.Count ||
            People.TryGetValue(id, out var p) && !p.Wild) return false;
        int keep = start;
        for (int i = start; i < pile.Count; i++)
        {
            var item = pile[i];
            if (attractedOnly && (p == null || !p.Draws(item.Key))) pile[keep++] = item;
            else if (item.Key % 10 == 0)
            {
                if (People.TryGetValue(id, out var holder) && holder.Draws(item.Key))
                {
                    item.GroundDay = item.DriftDay = -1;
                    Bag(Packs, id).Add(item);
                }
                else pile[keep++] = item;
            }
            else Absorb(id, item, now);
        }
        if (keep == pile.Count) return false;
        pile.RemoveRange(keep, pile.Count - keep);
        if (keep == 0) field.Remove(tile);
        return true;
    }

    /// <summary>直接入体，保留编号，同途径只提升最高阶。</summary>
    private void Absorb(long id, PotionItem item, double now)
    {
        var path = (Pathway)(item.Key / 10);
        if (!People.TryGetValue(id, out var p))
            People.Add(id, p = new Drinker { Swallowed = new(), Path = path, Updated = now, Digestion = 100, CheckAt = now + 30 });
        item.GroundDay = item.DriftDay = -1;
        item.Bottled = item.Pending = item.Keep = false;
        p.Swallowed.Add(item);
        if (p.Path == path)
        {
            p.First = p.AuthorityOnly ? item.Key % 10 : Math.Min(p.First, item.Key % 10);
            p.Spirit = Math.Min(p.Spirit, p.Capacity);
        }
    }

    /// <summary>每个孩子最多承接一份，先异途径，再同途径重复份。不会剥离主途径的最后一份能力。</summary>
    internal bool PassWild(long child, long a, long b, double now)
    {
        if (child <= 0 || People.ContainsKey(child)) return false;
        bool Move(long parent, bool foreign)
        {
            if (!People.TryGetValue(parent, out var p) || !p.Wild) return false;
            ulong seen = 0;
            for (int i = 0; i < p.Swallowed.Count; i++)
            {
                var item = p.Swallowed[i];
                ulong bit = 1UL << item.Key;
                if ((item.Key / 10 != (int)p.Path) != foreign) continue;
                if (!foreign && (seen & bit) == 0) { seen |= bit; continue; }
                p.Swallowed.RemoveAt(i);
                if (!p.HasKey(item.Key)) p.Ready.Remove(item.Key);
                Absorb(child, item, now);
                return true;
            }
            return false;
        }
        return Move(a, true) || Move(b, true) || Move(a, false) || Move(b, false);
    }
}
