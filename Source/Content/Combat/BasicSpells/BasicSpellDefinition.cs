using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>自主战斗使用的主要用途。</summary>
internal enum BasicSpellRole { Attack, Guard, Support, Control }

/// <summary>一招的技能栏资料与受理时需要执行的专有规则。</summary>
internal sealed class BasicSpellDefinition(string id, string label, string icon, float cost, float range, float radius,
    Func<PixelWorldCastInput, ActiveAbilityTarget, PixelWorldCast> start,
    ActiveAbilityTargetMode targetMode = ActiveAbilityTargetMode.ObjectOrPoint)
{
    /// <summary>由四代配方接入施放的招式资料。</summary>
    internal BasicSpellDefinition(string id, string label, string icon, float cost, float range, float radius,
        ActiveAbilityTargetMode targetMode = ActiveAbilityTargetMode.ObjectOrPoint)
        : this(id, label, icon, cost, range, radius, null, targetMode)
    {
    }

    /// <summary>技能栏使用的稳定编号、名称和图标。</summary>
    internal readonly string Id = id, Label = label, Icon = icon;

    /// <summary>自创术沿用基础术的任务许可。</summary>
    internal string PermissionId;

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

    /// <summary>点选时按目标离当地地面的高度筛选。离手后仍沿本招的真实刃段找人。</summary>
    internal float MinimumTargetLift;
    internal bool Reaches(float lift) => MinimumTargetLift<=0 || lift>=MinimumTargetLift;

    /// <summary>专有的瞄准条件。只在它额外限制通用瞄准时，再检查通用距离和地块。</summary>
    internal Func<Actor, ActiveAbilityTarget, bool> AimRule;
    /// <summary>目标和射程通过后核对出口，地形会变动，实际出手仍由配方重新确认。</summary>
    internal Func<Actor, ActiveAbilityTarget, bool> Outlet;
    internal bool AlsoCheckDefaultAim;

    /// <summary>由施放在实际生效时支付灵力。</summary>
    internal bool PayOnEffect;

    /// <summary>基础术与词条共用点人时的敌友、状态和专有条件。</summary>
    internal bool CanPrepareTarget(Actor caster, BaseSimObject target, Kingdom attackKingdom = null)
    {
        if (target == null) return true;
        if (target is Actor actor && !Reaches(actor.position_height)) return false;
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

    /// <summary>主图和洞天都从施力者的实际脚点量到目标。后招不借用搜索新目标时的半径。</summary>
    internal bool WithinRange(Vector2 from,Vector2 point)=>(point-from).sqrMagnitude<=Range*Range;

    /// <summary>用同一个原术准入检查正式瞄准，词条可以提供带阵位方向的专用检查。</summary>
    internal bool CanAim(Actor caster, in ActiveAbilityTarget target, Func<bool> checkPlacement = null)
    {
        if (TargetMode == ActiveAbilityTargetMode.Object && target.Object?.isActor() != true) return false;
        if (target.Object is Actor actor && !Reaches(actor.position_height)) return false;
        if (checkPlacement != null && !checkPlacement()) return false;
        if (checkPlacement == null && AimRule != null)
        {
            if (!AimRule(caster, target)) return false;
            if (!AlsoCheckDefaultAim) return Outlet?.Invoke(caster, target) != false;
        }

        Vector2 point = AimPoint(caster, target);
        if (!WithinRange(caster.current_position,point)) return false;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && target.WorldScope?.Allows(PermissionId ?? Id, tile) != false &&
               Outlet?.Invoke(caster, target) != false;
    }

    /// <summary>只有达到高境界才把这一招加入主动进攻的轮换。</summary>
    internal bool AdvancedCombat;
    /// <summary>基础招和已学变式共用的出招条件。</summary>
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
