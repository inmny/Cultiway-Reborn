using Cultiway.Content.Organizations;

namespace Cultiway.Content.ExternalPotions;

/// <summary>复用居民轮询安排入会与交易，不给信徒改职业、国家或原版宗教。</summary>
internal static class PotionCongregation
{
    /// <summary>同城或同组织的两名清醒非凡者可以交换私人权柄。</summary>
    internal static bool CanMeet(Actor a, Actor b)
    {
        bool Ready(Actor who) => PotionWorld.Present(who) && who.isSapient() && !who.isBaby() &&
            !who.hasStatus("sleeping") && !who.hasStatus("stunned") &&
            PotionWorld.Get(who) is { Wild: false } p && p.FrenzyUntil <= PotionWorld.Now;
        return a != b && Ready(a) && Ready(b) && (a.city != null && a.city == b.city ||
            PotionWorld.Book.SocietyOf(a.id)?.Members.ContainsKey(b.id) == true);
    }

    /// <summary>复核双方原件和身份后成交，称号只在首次跨越门槛时播报。</summary>
    internal static bool Exchange(Actor a, Actor b, PotionItem give, PotionItem receive)
    {
        if (!CanMeet(a, b)) return false;
        var first = PotionTitle.Read(a.id, PotionWorld.Get(a));
        var second = PotionTitle.Read(b.id, PotionWorld.Get(b));
        if (!PotionWorld.Book.ExchangeAuthority(a.id, b.id, give, receive)) return false;
        PotionTitle.Announce(a, first);
        PotionTitle.Announce(b, second);
        return true;
    }

    /// <summary>自主交换只以双方都需要的唯一性互换。用普通主材交换由玩家确认。</summary>
    private static void SwapSpare(Actor a, Drinker p)
    {
        var book = PotionWorld.Book;
        if (!book.Packs.TryGetValue(a.id, out var items)) return;
        foreach (var item in items)
        {
            if (item.Key % 10 != 0 || p.Retains(item.Key)) continue;
            foreach (long id in book.Packs.Keys)
            {
                var offer = book.AuthorityOffer(a.id, id);
                if (offer.receive == null || offer.receive.Key % 10 != 0) continue;
                var b = World.world.units.get(id);
                if (PotionWorld.Present(b) && PotionWorld.AvailableForWork(b) &&
                    Exchange(a, b, offer.give, offer.receive)) return;
            }
            break;
        }
    }

    /// <summary>创建时记下创立者和本城，后续按现任主持人招募。</summary>
    internal static bool Found(Actor actor) =>
        PotionWorld.Present(actor) && PotionWorld.Book.Found(actor.id, actor.getName(), actor.city?.id ?? 0, PotionWorld.Now);

    /// <summary>同国教会优先接纳居民。没有教会时，非凡者可加入同国密会。</summary>
    internal static PotionSociety Nearby(Actor actor, Drinker p)
    {
        if (actor.kingdom == null) return null;
        PotionSociety best = null;
        int priority = 0;
        var book = PotionWorld.Book;
        foreach (var s in book.Societies.Values)
        {
            if (!s.Church && (p == null || s.Members.Count >= 32)) continue;
            var leader = Registry.Person(s.Leader);
            var home = Registry.Town(s.HomeCity);
            if ((leader?.kingdom ?? home?.kingdom) != actor.kingdom ||
                leader != null && Registry.Where(leader) != Registry.Where(actor)) continue;
            int score = (s.Church ? 4 : 0) + (p != null && book.People[s.Leader].Path == p.Path ? 2 : 0)
                + (home != null && home == actor.city ? 1 : 0) + 1;
            if (score <= priority) continue;
            best = s;
            priority = score;
        }
        return best;
    }

    /// <summary>沿用普通居民的分批检查，只在已有教会时招募。</summary>
    internal static void Visit(Actor actor)
    {
        var book = PotionWorld.Book;
        if (book.Societies.Count == 0 || book.SocietyOf(actor.id) != null || !Randy.randomChance(.12f)) return;
        var s = Nearby(actor, null);
        if (s != null) book.Join(actor.id, s);
    }

    /// <summary>先落实真神的教会。其余人优先入教，独立天使可创立密会。</summary>
    internal static void Tick(Actor actor, Drinker p)
    {
        SwapSpare(actor, p);
        var book = PotionWorld.Book;
        long id = actor.id;
        var s = book.SocietyOf(id);
        if (p.Divine && (s?.Leader != id || !s.Church))
        {
            Found(actor);
            return;
        }
        if (s == null)
        {
            if (p.Rank > 2 && (book.Societies.Count == 0 || !Randy.randomChance(.15f))) return;
            var local = Nearby(actor, p);
            if (local?.Church == true) book.Join(id, local);
            else if (p.Rank <= 2) Found(actor);
            else if (local != null) book.Join(id, local);
            s = book.SocietyOf(id);
        }
        if (s == null || p.Rank < 2 || p.Digestion < 100) return;
        if (s.Church && s.Members[id] < PotionSociety.MaterialPrice(p.Rank - 1)) return;
        if (!s.Church) book.Barter(id);
        else if (book.Offer(id) is { } item) book.Redeem(id, item);
    }
}
