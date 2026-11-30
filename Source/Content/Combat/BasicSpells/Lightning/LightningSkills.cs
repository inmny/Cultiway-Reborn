namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>普通落雷的生效范围、蓄势时间和伤害。</summary>
internal sealed class LightningSpec
{
    internal readonly string Id = "v4.lightning", Label = "Cultiway.Lightning.basic";
    internal readonly float Radius = 2f, Windup = .45f, Damage = 31f, Cost = 6f, Range = 22f, Height = 14f;
}

internal static class LightningSkills
{
    internal static readonly LightningSpec Basic = new();
}
