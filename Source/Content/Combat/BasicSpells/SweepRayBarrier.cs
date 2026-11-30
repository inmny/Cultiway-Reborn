using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills
{
    /// <summary>转辉与其他招式共用已经确认的三维屏障。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>附近有三维屏障时，画面沿用正式的屏障碰撞规则。</summary>
        internal static bool HasSweepRayBarrierNear(Vector2 centre, float radius)
        {
            barrierIndex.QueryPlane(centre, radius, barrierCandidates);
            foreach (int index in barrierCandidates)
            {
                BarrierContact barrier = barriers[index];
                if (BarrierLive(barrier) && barrier.Running.Cast.Plan.Id != WaterVeilCast.BarrierId) return true;
            }
            return false;
        }

        /// <summary>用本次刃向查最近的敌方屏障，供裁刃和验证通路。</summary>
        /// <param name="from">原版地表坐标中的射线起点。</param>
        /// <param name="to">原版地表坐标中的射线终点。</param>
        /// <param name="kingdom">本次攻击的阵营。</param>
        /// <param name="actorId">施术者编号。</param>
        /// <param name="fraction">撞到正式屏障时截住的距离比例。</param>
        internal static bool TryClipSweepRay(Vector3 from, Vector3 to, Kingdom kingdom, long actorId, out float fraction)
        {
            fraction = 1f;
            if (barriers.Count == 0) return false;
            from = BarrierWorldPoint(from);
            to = BarrierWorldPoint(to);
            return FindBarrier(new AbilityCapsule(0, from, from, 0f, null), new AbilityCapsule(0, to, to, 0f, null),
                kingdom, actorId, null, false, out _, out fraction, out _, out _);
        }
    }
}

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>扇区的连续转角、低位刃体和地面遮挡。</summary>
    internal sealed partial class SweepRayCast
    {
        /// <summary>取相对瞄准方向的地图轴，角度随人物左右镜像。</summary>
        /// <param name="angle">从瞄准方向量起的角度。</param>
        private Vector2 Axis(float angle) => Axis(forward, sweepSide, angle);

        internal static Vector2 Axis(Vector2 forward, float sweepSide, float angle) =>
            Quaternion.AngleAxis(angle * sweepSide, Vector3.forward) * (Vector3)forward;

        /// <summary>当前实际刃向及墙格或屏障截住后的长度。</summary>
        /// <param name="at">施放后的世界秒数。</param>
        private Edge EdgeAt(float at)
        {
            Vector2 axis = Axis(Mathf.Lerp(-sweepHalfAngle, sweepHalfAngle, Mathf.InverseLerp(ReleaseAt, recovery, at)));
            return new Edge(axis, ObstructedReach(axis, sweepReach));
        }

        /// <summary>让共用扫边沿脚下转动，刃尖最远处包含边缘宽度。</summary>
        /// <param name="edge">该时点的真实刃向和截断距离。</param>
        private AbilityCapsule Boundary(Edge edge) => Boundary(pivot, edge);

        internal static AbilityCapsule Boundary(Vector3 pivot, Edge edge)
        {
            float radius = Mathf.Clamp((edge.Reach - StartAt) * .5f, 0f, EdgeRadius);
            var pose = new AbilitySweepPose(pivot, Quaternion.AngleAxis(
                Mathf.Atan2(edge.Direction.y, edge.Direction.x) * Mathf.Rad2Deg, Vector3.forward));
            return new AbilityCapsule(0, pivot + (Vector3)edge.Direction * StartAt,
                pivot + (Vector3)edge.Direction * Mathf.Max(StartAt, edge.Reach - radius), radius, null, sweepPose: pose);
        }

        /// <summary>从共享脚下转轴量到这一拍的最远触点。</summary>
        /// <param name="edge">截短后的刃。</param>
        private Vector2 At(Edge edge) => (Vector2)pivot + edge.Direction * edge.Reach;

        /// <summary>取前方最先碰到的硬地格或三维敌方屏障。墙角也可以挡光。</summary>
        /// <param name="direction">当前位置的单位刃向。</param>
        /// <param name="reach">本次检查的最远距离。</param>
        private float ObstructedReach(Vector2 direction, float reach) =>
            ObstructedReach(pivot, direction, reach, Map, TileAllows, attackKingdom, Source.id);

        internal static float ObstructedReach(Vector3 pivot, Vector2 direction, float reach, MapBox map,
            Func<WorldTile, bool> allowed, Kingdom kingdom, long caster)
        {
            Vector2 delta = direction * reach;
            Vector2 end = (Vector2)pivot + delta;
            int left = Mathf.CeilToInt(Mathf.Min(pivot.x, end.x)) - 1, right = Mathf.FloorToInt(Mathf.Max(pivot.x, end.x));
            int bottom = Mathf.CeilToInt(Mathf.Min(pivot.y, end.y)) - 1, top = Mathf.FloorToInt(Mathf.Max(pivot.y, end.y));
            float first = 1f;
            for (int row = bottom; row <= top; row++)
            for (int column = left; column <= right; column++)
            {
                if (allowed(map.GetTile(column, row))) continue;
                float enter = 0f, leave = 1f;
                if (ClipAxis(pivot.x, delta.x, column, ref enter, ref leave) &&
                    ClipAxis(pivot.y, delta.y, row, ref enter, ref leave) && leave > 0f)
                    first = Mathf.Min(first, enter);
            }

            reach *= first;
            if (reach > 0f && ConstructedAbilityService.TryClipSweepRay(pivot, pivot + (Vector3)direction * reach,
                    kingdom, caster, out float fraction))
                reach *= fraction;
            return reach;
        }

        /// <summary>并入线段落在该格一轴的时间范围。共用扬砂的格角规则。</summary>
        /// <param name="start">本轴的起点。</param>
        /// <param name="delta">本轴的偏移。</param>
        /// <param name="cell">地格的较小边。</param>
        /// <param name="enter">两轴已知的最晚进入比例。</param>
        /// <param name="leave">两轴已知的最早离开比例。</param>
        private static bool ClipAxis(float start, float delta, int cell, ref float enter, ref float leave)
        {
            if (delta == 0f) return start >= cell && start <= cell + 1f;
            float near = (cell - start) / delta, far = (cell + 1f - start) / delta;
            enter = Mathf.Max(enter, Mathf.Min(near, far));
            leave = Mathf.Min(leave, Mathf.Max(near, far));
            return enter <= leave;
        }

        /// <summary>取得已知位置正下方的原版地图格。</summary>
        /// <param name="point">实际接触或人物的位置。</param>
        private static WorldTile TileAt(MapBox map, Vector2 point) =>
            map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        /// <summary>允许通过开放地格，并按本次任务的真实许可裁边。</summary>
        /// <param name="tile">当前路径经过的地块。</param>
        private bool TileAllows(WorldTile tile) => tile?.Type is { block: false, wall: false } &&
            tile.top_type?.wall != true && tile.building?.isAlive() != true &&
            order.WorldScope?.Allows(AbilityId, tile) != false;
    }
}
