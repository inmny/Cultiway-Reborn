using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content;

/// <summary>登记由狐火腺提供的吐息。</summary>
[Dependency(typeof(SkillVfxElements), typeof(SkillTrajectories), typeof(SkillCastResources))]
public sealed class FoxfireBreathSkill : ExtendLibrary<SkillEntityAsset, FoxfireBreathSkill>
{
    /// <summary>狐火腺和吻端可用时开放的吐息资料。</summary>
    public static SkillEntityAsset FoxfireBreath { get; private set; }

    protected override bool AutoRegisterAssets() => true;

    protected override void OnInit()
    {
        FoxfireBreath.Type = SkillEntityType.Attack;
        FoxfireBreath.Element = ElementComposition.Static.Fire;
        FoxfireBreath.AddSemantics(SkillSemantics.Element.Fire, SkillSemantics.Role.Offensive);
        const string animation = "cultiway/effect/fireball/0";
        var transition = SkillEntityAnimationSettings.Inherit.WithFrameRate(18f);
        FoxfireBreath.SetupCommonPrefab(SkillEntityAnimation.Create($"{animation}/runtime", .025f)
            .WithAppearance($"{animation}/appearance", transition, SkillAnimationGameplayFlags.None)
            .WithDissipation($"{animation}/dissipation", transition), false);
        FoxfireBreath.SetupImpactProfile(SkillImpactProfileLibrary.Piercing, new ColliderConfig
            { Enabled = true, Enemy = true, Actor = true, Building = true })
            .SetupDefaultTraj(SkillTrajectories.TowardsPosition)
            .SetupUseProfile(SkillUseProfileLibrary.SingleEnemyObjectOrPoint)
            .AcceptTrajectoryDomains(SkillTrajectoryDomain.FlyingBody)
            .RequireCarrier(SkillCarrierRequirement.PhysicalBody)
            .RequireCastResource(SkillCastResources.YaoPower)
            .SetBaseCastDemand(4f);
    }
}
