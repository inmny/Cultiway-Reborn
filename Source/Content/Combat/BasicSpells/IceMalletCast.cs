using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在身旁凝成厚冰，沿地面推出，先碰到谁就在哪里收槌。</summary>
/// <param name="order">正式受理交来的选点、倍率和世界许可。</param>
/// <param name="widthScale">冰槌横向宽度的倍率。</param>
/// <param name="appearance">冰槌巨相的外形及生长时长。</param>
/// <param name="targets">阵中可以限制同一敌人重复受伤的记录。</param>
internal static partial class IceMalletCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IceMallet", "skill_modifiers/freeze",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>基础法术的编号、灵力消耗和最远选点距离。</summary>
    internal const string AbilityId = "basic.ice_mallet";
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>凝冰、推槌、回身和碎片收完的时间，以世界秒计。</summary>
    internal const float ReleaseAt = .22f, TravelTime = .21f, RecoverAfter = .16f, FinishAfter = .39f;

    /// <summary>推出时的冰槌中心行程，以及普通冰伤和贴地余量。</summary>
    internal const float StartDepth = .85f, EndDepth = 2.88f, BaseDamage = 22f, GroundTolerance = .03f;

    /// <summary>选点定向，来源须站在允许施放的地面。可以瞄向墙格。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">共用入口提交的实际选点。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !IsGrounded(source) ||
            target.Object != null || target.WorldScope?.IsValid() == false) return false;

        Vector2 aim = target.Position;
        float distance = (aim - source.current_position).sqrMagnitude;
        if (!(distance > .000001f && distance <= Range * Range)) return false;

        WorldTile start = TileAt(map, source.current_position);
        return Allows(start, target.WorldScope) && OpenGround(start) && Allows(TileAt(map, aim), target.WorldScope);
    }

    /// <summary>排除飞行、离地、乘船与藏在物体内的原版人物。</summary>
    /// <param name="actor">实际施术者或候选敌人。</param>
    internal static bool IsGrounded(Actor actor) =>
        actor.position_height <= GroundTolerance && !actor.isInAir() && !actor.asset.is_boat && !actor.isInsideSomething();

    /// <summary>从世界坐标取原版格子。</summary>
    /// <param name="map">本次施放所在的原版地图。</param>
    /// <param name="point">需要检查的脚点或触点。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>格子须存在并属于本次任务许可。</summary>
    /// <param name="tile">实际格子。</param>
    /// <param name="scope">可选的任务范围。</param>
    private static bool Allows(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && scope?.Allows(AbilityId, tile) != false;

    /// <summary>只允许原版可通行的地面承载冰槌行程。</summary>
    /// <param name="tile">脚下或扫过的地图格。</param>
    internal static bool OpenGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && tile.building?.isAlive() != true;
}
