using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把正在挑高的火尖与墙、挡面和真实离地的人物同步比较。</summary>
internal sealed partial class FlareLiftCast
{
    /// <summary>火尖厚度和单次曲线取样的最长世界秒数。</summary>
    internal const float TipRadius = .135f, SweepStep = .018f;

    /// <summary>预先采集的敌人边界与挡面索引。</summary>
    private CombatTargeting.CastEnemies enemies;
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();
    private readonly List<int> faces = new();

    /// <summary>同一小段最先到达的触面。挡面比同刻的人物优先。</summary>
    /// <param name="fraction">实际接触在该小段中的比例。</param><param name="point">真实触点。</param>
    /// <param name="kind">接触类型。</param><param name="id">人物或墙格编号。</param>
    /// <param name="foot">碰到人物时的真实脚点和相对脚高。</param>
    internal readonly struct Touch(float fraction, Vector3 point, EndKind kind, long id, Vector3 foot = default)
    {
        /// <summary>在小段中的首次接触比例。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际触点和人物脚点。</summary>
        internal readonly Vector3 Point = point, Foot = foot;
        /// <summary>挡住还是命中，以及对应编号。</summary>
        internal readonly EndKind Kind = kind;
        internal readonly long Id = id;
    }

    /// <summary>沿共用敌我和位置入口采集附近人物的实际身体。</summary>
    private void SampleBodies() => CombatTargeting.CaptureBodies(root, Mathf.Max(1.5f, .93f / shape + .57f), enemies, excluded, bodies);

    /// <summary>保留上一帧位置，用于检查人物和火在同一刻相碰。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>从上次已经画出的火尖向前扫；有效弧一旦截断便停止后续扫掠。</summary>
    /// <param name="elapsed">当前实际帧的时点。</param>
    private void Sweep(float elapsed)
    {
        SampleBodies();
        float limit = releaseAt + Rise;
        float until = Mathf.Min(elapsed, limit);
        var before = TipAt(time);
        for (float start = time; start < until;)
        {
            float end = Mathf.Min(start + SweepStep, until);
            var after = TipAt(end);
            var first = new Touch(float.PositiveInfinity, default, EndKind.Flying, 0);
            FindBlock(before, after, ref first);
            FindEnemy(before, after, Mathf.InverseLerp(time, elapsed, start),
                Mathf.InverseLerp(time, elapsed, end), ref first);
            if (first.Kind != EndKind.Flying)
            {
                Cut(Mathf.Lerp(start, end, first.Fraction), first);
                return;
            }
            before = after;
            start = end;
        }

        reach = Mathf.Clamp01((until - releaseAt) / Rise);
        if (until >= limit)
            Cut(limit, new Touch(1f, before.A, EndKind.Miss, 0));
        else
            RememberBodies();
    }

    /// <summary>取画面与结算共用的真实火尖位置，低处逐渐张开。</summary>
    /// <param name="at">实际扫掠时点。</param>
    private AbilityCapsule TipAt(float at)
    {
        float step = Mathf.Clamp01((at - releaseAt) / Rise);
        Vector3 point = Path(root, facing, side, step, shape);
        point.z += Floor(point);
        return new AbilityCapsule(0, point, point, Mathf.Lerp(.045f, TipRadius, step), null);
    }

    /// <summary>每次先找能够碰到的实体面和本次任务的边界。</summary>
    /// <param name="before">小段起点的火尖。</param><param name="after">小段终点的火尖。</param>
    /// <param name="first">当前最早挡点。</param>
    private void FindBlock(in AbilityCapsule before, in AbilityCapsule after, ref Touch first)
        => FindBlock(Map, terrain, kingdom, Source.id, faces, Allows, before, after, ref first);

    internal static void FindBlock(MapBox map, AbilityHeightField terrain, Kingdom kingdom, long source, List<int> faces,
        Func<WorldTile, bool> allows, in AbilityCapsule before, in AbilityCapsule after, ref Touch first)
    {
        if (ConstructedAbilityService.TryClipLobStone(before, after, kingdom, source,
                out float fraction, out Vector3 point, out _))
            first = new Touch(fraction, point, EndKind.Block, 0);

        Bounds bounds = AbilityContactIndex.Swept(before, after);
        bounds.Expand(.00004f);
        foreach (var obstacle in ConstructedAbilityService.BodyEnvironmentProvider?.Invoke(bounds, terrain) ??
                 Array.Empty<BodySurfaceObstacle>())
        {
            var mesh = obstacle.Mesh;
            mesh.Query(bounds, faces);
            foreach (int face in faces)
            {
                int index = face * 3;
                Vector3 head = mesh.Points[mesh.Triangles[index]];
                Vector3 edge = mesh.Points[mesh.Triangles[index + 1]];
                Vector3 side = mesh.Points[mesh.Triangles[index + 2]];
                if (!AbilityTriangleSweep.Find(before, after, head, edge, side, head, edge, side,
                        out fraction, out point, out _) || fraction >= first.Fraction) continue;
                first = new Touch(fraction, point, EndKind.Block, obstacle.Owner);
            }
        }

        Vector3 low = bounds.min, high = bounds.max;
        for (int row = Mathf.FloorToInt(low.y); row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.FloorToInt(low.x); column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool outside = !allows(tile);
            TileTypeBase type = tile?.Type;
            bool solid = type is { block: true, block_height: > 0f };
            if (!outside && !solid && tile.building?.isAlive() != true) continue;
            Vector2 ground = new(column + .5f, row + .5f);
            float bottom = low.z - .1f, top = high.z + .1f;
            if (!outside && solid)
            {
                Vector2? wall = type.wall ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                bottom = wall?.x ?? Floor(terrain, ground);
                top = wall?.y ?? bottom + type.block_height;
            }
            Vector3 centre = new(ground.x, ground.y, (bottom + top) * .5f);
            var block = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (top - bottom) * .5f));
            if (AbilityPairSweep.Find(before, after, block, block, out fraction, out point, out _) &&
                fraction < first.Fraction)
                first = new Touch(fraction, point, EndKind.Block, tile?.tile_id ?? 0);
        }
    }

    /// <summary>只扫人物双脚实际离地至少 .65 格时的身体，留下首个敌人的触点。</summary>
    /// <param name="before">火尖在本段的前态。</param><param name="after">火尖在本段的后态。</param>
    /// <param name="frameStart">本段前态在游戏帧中的比例。</param><param name="frameEnd">本段后态的比例。</param>
    /// <param name="first">目前最早的挡面或人物。</param>
    private void FindEnemy(in AbilityCapsule before, in AbilityCapsule after, float frameStart, float frameEnd,
        ref Touch first) =>
        FindEnemy(Map, terrain, bodies, previousBodies, Allows, Accepted, before, after, frameStart, frameEnd, ref first);

    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    private bool Accepted(long actor) => targets?.CanAffect(actor) != false;

    internal static void FindEnemy(MapBox map, AbilityHeightField terrain, List<CombatTargeting.TargetBody> bodies,
        Dictionary<long, AbilityCapsule> prior, Func<WorldTile, bool> allows, Predicate<long> accepts,
        in AbilityCapsule before, in AbilityCapsule after, float frameStart, float frameEnd, ref Touch first)
    {
        foreach (var body in bodies)
        {
            if (accepts?.Invoke(body.Id) == false) continue;
            var current = body.Boundary;
            if (!prior.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var start = previous.At(current, frameStart);
            var end = previous.At(current, frameEnd);
            Vector3 footStart = start.A - Vector3.forward * start.Radius;
            Vector3 footEnd = end.A - Vector3.forward * end.Radius;
            if (Mathf.Max(footStart.z, footEnd.z) < MinimumAir) continue;
            float from = footStart.z >= MinimumAir ? 0f : Mathf.InverseLerp(footStart.z, footEnd.z, MinimumAir);
            float to = footEnd.z >= MinimumAir ? 1f : Mathf.InverseLerp(footStart.z, footEnd.z, MinimumAir);
            if (from > first.Fraction) continue;

            var airStart = WorldBody(terrain, start.At(end, from));
            var airEnd = WorldBody(terrain, start.At(end, to));
            if (!AbilityPairSweep.Find(before.At(after, from), before.At(after, to), airStart, airEnd,
                out float step, out Vector3 point, out _)) continue;
            float at = Mathf.Lerp(from, to, step);
            if (at > first.Fraction || at == first.Fraction && (first.Kind == EndKind.Block || body.Id >= first.Id))
                continue;
            if (point.z - Floor(terrain, point) < MinimumAir - .00001f) continue;
            Vector3 foot = Vector3.Lerp(footStart, footEnd, at);
            if (!allows(map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y)))) continue;
            first = new Touch(at, point, EndKind.Hit, body.Id, foot);
        }
    }

    /// <summary>从人物相对脚高换到墙和火使用的世界高度。</summary>
    /// <param name="body">实际身体边界。</param>
    private static AbilityCapsule WorldBody(AbilityHeightField terrain, in AbilityCapsule body) =>
        body.At(body, 0f, Vector3.back * Floor(terrain, body.A));

    /// <summary>冻结最后到达的一截火尖，只有一次有效触身能向原版受击队列送火伤。</summary>
    /// <param name="at">实际停止时点。</param><param name="hit">挡住、命中或掠空的结果。</param>
    private void Cut(float at, in Touch hit)
    {
        stopAt = at;
        reach = Mathf.Clamp01((at - releaseAt) / Rise);
        endKind = hit.Kind;
        endPoint = hit.Point;
        if (endKind != EndKind.Hit)
        {
            if (endKind == EndKind.Block) Note("挑焰截断", endPoint, at, EffectEventKind.Clash, hit.Id);
            else Note("挑焰掠空", endPoint, at, EffectEventKind.Recovering);
            return;
        }

        long target = hit.Id;
        Vector3 point = hit.Point;
        float height = point.z - Floor(point);
        Note("挑焰触身", point, at, EffectEventKind.Contact, target);
        Report("挑焰触身脚高", hit.Foot, at, facing, target, kind: EffectEventKind.WorldResult, height: hit.Foot.z);
        pending = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            pending = false;
            if (interrupted || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
            {
                ReportResult(SpellResultKind.Damage, point, facing, target, result.HealthLost, height: height);
                Report("挑焰确认扣血", point, at, facing, target, result.HealthLost, kind: EffectEventKind.Damage,
                    height: height);
            }
            EffectEventKind kind = result.HealthLost > 0 ? EffectEventKind.Damage :
                result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.WorldResult;
            Report("挑焰火伤结算", point, at, facing, target, result.HealthLost, result.ShieldAbsorbed, kind, height: height);
        });
        if (pending) targets?.Mark(target);
    }
}
