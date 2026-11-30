using System.Collections.Generic;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CrawlingBoltCast
{
    /// <summary>已经送入受击队列的人物，本次施放永远只送一次。</summary>
    private readonly HashSet<long> touched = new();

    /// <summary>相邻原版帧的人体边界及当前折段内按时点排序的接触。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly List<(long Id, float At, Vector3 Point)> contacts = new();

    /// <summary>沿用内容侧共用选敌与人体边界，包括人物此刻的离地高度。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range * PathScale, enemies, touched, bodies);

    /// <summary>将下一帧还可能遇到的人物边界保下来。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>折段内先固定最早的挡路时点，再比较人物同时移动后的首次接触。</summary>
    /// <param name="from">本段实际开始的时点。</param>
    /// <param name="to">本段这帧应到达的末端时点。</param>
    /// <param name="elapsed">当前原版帧的时间，用于截取人物同时移动的范围。</param>
    private void Sweep(float from, float to, float elapsed)
    {
        var start = Sample(segment, from);
        var end = Sample(segment, to);
        AbilityCapsule first = Front(start.Point, start.Width), last = Front(end.Point, end.Width);
        float block = FirstBlock(Map, order.WorldScope, first, last, out Vector2 wall);
        float beginFrame = Mathf.InverseLerp(time, elapsed, from), endFrame = Mathf.InverseLerp(time, elapsed, to);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var before = previous.At(current, beginFrame);
            var after = previous.At(current, endFrame);
            if (!FindBody(Map, order.WorldScope, first, last, before, after, block,
                    out float fraction, out Vector3 point)) continue;
            contacts.Add((body.Id, fraction, point));
        }
        contacts.Sort(static (left, right) => left.At != right.At
            ? left.At.CompareTo(right.At) : left.Id.CompareTo(right.Id));
        Vector2 direction = (end.Point - start.Point).normalized;
        foreach (var contact in contacts)
            if (touched.Add(contact.Id))
                Strike(contact.Id, contact.Point, direction, Mathf.Lerp(from, to, contact.At));

        if (block <= 1f)
            EndSweep(Mathf.Lerp(from, to, block), wall, "流雷遇阻", EffectEventKind.Clash);
    }

    /// <summary>用现有胶囊与箱形扫掠找最早碰到的格面或格角，地图外也当作挡路格。</summary>
    /// <param name="first">查询的前态。</param>
    /// <param name="last">查询的后态。</param>
    /// <param name="point">挡路格上实际接触的地图位置。</param>
    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, out Vector2 point)
    {
        float nearest = float.PositiveInfinity;
        point = default;
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x - first.Radius, last.A.x - last.Radius)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x + first.Radius, last.A.x + last.Radius));
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y - first.Radius, last.A.y - last.Radius)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y + first.Radius, last.A.y + last.Radius));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (OpenTile(map.GetTile(column, row), scope)) continue;
            Vector3 centre = new(column + .5f, row + .5f, HalfWidth);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, HalfWidth));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction >= nearest) continue;

            Vector2 start = first.A;
            if (fraction == 0f && first.Radius == 0f &&
                (start.x <= column || start.x >= column + 1f || start.y <= row || start.y >= row + 1f))
            {
                Vector2 step = Vector3.Lerp(first.A, last.A, .01f);
                float width = Mathf.Lerp(first.Radius, last.Radius, .01f);
                if (Vector2.Distance(step, CellSurface(step, column, row)) > width + .00001f) continue;
            }
            Vector3 front = Vector3.Lerp(first.A, last.A, fraction);
            point = CellSurface(front, column, row);
            nearest = fraction;
        }
        return nearest;
    }

    /// <summary>返回方格上最靠近路径中心的格面或格角。</summary>
    /// <param name="point">路径的地图位置。</param>
    /// <param name="column">挡路格的列。</param>
    /// <param name="row">挡路格的行。</param>
    private static Vector2 CellSurface(Vector2 point, int column, int row) =>
        new(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));

    /// <summary>地块类型、地图和任务许可是判定与地面画布共同的裁剪边界。</summary>
    /// <param name="tile">原版地块，地图外为空。</param>
    private static bool OpenTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false } &&
        tile.top_type?.wall != true && scope?.Allows(AbilityId, tile) != false;

    /// <summary>从实际地图点查脚下的地块。</summary>
    /// <param name="point">要检查的地图位置。</param>
    private bool OpenAt(Vector2 point) => OpenAt(Map, order.WorldScope, point);

    internal static bool OpenAt(MapBox map, ConstructionWorldScope scope, Vector2 point) =>
        OpenTile(map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), scope);

    internal static bool FindBody(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, in AbilityCapsule before, in AbilityCapsule after, float block,
        out float fraction, out Vector3 point)
    {
        if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, block,
                out fraction, out point, out _)) return false;
        Vector2 head = Vector3.Lerp(first.A, last.A, fraction);
        Vector2 foot = Vector3.Lerp(before.A, after.A, fraction);
        return OpenAt(map, scope, foot) && OpenAt(map, scope, point) &&
               FirstBlock(map, scope, Front(head, 0f), Front(foot, 0f), out _) > 1f;
    }

    /// <summary>与旧落雷共用普通雷伤队列，只根据实际扣血或护盾吸收绘制接触亮点。</summary>
    /// <param name="target">发生接触的人物编号。</param>
    /// <param name="point">前沿的实际接触面。</param>
    /// <param name="direction">此处的雷线来向。</param>
    /// <param name="at">连续扫掠确认的接触时点。</param>
    private void Strike(long target, Vector3 point, Vector2 direction, float at)
    {
        if (sharedTargets?.CanAffect(target) == false)
        {
            Report("流雷绕过已击者", point, at, direction, target, kind: EffectEventKind.Contact, height: point.z);
            return;
        }
        if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                bool hurt = result.HealthLost > 0;
                if (!hurt && result.ShieldAbsorbed <= 0f) return;
                float settledAt = (float)(Map.getCurWorldTime() - startedAt);
                if (hurt) ReportResult(SpellResultKind.Damage, point, direction, target, result.HealthLost, height: point.z);
                flashes.Add((point, direction, settledAt, hurt));
                Report(hurt ? "流雷受伤" : "流雷护盾吸收", point, settledAt, direction,
                    target, result.HealthLost, result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : EffectEventKind.Clash,
                    strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            }))
        {
            touched.Remove(target);
            return;
        }

        sharedTargets?.Mark(target);
        pending++;
        Report("流雷接触", point, at, direction, target, kind: EffectEventKind.Contact, height: point.z);
    }
}
