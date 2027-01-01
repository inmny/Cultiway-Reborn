namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一片短程弯火，同一次施放对每名碰到的敌人提交一次火伤。</summary>
internal static partial class EmberSickleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.EmberSickle", "element_root/fire",
        Cost, Range, 0f);

    /// <summary>登记编号、灵力消耗、脚下量起的瞄准距离和基础火伤。</summary>
    internal const string AbilityId = "basic.ember_sickle";
    internal const float Cost = 4f, Range = 2.1f, BaseDamage = 17f;
}
