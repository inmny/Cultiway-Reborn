using Cultiway.Core.Visuals.Forms;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using UnityEngine;

using Friflo.Engine.ECS;

namespace Cultiway.Content.Skills;

/// <summary>范围法相分别沿用原本的结算规则。</summary>
internal enum FormationAreaKind
{
    /// <summary>龙相震击。</summary>
    Dragon,
    /// <summary>只眩晕和震退的龙威派生。</summary>
    DragonMight,
    /// <summary>纯阳净域。</summary>
    Yang,
    /// <summary>玄阴寒域。</summary>
    Yin
}

/// <summary>冻结本次形成效果强度，与人物、模型及可编辑资料分开。</summary>
internal readonly struct FormationAreaContact
{
    /// <summary>实际结算规则。</summary>
    internal readonly FormationAreaKind Kind;
    /// <summary>本次出手确定的状态和资源强度。</summary>
    internal readonly float Strength;
    /// <summary>未受屏障或交锋衰减的震击伤害。</summary>
    internal readonly float DragonDamage;
    /// <summary>保存本次发射的不可变数值。</summary>
    /// <param name="kind">实际规则。</param><param name="strength">形成强度。</param>
    /// <param name="dragonDamage">震击原始伤害。</param>
    internal FormationAreaContact(FormationAreaKind kind, float strength, float dragonDamage)
    {
        Kind = kind;
        Strength = strength;
        DragonDamage = dragonDamage;
    }
}

/// <summary>修炼范围能力从原技能发射进入同一套立体接触。</summary>
internal static class FormationAreaConstruction
{
    internal static bool Supports(Entity skill) => ShapeFor(skill).Family != null;

    private static (string Family, FormationAreaKind kind, string matter) ShapeFor(Entity skill) => skill switch
    {
        var entry when entry == CoreFormationSkills.DragonAspectBurst =>
            (CoreFormationEffectFamilies.Dragon, FormationAreaKind.Dragon, "earth"),
        var entry when entry == CoreFormationSkills.DragonMight || entry == CoreFormationSkills.DragonAspectMight =>
            (CoreFormationEffectFamilies.Dragon, FormationAreaKind.DragonMight, "earth"),
        var entry when entry == CoreFormationSkills.PureYangDomain =>
            (CoreFormationEffectFamilies.Yang, FormationAreaKind.Yang, "yang"),
        var entry when entry == CoreFormationSkills.MysteriousYinDomain =>
            (CoreFormationEffectFamilies.Yin, FormationAreaKind.Yin, "yin"),
        _ => default
    };

    /// <summary>根据原圆面半径和持续时间生成实际落点，继承该次施展的付款和所属人物。</summary>
    /// <param name="emission">原入口已受理的单次发射。</param>
    internal static SkillEmissionResult Emit(SkillEmission emission)
    {
        var skill = emission.SkillContainer;
        (string family, FormationAreaKind kind, string matter) = ShapeFor(skill);
        if (family == null) return SkillEmissionResult.Rejected;
        if (emission.Sourceless || emission.Source.isRekt() || !emission.Source.isActor() ||
            !emission.Source.a.isAlive()) return SkillEmissionResult.Rejected;
        var caster = emission.Source.a.GetExtend();
        if (!CoreFormationEffectResolver.TryResolveFamily(caster, family, out var effect)) return SkillEmissionResult.Rejected;
        bool derived = kind == FormationAreaKind.DragonMight;
        if (derived ? effect.Definition.TriggerSkill != skill : effect.Definition.active?.SkillContainer != skill)
            return SkillEmissionResult.Rejected;

        var asset = skill.GetComponent<SkillContainer>().Asset;
        float radius = SkillEffectRadius.ResolveForCaster(caster, skill, asset.ImpactProfile.CollisionRadius);
        float duration = asset.ResolveRuntimeLifetime(skill, asset.ImpactProfile.Lifetime * asset.ImpactTuning.LifetimeMultiplier);
        float strength = emission.RuntimeData.ResolveEffectScale();
        float damage = kind == FormationAreaKind.Dragon ? emission.Strength * strength * 1.2f : 0f;
        const float release = .30f;
        var definition = new AbilityDefinition
        {
            Id = asset.id, Name = derived ? asset.id.Localize() : effect.Definition.active.GetName(),
            Resource = "none", Cost = 0f, Cooldown = 0f, Lifetime = duration + release, TargetRange = 10000f,
            Use = new ConstructionUse { Channels = ActiveAbilityChannel.Combat, Target = ActiveAbilityTargetMode.Point },
            Binding = new ConstructionBinding { Anchor = AbilityAnchor.Target },
            Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Hostile, DamageScale = 0f },
            Root = new ConstructionNode
            {
                Id = "origin", Form = ActionStructures.Origin, Matter = matter, ContactRole = ConstructionContactRole.Decoration,
                Children = new[]
                {
                    new ConstructionNode
                    {
                        Id = "range", Form = ActionStructures.Area, Matter = matter,
                        Scale = radius, Volume = 0f, DisappearAt = duration, ContactRole = ConstructionContactRole.Attack,
                        Contact = new ConstructionContactPolicy { MaximumPerTarget = 1 }
                    },
                    new ConstructionNode
                    {
                        Id = "field", Form = ActionStructures.Origin, Matter = matter, Scale = 2f * radius, Volume = 0f,
                        ContactRole = ConstructionContactRole.Decoration, ActiveUntil = duration,
                        PixelPainter = FormationField.Painter(kind)
                    }
                }
            }
        };
        Vector3 point = emission.Scene == null && emission.Target?.isRekt() == false ? emission.Target.GetSimPos() : emission.TargetPos;
        var target = new ActiveAbilityTarget(null, point, runtimeData: emission.RuntimeData,
            worldScope: emission.RuntimeData.WorldScope);
        var force = new GetHitEvent
        {
            Damage = Mathf.Max(1f, damage),
            Element = emission.RuntimeData.ResolveElement(asset.Element), AttackType = AttackType.Other,
            AttackerPowerLevel = emission.PowerLevel, DamageOrigin = emission.RuntimeData.DamageOrigin
        };
        force.BindAttacker(emission.Source);
        var area = new FormationAreaContact(kind, strength, damage);
        if (emission.Scene != null)
            return ActionSimulation.StartLocalFormation(emission, definition, force, area: area, radius: radius);
        return ActionSimulation.StartPrepaid(caster, definition, target, emission.SourcePos,
            emission.Payment, force, sourceInstance: skill.Id, spatialSource: emission.SpatialSource,
            groundContact: ActionSimulation.LegacyContactElement(in emission),
            formationArea: area,
            reportPreview: emission.ReportPreview)
            ? SkillEmissionResult.Accepted : SkillEmissionResult.Rejected;
    }
}
