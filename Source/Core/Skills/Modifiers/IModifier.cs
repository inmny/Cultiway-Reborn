using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Modifiers;

public interface IModifier : IComponent
{
    public SkillModifierAsset ModifierAsset { get; }
    public string GetKey();
    public string GetValue();
}