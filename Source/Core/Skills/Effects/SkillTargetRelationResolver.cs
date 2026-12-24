using Cultiway.Core.Skills.Usage;

namespace Cultiway.Core.Skills.Effects;

/// <summary>统一技能效果、玩家选取和战术 AI 使用的敌我关系判定。</summary>
public static class SkillTargetRelationResolver
{
    /// <summary>同场关系由已发布的只读队伍快照提供。正数友方、负数对手、零沿用原有规则。</summary>
    internal static System.Func<long,long,int> FieldRelation;
    /// <summary>判断目标是否属于施法者本人，或不存在战斗敌意的同国、同联盟单位。</summary>
    public static bool IsFriendly(BaseSimObject source, BaseSimObject target, Kingdom attackKingdom = null)
    {
        if (source == null || target == null || source.isRekt() || target.isRekt()) return false;
        if (source == target) return true;
        if (!target.isActor()) return false;
        if (HasHostileRelation(source, target, attackKingdom)) return false;
        if (source.isActor() && FieldRelation?.Invoke(source.a.id,target.a.id)>0) return true;
        Kingdom sourceKingdom = attackKingdom ?? source.kingdom;
        if (sourceKingdom == null || target.kingdom == null) return false;
        if (sourceKingdom == target.kingdom) return true;
        var sourceAlliance = sourceKingdom.getAlliance();
        return sourceAlliance != null && sourceAlliance == target.kingdom.getAlliance();
    }

    /// <summary>判断目标是否可以作为群组共享的敌人；个人仇恨不会传播，发狂目标会传播。</summary>
    public static bool IsSharedHostile(
        BaseSimObject source,
        BaseSimObject target,
        Kingdom attackKingdom = null)
    {
        if (source == null || target == null || source.isRekt() || target.isRekt() || source == target)
            return false;
        Kingdom sourceKingdom = attackKingdom ?? source.kingdom;
        return sourceKingdom?.isEnemy(target.kingdom) == true ||
               target.isActor() && target.a.hasStatusTantrum();
    }

    /// <summary>判断目标是否与来源存在公开敌对、发狂敌对或来源自身的个人仇恨。</summary>
    public static bool HasHostileRelation(
        BaseSimObject source,
        BaseSimObject target,
        Kingdom attackKingdom = null)
    {
        if (source == null || target == null || source.isRekt() || target.isRekt() || source == target)
            return false;
        if (source.isActor() && target.isActor())
        {
            int pact=FieldRelation?.Invoke(source.a.id,target.a.id) ?? 0;
            if(pact!=0)return pact<0;
        }
        if (IsSharedHostile(source, target, attackKingdom)) return true;
        return source.isActor() &&
               target.isActor() &&
               source.a.isInAggroList(target.a);
    }

    /// <summary>判断目标是否与来源敌对且当前允许受到来源攻击。</summary>
    /// <param name="source">技能当前来源。</param><param name="target">候选目标。</param>
    /// <param name="attackKingdom">可选的实际攻击阵营。</param>
    public static bool IsHostile(BaseSimObject source, BaseSimObject target, Kingdom attackKingdom = null)
    {
        if (!HasHostileRelation(source, target, attackKingdom)) return false;
        if (!source.isAlive() || !target.isAlive()) return false;
        if (source.isActor() && source.a.asset.skip_fight_logic) return false;
        if (!target.isActor()) return !source.isActor() || source.a.canAttackTarget(target);
        Actor receiver = target.a;
        // 这里只判断是否允许受技能作用；武器种类、水面与飞行不代替技能自己的实际可达范围。
        return receiver.asset.can_be_killed_by_stuff && !receiver.isInsideSomething() &&
               receiver.ai.action?.special_prevent_can_be_attacked != true && !receiver.isInMagnet();
    }

    /// <summary>判断对象是否满足指定结构化效果的目标关系。</summary>
    public static bool Matches(
        SkillEffectTargetRelation relation,
        BaseSimObject source,
        BaseSimObject target,
        Kingdom attackKingdom = null)
    {
        return relation switch
        {
            SkillEffectTargetRelation.Hostile => IsHostile(source, target, attackKingdom),
            SkillEffectTargetRelation.Friendly => IsFriendly(source, target, attackKingdom),
            SkillEffectTargetRelation.Self => source == target,
            _ => false,
        };
    }

    /// <summary>判断对象是否满足主动能力公开的敌对、友方、自身或世界地块关系。</summary>
    public static bool Matches(
        SkillUseTargetRelation relation,
        BaseSimObject source,
        BaseSimObject target,
        Kingdom attackKingdom = null)
    {
        return relation switch
        {
            SkillUseTargetRelation.Hostile => IsHostile(source, target, attackKingdom),
            SkillUseTargetRelation.Friendly => IsFriendly(source, target, attackKingdom),
            SkillUseTargetRelation.Self => source == target,
            _ => false,
        };
    }
}
