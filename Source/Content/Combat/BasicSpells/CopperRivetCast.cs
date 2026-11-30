using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一颗短铆钉打进点中的原版铁墙，只恢复这一格的耐久。</summary>
internal static class CopperRivetCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CopperRivet", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>供基础法术登记使用的编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.copper_rivet";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>原版格的满耐久，以及一锤最多补回的耐久。</summary>
    internal const int FullHealth = 10, MaxRepair = 3;

    /// <summary>聚成铆钉、飞行、散屑和空收各自经过的世界秒数。</summary>
    internal const float GatherTime = .14f, FlightTime = .30f, SettleTime = .34f, EmptyTime = .15f;

    /// <summary>在扣灵力前拒绝满耐久、其他材质和太远的格。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选的地图位置。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TargetTile(source, target) != null;

    internal static bool CanPickWall(Actor source, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        IsIronWall(World.world?.GetTile(Mathf.FloorToInt(target.Position.x), Mathf.FloorToInt(target.Position.y)),
            target.WorldScope) && ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>只解析点中的格，不在附近寻找可修的墙。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选的地图位置。</param>
    private static WorldTile TargetTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanRepair(source, tile, point, target.WorldScope) ? tile : null;
    }

    /// <summary>用当前耐久、实际原版材质、距离和世界许可核对这格。</summary>
    /// <param name="source">用当前位置量距离的人物。</param>
    /// <param name="tile">从地图读回的格。</param>
    /// <param name="point">原点选位置。</param>
    /// <param name="scope">本次行动的世界许可。</param>
    private static bool CanRepair(Actor source, WorldTile tile, Vector2 point, ConstructionWorldScope scope) =>
        tile is { health: >= 0 and < FullHealth } && IsIronWall(tile, scope) &&
        (point - source.current_position).sqrMagnitude <= Range * Range;

    private static bool IsIronWall(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && ReferenceEquals(tile.top_type, TopTileLibrary.wall_iron) &&
        ReferenceEquals(tile.Type, TopTileLibrary.wall_iron) &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile));

    internal static (Vector2 Point, Vector2 Outward, Vector2 Direction) Face(Vector2 centre, Vector2 aim,
        Vector2 source, Vector2 forward)
    {
        Vector2 approach = source - centre;
        if (approach == Vector2.zero) approach = -forward;
        Vector2 outward = Mathf.Abs(approach.x) >= Mathf.Abs(approach.y)
            ? new Vector2(Mathf.Sign(approach.x), 0f) : new Vector2(0f, Mathf.Sign(approach.y));
        Vector2 tangent = new(-outward.y, outward.x);
        Vector2 face = centre + outward * .32f + tangent * Mathf.Clamp(Vector2.Dot(aim - centre, tangent), -.22f, .22f);
        return (face, outward, -approach.normalized);
    }
}
