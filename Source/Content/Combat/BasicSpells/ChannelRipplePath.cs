using System;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>水脉的直线、浅水边界及贴水浪头。</summary>
/// <param name="map">本次所属的原版地图。</param>
/// <param name="scope">本次可选的地块许可。</param>
/// <param name="origin">施术者实际入水脚点。</param>
/// <param name="direction">点选确定的单位朝向。</param>
internal sealed class ChannelRipplePath(MapBox map, ConstructionWorldScope scope, Vector2 origin, Vector2 direction,
    Core.SubWorlds.Runtime.SubWorldCombat local = null)
{
    /// <summary>浪头的半宽、前后厚度及两侧向后弯的斜率。</summary>
    internal const float HalfWidth = .46f, FrontDepth = .30f, Bend = .43f;

    /// <summary>只碰距水面这么高以内的脚点，单位为格。</summary>
    internal const float FootHeight = .12f;

    /// <summary>实际出手点、传播朝向及两侧方向。</summary>
    internal readonly Vector2 Origin = origin, Direction = direction, Side = new(-direction.y, direction.x);

    /// <summary>哪一种实际边界截住了水脉。</summary>
    internal enum Edge { None, Bank, DeepWater, Map, Scope }

    /// <summary>按原版地块坐标取点，地图外返回空。</summary>
    /// <param name="map">本次地图。</param>
    /// <param name="point">地图平面上的位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>核对地图的真实浅水状态及本次任务许可。</summary>
    /// <param name="tile">脚点或射线碰到的地块。</param>
    /// <param name="scope">可选的任务范围。</param>
    internal static Edge Boundary(WorldTile tile, ConstructionWorldScope scope)
    {
        if (tile == null) return Edge.Map;
        if (!tile.Type.liquid || tile.Type.block || tile.Type.wall) return Edge.Bank;
        if (tile.main_type != TileLibrary.shallow_waters) return Edge.DeepWater;
        return scope?.Allows(ChannelRippleCast.AbilityId, tile) == false ? Edge.Scope : Edge.None;
    }

    /// <summary>沿本次实际方向取得浪头前端。</summary>
    /// <param name="distance">已传播的距离。</param>
    internal Vector2 At(float distance) => Origin + Direction * distance;

    /// <summary>找线段碰到的第一条非浅水边，包括只碰到的格角。</summary>
    /// <param name="from">已经抵达的位置。</param>
    /// <param name="to">本段在未受阻时的末端。</param>
    /// <param name="fraction">真实触边在本段的位置比例。</param>
    internal Edge BoundaryAt(Vector2 point) => local == null ? Boundary(TileAt(map, point), scope) :
        local.Wet(Vector2Int.FloorToInt(point)) ? Edge.None : Edge.Bank;

    internal Edge FirstEdge(Vector2 from, Vector2 to, out float fraction)
    {
        Edge edge = BoundaryAt(from);
        fraction = 0f;
        if (edge != Edge.None) return edge;

        Vector2 delta = to - from;
        int left = FirstCell(from.x, to.x), right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = FirstCell(from.y, to.y), top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        double nearest = 1d;
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, exit = nearest;
            if (!ClipCell(from, delta, column, row, ref enter, ref exit) || exit <= 0d) continue;
            Edge boundary = BoundaryAt(new Vector2(column, row));
            if (boundary == Edge.None) continue;
            edge = boundary;
            nearest = enter;
        }

        fraction = (float)nearest;
        return edge;
    }

    /// <summary>从中心线到这个像素或脚点也须是同一片实际浅水。</summary>
    /// <param name="point">待显示或接触的水面点。</param>
    /// <param name="along">此点在主方向的投影距离。</param>
    internal bool IsConnected(Vector2 point, float along) =>
        BoundaryAt(point) == Edge.None && FirstEdge(At(along), point, out _) == Edge.None;

    /// <summary>将移动脚点和浪头放在同一段时间里，先裁出碰撞时段，再找真正接入浅水的第一点。</summary>
    /// <param name="from">上一拍取得的脚点和高度。</param>
    /// <param name="to">当前拍取得的脚点和高度。</param>
    /// <param name="distance">上一拍浪头的传播距离。</param>
    /// <param name="travel">以本拍完整时间计算的浪头位移。</param>
    /// <param name="last">边界、最远范围或已有更早接触限定的最晚时点。</param>
    /// <param name="fraction">首次接触占本拍的比例。</param>
    internal bool TryTouch(Vector3 from, Vector3 to, float distance, float travel, float last, out float fraction)
    {
        fraction = 0f;
        Vector2 start = (Vector2)from - Origin, movement = to - from;
        float along = Vector2.Dot(start, Direction), across = Vector2.Dot(start, Side);
        float alongStep = Vector2.Dot(movement, Direction), acrossStep = Vector2.Dot(movement, Side);
        float back = distance - along, backStep = travel - alongStep;
        double enter = 0d, exit = last;
        if (!Clip(along, alongStep, 0d, ChannelRippleCast.Range, ref enter, ref exit) ||
            !Clip(across, acrossStep, -HalfWidth, HalfWidth, ref enter, ref exit) ||
            !Clip(from.z, to.z - from.z, 0d, FootHeight, ref enter, ref exit) ||
            !Clip(back, backStep, 0d, FrontDepth, ref enter, ref exit) ||
            !Clip(back + Bend * across, backStep + Bend * acrossStep, 0d, double.PositiveInfinity, ref enter, ref exit) ||
            !Clip(back - Bend * across, backStep - Bend * acrossStep, 0d, double.PositiveInfinity, ref enter, ref exit))
            return false;

        Vector2 first = (Vector2)from + movement * (float)enter;
        if (IsConnected(first, along + alongStep * (float)enter))
        {
            fraction = (float)enter;
            return true;
        }

        Vector2 end = (Vector2)from + movement * (float)exit;
        Vector2 centre = At(along), centreStep = Direction * alongStep;
        double nearest = double.PositiveInfinity;
        for (int row = Mathf.FloorToInt(Mathf.Min(first.y, end.y)); row <= Mathf.FloorToInt(Mathf.Max(first.y, end.y)); row++)
        for (int column = Mathf.FloorToInt(Mathf.Min(first.x, end.x)); column <= Mathf.FloorToInt(Mathf.Max(first.x, end.x)); column++)
        {
            if (!IsWetCell(column, row)) continue;
            double wetFrom = enter, wetTo = Math.Min(exit, nearest);
            if (!ClipCell(from, movement, column, row, ref wetFrom, ref wetTo)) continue;
            for (int centreRow = row - 1; centreRow <= row + 1; centreRow++)
            for (int centreColumn = column - 1; centreColumn <= column + 1; centreColumn++)
            {
                double connectedFrom = wetFrom, connectedTo = Math.Min(wetTo, nearest);
                if (!IsWetCell(centreColumn, centreRow) ||
                    !ClipCell(centre, centreStep, centreColumn, centreRow, ref connectedFrom, ref connectedTo) ||
                    !ClipSharedCorner(column, row, centreColumn, centreRow, along, alongStep,
                        ref connectedFrom, ref connectedTo)) continue;

                float inside = (float)((connectedFrom + connectedTo) * .5d);
                Vector2 wetFoot = (Vector2)from + movement * inside;
                if (IsConnected(wetFoot, along + alongStep * inside)) nearest = connectedFrom;
            }
        }

        if (double.IsPositiveInfinity(nearest)) return false;
        fraction = (float)nearest;
        return true;
    }

    /// <summary>浪头不足半格宽，中心与脚点斜跨相邻两格时只会从共用格角的一侧经过。</summary>
    /// <param name="column">脚点格的横坐标。</param>
    /// <param name="row">脚点格的纵坐标。</param>
    /// <param name="centreColumn">中心线格的横坐标。</param>
    /// <param name="centreRow">中心线格的纵坐标。</param>
    /// <param name="along">脚点原先在中心线上的投影距离。</param>
    /// <param name="alongStep">脚点在本拍沿中心线的位移量。</param>
    /// <param name="enter">可连到中心线的最早时点。</param>
    /// <param name="exit">可连到中心线的最晚时点。</param>
    private bool ClipSharedCorner(int column, int row, int centreColumn, int centreRow, float along, float alongStep,
        ref double enter, ref double exit)
    {
        if (column == centreColumn || row == centreRow) return true;
        bool acrossWet = IsWetCell(column, centreRow), forwardWet = IsWetCell(centreColumn, row);
        if (acrossWet == forwardWet) return acrossWet;

        Vector2 corner = new(Mathf.Max(column, centreColumn), Mathf.Max(row, centreRow));
        Vector2 wetMiddle = (acrossWet ? new Vector2(column, centreRow) : new Vector2(centreColumn, row)) +
            Vector2.one * .5f;
        float limit = Vector2.Dot(corner - Origin, Direction);
        return Vector2.Dot(wetMiddle - corner, Direction) > 0f
            ? Clip(along, alongStep, limit, double.PositiveInfinity, ref enter, ref exit)
            : Clip(along, alongStep, double.NegativeInfinity, limit, ref enter, ref exit);
    }

    /// <summary>取得指定格仍可通过的实际状态。</summary>
    /// <param name="column">地图横坐标。</param>
    /// <param name="row">地图纵坐标。</param>
    private bool IsWetCell(int column, int row) => BoundaryAt(new Vector2(column, row)) == Edge.None;

    /// <summary>反向触到格边时把边外一格纳入检查，平行时沿原版坐标所归地块走。</summary>
    /// <param name="from">这一轴的起点。</param>
    /// <param name="to">这一轴的终点。</param>
    private static int FirstCell(float from, float to) =>
        from == to ? Mathf.FloorToInt(from) : Mathf.CeilToInt(Mathf.Min(from, to)) - 1;

    /// <summary>在两个轴上共同裁出位于该地块的时间段。</summary>
    /// <param name="from">脚点或水脉的起点。</param>
    /// <param name="delta">这段的总位移。</param>
    /// <param name="column">地图横坐标。</param>
    /// <param name="row">地图纵坐标。</param>
    /// <param name="enter">已知最早进入时点。</param>
    /// <param name="exit">已知最晚离开时点。</param>
    private static bool ClipCell(Vector2 from, Vector2 delta, int column, int row, ref double enter, ref double exit) =>
        Clip(from.x, delta.x, column, column + 1d, ref enter, ref exit) &&
        Clip(from.y, delta.y, row, row + 1d, ref enter, ref exit);

    /// <summary>求匀速变化的一个量落在闭区间内的时段。</summary>
    /// <param name="from">起始值。</param>
    /// <param name="delta">整段变化量。</param>
    /// <param name="lower">允许的最小值。</param>
    /// <param name="upper">允许的最大值。</param>
    /// <param name="enter">已知最早进入时点。</param>
    /// <param name="exit">已知最晚离开时点。</param>
    private static bool Clip(double from, double delta, double lower, double upper, ref double enter, ref double exit)
    {
        if (delta == 0d) return from >= lower && from <= upper && enter <= exit;
        double begin = (lower - from) / delta, end = (upper - from) / delta;
        enter = Math.Max(enter, Math.Min(begin, end));
        exit = Math.Min(exit, Math.Max(begin, end));
        return enter <= exit;
    }
}
