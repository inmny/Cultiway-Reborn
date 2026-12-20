using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以施放时的脚点压出焰环，火唇翻到峰值时结算一次贴地火伤。</summary>
/// <param name="order">本次施放的倍率、交战对象及地图许可。</param>
internal static partial class FlameRingCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlameRing", "element_root/fire",
        Cost, 0f, OuterRadius, ActiveAbilityTargetMode.Self);

    /// <summary>供基础法术表和实录使用的编号。</summary>
    internal const string AbilityId = "basic.flame_ring";

    /// <summary>支付灵力，及从固定脚点量出的环带内外半径。</summary>
    internal const float Cost = 6f, InnerRadius = 2.65f, OuterRadius = 3.65f;

    /// <summary>压火、上折和峰值后收势所需的世界秒数。</summary>
    internal const float PressTime = .14f, RiseTime = .10f, FinishAfter = .23f;

    /// <summary>交给正常抗性和护盾结算的基础火伤。</summary>
    internal const float BaseDamage = 20f;
}

/// <summary>原版焰环的环带和墙面判定，供画面与实际接触共同使用。</summary>
/// <param name="centre">当前环心的地图坐标。</param>
/// <param name="forward">环带的前向单位方向。</param>
/// <param name="size">环带的横向、前向倍率。</param>
internal readonly struct FlameRingFootprint(Vector2 centre, Vector2 forward, Vector2 size)
{
    /// <summary>把本地方向上的大小换算为指定地图方向的半径倍率。</summary>
    /// <param name="direction">由环心朝外的地图单位方向。</param>
    internal float ScaleAlong(Vector2 direction)
    {
        if (size.x == size.y) return size.x;
        float side = Vector2.Dot(direction, new Vector2(-forward.y, forward.x)) / size.x;
        float ahead = Vector2.Dot(direction, forward) / size.y;
        return 1f / Mathf.Sqrt(side * side + ahead * ahead);
    }

    /// <summary>按人物编号依次返回真实脚点或实际挡住该方向的墙面。</summary>
    /// <param name="world">本次施放所属场地。</param>
    /// <param name="enemies">本次施放的敌我范围。</param>
    /// <param name="allows">该脚点是否在本次施放许可内。</param>
    internal IEnumerable<(long Target, Vector3 Point, Vector2 Direction, bool Blocked)> Contacts(
        SkillV4.WorldSpellCast world, long named)
    {
        float reach = FlameRingCast.OuterRadius * Mathf.Max(size.x, size.y);
        foreach (var actor in world.Opponents(centre, reach, named).Distinct().OrderBy(actor => actor.Id))
        {
            Vector3 foot = actor.Foot;
            Vector2 delta = (Vector2)foot - centre;
            float distance = delta.magnitude;
            if (distance == 0f) continue;
            Vector2 direction = delta / distance;
            float scale = ScaleAlong(direction);
            if (distance < FlameRingCast.InnerRadius * scale || distance > FlameRingCast.OuterRadius * scale ||
                foot.z > .0001f || actor.Person?.asset.is_boat == true || !world.Allows(foot)) continue;
            if (world.Local == null ? actor.Person.isInAir() || actor.Person.isAffectedByLiquid() ||
                TileAt(World.world, foot)?.Type.ground != true : !world.DryFoot(foot, false)) continue;
            if (FindWall(world, direction, distance, out float wallDistance))
                yield return (actor.Id, centre + direction * wallDistance, direction, true);
            else yield return (actor.Id, foot, direction, false);
        }
    }

    /// <summary>沿地面找首先触及的真实墙格，贴到格边或格角也算挡住。</summary>
    /// <param name="world">本次施放所属场地。</param>
    /// <param name="direction">从固定圆心出发的单位方向。</param>
    /// <param name="reach">这条线需要检查到的距离。</param>
    /// <param name="distance">墙面距离，无墙时等于线长。</param>
    internal bool FindWall(SkillV4.WorldSpellCast world, Vector2 direction, float reach, out float distance)
    {
        Vector2 end = centre + direction * reach;
        Vector2 low = Vector2.Min(centre, end), high = Vector2.Max(centre, end);
        var ray = new Ray(centre, direction);
        distance = reach;
        bool blocked = false;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (world.Local != null)
            {
                if (!world.Local.Wall(new Vector2Int(column, row))) continue;
            }
            else
            {
                WorldTile tile = World.world.GetTile(column, row);
                if (tile == null || tile.Type is not ({ block: true } or { wall: true }) &&
                    tile.top_type is not ({ block: true } or { wall: true })) continue;
            }

            var wall = new Bounds(new Vector3(column + .5f, row + .5f), Vector3.one);
            float touch = 0f;
            if ((!wall.Contains(centre) && !wall.IntersectRay(ray, out touch)) || touch > distance) continue;
            distance = touch;
            blocked = true;
        }
        return blocked;
    }

    /// <summary>读取实际脚点所在的原版地块。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">地面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
