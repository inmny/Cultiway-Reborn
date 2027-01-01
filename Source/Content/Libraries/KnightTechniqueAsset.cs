using System;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Libraries;

/// <summary>一次战技回调调用期间使用的临时上下文。</summary>
public readonly struct KnightTechniqueContext
{
    public readonly ActorExtend Caster;
    public readonly KnightTechniqueAsset Technique;
    public readonly Item Weapon;
    public readonly EquipmentAsset WeaponAsset;
    public readonly BaseSimObject Target;
    public readonly ActiveAbilityTarget ActiveTarget;

    public KnightTechniqueContext(
        ActorExtend caster,
        KnightTechniqueAsset technique,
        Item weapon,
        EquipmentAsset weaponAsset,
        BaseSimObject target,
        in ActiveAbilityTarget activeTarget)
    {
        Caster = caster;
        Technique = technique;
        Weapon = weapon;
        WeaponAsset = weaponAsset;
        Target = target;
        ActiveTarget = activeTarget;
    }
}

public delegate bool KnightTechniqueCondition(KnightTechniqueContext context);
public delegate int KnightTechniqueAiWeightResolver(KnightTechniqueContext context);
public delegate float KnightTechniqueFloatResolver(KnightTechniqueContext context);
public delegate ActiveAbilityTacticalProfile KnightTechniqueTacticalProfileResolver(
    KnightTechniqueContext context);
public delegate bool KnightTechniqueUseHandler(
    KnightTechniqueContext context,
    ActiveAbilityUseOrigin origin);

/// <summary>战技向统一主动能力系统声明的使用画像。</summary>
public sealed class KnightTechniqueActiveUseProfile
{
    public ActiveAbilityChannel Channels = ActiveAbilityChannel.Combat;
    public ActiveAbilityTargetMode TargetMode = ActiveAbilityTargetMode.Object;
    public ActiveAbilityActivationMode ActivationMode = ActiveAbilityActivationMode.Instant;
    public ActiveAbilityCastMobility CastMobility = ActiveAbilityCastMobility.Mobile;
    public SkillUseTargetRelation TargetRelation = SkillUseTargetRelation.Hostile;
    public KnightTechniqueCondition PrepareCondition;
    public KnightTechniqueCondition UseCondition;
    public KnightTechniqueAiWeightResolver ResolveAiWeight;
    public KnightTechniqueFloatResolver ResolveAiDamageMultiplier;
    public KnightTechniqueTacticalProfileResolver ResolveTacticalProfile;
    public KnightTechniqueFloatResolver ResolveRange;
    public KnightTechniqueFloatResolver ResolveEffectRadius;
    /// <summary>实际战技构造；使用原学习和支付入口，动作交给共同执行。</summary>
    public AbilityDefinition Construction;
    /// <summary>同一战技按武器类型选择不同的实际握持和器物形状。</summary>
    public Func<string, AbilityDefinition> ResolveConstruction;
    /// <summary>按受理的武器组取得同一份动作资料。</summary>
    internal AbilityDefinition ConstructionFor(string group) =>
        group == null ? Construction : ResolveConstruction?.Invoke(group) ?? Construction;
    /// <summary>实战按这一招实际作用和身位临场选用。</summary>
    internal KnightCombat.KnightManeuverUse Maneuver;
    internal KnightCombat.KnightArrowFlight? Flight;
    public KnightTechniqueUseHandler TryUse;
    /// <summary>已经确认出手的原动作允许使用真实装备发出离手的事物。</summary>
    internal Action<KnightTechniqueContext, Vector3, Vector2, int, SpellV4Cadence?, Action<SpellEvent, Vector2>, string[], Action<float>> Release;
    /// <summary>分次搭弓的招式在每次正式松弦时出箭。</summary>
    internal bool ReleasesEachStage;
    /// <summary>离手物支持同一次释放朝扇面各方向发出。</summary>
    internal bool ReleasesInFan;
    /// <summary>器物真正落地后，可以从该触点结算范围作用并报告确认的伤害。</summary>
    internal KnightCombat.KnightGroundImpact GroundImpact;
}

/// <summary>描述一个流派下可被训练和执行的战技。</summary>
public sealed class KnightTechniqueAsset : Asset
{
    /// <summary>该战技所属流派。</summary>
    public KnightStyleAsset Style;

    /// <summary>战技名称本地化键。</summary>
    public string NameKey;

    /// <summary>战技效果描述本地化键。</summary>
    public string DescriptionKey;

    /// <summary>流派和战技展示使用的图标路径。</summary>
    public string IconPath;

    /// <summary>战技开放所需的最低骑士等级。</summary>
    public int MinimumKnightLevel;

    /// <summary>一次完整动作消耗的斗气。</summary>
    public float VigorCost;

    /// <summary>战术 AI 计算该战技直接伤害时，每段真实武器攻击采用的倍率。</summary>
    public float AiDamageMultiplier;

    /// <summary>战技固定执行的真实武器攻击段数。</summary>
    public int AiAttackSegments;

    /// <summary>范围附带攻击相对于每个额外目标采用的倍率。</summary>
    public float AiSecondaryDamageMultiplier;

    /// <summary>生命危急时是否允许 AI 忽略斗气保留。</summary>
    public bool AiIgnoreResourceReserveWhenCritical;

    /// <summary>后续执行层在施放成功后采用的独立冷却秒数。</summary>
    public float Cooldown;

    /// <summary>战技级额外装备条件。</summary>
    public KnightTechniqueCondition EquipmentCondition;
    /// <summary>物品鉴定与学习目录使用这项战技自己的装备组。</summary>
    internal string WeaponGroup;

    /// <summary>随本人握点、锋面和真实接触移动的装饰笔画，不参加伤害与碰撞。</summary>
    internal KnightCombat.WeaponAccent Accent;

    /// <summary>主动能力画像；未配置时没有可执行入口。</summary>
    public KnightTechniqueActiveUseProfile ActiveUse;

    /// <summary>取得战技显示名称。</summary>
    public string ResolveName() => NameKey.Localize();

    /// <summary>取得战技描述。</summary>
    public string ResolveDescription() => DescriptionKey.Localize();

    /// <summary>取得战技图标。</summary>
    public Sprite ResolveIcon() => SpriteTextureLoader.getSprite(IconPath);

    /// <summary>判断战技是否满足资产层额外装备条件。</summary>
    public bool MeetsEquipmentCondition(KnightTechniqueContext context)
    {
        return EquipmentCondition?.Invoke(context) ?? true;
    }
}

/// <summary>骑士战技资产库。</summary>
public sealed class KnightTechniqueLibrary : AssetLibrary<KnightTechniqueAsset>
{
}
