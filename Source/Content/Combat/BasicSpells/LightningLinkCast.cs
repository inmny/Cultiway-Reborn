using Cultiway.Core.Skills.ActiveAbilities;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁定一名敌人，首击确实扣血后才尝试向附近另一名敌人放电。</summary>
internal static class LightningLinkCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LightningLink", "artifact_atoms/thunder_pattern",
        6f, Range, 0f, ActiveAbilityTargetMode.Object);

    /// <summary>供正式能力登记与实战记录共用的编号。</summary>
    internal const string AbilityId = "basic.lightning_link";

    /// <summary>从施术者到首名敌人的最大距离，单位为地块。</summary>
    internal const float Range = 8f;

    /// <summary>从首击触点到第二名敌人的最大距离，单位为地块。</summary>
    internal const float JumpRange = 4f;

    /// <summary>蓄势时长、首击结算到跳闪的间隔，以及施术者出手后的回正时间，单位为世界秒。</summary>
    internal const float ChargeTime = .20f;
    internal const float JumpDelay = .07f, RecoveryTime = .16f;

    /// <summary>首击基础雷伤和第二段保留的伤害比例。</summary>
    internal const float BaseDamage = 18f, JumpScale = .65f;
}
