using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class ThunderKnockCast
{

    internal static AbilityCapsule FaceAt(Vector2 head, Vector2 forward, float width, float form)
    {
        Vector3 centre = (Vector3)head + Vector3.forward * EdgeHeight;
        Vector3 wing = new Vector3(-forward.y, forward.x) * (EdgeSpan * width * form);
        return new AbilityCapsule(0, centre - wing, centre + wing, EdgeRadius * form, null);
    }

    internal static bool FindBody(SkillV4.WorldSpellCast cast, long id, in AbilityCapsule first,
        in AbilityCapsule last, in AbilityCapsule before, in AbilityCapsule after, float cursor, float block,
        out float fraction, out Vector3 point)
    {
        fraction = 0f;
        point = default;
        if (cast.Local == null && (cast.ContactPerson(id) is not { } actor || !IsGrounded(actor))) return false;
        if (!AbilityPairSweep.FindWithin(first, last, before, after, cursor,
                1f, block, out fraction, out point, out _)) return false;
        AbilityCapsule touched = before.At(after, fraction);
        return touched.A.z - touched.Radius <= FootTolerance && cast.DryFoot(touched.A, true) &&
               cast.DryFoot(point, true) &&
               FirstWall(cast, GroundPoint(point), GroundPoint(touched.A), out _, out _) > 1f;
    }

    /// <summary>用已有的胶囊和方格求交，在第一个确实挡路的格子面上取触点。</summary>
    /// <param name="first">雷面当前这段的前态。</param>
    /// <param name="last">雷面当前这段的后态。</param>
    /// <param name="point">最早接触的格面或格角坐标。</param>
    /// <param name="phase">原版墙面或地面边界的实录名称。</param>
    internal static float FirstWall(SkillV4.WorldSpellCast cast, in AbilityCapsule first,
        in AbilityCapsule last, out Vector3 point, out string phase)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 min = swept.min, max = swept.max;
        float nearest = float.PositiveInfinity;
        point = default;
        phase = null;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            Vector3 centre = new(column + .5f, row + .5f, EdgeHeight);
            if (cast.DryFoot(centre, true)) continue;
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(cell, cell, first, last, out float fraction, out Vector3 touch, out _) ||
                fraction >= nearest) continue;

            if (fraction == 0f && first.Radius == 0f)
            {
                var inside = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.4999f, .4999f, 1f));
                if (!AbilityPairSweep.Find(first, last, inside, inside, out _, out _, out _)) continue;
            }

            nearest = fraction;
            point = touch;
            phase = (cast.Local?.Wall(new Vector2Int(column, row)) ?? IsSolid(World.world.GetTile(column, row))) ? "叩雷墙挡" : "叩雷地面边界";
        }
        return nearest;
    }

    /// <summary>将触点到目标脚点的短线压到地面，用同一个方格查询挡墙。</summary>
    /// <param name="point">地图上的实际投影位置。</param>
    private static AbilityCapsule GroundPoint(Vector2 point) => new(0, point, point, 0f, null);

    /// <summary>识别原版的飞行、跳起及乘船等离开地皮的状态。</summary>
    /// <param name="actor">要核对脚位的原版人物。</param>
    private static bool IsGrounded(Actor actor) =>
        !actor.isInAir() && actor.position_height <= FootTolerance &&
        !actor.asset.is_boat && !actor.isInsideSomething();

    /// <summary>读取实际地图位置下的格子。</summary>
    /// <param name="map">本次施放所在的地图。</param>
    /// <param name="point">要读取的地图投影。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>由地块、覆盖层和原版建筑判定实心遮挡。</summary>
    /// <param name="tile">被雷面扫到的原版格子。</param>
    private static bool IsSolid(WorldTile tile) =>
        tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile?.top_type is { wall: true } or { block: true } || tile?.building?.isAlive() == true;

    /// <summary>实际能承载低雷面的地面，还须落在本次施放许可内。</summary>
    /// <param name="tile">当前格子，地图外为空。</param>
    /// <param name="scope">这次可选的世界范围许可。</param>
    private static bool IsOpen(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, liquid: false, lava: false } && !IsSolid(tile) &&
        scope?.Allows(AbilityId, tile) != false;

    internal static bool OpenAt(MapBox map, ConstructionWorldScope scope, Vector2 point) =>
        IsOpen(TileAt(map, point), scope);
}
