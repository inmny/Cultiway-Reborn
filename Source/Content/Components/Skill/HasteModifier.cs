using Cultiway.Content;
using Cultiway.Core.Skills.Shared;
using Cultiway.Core.Skills.Shared.Modifiers;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components.Skill;

public struct HasteModifier : IModifier
{
    public float SpeedMultiplier;
    public SkillModifierAsset ModifierAsset => SkillModifiers.Haste;
    public string GetKey() => ModifierAsset.id.Localize();
    public string GetValue() => $"速度+{SpeedMultiplier:P0}";
}
