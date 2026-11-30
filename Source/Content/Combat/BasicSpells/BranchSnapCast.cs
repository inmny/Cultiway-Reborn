using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>借点选的原版树根抽出一根短枝，只对首次扫中的接地敌人结算木伤。</summary>
internal static partial class BranchSnapCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BranchSnap", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力消耗和最远借树距离。</summary>
    internal const string AbilityId = "basic.branch_snap";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>点选吸附距离、短枝最大臂长和原始木伤。</summary>
    internal const float PickRadius = .8f;
    internal const float Reach = 2.38f, Damage = 16f;

    /// <summary>起枝、抽击、回收的时长与扫掠取样间隔，单位为世界秒。</summary>
    internal const float Windup = .21f, Swing = .23f, Recover = .31f, Step = 1f / 100f;

    /// <summary>巨相枝冠回根所需的时间，短枝本体仍按原时点折回。</summary>
    internal const float GrandRecover = .57f;

    /// <summary>供正式入口在扣费前检查是否点到可借的树。</summary>
    /// <param name="source">准备施术的人物。</param>
    /// <param name="target">点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindTree(source, target) != null;

    /// <summary>优先取点中格上的树，再取点附近最近的合格原株。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选坐标和世界许可。</param>
    internal static Building FindTree(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return null;
        Vector2 point = target.Position;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile picked = WallSparkContact.TileAt(map, point);
        if (picked == null || target.WorldScope?.Allows(AbilityId, picked) == false) return null;
        if (CanBorrow(source, picked.building, target.WorldScope)) return picked.building;

        Building nearest = null;
        float best = PickRadius * PickRadius;
        for (int row = Mathf.FloorToInt(point.y - PickRadius); row <= Mathf.FloorToInt(point.y + PickRadius); row++)
        for (int column = Mathf.FloorToInt(point.x - PickRadius); column <= Mathf.FloorToInt(point.x + PickRadius); column++)
        {
            Building candidate = map.GetTile(column, row)?.building;
            if (!CanBorrow(source, candidate, target.WorldScope)) continue;
            float distance = ((Vector2)candidate.current_tile.posV3 - point).sqrMagnitude;
            if (distance > best || distance == best && nearest != null && candidate.id >= nearest.id) continue;
            nearest = candidate;
            best = distance;
        }
        return nearest;
    }

    /// <summary>只借仍占据原根格且处于正常生长状态的原版树。</summary>
    /// <param name="candidate">原版地图上读到的建筑对象。</param>
    private static bool IsTree(Building candidate) =>
        candidate?.data != null && !candidate.isRekt() && candidate.isAlive() && candidate.isNormal() &&
        !candidate.chopped && candidate.getHealth() > 0 && candidate.current_tile?.building == candidate &&
        candidate.asset is { building_type: BuildingType.Building_Tree, main_path: "buildings/trees/" };

    /// <summary>根格仍在合法距离内，且有明确的施术来向。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="candidate">准备借用的树。</param>
    /// <param name="scope">本次可作用的地块。</param>
    internal static bool CanBorrow(Actor source, Building candidate, ConstructionWorldScope scope) =>
        IsTree(candidate) && InRange(source, candidate.current_tile.posV3) &&
        scope?.Allows(AbilityId, candidate.current_tile) != false;

    /// <summary>检查施术者脚点到树根的距离。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">原版树根坐标。</param>
    private static bool InRange(Actor source, Vector2 point) =>
        (point - (Vector2)SpatialActorPose.Foot(source)).sqrMagnitude is > .0001f and <= Range * Range;
}
