using Cultiway.Content;
using Cultiway.Core.Skills.Shared;
using Cultiway.Core.Skills.Shared.Modifiers;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components.Skill;

public struct BurnModifier : IModifier
{
    public float Duration;
    public float DamageRatio;
    public SkillModifierAsset ModifierAsset => SkillModifiers.Burn;
    public string GetKey() => ModifierAsset.id.Localize();
    public string GetValue() => $"持续{Duration:F1}s，灼烧{DamageRatio:P0}法术伤害";
}
