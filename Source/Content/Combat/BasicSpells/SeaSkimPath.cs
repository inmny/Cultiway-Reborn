using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版水线两侧放置同一个水梭，用梭体扫出最早的挡面。</summary>
/// <param name="map">本次施放所属的原版地图。</param>
/// <param name="scope">本次施放的地块许可。</param>
/// <param name="origin">施术者出手时在浅水里的位置。</param>
/// <param name="aim">玩家点选的位置。</param>
/// <param name="widthScale">梭面横向展开的倍率。</param>
internal sealed class SeaSkimPath(MapBox map, ConstructionWorldScope scope, Vector2 origin, Vector2 aim, float widthScale)
{
    /// <summary>水线是原版地面相对高度零，梭体在水线上下各占相同的厚度。</summary>
    internal const float HalfHeight = .11f, Length = 1.02f, TailAtRelease = .14f, HalfWidth = .19f;
    internal const float FullyFormedAt = Length - TailAtRelease;

    /// <summary>从梭尖量到梭尾的闭合轮廓，横截面先撑开再缩回水线。</summary>
    private static readonly Vector2[] Outline =
    {
        new(0f, 0f), new(.18f, -.72f), new(.43f, -1f), new(.75f, -.58f), new(1f, 0f),
        new(.75f, .58f), new(.43f, 1f), new(.18f, .72f)
    };

    /// <summary>把判定用的前半段轮廓交给水梭画层，另一半与之对称。</summary>
    internal static Vector2 WidthProfilePoint(int index) => Outline[index];

    /// <summary>出手点、固定来向及点选长度。</summary>
    internal readonly Vector2 Origin = origin, Forward = (aim - origin).normalized;
    internal readonly float Reach = Vector2.Distance(origin, aim);

    /// <summary>沿水面横过梭体的方向。</summary>
    internal Vector2 Side => new(-Forward.y, Forward.x);

    /// <summary>展开更宽的梭面会减慢推进。</summary>
    internal readonly float Speed = SeaSkimCast.Speed / Mathf.Sqrt(widthScale);

    /// <summary>描述最早接触到的岸、断水或实体。</summary>
    /// <param name="at">挡面在本段的相遇进度。</param>
    /// <param name="point">实际相碰的位置。</param>
    /// <param name="away">从挡面退回水边的方向。</param>
    /// <param name="phase">用于记录本次阻挡的名字。</param>
    internal readonly struct Stop(float at, Vector3 point, Vector2 away, string phase)
    {
        /// <summary>挡面在本段的相遇进度。</summary>
        internal readonly float At = at;
        /// <summary>实际相碰的位置。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>退回水边的方向。</summary>
        internal readonly Vector2 Away = away;
        /// <summary>实录所用的阻挡名字。</summary>
        internal readonly string Phase = phase;
    }

    /// <summary>从实际世界坐标取原版地格。</summary>
    /// <param name="point">要查询的平面点。</param>
    internal WorldTile TileAt(Vector2 point) => map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>刚好能托住梭体或尾涡的原版浅水。</summary>
    /// <param name="point">实际水面位置。</param>
    internal bool IsWater(Vector2 point) => Obstruction(TileAt(point)) == null;

    /// <summary>确认巨相的白浪终点仍在真实干岸格。</summary>
    /// <param name="point">岸边的实际位置。</param>
    internal bool IsDryBank(Vector2 point) => Obstruction(TileAt(point)) == "割沫破岸";

    /// <summary>按实际梭尖离出手点的距离取位置。</summary>
    /// <param name="distance">梭尖已经走过的距离。</param>
    internal Vector2 Front(float distance) => Origin + Forward * distance;

    /// <summary>水梭从出手点抽长，到完整长度后保持体积。</summary>
    /// <param name="distance">梭尖已经走过的距离。</param>
    internal static float BodyLength(float distance) => Mathf.Min(Length, TailAtRelease + distance);

    /// <summary>水梭的横向厚度与出手成形同步。</summary>
    /// <param name="length">当前梭长。</param>
    internal float BodyWidth(float length) => widthScale * Mathf.Lerp(.095f, HalfWidth,
        (length - TailAtRelease) / FullyFormedAt);

    /// <summary>从实际岸面退回相邻水格。两格仍需分别是干岸和本次能承托水梭的浅水。</summary>
    /// <param name="stop">水梭实际撞到的岸面。</param>
    /// <param name="water">接续取用的浅水格中心。</param>
    internal bool TryBankWater(in Stop stop, out Vector2 water)
    {
        Vector2 face = stop.Point;
        Vector2 inside = face + stop.Away * .02f;
        water = new Vector2(Mathf.Floor(inside.x) + .5f, Mathf.Floor(inside.y) + .5f);
        return IsWater(water) && Obstruction(TileAt(water - stop.Away)) == "割沫破岸";
    }

    /// <summary>确认触敌处横向散开的水花实际能够碰到近旁干岸，沿途离开浅水就收住。</summary>
    /// <param name="contact">泳敌实际受击的水面位置。</param>
    /// <param name="bank">岸上接续可用的贴岸落点。</param>
    internal bool TryHitBank(Vector2 contact, out Vector2 bank)
    {
        bool leftOpen = true, rightOpen = true;
        for (int step = 1; step <= 12; step++)
        {
            Vector2 left = contact - Side * (step / 16f);
            Vector2 right = contact + Side * (step / 16f);
            string leftStop = leftOpen ? Obstruction(TileAt(left)) : null;
            string rightStop = rightOpen ? Obstruction(TileAt(right)) : null;
            if (leftStop == "割沫破岸" || rightStop == "割沫破岸")
            {
                bank = leftStop == "割沫破岸" ? left : right;
                return true;
            }
            leftOpen &= leftStop == null;
            rightOpen &= rightStop == null;
            if (!leftOpen && !rightOpen) break;
        }
        bank = default;
        return false;
    }

    /// <summary>给画层取某一横截面的边缘，沿用接触所用的同一轮廓。</summary>
    /// <param name="back">从梭尖到梭尾的比例。</param>
    internal static float WidthAt(float back)
    {
        for (int edge = 1; edge <= 4; edge++)
            if (back <= Outline[edge].x)
                return -Mathf.Lerp(Outline[edge - 1].y, Outline[edge].y,
                    Mathf.InverseLerp(Outline[edge - 1].x, Outline[edge].x, back));
        return 0f;
    }

    /// <summary>用原版人物共用的三维接触入口表示水梭的真实厚度。</summary>
    /// <param name="distance">梭尖已经走过的距离。</param>
    internal AbilityCapsule Body(float distance)
    {
        float length = BodyLength(distance);
        Vector2 front = Front(distance), back = -Forward * length, side = Side * BodyWidth(length);
        var pose = new Matrix4x4(new Vector4(back.x, back.y, 0f, 0f), new Vector4(0f, 0f, HalfHeight, 0f),
            new Vector4(side.x, side.y, 0f, 0f), new Vector4(front.x, front.y, 0f, 1f));
        return new AbilityCapsule(0, front, front, 0f, null, prism: new AbilityPrism(Outline, pose));
    }

    /// <summary>在本拍实际扫过的体积里同时检查岸沿、截水地格和敌方实体屏障。</summary>
    /// <param name="before">梭体前一拍的边界。</param>
    /// <param name="after">梭体本拍计划到达的边界。</param>
    /// <param name="kingdom">本次施放的攻击阵营。</param>
    /// <param name="source">本次施术者的编号。</param>
    internal Stop FirstStop(in AbilityCapsule before, in AbilityCapsule after, Kingdom kingdom, long source)
    {
        Stop nearest = new(float.PositiveInfinity, default, default, null);
        Bounds span = AbilityContactIndex.Swept(before, after);
        Vector3 low = span.min, high = span.max;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            string phase = Obstruction(map.GetTile(column, row));
            if (phase == null) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.FindWithin(before, after, cell, cell, 0f, 1f, nearest.At,
                    out float at, out Vector3 point, out Vector3 normal)) continue;

            Vector2 across = (Vector2)point - (Vector2)centre;
            Vector2 outward = Mathf.Abs(across.x) >= Mathf.Abs(across.y)
                ? new Vector2(Mathf.Sign(across.x), 0f) : new Vector2(0f, Mathf.Sign(across.y));
            if (across.sqrMagnitude < .00001f)
            {
                Vector2 inbound = (Vector2)normal == Vector2.zero ? Forward : normal;
                outward = Mathf.Abs(inbound.x) >= Mathf.Abs(inbound.y)
                    ? new Vector2(-Mathf.Sign(inbound.x), 0f) : new Vector2(0f, -Mathf.Sign(inbound.y));
            }
            point = new Vector3(centre.x + (outward.x != 0f ? outward.x * .5f : Mathf.Clamp(across.x, -.5f, .5f)),
                centre.y + (outward.y != 0f ? outward.y * .5f : Mathf.Clamp(across.y, -.5f, .5f)), 0f);
            nearest = new Stop(at, point, outward, phase);
        }

        if (ConstructedAbilityService.TryClipCrossBlades(before, after, kingdom, source,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < nearest.At)
            return new Stop(barrierAt, barrierPoint, -Forward, "割沫碰挡");
        return nearest;
    }

    /// <summary>原版浅水内也可能有实体、封冻或本次不允许经过的地格。</summary>
    /// <param name="tile">要检查的原版地格。</param>
    private string Obstruction(WorldTile tile)
    {
        if (tile == null || scope?.Allows(SeaSkimCast.AbilityId, tile) == false) return "割沫断水";
        if (tile.Type is { wall: true } or { block: true } or { mountains: true } ||
            tile.top_type is { wall: true } or { block: true } || tile.building?.isAlive() == true) return "割沫碰挡";
        if (SwimSlapPath.IsShallow(tile) && !tile.isFrozen()) return null;
        return tile.Type.ground && !tile.isFrozen() ? "割沫破岸" : "割沫断水";
    }
}
