using System;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>沿原来的抛物线区分挡面、越界和真正触地。</summary>
    internal sealed partial class WaterOrbCast
    {
        /// <summary>用于拦截的水团半径、原版墙的挡面高度和扫掠步幅。</summary>
        internal const float BodyRadius = .30f, FlightStep = .04f;

        /// <summary>原版墙的挡面高度。</summary>
        private const float WallHeight = 1.35f;

        /// <summary>水团沿原抛物线飞行时最低点的位置和离地高度。</summary>
        /// <param name="flight">从离手到落地的飞行比例。</param>
        private Vector3 TipAt(float flight) => TipAt(new Vector3(origin.x, origin.y, launchHeight), landing, flight);

        /// <summary>按出手点和落点求原抛物线上水团底部的位置。</summary>
        /// <param name="launch">水团底部的出手位置。</param>
        /// <param name="aim">锁定的地面点。</param>
        /// <param name="flight">从离手到落地的飞行比例。</param>
        internal static Vector3 TipAt(Vector3 launch, Vector2 aim, float flight)
        {
            Vector2 foot = Vector2.Lerp(launch, aim, flight);
            return new Vector3(foot.x, foot.y, (launch.z + 4f * ArcLift * flight) * (1f - flight));
        }

        /// <summary>先比较本段的地图边界与墙，再取更早的敌方屏障。挡下时沿真实触点收住。</summary>
        /// <param name="from">上一拍已确认的飞行比例。</param>
        /// <param name="to">本拍预计到达的飞行比例。</param>
        private bool SweepFlight(float from, float to)
        {
            float previous = from;
            while (from < to)
            {
                float end = Mathf.Min(from + FlightStep, to);
                Vector3 next = TipAt(end);
                float first = FirstTileStop(Map, Allows, flightTip, next, BodyRadius, out bool outside, out Vector3 point);
                Vector3 rise = Vector3.forward * BodyRadius;
                if (ConstructedAbilityService.FindFlightBarrier(flightTip + rise, next + rise, BodyRadius,
                        kingdom, sourceId, damage.Damage, first, out float at, out Vector3 hit, out Action confirm))
                {
                    confirm();
                    first = at;
                    point = hit;
                    outside = false;
                }

                if (first <= 1f)
                {
                    blockedAt = from == previous && first == 0f
                        ? time : releasedAt + FlightTime * Mathf.Lerp(from, end, first);
                    blockedPoint = point;
                    Report(outside ? "水弹越界" : "水弹受阻", point, blockedAt, direction,
                        kind: outside ? EffectEventKind.Interrupted : EffectEventKind.Clash, height: point.z);
                    if (outside) Cancel();
                    else drawing.Blocked(point, direction, 0f);
                    return true;
                }

                flightTip = next;
                from = end;
            }
            return false;
        }

        /// <summary>以水团前后位置检查墙面，地块许可按水团脚下的投影判断。</summary>
        /// <param name="map">当前施放所属的世界。</param>
        /// <param name="allows">判断投影是否在本次作用许可范围内。</param>
        /// <param name="from">上一位置的最低点。</param>
        /// <param name="to">预计下一位置的最低点。</param>
        /// <param name="radius">用来判定撞墙的水团半径。</param>
        /// <param name="outside">最早挡住水团的是地图或任务边界。</param>
        /// <param name="point">实际的边界点或墙面触点。</param>
        internal static float FirstTileStop(MapBox map, Func<Vector2, bool> allows, Vector3 from, Vector3 to,
            float radius, out bool outside, out Vector3 point)
        {
            outside = false;
            point = default;
            float first = float.PositiveInfinity;
            Vector3 rise = Vector3.forward * radius;
            var start = new AbilityCapsule(0, from + rise, from + rise, radius, null);
            var end = new AbilityCapsule(0, to + rise, to + rise, radius, null);
            Bounds bounds = AbilityContactIndex.Swept(start, end);
            for (int row = Mathf.FloorToInt(bounds.min.y); row <= Mathf.FloorToInt(bounds.max.y); row++)
            for (int column = Mathf.FloorToInt(bounds.min.x); column <= Mathf.FloorToInt(bounds.max.x); column++)
            {
                WorldTile tile = map.GetTile(column, row);
                Vector3 centre = new(column + .5f, row + .5f, 0f);
                if (tile == null || !allows(new Vector2(column, row)))
                {
                    if (!EntersTile(from, to, column, row, out float entry) || entry > first) continue;
                    first = entry;
                    point = Vector3.Lerp(from, to, entry);
                    outside = true;
                }
                else if (tile.Type is { block: true } or { wall: true } ||
                         tile.top_type is { block: true } or { wall: true })
                {
                    centre.z = WallHeight * .5f;
                    var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, centre.z));
                    if (!AbilityPairSweep.Find(start, end, wall, wall, out float at, out _, out _) || at >= first)
                        continue;
                    first = at;
                    AbilityBoxContact.Distance(start, end, wall, wall, at, out _, out point);
                    outside = false;
                }
            }
            if (first >= 1f && !allows(to))
            {
                outside = true;
                point = to;
                return 1f;
            }
            return first;
        }

        /// <summary>取投影在指定地格里实际走过的时段，排除只擦到格角的情况。</summary>
        /// <param name="from">投影起点。</param>
        /// <param name="to">投影终点。</param>
        /// <param name="column">地格横坐标。</param>
        /// <param name="row">地格纵坐标。</param>
        /// <param name="entry">进入地格时走过的比例。</param>
        private static bool EntersTile(Vector2 from, Vector2 to, int column, int row, out float entry)
        {
            entry = 0f;
            float exit = 1f;
            return ClipTileAxis(from.x, to.x - from.x, column, ref entry, ref exit) &&
                   ClipTileAxis(from.y, to.y - from.y, row, ref entry, ref exit) && entry < exit;
        }

        /// <summary>把当前经过的时段限制在这一格的一条轴上。</summary>
        /// <param name="start">投影在该轴上的起点。</param>
        /// <param name="delta">投影在该轴上走过的距离。</param>
        /// <param name="tile">地格在该轴上的坐标。</param>
        /// <param name="entry">已有的进入比例。</param>
        /// <param name="exit">已有的离开比例。</param>
        private static bool ClipTileAxis(float start, float delta, int tile, ref float entry, ref float exit)
        {
            if (delta == 0f) return Mathf.FloorToInt(start) == tile;
            float near = (tile - start) / delta, far = (tile + 1f - start) / delta;
            entry = Mathf.Max(entry, Mathf.Min(near, far));
            exit = Mathf.Min(exit, Mathf.Max(near, far));
            return entry < exit;
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>水弹与真实屏障沿用共同的接触形状和容量。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>只取先于其他挡面的最近一面敌方屏障，实际相撞时才扣容量。</summary>
        /// <param name="from">水团前一位置及离地高度。</param>
        /// <param name="to">水团下一位置及离地高度。</param>
        /// <param name="radius">水团用于接触的半径。</param>
        /// <param name="kingdom">出手阵营。</param>
        /// <param name="source">出手人物编号。</param>
        /// <param name="force">这发水弹的作用量。</param>
        /// <param name="limit">碰到其他挡面时走过的本段比例。</param>
        /// <param name="fraction">撞屏障时走过的本段比例。</param>
        /// <param name="point">屏障表面实际触点及离地高度。</param>
        /// <param name="confirm">实际撞上时扣除屏障容量的操作。</param>
        internal static bool FindFlightBarrier(Vector3 from, Vector3 to, float radius, Kingdom kingdom, long source,
            float force, float limit, out float fraction, out Vector3 point, out Action confirm)
        {
            fraction = float.PositiveInfinity;
            point = default;
            confirm = null;
            Vector3 start = BarrierWorldPoint(from), end = BarrierWorldPoint(to);
            var before = new AbilityCapsule(0, start, start, radius, null);
            var after = new AbilityCapsule(0, end, end, radius, null);
            BarrierContact wall = default;
            bool hasLegacy = barriers.Count != 0 && FindBarrier(before, after, kingdom, source, null, false, out wall,
                out fraction, out point, out _) && fraction < limit;
            Actor actor = source == 0 ? null : World.world.units.get(source);
            if (WorldSpellCast.FindBarrier(actor, source, kingdom, from, to, radius, out var newWall) &&
                newWall.Fraction < (hasLegacy ? fraction : limit))
            {
                fraction = newWall.Fraction;
                point = newWall.Point;
                confirm = () => newWall.Confirm(force);
                return true;
            }
            if (!hasLegacy) return false;
            Vector3 worldPoint = point;
            confirm = () => ConsumeBarrier(wall, force, worldPoint);
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            return true;
        }
    }
}
