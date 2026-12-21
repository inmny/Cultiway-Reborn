using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从脚前推出贴地砂扇，展开到头时只结算一次。</summary>
/// <param name="order">正式受理的瞄准、伤害倍率和任务许可。</param>
internal static class DuneFanCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DuneFan", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>技能登记和实录共用的编号。</summary>
    internal const string AbilityId = "basic.dune_fan";

    /// <summary>灵力消耗、最远作用距离、脚前留空和左右半角。</summary>
    internal const float Cost = 4f, Range = 4.2f, InnerRange = .28f, HalfAngle = 40f;

    /// <summary>起手、展开和收完余砂所需的世界秒数。</summary>
    internal const float Windup = .10f, Travel = .28f, Scatter = .27f;

    /// <summary>经由共用受击规则处理的基础土伤。</summary>
    internal const float BaseDamage = 12f;

    /// <summary>施术者脚下必须是可站立的实地。</summary>
    /// <param name="source">准备起脚的人物。</param>
    internal static bool CanStart(Actor source) =>
        source != null && IsGrounded(source) && OpenGroundAt(source.current_position);

    /// <summary>检查起砂的位置是否落在可承接砂扇的地块上。</summary>
    /// <param name="point">需要核对的地面坐标。</param>
    internal static bool OpenGroundAt(Vector2 point) =>
        OpenGround(World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

    /// <summary>液面、挡格和地图外都不能承接砂扇。铁墙也可能叠在普通土格上。</summary>
    /// <param name="tile">这条砂路经过的地图格。</param>
    internal static bool OpenGround(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false } && tile.top_type?.wall != true;

    /// <summary>按原版人物的脚下高度和离地动作判断接地。</summary>
    /// <param name="actor">要检查脚下的人物。</param>
    internal static bool IsGrounded(Actor actor) =>
        actor.position_height <= .05f && !actor.isInAir() && !actor.isAffectedByLiquid();
}

/// <summary>砂扇的地面范围和挡格，供画面和真实触点使用。</summary>
internal sealed class DuneFanFootprint
{
    /// <summary>用点积检查扇面两侧的界线。</summary>
    private static readonly float FanCos = Mathf.Cos(DuneFanCast.HalfAngle * Mathf.Deg2Rad);

    /// <summary>这份砂扇的起点、内外缘距离和附近挡格。</summary>
    private readonly Vector2 origin;
    private readonly float inner, outer;
    private readonly List<AbilityCapsule> barriers = new();

    /// <summary>采集当前地图上的不通行格，供扇面中的各条射线重复使用。</summary>
    /// <param name="world">砂扇所在场地。</param>
    /// <param name="origin">这份砂扇的地面起点。</param>
    /// <param name="scale">扇面沿地面的大小倍率。</param>
    internal DuneFanFootprint(SkillV4.WorldSpellCast world, Vector2 origin, float scale)
    {
        this.origin = origin;
        inner = DuneFanCast.InnerRange * scale;
        outer = DuneFanCast.Range * scale;
        for (int row = Mathf.CeilToInt(origin.y - outer) - 1; row <= Mathf.FloorToInt(origin.y + outer); row++)
        for (int column = Mathf.CeilToInt(origin.x - outer) - 1; column <= Mathf.FloorToInt(origin.x + outer); column++)
        {
            Vector2 cell = new(column, row);
            if (world.Allows(cell) && (world.Local == null ? DuneFanCast.OpenGround(World.world.GetTile(column, row)) :
                world.DryFoot(cell, false))) continue;
            Vector3 centre = new(column + .5f, row + .5f, 0f);
            barriers.Add(new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f));
        }
    }

    /// <summary>沿给定方向检查整份扇面的挡格。</summary>
    /// <param name="axis">从起点出发的地面单位方向。</param>
    internal float Reach(Vector2 axis) => BlockReach(axis, outer);

    /// <summary>找出扇内敌人的真实脚点或挡住它的第一个格边。</summary>
    /// <param name="forward">扇面的中央方向。</param>
    /// <param name="world">场内目标来源。</param>
    /// <param name="named">原始点选编号。</param>
    internal IEnumerable<(long Target, Vector2 Point, Vector2 Axis, bool Blocked)> Contacts(
        Vector2 forward, SkillV4.WorldSpellCast world, long named)
    {
        foreach (var actor in world.Opponents(origin, outer, named))
        {
            if (world.Local != null ? actor.Foot.z > .01f : !DuneFanCast.IsGrounded(actor.Person)) continue;
            Vector2 foot = actor.Foot;
            Vector2 offset = foot - origin;
            float distance = offset.magnitude;
            if (distance < inner || Vector2.Dot(offset, forward) < distance * FanCos) continue;

            Vector2 axis = offset / distance;
            float reach = BlockReach(axis, distance);
            bool blocked = !float.IsPositiveInfinity(reach);
            yield return (actor.Id, blocked ? origin + axis * reach : foot, axis, blocked);
        }
    }

    /// <summary>沿地面方向与挡格求交，未受阻时返回正无穷。</summary>
    /// <param name="axis">从起点出发的地面单位方向。</param>
    /// <param name="distance">要查的最远距离。</param>
    private float BlockReach(Vector2 axis, float distance)
    {
        var ray = new AbilityCapsule(0, origin, origin + axis * distance, 0f, null);
        float first = float.PositiveInfinity;
        foreach (AbilityCapsule barrier in barriers)
        {
            Vector2 offset = (Vector2)barrier.A - origin;
            if (Mathf.Abs(offset.x) >= .5f && offset.x * axis.x < 0f ||
                Mathf.Abs(offset.y) >= .5f && offset.y * axis.y < 0f) continue;
            if (AbilityPairSweep.RayEntry(ray, barrier, out float reach, out _, out _))
                first = Mathf.Min(first, reach);
        }
        return first;
    }
}
