using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选的敌人送出一截短光签，实际碰到时才尝试施加一次衰弱。</summary>
/// <param name="order">正式入口确认的点选人物、敌我关系和地块许可。</param>
/// <param name="appearance">光签外侧折片的大小和展开时间。</param>
internal static partial class DampenRayCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DampenRay", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.dampen_ray";

    /// <summary>受理花费及双方脚点间的最大距离。</summary>
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>普通接触时交给共用入口的衰弱时长，按原规则接受战力压制。</summary>
    internal const float Duration = 1.1f;

    /// <summary>这次衰弱使原版普攻的伤害倍率下降二成。</summary>
    internal const float DamageMultiplierDelta = -.2f;

    /// <summary>光签碰撞半宽、轴长和每世界秒前进的距离。</summary>
    internal const float Radius = .14f, ShaftLength = .64f, Speed = 15.5f;

    /// <summary>蓄势、人物回正、成功收光和空收的世界秒数。</summary>
    internal const float Windup = .14f, Recovery = .16f, HitFade = .19f, EmptyFade = .13f;

    /// <summary>支付前检查真实点选、敌我、脚点距离及任意来源的有效衰弱。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="request">点选对象与本次任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        CanChooseTarget(source, request) &&
        !CombatStatusEffects.TryGetActiveStatus(request.Object.a, StatusEffects.Weaken, out _);

    /// <summary>检查光签能点选的敌人；当前衰弱状态由衰弱效果自行检查。</summary>
    internal static bool CanChooseTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && request.Object is Actor { data: not null } receiver &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        CanReach(source, receiver, World.world, request);

    /// <summary>检查人物仍在本地图、保持敌对并且允许在脚下作用。</summary>
    /// <param name="source">本次施术者。</param><param name="receiver">真正选中的人物。</param>
    /// <param name="map">本次施放所在的地图。</param><param name="request">攻击归属与地块许可。</param>
    internal static bool CanReach(Actor source, Actor receiver, MapBox map, in ActiveAbilityTarget request) =>
        map != null && map.units.get(receiver.data.id) == receiver &&
        SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        request.WorldScope?.IsValid() != false && Allows(TileAt(map, receiver.current_position), request);

    /// <summary>只有实际地图格和任务允许的落点才能生效。</summary>
    /// <param name="tile">对应的原版地块。</param><param name="request">本次法术的任务许可。</param>
    private static bool Allows(WorldTile tile, in ActiveAbilityTarget request) =>
        tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>用实际地图坐标取得下方的原版格子。</summary>
    /// <param name="map">本次施放所在地图。</param><param name="point">待检查地点。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
