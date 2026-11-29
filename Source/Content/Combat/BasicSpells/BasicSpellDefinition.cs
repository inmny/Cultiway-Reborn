using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV3.Usage;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>自主战斗使用的主要用途。</summary>
internal enum BasicSpellRole { Attack, Guard, Support, Control }

/// <summary>一招的技能栏资料与受理时需要执行的专有规则。</summary>
internal sealed class BasicSpellDefinition(string id, string label, string icon, float cost, float range, float radius,
    Func<PixelWorldCastInput, ActiveAbilityTarget, PixelWorldCast> start,
    ActiveAbilityTargetMode targetMode = ActiveAbilityTargetMode.ObjectOrPoint)
{
    /// <summary>只依赖点选资料的招式可以直接交出构造方法。</summary>
    internal BasicSpellDefinition(string id, string label, string icon, float cost, float range, float radius,
        Func<ActiveAbilityTarget, PixelWorldCast> start, ActiveAbilityTargetMode targetMode = ActiveAbilityTargetMode.ObjectOrPoint)
        : this(id, label, icon, cost, range, radius, (_, target) => start(target), targetMode)
    {
    }

    /// <summary>技能栏使用的稳定编号、名称和图标。</summary>
    internal readonly string Id = id, Label = label, Icon = icon;

    /// <summary>单次灵力消耗、瞄准距离和圆形预览半径。</summary>
    internal readonly float Cost = cost, Range = range, Radius = radius;

    /// <summary>这招接受的位置或对象，以及建立一次施放的方法。</summary>
    internal readonly ActiveAbilityTargetMode TargetMode = targetMode;
    internal readonly Func<PixelWorldCastInput, ActiveAbilityTarget, PixelWorldCast> Start = start;

    /// <summary>技能栏入口、施放期间能否移动以及对象关系。</summary>
    internal ActiveAbilityChannel Channel =
        targetMode == ActiveAbilityTargetMode.Point ? ActiveAbilityChannel.World : ActiveAbilityChannel.Combat;
    internal ActiveAbilityCastMobility Mobility = ActiveAbilityCastMobility.StationaryDuringRecovery;
    internal SkillUseTargetRelation? Relation =
        targetMode == ActiveAbilityTargetMode.Point ? SkillUseTargetRelation.WorldTile : null;

    /// <summary>选目标之前检查施术者自身的状态。</summary>
    internal Func<Actor, bool> Ready;

    /// <summary>选中对象时使用的专有条件，或直接复用本招的瞄准条件。</summary>
    internal Func<Actor, BaseSimObject, bool> PrepareTarget;
    internal bool PrepareWithAim;

    /// <summary>专有的瞄准条件。只在它额外限制通用瞄准时，再检查通用距离和地块。</summary>
    internal Func<Actor, ActiveAbilityTarget, bool> AimRule;
    internal bool AlsoCheckDefaultAim;

    /// <summary>由施放在实际生效时支付灵力。</summary>
    internal bool PayOnEffect;

    /// <summary>这招向词条开放的能力。空值表示尚未接入编排。</summary>
    internal BasicSpellPattern Pattern;

    /// <summary>基础术与词条共用点人时的敌友、状态和专有条件。</summary>
    internal bool CanPrepareTarget(Actor caster, BaseSimObject target, Kingdom attackKingdom = null)
    {
        if (target == null) return true;
        if (PrepareTarget != null) return PrepareTarget(caster, target);
        if (PrepareWithAim)
            return AimRule(caster, new ActiveAbilityTarget(target, target.current_position, attackKingdom: attackKingdom));
        return TargetMode switch
        {
            ActiveAbilityTargetMode.Self => true,
            ActiveAbilityTargetMode.Point => false,
            _ => SkillTargetRelationResolver.IsHostile(caster, target, attackKingdom)
        };
    }

    /// <summary>读取正在移动的对象的位置，自身术使用施术者当前脚点。</summary>
    internal Vector2 AimPoint(Actor caster, in ActiveAbilityTarget target) => TargetMode == ActiveAbilityTargetMode.Self
        ? caster.current_position : target.Object?.current_position ?? (Vector2)target.Position;

    /// <summary>用同一个原术准入检查正式瞄准，词条可以提供带阵位方向的专用检查。</summary>
    internal bool CanAim(Actor caster, in ActiveAbilityTarget target, Func<bool> checkPlacement = null)
    {
        if (TargetMode == ActiveAbilityTargetMode.Object && target.Object?.isActor() != true) return false;
        if (checkPlacement != null && !checkPlacement()) return false;
        if (checkPlacement == null && AimRule != null)
        {
            if (!AimRule(caster, target)) return false;
            if (!AlsoCheckDefaultAim) return true;
        }

        Vector2 point = AimPoint(caster, target);
        if (!((point - caster.current_position).sqrMagnitude <= Range * Range)) return false;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && target.WorldScope?.Allows(Id, tile) != false;
    }

    /// <summary>自主战斗的选招权重和主要用途。</summary>
    internal Func<Actor, BaseSimObject, int> AiWeight = static (_, _) => 12;
    internal BasicSpellRole Role;

    /// <summary>贴身范围内才会主动使用的招式共用这一判断。</summary>
    internal static Func<Actor, BaseSimObject, int> NearbyWeight(float radius) =>
        (caster, target) => ((Vector2)target.current_position - caster.current_position).sqrMagnitude <= radius * radius ? 12 : 0;

    /// <summary>按本招的用途生成战斗选招所需的资料。</summary>
    internal ActiveAbilityTacticalProfile TacticalProfile => Role switch
    {
        BasicSpellRole.Guard => new(0f, 1f, 0f, 0f, 1f, Cost, 1f),
        BasicSpellRole.Support => new(0f, 0f, 1f, 0f, 1f, Cost, 1f),
        BasicSpellRole.Control => new(0f, 0f, 0f, 1f, 1f, Cost, 2f),
        _ => new(1f, 0f, 0f, 0f, 1f, Cost, 2f)
    };
}
