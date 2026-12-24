using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Friflo.Engine.ECS;

namespace Cultiway.Core.EventSystem.Events;

/// <summary>
/// 一次技能施法序列完成后的结算事件。
/// </summary>
public readonly struct SkillCastCompletedEvent
{
    public ActorExtend Caster { get; }
    public Entity SkillContainer { get; }
    public int EmittedCount { get; }
    public SkillCastFundingSource FundingSource { get; }
    public SkillCastRuntimeData RuntimeData { get; }

    /// <summary>本人实际出资的独立使用。练习、内部接续和反应仍可被记录，但不再次产生付费收益。</summary>
    public bool PersonalUse { get; }

    public SkillCastCompletedEvent(ActorExtend caster, Entity skillContainer, int emittedCount,
        SkillCastFundingSource fundingSource, SkillCastRuntimeData runtimeData = default, bool spent = false)
    {
        Caster = caster;
        SkillContainer = skillContainer;
        EmittedCount = emittedCount;
        FundingSource = fundingSource;
        RuntimeData = runtimeData;
        PersonalUse = spent && emittedCount > 0 && fundingSource == SkillCastFundingSource.CasterResources &&
                      runtimeData.DamageOrigin != Combat.DamageOrigin.Reaction &&
                      runtimeData.Origin is not (Skills.ActiveAbilities.ActiveAbilityUseOrigin.Practice or
                          Skills.ActiveAbilities.ActiveAbilityUseOrigin.Reaction);
    }
}
