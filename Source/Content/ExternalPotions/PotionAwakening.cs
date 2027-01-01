namespace Cultiway.Content.ExternalPotions;

internal sealed partial class PotionLedger
{
    /// <summary>只有新落地或旧版缺少日期的原件开始计时，移动和读档保留原日期。</summary>
    /// <param name="tile">落点编号。</param>
    /// <param name="day">当前连续游戏日。</param>
    internal void DateGround(int tile, double day)
    {
        if (!Ground.TryGetValue(tile, out var pile)) return;
        foreach (var item in pile)
            if (item.GroundDay < 0) item.GroundDay = item.DriftDay = day;
    }

    /// <summary>到期的同途径原件移交给新生物。唯一性独立绑定，成药拆瓶后沿用原编号。</summary>
    /// <param name="id">新生物编号。</param>
    /// <param name="tile">原落点。</param>
    /// <param name="path">本次活化的途径。</param>
    /// <param name="day">当前游戏日。</param>
    /// <param name="now">世界秒。</param>
    internal bool Awaken(long id, int tile, Pathway path, double day, double now)
    {
        if (id <= 0 || People.ContainsKey(id) || Packs.ContainsKey(id) ||
            !Ground.TryGetValue(tile, out var pile)) return false;
        int keep = 0;
        for (int i = 0; i < pile.Count; i++)
        {
            var item = pile[i];
            if (item.Key / 10 != (int)path || !item.Mature(day))
            {
                pile[keep++] = item;
                continue;
            }
            if (item.Key % 10 != 0)
            {
                Absorb(id, item, now);
                continue;
            }
            if (!People.TryGetValue(id, out var p))
                People.Add(id, p = new Drinker { Path = path, First = 0, Swallowed = new(),
                    Updated = now, Digestion = 100, CheckAt = now + 30 });
            item.GroundDay = item.DriftDay = -1;
            Bag(Packs, id).Add(item);
            p.AuthorityDay = (int)day;
            p.AuthorityProgress = 100;
        }
        if (keep == pile.Count) return false;
        pile.RemoveRange(keep, pile.Count - keep);
        if (keep == 0) Ground.Remove(tile);
        return true;
    }

    /// <summary>向同途径生物移动，原件保留各自的活化时间。</summary>
    /// <param name="from">原地块。</param>
    /// <param name="to">相邻目标地块。</param>
    /// <param name="path">发生聚合的途径。</param>
    /// <param name="day">当前游戏日。</param>
    internal bool Drift(int from, int to, Pathway path, double day)
    {
        if (from == to || !Ground.TryGetValue(from, out var pile)) return false;
        int keep = 0;
        for (int i = 0; i < pile.Count; i++)
        {
            var item = pile[i];
            if (item.Key / 10 != (int)path || !item.CanDrift(day)) pile[keep++] = item;
            else
            {
                item.DriftDay = day;
                Bag(Ground, to).Add(item);
            }
        }
        if (keep == pile.Count) return false;
        pile.RemoveRange(keep, pile.Count - keep);
        if (keep == 0) Ground.Remove(from);
        return true;
    }
}
