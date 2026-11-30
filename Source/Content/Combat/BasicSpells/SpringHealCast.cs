using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收息后为自己或已锁定的伤员恢复一次生命，根据实收结果展开或收拢春息。</summary>
/// <param name="order">正式受理时确认的作用倍率与任务边界。</param>
/// <param name="payOnEffect">是否由配方的一拍在实际恢复时付款。</param>
/// <param name="paymentPower">这一拍费用使用的作用量倍率。</param>
/// <param name="appearance">春叶的外观倍率与生长时间。</param>
internal static partial class SpringHealCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpringHeal", "skills/healing_light",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        Ready = caster =>
        {
            var life = ReadLife(caster);
            return !(life.Current >= life.Maximum);
        },
        AiWeight = static (caster, _) =>
        {
            var life = ReadLife(caster);
            return life.Current < life.Maximum * .75f ? 14 : 0;
        },
        Role = BasicSpellRole.Support,
    };

    /// <summary>供上游登记和任务边界使用的编号。</summary>
    internal const string AbilityId = "basic.spring_heal";

    /// <summary>单次施放的基础灵力消耗。</summary>
    private const float Cost = 5f;

    /// <summary>收息时长，以及结算后升亮与收尾各自占用的时间，单位为世界秒。</summary>
    internal const float GatherTime = .28f, RiseTime = .26f, FinishAfter = .62f, EmptyAfter = .22f;

    /// <summary>倍率为一时，请求恢复生命或命魂完整度上限的比例。</summary>
    private const float HealRatio = .12f;

    /// <summary>读取恢复入口对应的当前值与上限，供受理和结算使用。</summary>
    /// <param name="actor">实际受术人物。</param>
    internal static (float Current, float Maximum) ReadLife(Actor actor) =>
        actor.GetExtend().TryGetComponent(out YuanshenSoulCarrierState soul)
            ? (soul.current_integrity, soul.maximum_integrity)
            : (actor.getHealth(), actor.getMaxHealth());

    /// <summary>求这一次最多能补回多少生命或命魂完整度。</summary>
    /// <param name="life">恢复前的当前值和上限。</param>
    /// <param name="scale">受理时确认的作用倍率。</param>
    internal static float RequestRecovery((float Current, float Maximum) life, float scale) =>
        Mathf.Clamp(life.Maximum * HealRatio * scale, 0f, Mathf.Max(0f, life.Maximum - life.Current));
}
