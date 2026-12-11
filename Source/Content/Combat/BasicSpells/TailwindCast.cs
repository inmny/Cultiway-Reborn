using Cultiway.Core.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂聚风为自己加速，转施阵位可以把疾行递给身边友军。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="appearance">施放画面的大小与生长时长。</param>
/// <param name="transferTo">由友军转施阵位选中的受术者。</param>
internal static class TailwindCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Tailwind", "skills/haste_blessing",
        4f, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = caster => !(CombatStatusEffects.GetStatusRemaining(caster, StatusEffects.HasteBlessing) > 0f),
        AiWeight = static (_, _) => 5,
        Role = BasicSpellRole.Support,
    };

    /// <summary>由基础法术入口登记的编号。</summary>
    internal const string AbilityId = "basic.tailwind";

    /// <summary>本术转施友军的最大地块距离。</summary>
    internal const float TransferReach = 8f;

    /// <summary>聚风、成功收势和空收的时长，单位为世界秒。</summary>
    internal const float GatherTime = .10f, ReleaseTime = .24f, EmptyTime = .09f;

    /// <summary>疾行的世界秒数及单项移动速度倍率加成。</summary>
    internal const float HasteTime = 2f, MoveBonus = .20f;

    /// <summary>停步后旧风尾最多留下的世界秒数。</summary>
    internal const float StepMemory = .12f;

    /// <summary>疾行生效后实际走出这段距离，才允许从新的脚点接出下一招。</summary>
    internal const float FollowupStep = .25f;

    /// <summary>接续在脚风收完后仍可等一小段时间，让实际步伐赶上。</summary>
    internal const float FollowupWindow = .85f;

    internal static void ReadStep(Actor actor, float time, ref Vector2 previousFoot, ref Vector2 stepDirection,
        ref float stepAt, ref float stepDistance)
    {
        Vector2 foot = actor.current_position;
        Vector2 step = foot - previousFoot;
        previousFoot = foot;
        if (step.sqrMagnitude < .000001f || actor.under_forces) return;

        Vector2 direction = step.normalized;
        if (time - stepAt >= StepMemory || Vector2.Dot(stepDirection, direction) < .5f)
            stepDistance = 0f;
        stepDistance = Mathf.Min(1.6f, stepDistance + step.magnitude);
        stepDirection = direction;
        stepAt = time;
    }

    internal static StatusReceipt GiveHaste(Actor caster, Actor recipient, float bonus)
    {
        var status = CombatStatusEffects.ApplyContactStatusValues(recipient, StatusEffects.HasteBlessing, HasteTime,
            caster, caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Refresh,
            new BaseStats { [S.multiplier_speed] = bonus });
        if (status.Changed) status.Instance.GetComponent<StatusPotency>().Value = bonus;
        return status;
    }
}
