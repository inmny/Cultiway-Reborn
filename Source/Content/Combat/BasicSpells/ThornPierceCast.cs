namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从出手的脚边沿地面推出一根木枝，只让向前伸出的枝尖触敌。</summary>
internal static class ThornPierceCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThornPierce", "element_root/wood",
        Cost, Range, 0f);

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.thorn_pierce";

    /// <summary>灵力费用、从脚点量起的距离和每人减伤前的木伤。</summary>
    internal const float Cost = 5f, Range = 3.4f, BaseDamage = 18f;

    /// <summary>枝根离脚的距离、枝身半宽和枝芯高于出手脚底的高度。</summary>
    internal const float RootAt = .12f, HalfWidth = .25f, Lift = .18f;

    /// <summary>裂皮起势、枝尖伸出、定住和断后散尽的世界秒数。</summary>
    internal const float Windup = .075f, Grow = .14f, Hold = .075f, Scatter = .24f;

    /// <summary>枝尖实芯半宽和最多可触及的人数。</summary>
    internal const float PointHalfWidth = .075f;
    internal const int MaxHits = 2;
}
