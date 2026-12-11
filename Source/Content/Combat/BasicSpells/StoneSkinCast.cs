using Cultiway.Core.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚边聚拢碎石，短时加固施术者本人的护甲。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="extend">是否沿用剩余护甲时间。</param>
/// <param name="sharedTargets">整阵共用的受术限制。</param>
/// <param name="transferTo">转施的友军。</param>
/// <param name="armorScale">这份护甲的强度倍率。</param>
/// <param name="appearance">构成岩铠的巨相尺寸与增长时间。</param>
internal static class StoneSkinCast
{

    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneSkin", "skills/guard_blessing",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
    };

    /// <summary>基础法术登记使用的编号和灵力消耗。</summary>
    internal const string AbilityId = "basic.stone_skin";
    internal const float Cost = 5f, TransferRange = 6f;

    /// <summary>给予的固定护甲点数和状态持续的世界秒数。</summary>
    internal const float ArmorBonus = 8f, Duration = 1.8f;

    /// <summary>聚砾、生效后的收势、未生效时碎砾回落的世界秒数。</summary>
    internal const float GatherTime = .18f;
    internal const float FinishTime = .22f, DropTime = .11f;

    /// <summary>巨铠起到足以扣合才加甲，碎岩收尽前保留独立画层。</summary>
    internal const float GrandGather = .62f, GrandFinish = 1.38f, GrandDrop = .46f;

    /// <summary>连脊先让三拍岩面扣齐，再落余砾，最后各自收尽。</summary>
    internal const float MantleFinish = 1.48f;

    /// <summary>受理时可以直接拒绝；结算时也检查，保留聚砾途中获得的同类状态。</summary>
    /// <param name="actor">准备施法的人物。</param>
    internal static bool CanStart(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.GuardBlessing);

    internal static StatusReceipt GiveArmor(Actor source, Actor target, float duration, float armor) =>
        CombatStatusEffects.ApplyStrongestStats(target, StatusEffects.GuardBlessing, duration,
            armor, source, new BaseStats { [S.armor] = armor });
}
