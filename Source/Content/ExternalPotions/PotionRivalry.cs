using System.Collections.Generic;
using ai.behaviours;
using Cultiway.Const;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>同途径争夺与仪式狩猎共用追踪和接敌。个人仇恨不修改国家关系。</summary>
internal static partial class PotionRivalry
{
    /// <summary>每条途径至多三人，在轮询时登记，不扫描全地图。</summary>
    private static readonly HashSet<long> candidates = new();
    /// <summary>追踪对象和下次可出发的时间，不写入存档。</summary>
    private static readonly Dictionary<long, (long rival, double next)> orders = new();

    /// <summary>切换世界后按在场人物重新建立。</summary>
    internal static void Clear()
    {
        candidates.Clear();
        orders.Clear();
        opponents.Clear();
        wolves.Clear();
    }

    /// <summary>死亡或成神后不再参加序列一争夺。</summary>
    internal static void Forget(long id)
    {
        candidates.Remove(id);
        orders.Remove(id);
        if (opponents.TryGetValue(id, out long other)) EndDuel(id, other);
        wolves.Remove(id);
    }

    /// <summary>仪式进行中按真实目标复核。教会保护、可攻击性和跨海落点对两种追踪都有效。</summary>
    internal static bool Rival(Actor a, Actor other, Drinker p)
    {
        if (other == a || !PotionWorld.Present(other) || other.isBaby() ||
            PotionWorld.Book.Protected(a.id, other.id)) return false;
        if (p.Active)
        {
            if (!PotionRites.Matches(a, p, other)) return false;
        }
        else if (PotionWorld.Get(other) is not { Rank: 1, Active: false } t || t.Path != p.Path ||
                 opponents.TryGetValue(other.id, out long against) && against != a.id ||
                 opponents.TryGetValue(a.id, out long locked) && locked != other.id) return false;
        return (PotionFlight.CanReach(a, other.current_tile) ||
            p.Active && other.current_tile.Type.liquid && a.current_tile.distanceTo(other.current_tile) <= 12) &&
            a.canAttackTarget(other);
    }

    /// <summary>隔海的陆地目标即便已在十二格内，也要先飞到对岸，不能隔岸转入近战。</summary>
    private static bool NeedsCrossing(Actor actor, Actor target) =>
        !actor.current_tile.isSameIsland(target.current_tile) && PotionFlight.Eligible(actor) &&
        PotionFlight.CanLand(actor, target.current_tile);

    /// <summary>追到近处才产生个人敌意，唤醒原有战斗决策。</summary>
    private static void Engage(Actor a, Actor other, bool ritual)
    {
        if (!ritual)
        {
            BeginDuel(a, other);
            return;
        }
        Attack(a, other);
    }

    /// <summary>只在目标变化时唤醒战斗决策，不反复重置已安排的出招。</summary>
    private static void Attack(Actor a, Actor other)
    {
        if (!a.isInAggroList(other)) a.addAggro(other);
        if (a.attack_target == other || !CombatWorldService.CanEngageTarget(a, other)) return;
        a.setAttackTarget(other);
        CombatWorldService.WakeForNearbyThreat(a);
    }

    /// <summary>空闲时选最近的对手。追踪失败或目标离场可在下一轮重新选择。</summary>
    internal static bool Seek(Actor a, Drinker p)
    {
        if (p.Rank != 1 || p.Active) return false;
        candidates.Add(a.id);
        if (opponents.ContainsKey(a.id)) return true;
        if (!ControllableUnit.isControllingUnit(a) && a.has_attack_target && a.attack_target?.a is Actor old &&
            old.data != null && PotionWorld.Book.Protected(a.id, old.id)) a.clearAttackTarget();
        if (!PotionWorld.AvailableForWork(a) || a.isStarving() || a.is_ai_frozen || a.ai == null ||
            a.asset.skip_fight_logic || a.ai.job == ActorJobs.PotionSearch ||
            !VillageDuties.VillageDutyService.CanChangeAssignment(a)) return false;
        if (a.ai.job == ActorJobs.PotionRivalry) return true;
        if (orders.TryGetValue(a.id, out var order) && order.next > PotionWorld.Now) return false;
        Actor best = null;
        float distance = float.MaxValue;
        foreach (long id in candidates)
        {
            var other = World.world.units.get(id);
            if (!Rival(a, other, p)) continue;
            float d = a.current_tile.distanceTo(other.current_tile);
            if (d >= distance) continue;
            best = other;
            distance = d;
        }
        return Pursue(a, best);
    }

    /// <summary>仅对已核验的目标下达追踪，接近后再由战斗系统决定实际出手。</summary>
    internal static bool Pursue(Actor a, Actor best, bool ritual = false)
    {
        if (best == null) return false;
        if (a.current_tile.distanceTo(best.current_tile) <= 12 && !NeedsCrossing(a, best))
        {
            Engage(a, best, ritual);
            return a.has_attack_target;
        }
        orders[a.id] = (best.id, PotionWorld.Now + 20);
        a.cancelAllBeh();
        a.ai.setJob(ritual ? ActorJobs.PotionRitualHunt.id : ActorJobs.PotionRivalry.id);
        return true;
    }

    /// <summary>出发和抵达时都重查身份、距离与教会保护，旧命令不得攻击新教友。</summary>
    internal sealed class Step(bool arrived) : BehaviourActionActor
    {
        /// <inheritdoc/>
        public override BehResult execute(Actor a)
        {
            if (!GeneralSettings.EnableSkillSystems || !PotionWorld.Present(a) ||
                !orders.TryGetValue(a.id, out var order) || !PotionWorld.AvailableForWork(a) ||
                PotionWorld.Get(a) is not { Rank: 1 } p || p.FrenzyUntil > PotionWorld.Now ||
                p.Active != (a.ai.job == ActorJobs.PotionRitualHunt) ||
                p.Active && (a.isHungry() || !a.isInStablePlace() || a.getHealth() < a.getMaxHealth() * .5f))
                return BehResult.Stop;
            var target = World.world.units.get(order.rival);
            if (!Rival(a, target, p)) return BehResult.Stop;
            if (arrived)
            {
                if (a.current_tile.distanceTo(target.current_tile) <= 12 && !NeedsCrossing(a, target))
                    Engage(a, target, p.Active);
                return BehResult.Stop;
            }
            a.beh_tile_target = target.current_tile;
            return BehResult.Continue;
        }
    }
}
