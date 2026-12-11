using Cultiway.Core.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂聚势，给本人或阵位选中的友军加上普通攻击伤害倍率。</summary>
/// <param name="order">正式受理后的施放请求。</param>
/// <param name="appearance">电弧的大小与增长时长。</param>
/// <param name="transferTo">由正式阵位选中的受术者。</param>
internal static class ThunderMightCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderMight", "artifact_atoms/thunder_pattern",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AiWeight = static (_, _) => 5,
        Role = BasicSpellRole.Support,
    };

    /// <summary>基础法术登记使用的编号和灵力消耗。</summary>
    internal const string AbilityId = "basic.thunder_might";
    internal const float Cost = 5f;

    /// <summary>转施的最大距离，以地图格为单位。</summary>
    internal const float TransferRange = 11f;

    /// <summary>普通攻击伤害倍率加成与状态持续的世界秒数。</summary>
    internal const float DamageBonus = .15f, Duration = 1.8f;

    /// <summary>聚势、成功收势、空收的世界秒数。</summary>
    internal const float GatherTime = .16f, ReleaseTime = .17f, EmptyTime = .09f;

    /// <summary>聚势期间稳站和前移的位移界限，以地图格为单位。</summary>
    internal const float BraceDistance = .06f, AdvanceDistance = .35f;

    /// <summary>本人已有战意祝福时，保留其强度和剩余时间。</summary>
    /// <param name="actor">准备施法的人物。</param>
    internal static bool CanStart(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.BattleBlessing);

    internal static StatusReceipt GiveMight(Actor source, Actor receiver, float bonus) =>
        CombatStatusEffects.ApplyStrongestStats(receiver, StatusEffects.BattleBlessing, Duration, bonus,
            source, new BaseStats { [S.multiplier_damage] = bonus });

    /// <summary>确认当下是人物自己踩在干地上。</summary>
    internal static bool HasFooting(Actor receiver) =>
        !receiver.isInAir() && !receiver.isFlying() && !receiver.under_forces &&
        receiver.position_height <= .0001f && receiver.current_tile?.Type.ground == true &&
        !receiver.isAffectedByLiquid();
}
