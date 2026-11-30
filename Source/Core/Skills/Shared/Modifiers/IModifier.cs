using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Shared.Modifiers;

public interface IModifier : IComponent
{
    public SkillModifierAsset ModifierAsset { get; }
    public string GetKey();
    public string GetValue();
}