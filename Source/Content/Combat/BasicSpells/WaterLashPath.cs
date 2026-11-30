using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>同一根有厚度的水带供作画、墙格裁切与鞭梢触身使用。</summary>
internal sealed class WaterLashPath
{
    /// <summary>从鞭根量到鞭梢的短段数量。仅最后两段能对指定目标交付伤害。</summary>
    internal const int Segments = 12;
    private const int StrikingSegments = 2;

    /// <summary>三维水带轴线，以及当前实际存在的最后一个点。</summary>
    internal readonly Vector3[] Points = new Vector3[Segments + 1];
    internal int Last { get; private set; } = Segments;
    internal Vector3 Tip => Points[Last];
    internal float WidthScale { get; set; } = 1f;

    /// <summary>同一步内的首次相交比例、短段编号与实际表面位置。</summary>
    /// <param name="Fraction">从本步起点开始经过的比例。</param>
    /// <param name="Segment">鞭根向外数的短段编号，从一数起。</param>
    /// <param name="Point">实际碰到的面。</param>
    internal readonly struct Touch(float Fraction, int Segment, Vector3 Point)
    {
        internal readonly float Fraction = Fraction;
        internal readonly int Segment = Segment;
        internal readonly Vector3 Point = Point;
    }

    /// <summary>收带时鞭梢卷回，上下游随后错时展开，末拍仍留住一道弯。</summary>
    /// <param name="foot">原版施术者脚位。</param>
    /// <param name="lift">水带高出施术者脚位的高度。</param>
    /// <param name="forward">锁定的地图来向。</param>
    /// <param name="reach">最初指定敌人的脚距。</param>
    /// <param name="at">经过的世界秒数。</param>
    internal void Sample(Vector3 foot, float lift, Vector2 forward, float reach, float at)
    {
        Last = Segments;
        float charge = Mathf.SmoothStep(0f, 1f, at / WaterLashCast.Windup);
        float throwAt = Mathf.InverseLerp(WaterLashCast.Windup, WaterLashCast.Windup + WaterLashCast.Swing, at);
        float shoulder = Mathf.SmoothStep(0f, 1f, throwAt / .72f);
        float snap = Mathf.SmoothStep(0f, 1f, (throwAt - .17f) / .83f);
        float size = Mathf.Clamp(reach, .17f, 1f);
        Vector3 side = new(-forward.y, forward.x, 0f);
        Vector3 along = forward;
        float start = Mathf.Min(.22f, reach * .35f);
        Vector3 root = foot + along * start + Vector3.forward * lift;

        Vector3 first = root + along * Mathf.Lerp(.38f * size, (reach - start) * .28f, shoulder) +
            side * Mathf.Lerp(-.33f * size, -.69f * size, shoulder) - Vector3.forward * (.06f * size);
        Vector3 second = root + along * Mathf.Lerp(Mathf.Lerp(.52f, .36f, charge) * size, (reach - start) * .73f, shoulder) +
            side * (Mathf.Lerp(.25f, 1.14f, shoulder) * size) + Vector3.forward * (.24f * size);
        float tipReach = Mathf.Lerp(Mathf.Lerp(.30f, .14f, charge) * size, reach - start, snap);
        Vector3 tip = root + along * tipReach + side * (Mathf.Lerp(.35f, 0f, snap) * size) +
            Vector3.forward * (Mathf.Lerp(.15f, -.04f, snap) * size);

        for (int index = 0; index <= Segments; index++)
        {
            float amount = index / (float)Segments, back = 1f - amount;
            Points[index] = root * (back * back * back) + first * (3f * back * back * amount) +
                second * (3f * back * amount * amount) + tip * (amount * amount * amount);
        }
    }

    /// <summary>水带腰厚，梢尖薄，两个能命中的短段也沿用同一个厚度。</summary>
    /// <param name="segment">从一数起的短段编号。</param>
    internal static float HalfWidth(int segment)
    {
        float along = (segment - .5f) / Segments;
        return Mathf.Lerp(.135f, .05f, along) + .13f * Mathf.Sin(Mathf.PI * along);
    }

    /// <summary>绘制和接触都使用这一份水带的真实厚度。</summary>
    internal float WidthAt(int segment) => HalfWidth(segment) * WidthScale;

    /// <summary>只扫鞭梢及它紧邻的一段，用移动中的原目标身体检查首次相交。</summary>
    /// <param name="next">下一小步的鞭形。</param>
    /// <param name="body">这一小步开始时的目标身体。</param>
    /// <param name="nextBody">这一小步结束时的目标身体。</param>
    /// <param name="hit">最早的触身位置。</param>
    internal bool TryHit(WaterLashPath next, in AbilityCapsule body, in AbilityCapsule nextBody, out Touch hit)
    {
        hit = default;
        float best = 1f;
        for (int segment = Segments - StrikingSegments + 1; segment <= Segments; segment++)
        {
            if (!AbilityPairSweep.Find(Section(segment), next.Section(segment), body, nextBody,
                    out float at, out Vector3 point, out _) || at > best) continue;
            best = at;
            hit = new Touch(at, segment, point);
        }
        return hit.Segment != 0;
    }

    /// <summary>沿整根水带扫过的地图格寻找最早的墙、建筑或任务边界。</summary>
    /// <param name="next">下一小步的鞭形。</param>
    /// <param name="map">本次所属世界。</param>
    /// <param name="scope">本次任务的地格许可。</param>
    /// <param name="until">只检查到可能触身的时间，遇阻同拍时先收鞭。</param>
    /// <param name="block">最早的挡点。</param>
    internal bool TryBlock(WaterLashPath next, MapBox map, ConstructionWorldScope scope, float until, out Touch block)
    {
        block = default;
        for (int segment = 1; segment <= Segments; segment++)
        {
            AbilityCapsule from = Section(segment, true), to = next.Section(segment, true);
            Vector3 pad = Vector3.one * from.Radius;
            Vector3 low = Vector3.Min(Vector3.Min(from.A, from.B), Vector3.Min(to.A, to.B)) - pad;
            Vector3 high = Vector3.Max(Vector3.Max(from.A, from.B), Vector3.Max(to.A, to.B)) + pad;
            for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
            for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                    tile.building?.isAlive() != true && scope?.Allows(WaterLashCast.AbilityId, tile) != false) continue;

                Vector3 centre = new(column + .5f, row + .5f, 0f);
                var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
                if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out Vector3 point, out _) ||
                    at > until || block.Segment != 0 && at == until) continue;

                until = at;
                var axis = from.At(to, at);
                float along = Mathf.InverseLerp(0f, (axis.B - axis.A).sqrMagnitude, Vector3.Dot(point - axis.A, axis.B - axis.A));
                point.z = Mathf.Lerp(Mathf.Lerp(Points[segment - 1].z, next.Points[segment - 1].z, at),
                    Mathf.Lerp(Points[segment].z, next.Points[segment].z, at), along);
                block = new Touch(at, segment, point);
            }
        }
        return block.Segment != 0;
    }

    /// <summary>冻结真实相交这一拍，并将鞭梢裁在相交的那一段。</summary>
    /// <param name="next">本来将到达的下一小步鞭形。</param>
    /// <param name="touch">墙面或人物表面实际碰到的点。</param>
    internal void StopAt(WaterLashPath next, in Touch touch)
    {
        Last = touch.Segment;
        for (int index = 0; index <= Last; index++)
            Points[index] = Vector3.Lerp(Points[index], next.Points[index], touch.Fraction);

        Points[Last] = Section(Last).ClosestAxisPoint(touch.Point);
    }

    /// <summary>取一段带有真实厚度的水带。挡路的原版墙按它占据的地图格判断。</summary>
    /// <param name="segment">从一数起的短段编号。</param>
    /// <param name="flat">是否只取地图投影。</param>
    private AbilityCapsule Section(int segment, bool flat = false)
    {
        Vector3 start = Points[segment - 1], end = Points[segment];
        if (flat) start.z = end.z = 0f;
        return new AbilityCapsule(0, start, end, WidthAt(segment), null);
    }
}
