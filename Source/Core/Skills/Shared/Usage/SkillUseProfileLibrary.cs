using Cultiway.Core.Skills.Shared.ActiveAbilities;

namespace Cultiway.Core.Skills.Shared.Usage;

public sealed class SkillUseProfileLibrary : AssetLibrary<SkillUseProfileAsset>
{
    public static SkillUseProfileAsset EnemyObjectOrPoint { get; private set; }
    /// <summary>只有一次起手，后续段由本次施放的实际条件决定。</summary>
    public static SkillUseProfileAsset SingleEnemyObjectOrPoint { get; private set; }
    public static SkillUseProfileAsset EnemyPoint { get; private set; }
    public static SkillUseProfileAsset EnemyArea { get; private set; }
    public static SkillUseProfileAsset CasterSelf { get; private set; }
    public static SkillUseProfileAsset BetweenCasterAndEnemy { get; private set; }
    public static SkillUseProfileAsset FriendlyObject { get; private set; }
    public static SkillUseProfileAsset FriendlyArea { get; private set; }
    public static SkillUseProfileAsset WorldArea { get; private set; }

    public override void init()
    {
        base.init();
        EnemyObjectOrPoint = Add("EnemyObjectOrPoint", ActiveAbilityTargetMode.ObjectOrPoint,
            SkillUsePlacement.EnemyObjectOrPoint, 1, 0);
        SingleEnemyObjectOrPoint = Add("SingleEnemyObjectOrPoint", ActiveAbilityTargetMode.ObjectOrPoint,
            SkillUsePlacement.EnemyObjectOrPoint, 1, 0);
        SingleEnemyObjectOrPoint.Multiplicity = SkillUseMultiplicity.Single;
        EnemyPoint = Add("EnemyPoint", ActiveAbilityTargetMode.Point,
            SkillUsePlacement.EnemyPoint, 2, 0);
        EnemyArea = Add("EnemyArea", ActiveAbilityTargetMode.Area,
            SkillUsePlacement.EnemyPoint, 2, 0);
        CasterSelf = Add("CasterSelf", ActiveAbilityTargetMode.Self,
            SkillUsePlacement.CasterSelf, 1, 5);
        CasterSelf.TargetRelation = SkillUseTargetRelation.Self;
        BetweenCasterAndEnemy = Add("BetweenCasterAndEnemy", ActiveAbilityTargetMode.ObjectOrPoint,
            SkillUsePlacement.BetweenCasterAndEnemy, 2, 4);
        FriendlyObject = Add("FriendlyObject", ActiveAbilityTargetMode.Object,
            SkillUsePlacement.FriendlyObject, 2, 0);
        FriendlyObject.TargetRelation = SkillUseTargetRelation.Friendly;
        FriendlyObject.Multiplicity = SkillUseMultiplicity.Single;
        FriendlyObject.Channels = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World;
        FriendlyArea = Add("FriendlyArea", ActiveAbilityTargetMode.Area,
            SkillUsePlacement.FriendlyPoint, 2, 0);
        FriendlyArea.TargetRelation = SkillUseTargetRelation.Friendly;
        FriendlyArea.Multiplicity = SkillUseMultiplicity.Single;
        FriendlyArea.Channels = ActiveAbilityChannel.Combat | ActiveAbilityChannel.World;
        WorldArea = Add("WorldArea", ActiveAbilityTargetMode.Area,
            SkillUsePlacement.WorldPoint, 0, 0);
        WorldArea.TargetRelation = SkillUseTargetRelation.WorldTile;
        WorldArea.Multiplicity = SkillUseMultiplicity.Single;
        WorldArea.Channels = ActiveAbilityChannel.World;
    }

    private SkillUseProfileAsset Add(string name, ActiveAbilityTargetMode targetMode,
        SkillUsePlacement placement, int baseAiWeight, int threatenedAiWeight)
    {
        return add(new SkillUseProfileAsset
        {
            id = $"Cultiway.SkillUseProfile.{name}",
            TargetMode = targetMode,
            Placement = placement,
            BaseAiWeight = baseAiWeight,
            ThreatenedAiWeight = threatenedAiWeight
        });
    }
}
