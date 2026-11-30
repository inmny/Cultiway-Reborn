using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SandJawsCast
{
    /// <summary>砂板的地面轮廓，前三段向内收成略带斜角的长边。</summary>
    internal const float Nose = .40f;
    internal static readonly Vector2[] Floor =
    [
        new(-.38f, -.60f), new(-.14f, -.83f), new(.24f, -.78f), new(.39f, -.25f),
        new(Nose, .26f), new(.23f, .77f), new(-.21f, .81f), new(-.36f, .53f)
    ];

    /// <summary>只有扣入槽口的一沿参与触脚，外侧厚根仍参与挡墙。</summary>
    private static readonly Vector2[] Lip =
    [
        new(.14f, -.73f), Floor[2], Floor[3], Floor[4], Floor[5], new(.12f, .70f)
    ];

    /// <summary>脚掌的贴地范围很小。板体高度用于挡面，触脚只读地面。</summary>
    private const float FootRadius = .052f, GroundTolerance = .02f, BodyHeight = .32f;

    /// <summary>一扇砂板的固定轴、真实位置和实际停止资料。</summary>
    /// <param name="release">这扇板开始滑动的时刻。</param>
    internal sealed class Board(float release, float width)
    {
        /// <summary>起划时刻以及完整划动抵达槽口的时刻。</summary>
        internal readonly float Release = release;
        internal readonly float Width = width;
        internal float End => Release + Stroke;

        /// <summary>由外向内的方向、板长方向与真实地面中心。</summary>
        internal Vector2 Inward, Along, Position;

        /// <summary>实撞后的表面、回砂方向与停时。起砂前被占的板没有成形。</summary>
        internal Vector2 BlockPoint, Away;
        internal float Stopped = -1f;
        internal bool NeverFormed;

        /// <summary>在槽口外沿固定各自的独立起点。</summary>
        /// <param name="slot">点选的槽口。</param>
        /// <param name="along">砂板的长边方向。</param>
        /// <param name="inward">砂板趋向槽口的方向。</param>
        internal void Set(Vector2 slot, Vector2 along, Vector2 inward)
        {
            Inward = inward;
            Along = along;
            Position = slot - inward * Outside;
        }

        /// <summary>从板的局部横、纵坐标求地面偏移，供画法使用。</summary>
        /// <param name="local">横向朝槽口，纵向沿板长。</param>
        internal Vector2 Offset(Vector2 local) => Inward * local.x + Along * (local.y * Width);

        /// <summary>用同一地面轮廓生成板体或板缘的有限厚度形状。</summary>
        /// <param name="position">实际地面中心。</param>
        /// <param name="edgeOnly">是否只求能够卷到脚掌的内沿。</param>
        internal AbilityCapsule Shape(Vector2 position, bool edgeOnly = false)
        {
            float halfHeight = edgeOnly ? GroundTolerance : BodyHeight * .5f;
            Vector3 middle = new(position.x, position.y, edgeOnly ? 0f : halfHeight);
            var frame = Matrix4x4.identity;
            frame.SetColumn(0, (Vector3)Inward);
            frame.SetColumn(1, Vector3.forward * halfHeight);
            frame.SetColumn(2, (Vector3)(Along * Width));
            frame.SetColumn(3, new Vector4(middle.x, middle.y, middle.z, 1f));
            return new AbilityCapsule(0, middle, middle, 0f, null,
                prism: new AbilityPrism(edgeOnly ? Lip : Floor, frame));
        }
    }

    /// <summary>一扇真实内沿第一次卷到脚时的位置与时点。</summary>
    /// <param name="board">卷到人物的砂板。</param>
    /// <param name="point">实际触脚位置。</param>
    /// <param name="time">沿各自轨迹求出的接触时点。</param>
    /// <param name="target">卷到的人物编号。</param>
    internal readonly struct Touch(Board board, Vector2 point, float time, long target)
    {
        /// <summary>碰到的是哪一扇、哪一双脚，以及发生的时点。</summary>
        internal readonly Board Board = board;
        internal readonly Vector2 Point = point;
        internal readonly float Time = time;
        internal readonly long Target = target;

        /// <summary>跨两扇比较真实时间，同点再按人物编号排序。</summary>
        /// <param name="other">另一处候选触脚。</param>
        internal bool Precedes(in Touch other) =>
            Target != 0 && (other.Target == 0 || Time < other.Time || Time == other.Time && Target < other.Target);
    }

    /// <summary>采集各个敌人的实际脚位，跳跃、飞行和跟着载具走的人不参与。</summary>
    /// <param name="output">用来保存这一帧的脚位表。</param>
    private void ReadFeet(Dictionary<long, Vector2> output)
        => ReadFeet(slot, width, enemies, output, targets);

    internal static void ReadFeet(Vector2 slot, float width, CombatTargeting.CastEnemies enemies,
        Dictionary<long, Vector2> output, SpellPatternTargets targets = null)
    {
        output.Clear();
        float reach = Mathf.Max(2.5f, new Vector2(Outside + Nose, .83f * width).magnitude + FootRadius);
        foreach (Actor actor in CombatTargeting.EnemiesAround(slot, reach, enemies))
        {
            if (targets?.CanAffect(actor.id) != false && !actor.isInAir() && !actor.isFlying() &&
                !actor.isInsideSomething() && !actor.asset.is_boat &&
                actor.position_height <= GroundTolerance && actor.move_jump_offset.y <= GroundTolerance)
                output[actor.id] = actor.current_position;
        }
    }

    /// <summary>先按整个板体找挡面，再用截短前的同一时间线试内沿与脚掌。</summary>
    /// <param name="board">正在推进的一扇砂板。</param>
    /// <param name="from">本段起始时点。</param>
    /// <param name="to">本段预计结束时点。</param>
    /// <param name="elapsed">当前帧采集脚位的时点。</param>
    private Touch Sweep(Board board, float from, float to, float elapsed)
    {
        Vector2 start = board.Position;
        float reach = Mathf.Lerp(Outside, Inside, Mathf.InverseLerp(board.Release, board.End, to));
        Vector2 end = slot - board.Inward * reach;
        var startShape = board.Shape(start);
        var endShape = board.Shape(end);
        float block = FirstBlock(board, startShape, endShape, out Vector2 point, out Vector2 away,
            out long tileId, out string phase);
        Touch touch = contact.Target != 0 || to <= board.Release ? default :
            FirstFoot(board, start, end, from, to, elapsed, block);
        board.Position = Vector2.Lerp(start, end, Mathf.Min(1f, block));
        if (phase != null)
        {
            board.Stopped = Mathf.Lerp(from, to, block);
            board.BlockPoint = point;
            board.Away = away;
            board.NeverFormed = to == 0f;
            Report(phase, point, board.Stopped, board.Inward, tileId,
                kind: phase == "砂铰到地界" ? EffectEventKind.WorldResult : EffectEventKind.Clash);
        }
        return touch;
    }

    /// <summary>查真实地块和敌方挡面，记下首个表面以及落砂可以退回的方向。</summary>
    /// <param name="board">被挡的一扇。</param>
    /// <param name="from">开始处的整个板体。</param>
    /// <param name="to">计划到达处的板体。</param>
    /// <param name="point">实际挡面上的触点。</param>
    /// <param name="away">从表面朝空地的一侧。</param>
    /// <param name="tileId">挡路的格号，独立屏障为零。</param>
    /// <param name="phase">区分墙、屏障和干地边界的现场记录。</param>
    private float FirstBlock(Board board, in AbilityCapsule from, in AbilityCapsule to, out Vector2 point,
        out Vector2 away, out long tileId, out string phase)
        => FirstBlock(Map, order.WorldScope, AbilityId, kingdom, sourceId, board, from, to,
            out point, out away, out tileId, out phase);

    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, string ability, Kingdom kingdom,
        long source, Board board, in AbilityCapsule from, in AbilityCapsule to, out Vector2 point,
        out Vector2 away, out long tileId, out string phase)
    {
        float first = float.PositiveInfinity;
        point = default;
        away = -board.Inward;
        tileId = 0;
        phase = null;
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Vector3 low = bounds.min, high = bounds.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (IsDry(tile) && scope?.Allows(ability, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var solid = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(from, to, solid, solid, out float at, out Vector3 touch, out _) ||
                at >= first) continue;

            Vector2 edge = (Vector2)(touch - centre);
            away = Mathf.Abs(edge.x) >= Mathf.Abs(edge.y)
                ? new Vector2(edge.x < 0f ? -1f : 1f, 0f)
                : new Vector2(0f, edge.y < 0f ? -1f : 1f);
            point = (Vector2)centre + new Vector2(
                away.x == 0f ? Mathf.Clamp(edge.x, -.5f, .5f) : away.x * .5f,
                away.y == 0f ? Mathf.Clamp(edge.y, -.5f, .5f) : away.y * .5f);
            first = at;
            tileId = tile?.tile_id ?? 0;
            phase = IsSolid(tile) ? "砂铰墙挡" : "砂铰到地界";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(from, to, kingdom, source,
                out float barrier, out Vector3 surface) && barrier < first)
        {
            first = barrier;
            point = surface;
            away = -board.Inward;
            tileId = 0;
            phase = "砂铰屏障挡";
        }
        return first;
    }

    /// <summary>比较板缘与移动中脚位的真实首触，到达挡面及之后的接触留给挡面。</summary>
    /// <param name="board">当前砂板。</param>
    /// <param name="start">实际起点。</param>
    /// <param name="end">未截短的末点。</param>
    /// <param name="from">本段起始时点。</param>
    /// <param name="to">本段结束时点。</param>
    /// <param name="elapsed">本帧采脚的时点。</param>
    /// <param name="block">挡面在本段中的比例。</param>
    private Touch FirstFoot(Board board, Vector2 start, Vector2 end, float from, float to, float elapsed, float block)
        => FirstFoot(Map, order.WorldScope, AbilityId, board, start, end, from, to,
            Mathf.InverseLerp(time, elapsed, from), Mathf.InverseLerp(time, elapsed, to), to == elapsed,
            previousFeet, feet, block);

    internal static Touch FirstFoot(MapBox map, ConstructionWorldScope scope, string ability, Board board,
        Vector2 start, Vector2 end, float from, float to, float feetFrom, float feetTo, bool measuredAtEnd,
        Dictionary<long, Vector2> previousFeet, Dictionary<long, Vector2> feet, float block)
    {
        if (block <= 0f) return default;
        var first = board.Shape(start, edgeOnly: true);
        var last = board.Shape(end, edgeOnly: true);
        Bounds area = AbilityContactIndex.Swept(first, last);
        Touch best = default;
        foreach (var pair in feet)
        {
            Vector2 current = pair.Value;
            if (!previousFeet.TryGetValue(pair.Key, out Vector2 previous))
            {
                if (!measuredAtEnd || block <= 1f) continue;
                if (OpenAt(map, scope, ability, current) && AbilityPairSweep.Find(last, last, Foot(current), Foot(current),
                        out _, out Vector3 landed, out _))
                {
                    var touch = new Touch(board, landed, to, pair.Key);
                    if (touch.Precedes(best)) best = touch;
                }
                continue;
            }

            var before = Foot(Vector2.Lerp(previous, current, feetFrom));
            var after = Foot(Vector2.Lerp(previous, current, feetTo));
            if (!area.Intersects(AbilityContactIndex.Swept(before, after)) ||
                !AbilityPairSweep.FindWithin(first, last, before, after, 0f, Mathf.Min(block, 1f), block,
                    out float at, out Vector3 point, out _) ||
                !OpenAt(map, scope, ability, Vector3.Lerp(before.A, after.A, at))) continue;
            var candidate = new Touch(board, point, Mathf.Lerp(from, to, at), pair.Key);
            if (candidate.Precedes(best)) best = candidate;
        }
        return best;
    }

    /// <summary>把脚掌放在原版脚位的贴地高度上。</summary>
    /// <param name="position">实际地图脚位。</param>
    private static AbilityCapsule Foot(Vector2 position) => new(0, position, position, FootRadius, null);

    /// <summary>核对触脚的位置也落在获准的干地上。</summary>
    /// <param name="position">接触时刻的人物位置。</param>
    private bool OpenAt(Vector2 position)
        => OpenAt(Map, order.WorldScope, AbilityId, position);

    internal static bool OpenAt(MapBox map, ConstructionWorldScope scope, string ability, Vector2 position)
    {
        WorldTile tile = TileAt(map, position);
        return IsDry(tile) && scope?.Allows(ability, tile) != false;
    }

    /// <summary>从实际地图位置找原版地块。</summary>
    /// <param name="map">本次施放所在的地图。</param>
    /// <param name="position">需要核对的位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 position) =>
        map?.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));

    /// <summary>真正的挡格来自原版硬地形、墙或实际建筑。</summary>
    /// <param name="tile">当前的原版地块。</param>
    private static bool IsSolid(WorldTile tile) =>
        tile?.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile?.top_type is { block: true } or { wall: true } || tile?.building?.isAlive() == true;

    /// <summary>两扇只能停留在原版干地。</summary>
    /// <param name="tile">要确认的地块。</param>
    private static bool IsDry(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false } && !IsSolid(tile);
}
