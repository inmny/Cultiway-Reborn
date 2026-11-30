using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Shared.Modifiers;

public struct Trajectory : IModifier
{
    public string ID;

    public TrajectoryAsset Asset
    {
        get
        {
            _asset ??= ModClass.I.SkillServices.TrajLib.get(ID);
            return _asset;
        }
    }

    private TrajectoryAsset _asset;
    public SkillModifierAsset ModifierAsset => SkillModifierLibrary.SetTrajectory;
    public string GetKey()
    {
        return ModifierAsset.id.Localize();
    }

    public string GetValue()
    {
        return ID.Localize();
    }
}