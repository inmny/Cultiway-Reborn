using System;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>灵性强度决定能否入门，施法花费的是另一项可恢复的灵性余额。</summary>
internal static class PotionAffinity
{
    /// <summary>入门强度下限。</summary>
    internal const int Threshold = 70;
    /// <summary>只分批查看现役居民，不按每人每帧扫描城仓。</summary>
    internal static int Cursor;
    /// <summary>出生时记录，亲本日后死亡不冲销血脉优势。</summary>
    internal const string Blood = "cw.potion.blood";

    /// <summary>稳定的先天差异，加上人物的才智和血脉。已入门者不因衰老丢失资格。</summary>
    internal static int Strength(Actor actor)
    {
        if (PotionWorld.Has(actor)) return PotionWorld.Get(actor).Capacity;
        // 亲本在孩子出生后服药或死亡，不改变孩子的先天资质。
        actor.data.get(Blood, out int bonus, 0);
        uint n = unchecked((uint)actor.id * 2654435761u);
        n = unchecked((n ^ (n >> 16)) * 2246822519u);
        return Math.Min(100, (int)(n % 75) + Math.Min(18, Math.Max(0, actor.intelligence)) + bonus);
    }

    /// <summary>双亲均已服药时加成更高。</summary>
    internal static int Bonus(long a, long b)
    {
        var people = PotionWorld.Book.People;
        return (people.ContainsKey(a) ? 20 : 0) + (a != b && people.ContainsKey(b) ? 20 : 0);
    }

    /// <summary>关注的血脉需要保留真正的出生编号。</summary>
    internal static bool FullBirth(Actor parent)
    {
        if (parent == null || !Cultiway.Const.GeneralSettings.EnableSkillSystems) return false;
        if (PotionWorld.Has(parent)) return true;
        return PotionWorld.Book.FamilyBonus(parent.id) > 0;
    }

    /// <summary>原版填好亲缘之后只调用一次。双亲都能传承时只选一位，绝不从世界补发。</summary>
    internal static void Birth(Actor child, Actor a, Actor b)
    {
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring ||
            child?.data == null || a?.data == null || child == a || child == b) return;
        long second = b?.id ?? -1;
        var book = PotionWorld.Book;
        if (book.Lines.Count != 0) book.RecordBirth(child.id, a.id, second, WorldCalendar.Year(PotionWorld.Now));
        if (!child.isSapient())
        {
            if ((PotionWorld.Get(a)?.Wild == true || PotionWorld.Get(b)?.Wild == true) &&
                PotionWildlife.Eligible(child) && book.PassWild(child.id, a.id, second, PotionWorld.TimeOf(child)))
            {
                PotionWorld.Track(child.id);
                child.setStatsDirty();
            }
            return;
        }
        if (!child.asset.civ) return;
        child.data.get(Blood, out int prior, -1);
        if (prior >= 0) return;
        int bonus = Bonus(a.id, second);
        if (bonus == 0) return;
        child.data.set(Blood, bonus);
        if (!Cultisyses.HasAnyCultisys(child.GetExtend()) &&
            Pass(child.id, a.id, second, PotionWorld.TimeOf(child))) child.setStatsDirty();
    }

    /// <summary>现场和城册用同一出生编号选定亲本与余份。只有原件转移成功才进入消化名单。</summary>
    /// <param name="child">新生者的永久编号。</param>
    /// <param name="a">第一位亲本。</param>
    /// <param name="b">第二位亲本，单亲时没有编号。</param>
    /// <param name="now">出生所在空间的时间。</param>
    internal static bool Pass(long child, long a, long b, double now)
    {
        var book = PotionWorld.Book;
        if (child <= 0 || child == a || child == b || book.People.ContainsKey(child)) return false;
        Drinker Parent(long id) => book.People.TryGetValue(id, out var p) &&
            !p.Wild && p.Rank <= 6 && p.Reserve.Count > 0 ? p : null;
        var first = Parent(a);
        var other = a == b ? null : Parent(b);
        if (first == null && other == null) return false;
        long seed = World.world.map_stats.life_dna;
        if (first == null || other != null && (FortuneSample.Mix(seed, child, 713) & 1) != 0) first = other;
        int chance = 20 + (6 - first.Rank) * 5;
        if (FortuneSample.Mix(seed, child, 719) % 100 >= chance) return false;
        int index = (int)(FortuneSample.Mix(seed, child, 727) % first.Reserve.Count);
        if (!book.Inherit(child, first, index, now)) return false;
        PotionWorld.Track(child);
        return true;
    }

    /// <summary>每秒分批询问居民，背包成品优先，其次是职业与性格相合的可用配方。</summary>
    internal static void Visit()
    {
        var actors = World.world.units.getSimpleList();
        int count = Math.Min(24, actors.Count);
        Actor reunite = null;
        for (int i = 0; i < count; i++)
        {
            if (Cursor >= actors.Count) Cursor = 0;
            Actor a = actors[Cursor++];
            if (!PotionWorld.Present(a) || !a.asset.civ || a.isBaby() || a.city?.isAlive() != true ||
                a.isStarving() || !PotionWorld.AvailableForWork(a)) continue;
            if (!a.hasLover() && Autonomy.PopulationRegister.SpouseOf(a.id) > 0 &&
                !a.isHungry() && a.canBreed() && BabyHelper.canMakeBabies(a) &&
                (reunite == null || PotionRites.HouseholdBonus(a) > PotionRites.HouseholdBonus(reunite))) reunite = a;
            if (PotionWorld.Has(a)) continue;
            if (PotionWorld.Book.Packs.ContainsKey(a.id)) PotionSearch.ReturnGoods(a);
            PotionCongregation.Visit(a);
            int spirit = Strength(a);
            if (spirit < Threshold || !Randy.randomChance(.04f + (spirit - Threshold) * .004f)) continue;
            Choose(a);
        }
        // 交接可能改变在场单位列表，退出遍历后再召回，每轮至多一人。
        if (reunite != null) Autonomy.PopulationRegister.Reunite(reunite);
        // 小世界每次会遍历完整名单，轮换起点，避免排在前面的家庭长期占着机会。
        if (count > 1 && count == actors.Count) Cursor = (Cursor + 1) % count;
    }

    /// <summary>只挑真正有成品或能付清辅料的途径。留存瓶不替主人选路。</summary>
    internal static bool Choose(Actor actor)
    {
        var book = PotionWorld.Book;
        if (book.Packs.TryGetValue(actor.id, out var bag) && bag.Exists(i => i.Pending || i.Keep)) return false;
        if (book.SocietyOf(actor.id) is { Church: true } s && s.Members[actor.id] > 0 &&
            book.Offer(actor.id) is { } offer && PotionWorld.Block(actor, (Pathway)(offer.Key / 10), 9) is "Empty")
            book.Redeem(actor.id, offer);
        long city = actor.city.id;
        int best = -1;
        Pathway choice = default;
        for (int i = 0; i < 6; i++)
        {
            var path = (Pathway)i;
            var bottle = book.Ready(actor.id, city, path, 9);
            if (bottle == null && !PotionWorld.CanBrew(actor, path, 9)) continue;
            int score = bottle == null ? 0 : bottle == book.Held(actor.id, path, 9, true) ? 100 : 50;
            score += Randy.randomInt(0, 14) + (path switch
            {
                Pathway.Life => Math.Min(10, actor.stewardship),
                Pathway.Beast => actor.hasTrait("greedy") ? 12 : 0,
                Pathway.Demon => actor.hasTrait("bloodlust") ? 12 : 0,
                Pathway.Calamity => Math.Min(10, actor.intelligence),
                Pathway.Chaos => actor.isWarrior() ? 12 : 0,
                _ => Math.Min(10, actor.diplomacy)
            });
            if (score <= best) continue;
            best = score;
            choice = path;
        }
        return best >= 0 && PotionWorld.Drink(actor, choice, 9, false);
    }
}
