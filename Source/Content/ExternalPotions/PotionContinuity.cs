using System.Collections.Generic;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class PotionLedger
{
    /// <summary>先核对血缘和神位，再析出宿主的原件，最后沿用真神的整份记录和教会。</summary>
    /// <param name="god">已死亡的生命真神。</param>
    /// <param name="host">确认在世且没有其他修炼体系的后代。</param>
    /// <param name="tile">宿主原件的掉落位置。</param>
    internal bool Rebirth(long god, long host, int tile)
    {
        if (god <= 0 || host <= 0 || god == host || tile < 0 ||
            !People.TryGetValue(god, out var source) || !source.Divine || source.Path != Pathway.Life ||
            !Lines.TryGetValue(god, out var line) || !line.Contains(host) ||
            People.TryGetValue(host, out var previous) && previous.Divine) return false;

        Depart(host);
        Drop(host, tile);
        Lines.Remove(host);
        Guards.TryGetValue(host, out var displaced);
        Guards.Remove(host);
        // 宿主已退出组织并清空魔药记录，换身时不会覆盖任何原件。
        if (!ReplaceBody(god, host)) throw new System.InvalidOperationException("生命真神换身失败");
        // 原宿主护卫交给已故编号，下一轮按原有离场规则清理。
        if (displaced != null) Guards[god] = displaced;
        return true;
    }

    /// <summary>转化换身时只改归属。新身体出生时已经携带的原件也保留。</summary>
    /// <param name="from">原身体编号。</param>
    /// <param name="to">本次转化的新身体编号。</param>
    internal bool ReplaceBody(long from, long to)
    {
        if (from <= 0 || to <= 0 || from == to || People.ContainsKey(to) || membership.ContainsKey(to)) return false;
        if (People.TryGetValue(from, out var p))
        {
            People.Remove(from);
            People.Add(to, p);
        }
        if (Packs.TryGetValue(from, out var items))
        {
            Packs.Remove(from);
            Bag(Packs, to).AddRange(items);
        }
        var s = SocietyOf(from);
        if (s != null)
        {
            membership.Remove(from);
            membership.Add(to, s);
            s.Members.Add(to, s.Members[from]);
            s.Members.Remove(from);
            if (s.Leader == from)
            {
                Societies.Remove(from);
                s.Leader = to;
                Societies.Add(to, s);
            }
            if (s.Founder == from) s.Founder = to;
            Organizations.Registry.Current.ReviseRoll(s.Group, from, to, replaced: true);
            if (s.Leader == to)
                Organizations.Registry.Current.Record(s.Group, to, Organizations.ProceedingText.Term("Bearer") + " #" + from + " → #" + to);
        }
        if (Guards.TryGetValue(from, out var guard))
        {
            Guards.Remove(from);
            Guards[to] = guard;
        }
        foreach (var g in Guards.Values) if (g.Unit == from) g.Unit = to;
        if (Lines.TryGetValue(from, out var blood))
        {
            Lines.Remove(from);
            Lines[to] = blood;
        }
        foreach (var pair in Lines)
        {
            if (pair.Value.Remove(from)) pair.Value.Add(to);
            if (People.TryGetValue(pair.Key, out var founder) && founder.Witnesses.Remove(from))
                founder.Witnesses.Add(to);
        }
        if (LastWars.Count > 0)
            foreach (long kingdom in new List<long>(LastWars.Keys))
                if (LastWars[kingdom] == from) LastWars[kingdom] = to;
        return true;
    }
}
