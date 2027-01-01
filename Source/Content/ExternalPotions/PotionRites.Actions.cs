using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Combat.Tactical;

namespace Cultiway.Content.ExternalPotions;

/// <summary>沿用魔药名册的主线程轮询。只安排真实行动，仪式进度仍由出生、击杀、灭国和日历结算。</summary>
internal static partial class PotionRites
{
    /// <summary>每条途径至多一位候选人。仅记录下次行动时间，不跨世界保留。</summary>
    private static readonly Dictionary<long, double> nextAttempt = new();

    /// <summary>重载或切换世界时重新选择目标。</summary>
    internal static void Clear()
    {
        nextAttempt.Clear();
        indexedLine = null;
        relatives = null;
    }

    /// <summary>死亡、换身或成神时取消旧身份的行动计时。</summary>
    internal static void Forget(long id)
    {
        nextAttempt.Remove(id);
        if (indexedLine?.Contains(id) != true) return;
        indexedLine = null;
        relatives = null;
    }

    /// <summary>生命唯一性同一时刻只支持一场仪式。城册按编号区间查血脉，不展开全城人口。</summary>
    private static HashSet<long> indexedLine;
    /// <summary>只在模拟线程按需更新，世界切换时清空。</summary>
    private static long[] relatives;
    /// <summary>当月新增的孩子还未成年，下月再合入候选名单即可。</summary>
    private static long indexedMonth;

    /// <summary>同一轮城册计算共享排序结果。血脉保留已故成员，仪式期间只增加编号。</summary>
    /// <param name="month">城册正在结算的月份。</param>
    internal static long[] FamilyIds(long month)
    {
        if (!GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring) return null;
        foreach (var pair in PotionWorld.Book.Lines)
        {
            if (PotionWorld.Book.FamilyBonus(pair.Key) == 0) continue;
            var line = pair.Value;
            if (line == indexedLine && (indexedMonth == month || relatives?.Length == line.Count)) return relatives;
            indexedLine = line;
            indexedMonth = month;
            relatives = new long[line.Count];
            line.CopyTo(relatives);
            System.Array.Sort(relatives);
            return relatives;
        }
        return null;
    }

    /// <summary>夫妻任意一人在生命仪式的血脉中，双方共享本次家庭加成。</summary>
    /// <param name="a">本人。</param>
    /// <param name="b">另一位亲本，允许为空。</param>
    internal static bool FamilyBlessing(Actor a, Actor b) => GeneralSettings.EnableSkillSystems &&
        PotionWorld.Book.Lines.Count != 0 && (a?.data != null && PotionWorld.Book.FamilyBonus(a.id) > 0 ||
        b?.data != null && PotionWorld.Book.FamilyBonus(b.id) > 0);

    /// <summary>配偶共享较高一方的名额，不叠加，也不会因配偶暂时入册而丢失。</summary>
    /// <param name="a">参与家庭决策的居民。</param>
    internal static int HouseholdBonus(Actor a)
    {
        var book = PotionWorld.Book;
        if (!GeneralSettings.EnableSkillSystems || book.Lines.Count == 0 || a?.data == null) return 0;
        long partner = a.lover?.id ?? Autonomy.PopulationRegister.SpouseOf(a.id);
        return System.Math.Max(book.FamilyBonus(a.id), partner > 0 ? book.FamilyBonus(partner) : 0);
    }

    /// <summary>只放大原版已允许的家庭决策。后裔不必服过魔药，也不需要每轮遍历整棵家谱。</summary>
    internal static void PreferFamily(string id)
    {
        var decision = AssetManager.decisions_library.get(id);
        if (decision == null) return;
        var previous = decision.weight_calculate_custom;
        decision.weight_calculate_custom = a =>
        {
            float weight = previous?.Invoke(a) ?? decision.weight;
            if (!GeneralSettings.EnableSkillSystems || PotionWorld.Book.Lines.Count == 0 ||
                a.isHungry() || a.hasReachedOffspringLimit() || !a.canProduceBabies()) return weight;
            return weight * (1 + HouseholdBonus(a));
        };
        decision.has_weight_custom = true;
    }

    /// <summary>只在空闲时安排仪式行动，保留玩家命令、进食、休养和已有追踪。</summary>
    internal static bool Act(Actor a, Drinker p)
    {
        if (!p.Active || p.Progress >= p.Goal || a.ai == null || a.is_ai_frozen || a.under_forces ||
            !PotionWorld.AvailableForWork(a) || !a.isInStablePlace() || a.isHungry() || a.isStarving() ||
            a.ai.task?.diet == true || a.ai.job == ActorJobs.SettleDistrict ||
            CombatWorldService.IsEngaged(a) || !VillageDuties.VillageDutyService.CanChangeAssignment(a)) return false;
        if (a.ai.job == ActorJobs.PotionRitualHunt) return true;
        if (nextAttempt.TryGetValue(a.id, out double next) && next > PotionWorld.Now) return false;
        nextAttempt[a.id] = PotionWorld.Now + 12;
        if (p.Path == Pathway.Miracle) return Shelter(a);
        if (a.getHealth() < a.getMaxHealth() * .5f) return false;
        if (p.Path == Pathway.Life) return Family(a);
        if (a.asset.skip_fight_logic) return false;

        Actor best = null;
        float distance = float.MaxValue;
        void Consider(Actor target)
        {
            if (!PotionRivalry.Rival(a, target, p)) return;
            float d = a.current_tile.distanceTo(target.current_tile);
            if (d >= distance) return;
            best = target;
            distance = d;
        }
        switch (p.Path)
        {
            case Pathway.Beast:
                var crabs = World.world.kingdoms_wild.get("crabzilla");
                if (crabs != null)
                    foreach (var crab in crabs.units) Consider(crab);
                break;
            case Pathway.Calamity:
                var enemy = WarTarget(a);
                if (enemy != null)
                    foreach (var unit in enemy.getUnits()) Consider(unit);
                break;
            case Pathway.Demon:
            case Pathway.Chaos:
                foreach (var pair in PotionWorld.Book.People)
                    if (pair.Value.Rank == 1 && (p.Path == Pathway.Demon || pair.Value.Active))
                        Consider(World.world.units.get(pair.Key));
                break;
        }
        return PotionRivalry.Pursue(a, best, ritual: true);
    }

    /// <summary>出发和到场都要核对目标。仪式中断、目标晋升、停战后不再为旧目的出手。</summary>
    internal static bool Matches(Actor a, Drinker p, Actor other) => p.Progress < p.Goal && p.Path switch
    {
        Pathway.Beast => other.asset.id == "crabzilla",
        Pathway.Demon => PotionWorld.Get(other)?.Rank == 1 && !p.Witnesses.Contains(other.id),
        Pathway.Chaos => PotionWorld.Get(other)?.Active == true,
        Pathway.Calamity => other.asset.civ && other.kingdom?.isCiv() == true &&
            a.kingdom != null && a.kingdom != other.kingdom && a.kingdom.isInWarWith(other.kingdom),
        _ => false
    };

    /// <summary>候选人优先发起原版择偶或相会，年龄、配偶、生育间隔、人口和住房仍由原版复查。</summary>
    private static bool Family(Actor a)
    {
        if (!WorldLawLibrary.world_law_civ_babies.isEnabled() || !a.isSapient() || !a.hasSubspecies() ||
            !a.subspecies.needs_mate || !a.canBreed() || !BabyHelper.canMakeBabies(a) ||
            a.isInDangerZone() || a.city?.isInDanger() == true) return false;
        string current = a.ai.task?.id;
        if (current == "find_lover" || current?.StartsWith("sexual_reproduction_") == true) return true;
        // 对方仍在城册时不能另找配偶。先把原配偶调回，下一轮再进入原版相会。
        if (!a.hasLover() && Autonomy.PopulationRegister.SpouseOf(a.id) > 0)
        {
            Autonomy.PopulationRegister.Reunite(a);
            return false;
        }
        bool paired = a.hasLover();
        if (paired && (BabyHelper.isMetaLimitsReached(a) || !a.lover.canBreed() ||
            !BabyHelper.canMakeBabies(a.lover) || !PotionWorld.Present(a.lover) ||
            !PotionWorld.AvailableForWork(a.lover) || a.lover.isHungry())) return false;
        if (paired && a.city != a.lover.city)
        {
            // 分城时先由原版检查迁居资格，不把异地相会当作一次生育。
            if (a.city == null || a.lover.city == null || a.kingdom != a.lover.kingdom) return false;
            var moving = a.isSexMale() ? a.lover : a;
            if (moving.ai == null || moving.is_ai_frozen || moving.under_forces || moving.isInDangerZone() ||
                moving.city.isInDanger() || moving.isWarrior() || CombatWorldService.IsEngaged(moving) ||
                !VillageDuties.VillageDutyService.CanChangeAssignment(moving)) return false;
            return StartFamilyTask(moving, "check_lover_city");
        }
        return StartFamilyTask(a, paired ? "sexual_reproduction_try" : "find_lover");
    }

    /// <summary>家庭行动必须通过原版物种决策、冷却和启动条件。</summary>
    /// <param name="a">实际执行任务的居民。</param>
    /// <param name="id">原版家庭决策编号。</param>
    private static bool StartFamilyTask(Actor a, string id)
    {
        var decision = AssetManager.decisions_library.get(id);
        if (decision == null || !a.isDecisionEnabled(decision.decision_index) ||
            a.isDecisionOnCooldown(decision.decision_index, decision.cooldown) ||
            !decision.isPossible(a) || decision.action_check_launch?.Invoke(a) == false) return false;
        a.setDecisionCooldown(decision);
        a.setTask(string.IsNullOrEmpty(decision.task_id) ? decision.id : decision.task_id, pClean: true, pCleanJob: true);
        return true;
    }

    /// <summary>优先追击交战中人口最少的文明。和平时经本国国王发起原版战争议案，不绕过外交规则。</summary>
    private static Kingdom WarTarget(Actor a)
    {
        var country = a.kingdom;
        if (country == null || !country.isCiv() || !country.isAlive()) return null;
        Kingdom best = null;
        if (country.hasEnemies())
        {
            using var enemies = country.getEnemiesKingdoms();
            foreach (var enemy in enemies)
                if (enemy != null && enemy.isAlive() && enemy.isCiv() && enemy.countUnits() > 0 &&
                    (best == null || enemy.countUnits() < best.countUnits())) best = enemy;
            return best;
        }
        var king = country.king;
        var war = AssetManager.plots_library.get("new_war");
        if (king != null && king.isAlive() && !ControllableUnit.isControllingUnit(king) &&
            !king.hasPlot() && war != null && war.checkIsPossible(king))
            World.world.plots.tryStartPlot(king, war, false);
        return null;
    }

    /// <summary>奇迹候选人回到安全家园，家乡遇袭就前往最近可达的安全友城。抵达前若城池易主则取消。</summary>
    private static bool Shelter(Actor a)
    {
        City refuge = a.city;
        if (refuge == null || a.kingdom == null) return false;
        bool Safe(City city) => city.isAlive() && city.kingdom == a.kingdom && !city.isInDanger() &&
            city.getTile() is { } tile && PotionSearch.Safe(tile) && !tile.Type.damage_units &&
            PotionFlight.CanReach(a, tile);
        if (!Safe(refuge))
        {
            refuge = null;
            float distance = float.MaxValue;
            foreach (var city in World.world.cities.list)
            {
                if (!Safe(city)) continue;
                float d = a.current_tile.distanceTo(city.getTile());
                if (d >= distance) continue;
                refuge = city;
                distance = d;
            }
        }
        if (refuge == null || a.current_tile.distanceTo(refuge.getTile()) <= 6) return false;
        return MainWorldActorTasks.Instance.Travel(a, refuge.getTile(), ActorTaskPlan.Evacuate, _ => { },
            valid: () => GeneralSettings.EnableSkillSystems && a.current_tile != null &&
                PotionWorld.Get(a) is { Active: true, Path: Pathway.Miracle } && Safe(refuge));
    }
}
