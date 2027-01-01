using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>近身后记住争夺双方。只在主线程维护编号，读档后重新选敌。</summary>
internal static partial class PotionRivalry
{
    /// <summary>双向登记，每人同时只参加一场争夺。</summary>
    private static readonly Dictionary<long, long> opponents = new();
    /// <summary>只有抚兽召出的卫狼继承敌意，实际存续时间仍按召唤记录判断。</summary>
    private static readonly Dictionary<long, (long owner, long target)> wolves = new();

    /// <summary>争夺期间不领取其他魔药任务。</summary>
    internal static bool InDuel(long id) => opponents.ContainsKey(id);

    /// <summary>只有同途径、未进入仪式且不受同教会保护的序列一可以争夺。</summary>
    private static bool Eligible(long a, long b)
    {
        var book = PotionWorld.Book;
        return book.People.TryGetValue(a, out var first) && first is { Rank: 1, Active: false } &&
               book.People.TryGetValue(b, out var second) && second is { Rank: 1, Active: false } &&
               first.Path == second.Path && !book.Protected(a, b);
    }

    /// <summary>远距离追踪和仪式狩猎均不直接建立生死战。</summary>
    private static void BeginDuel(Actor a, Actor b)
    {
        if (!PotionWorld.Present(a) || !PotionWorld.Present(b) || a == b || !Eligible(a.id, b.id) || opponents.ContainsKey(a.id) || opponents.ContainsKey(b.id)) return;
        opponents[a.id] = b.id;
        opponents[b.id] = a.id;
        orders.Remove(a.id);
        orders.Remove(b.id);
        PotionSociety.Contest(a.id, b.id, "Contest");
        Follow(a, b);
        Follow(b, a);
    }

    /// <summary>只查已交手的双方。入教或改制时立即解除本教内部的争夺，不枚举所有信徒。</summary>
    internal static void Reconcile(PotionSociety group)
    {
        if (opponents.Count == 0) return;
        foreach (long id in new List<long>(opponents.Keys))
            if (opponents.TryGetValue(id, out long other) && id < other && group.Members.ContainsKey(id) &&
                PotionWorld.Book.Protected(id, other)) EndDuel(id, other);
    }

    /// <summary>读当前已接战的对方，恢复世界时由实际接战重新确定。</summary>
    internal static long Opponent(long id) => opponents.TryGetValue(id, out long other) ? other : 0;

    /// <summary>只撤销这一对的敌意，保留对其他敌人的仇恨。</summary>
    private static void Withdraw(long id, long target)
    {
        var actor = World.world.units.get(id);
        if (actor?.data == null || !actor.isAlive()) return;
        actor._aggression_targets.Remove(target);
        if (actor.attack_target?.a?.data?.id == target && !ControllableUnit.isControllingUnit(actor))
            actor.clearAttackTarget();
    }

    /// <summary>结束争夺时双方一起释放，避免残留单向追杀。</summary>
    private static void EndDuel(long a, long b)
    {
        PotionSociety.Contest(a, b, "StandDown");
        opponents.Remove(a);
        opponents.Remove(b);
        Withdraw(a, b);
        Withdraw(b, a);
    }

    /// <summary>每模拟秒只检查已接战的少数人。短暂失控不解除配对。</summary>
    internal static void MaintainDuels()
    {
        if (opponents.Count == 0) return;
        foreach (long id in new List<long>(opponents.Keys))
        {
            if (!opponents.TryGetValue(id, out long other) || id > other) continue;
            var a = World.world.units.get(id);
            var b = World.world.units.get(other);
            if (!Eligible(id, other) || !PotionWorld.Present(a) || !PotionWorld.Present(b))
            {
                EndDuel(id, other);
                continue;
            }
            Follow(a, b);
            Follow(b, a);
        }
    }

    /// <summary>玩家控制、撤离水面、硬控和失控优先于自动追击。</summary>
    private static bool Ready(Actor a) => PotionWorld.Present(a) && !a.under_forces && !a.is_ai_frozen &&
        !a.asset.skip_fight_logic && !a.hasStatus("sleeping") && !CombatControl.Incapacitated(a) &&
        !a.isInWaterAndCantAttack() && !ControllableUnit.isControllingUnit(a) &&
        !(PotionWorld.Get(a)?.FrenzyUntil > PotionWorld.Now);

    /// <summary>近处交给战斗系统，远处或隔海时先追踪。</summary>
    private static void Follow(Actor a, Actor other)
    {
        if (!Ready(a) || !PotionWorld.Present(other) || !PotionFlight.CanReach(a, other.current_tile) ||
            !a.canAttackTarget(other) || CombatWorldService.TargetDeferred(a, other)) return;
        if (a.current_tile.distanceTo(other.current_tile) > 50 || NeedsCrossing(a, other))
        {
            if (a.attack_target == other) a.clearAttackTarget();
            if (a.ai.job != ActorJobs.PotionRivalry && !a.isStarving() && PotionWorld.AvailableForWork(a) &&
                VillageDuties.VillageDutyService.CanChangeAssignment(a)) Pursue(a, other);
            return;
        }
        if (a.hasTask() && a.ai.job != ActorJobs.PotionRivalry && !a.isStarving() &&
            VillageDuties.VillageDutyService.CanChangeAssignment(a))
            a.cancelAllBeh();
        Attack(a, other);
    }

    /// <summary>仅有效争夺双方及其协战卫狼豁免原版打架停手。</summary>
    internal static bool MortalCombat(Actor attacker, Actor victim)
    {
        if (!GeneralSettings.EnableSkillSystems || opponents.Count == 0 || attacker?.data == null ||
            victim?.data == null) return false;
        long source = attacker.id;
        if (wolves.TryGetValue(source, out var wolf))
        {
            if (wolf.target != victim.id || !Serving(source, wolf.owner)) return false;
            source = wolf.owner;
        }
        return opponents.TryGetValue(source, out long rival) && rival == victim.id && Eligible(source, rival);
    }

    /// <summary>战斗选敌和日常工作共用同一目标。不可攻击时交还原有行为。</summary>
    internal static Actor PriorityTarget(Actor actor)
    {
        if ((opponents.Count == 0 && wolves.Count == 0) || !GeneralSettings.EnableSkillSystems ||
            actor?.data == null) return null;
        if (opponents.TryGetValue(actor.id, out long id))
        {
            if (!Eligible(actor.id, id)) return null;
        }
        else if (wolves.TryGetValue(actor.id, out var wolf) && wolf.target != 0 && Serving(actor.id, wolf.owner) &&
                 !PotionWorld.Book.Protected(wolf.owner, wolf.target)) id = wolf.target;
        else return null;
        var target = World.world.units.get(id);
        return Ready(actor) && PotionWorld.Present(target) && actor.current_tile.isSameIsland(target.current_tile) &&
               !CombatWorldService.TargetDeferred(actor, target) &&
               CombatWorldService.CanEngageTarget(actor, target) ? target : null;
    }

    /// <summary>校验召唤有效期和归属，换身后旧编号不继续享受护卫规则。</summary>
    private static bool Serving(long unit, long owner) => PotionWorld.Book.Guards.TryGetValue(owner, out var guard) &&
        guard.Unit == unit && guard.Until > PotionWorld.Now;

    /// <summary>卫狼不得借个人仇恨绕过主人的同教会保护。</summary>
    internal static bool ProtectedFromWolf(long wolf, long target) =>
        wolves.TryGetValue(wolf, out var duty) && Serving(wolf, duty.owner) &&
        PotionWorld.Book.Protected(duty.owner, target);

    /// <summary>主人正在争夺时跟随对手，否则协助当前攻击或拦截仍在攻击主人的敌人。</summary>
    internal static void Assist(Actor owner, Actor guard, Actor initial = null)
    {
        if (guard?.asset?.id != "wolf" || owner?.data == null || !Serving(guard.id, owner.id)) return;
        wolves.TryGetValue(guard.id, out var last);
        bool Enemy(Actor t) => t != owner && t != guard && PotionWorld.Present(t) &&
            !PotionWorld.Book.Protected(owner.id, t.id) &&
            (SkillTargetRelationResolver.HasHostileRelation(owner, t) ||
             t.attack_target == owner && SkillTargetRelationResolver.HasHostileRelation(t, owner));
        Actor target = initial ?? owner.attack_target?.a;
        if (opponents.TryGetValue(owner.id, out long rival)) target = World.world.units.get(rival);
        else if (!Enemy(target))
        {
            var threat = owner.attackedBy?.a;
            target = Enemy(threat) && threat.attack_target == owner ? threat :
                last.target != 0 ? World.world.units.get(last.target) : null;
        }
        if (!Enemy(target)) target = null;
        if (last.target != 0 && last.target != target?.id) Withdraw(guard.id, last.target);
        wolves[guard.id] = (owner.id, target?.id ?? 0);
        if (target != null && Ready(guard) && guard.current_tile.isSameIsland(target.current_tile) &&
            !CombatWorldService.TargetDeferred(guard, target))
            Attack(guard, target);
    }
}
