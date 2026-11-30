using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴地送出一线热丝，在第一处实际接触收住。</summary>
/// <param name="order">正式施放确认的阵营和地块许可。</param>
/// <param name="widthScale">热头的横向倍率，铺开的热头推进更慢。</param>
/// <param name="appearance">实际引燃后，热丝回卷余形的大小和成长时间。</param>
internal sealed class SearThreadCast(ActiveAbilityTarget order, float widthScale = 1f, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SearThread", "element_root/fire",
        Cost, Range, 0f, target => new SearThreadCast(target))
    {
        Pattern = new("#f68c57")
        {
            Release = Windup,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, look, _) => new SearThreadCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>登记编号、灵力费用与脚边量起的最大距离。</summary>
    internal const string AbilityId = "basic.sear_thread";
    internal const float Cost = 4f, Range = 3.8f;

    /// <summary>起势、走完全程和碎片散尽的世界秒数。</summary>
    internal const float Windup = .13f, Travel = .25f, Recovery = .24f;

    /// <summary>共享短燃烧的原始时长与每秒火伤量。</summary>
    internal const float BurnDuration = 2.4f, BurnPerSecond = 3f;

    /// <summary>热丝离地的高度及亮头最大半宽。</summary>
    internal const float Lift = .23f, HalfWidth = .15f;

    /// <summary>第一次接触前，所有合适的敌人都能参与判断。</summary>
    private static readonly HashSet<long> NoExcludedBodies = new();

    /// <summary>用相邻帧采集到的实际人体边界连续求触点。</summary>
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly List<CombatTargeting.TargetBody> bodies = new();

    /// <summary>离手时的地图原点、实际来向和接触截面的横轴。</summary>
    private Vector2 origin, forward;

    /// <summary>本次施放固定的敌我与来源战力。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private float sourcePower;

    /// <summary>上一次取样、离手、收住的时点以及已经走过的距离。</summary>
    private float time, releasedAt = -1f, stoppedAt = -1f, distance;

    /// <summary>已确认的触点、离开挡面的方向与接触类别。</summary>
    private Vector3 stopPoint;
    private Vector2 retreat;
    private EffectEventKind endKind;

    /// <summary>随本次施放一起回收的画层。</summary>
    private SearThreadDrawing drawing;

    /// <summary>只有实际挂上燃烧后才保留这道回卷的烙影。</summary>
    private SearThreadGrandDrawing grand;

    /// <summary>热头摊开时，同样的路程需要更长时间。</summary>
    private float TravelTime => Travel * Mathf.Sqrt(widthScale);

    /// <summary>接触已经结算时，余形可以留在原地散完。</summary>
    protected override bool SurvivesSource => stoppedAt >= 0f;

    /// <summary>用实际点选方向起势，脚边聚线。</summary>
    /// <param name="input">正式入口交来的实际瞄准点和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        Vector2 aim = input.Target - origin;
        forward = aim.sqrMagnitude > .00001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        sourcePower = Source.GetExtend().GetPowerLevel();
        drawing = Own(new SearThreadDrawing(Root, forward, widthScale, appearance.Target > 1f));
        Note("烙线起势", Point(origin), 0f, EffectEventKind.Preparing);
        drawing.Prepare(Point(origin), 0f);
    }

    /// <summary>起势跟脚，离手后只沿固定直线推进，停下后只推进余形。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f && order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (releasedAt < 0f)
        {
            origin = Source.current_position;
            if (elapsed < Windup)
                drawing.Prepare(Point(origin), elapsed / Windup);
            else
            {
                releasedAt = elapsed;
                CaptureBodies();
                RememberBodies();
                Note("烙线离脚", Point(origin), releasedAt, EffectEventKind.Released);
                drawing.Prepare(Point(origin), 1f);
            }
        }
        else if (stoppedAt < 0f)
        {
            Sweep(elapsed);
            if (stoppedAt < 0f) drawing.Fly(PointAt(distance), distance);
        }

        time = elapsed;
        if (stoppedAt < 0f) return;
        float after = elapsed - stoppedAt;
        if (after >= (grand == null ? Recovery : SearThreadGrandDrawing.Duration))
        {
            Note("烙线散尽", stopPoint, elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        if (after < Recovery) drawing.Collapse(PointAt(distance), stopPoint, distance, retreat, endKind, after);
        else drawing.Clear();
        grand?.Draw(after);
    }

    /// <summary>比较同时移动的人体与真实挡面。最早接触收线，挡面在同一时点优先。</summary>
    /// <param name="elapsed">这帧的世界时点，用于取本段真实末端。</param>
    private void Sweep(float elapsed)
    {
        float end = Mathf.Min(elapsed, releasedAt + TravelTime);
        float wanted = Range * Mathf.Clamp01((end - releasedAt) / TravelTime);
        var first = Front(PointAt(distance), HalfWidth * widthScale);
        var last = Front(PointAt(wanted), HalfWidth * widthScale);
        float block = FirstGroundBlock(first, last, out Vector3 wall, out Vector2 away, out bool isWall);
        string blockPhase = isWall ? "烙线遇墙" : "烙线遇阻";
        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, Source.id,
                out float wardAt, out Vector3 ward) && wardAt < block)
        {
            block = wardAt;
            wall = ward;
            away = -forward;
            blockPhase = "烙线屏障挡";
            isWall = false;
        }

        CaptureBodies();
        float endSample = Mathf.InverseLerp(time, elapsed, end);
        long target = 0L;
        Vector3 contact = default;
        float earliest = 1f;
        foreach (var body in bodies)
        {
            var before = previousBodies.TryGetValue(body.Id, out var previous) ? previous : body.Boundary;
            var after = before.At(body.Boundary, endSample);
            if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, earliest, block,
                    out float at, out Vector3 point, out _) ||
                at == earliest && target != 0L && body.Id >= target) continue;

            Vector2 foot = Vector3.Lerp(before.A, after.A, at);
            Vector3 head = PointAt(Mathf.Lerp(distance, wanted, at));
            if (Vector2.Dot(foot - origin, forward) < 0f ||
                FirstGroundBlock(Front(head, 0f), Front(Point(foot), 0f), out _, out _, out _) <= 1f) continue;

            earliest = at;
            target = body.Id;
            contact = point;
        }

        if (target != 0L)
        {
            float at = Mathf.Lerp(time, end, earliest);
            distance = Mathf.Lerp(distance, wanted, earliest);
            Stop(contact, at, elapsed, "烙线触身", EffectEventKind.Contact, target);
            ApplyBurn(target, contact, at);
        }
        else if (block <= 1f)
        {
            float at = Mathf.Lerp(time, end, block);
            distance = Mathf.Lerp(distance, wanted, block);
            Stop(wall, at, elapsed, blockPhase, EffectEventKind.Clash);
            retreat = away;
            if (isWall) SettleAtWall(wall, at);
        }
        else
        {
            distance = wanted;
            if (end >= releasedAt + TravelTime)
                Stop(PointAt(distance), end, elapsed, "烙线落空", EffectEventKind.WorldResult);
            else
                RememberBodies();
        }
    }

    /// <summary>撞到硬挡面时，仅在来路半格内确有开放陆地才交付接续点。</summary>
    /// <param name="wall">实际碰到的挡面坐标。</param>
    /// <param name="at">实际撞上的时点。</param>
    private void SettleAtWall(Vector2 wall, float at)
    {
        Vector2 foot = wall - forward * .5f;
        if (!OpenTile(Map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y)))) return;
        Note("烙线挡前落点", Point(foot), at, EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, foot, forward);
    }

    /// <summary>沿贴地截面找首个挡格，返回格面上的真实点和朝向来路的方向。</summary>
    /// <param name="from">本段起点的截面。</param>
    /// <param name="to">本段末端的截面。</param>
    /// <param name="point">实际挡住热丝的格面或格角。</param>
    /// <param name="away">格面朝外的平面方向。</param>
    /// <param name="isWall">实际碰到墙或硬格。</param>
    private float FirstGroundBlock(in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out Vector2 away,
        out bool isWall) => FindGroundBlock(Map, OpenTile, from, to, forward, out point, out away, out isWall);

    internal static float FindGroundBlock(MapBox map, Predicate<WorldTile> open, in AbilityCapsule from,
        in AbilityCapsule to, Vector2 forward, out Vector3 point, out Vector2 away, out bool isWall)
    {
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Vector3 min = bounds.min, max = bounds.max;
        float first = float.PositiveInfinity;
        point = default;
        away = -forward;
        isWall = false;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (open(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, Lift);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) ||
                at >= first) continue;

            AbilityBoxContact.Distance(from, to, cell, cell, at, out _, out point);
            first = at;
            isWall = tile?.Type is { wall: true } or { block: true } or { mountains: true } ||
                tile?.top_type is { wall: true } or { block: true };
            Vector2 offset = point - centre;
            Vector2 edge = new(Mathf.Abs(offset.x) >= .4999f ? Mathf.Sign(offset.x) : 0f,
                Mathf.Abs(offset.y) >= .4999f ? Mathf.Sign(offset.y) : 0f);
            away = edge.sqrMagnitude > 0f ? edge.normalized : -forward;
        }
        return first;
    }

    /// <summary>开放陆地才承接热丝，硬格、墙、建筑、水面和任务边界都当作挡面。</summary>
    /// <param name="tile">实际经过的地图格。</param>
    private bool OpenTile(WorldTile tile) => IsOpen(tile) && order.WorldScope?.Allows(Definition, tile) != false;

    internal static bool IsOpen(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false, lava: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) && tile.building?.isAlive() != true;

    /// <summary>只尝试给第一名敌人加一份共享燃烧，已存在的人物燃烧照原本时长推进。</summary>
    /// <param name="target">实触人物编号。</param>
    /// <param name="point">热丝与人物的真实接触点。</param>
    /// <param name="at">连续接触计算给出的时点。</param>
    private void ApplyBurn(long target, Vector3 point, float at)
    {
        Actor victim = Map.units.get(target);
        if (QuenchAllyCast.HasActiveBurning(victim))
        {
            Note("烙线已有燃烧", point, at, EffectEventKind.WorldResult, target);
            return;
        }

        var status = CombatStatusEffects.ApplyContactStatus(victim, StatusEffects.Burn, BurnDuration, Source,
            sourcePower, ConstructionStatusApplication.Stack, null);
        if (status.IsNull)
        {
            Note("烙线燃烧未成", point, at, EffectEventKind.WorldResult, target);
            return;
        }

        ref var tick = ref status.GetComponent<StatusTickState>();
        tick.Value = BurnPerSecond;
        tick.Element = ElementComposition.Static.Fire;
        float duration = status.GetComponent<AliveTimeLimit>().value;
        Note("烙线燃烧生效", point, at, EffectEventKind.WorldResult, target, duration);
        if (appearance.Target <= 1f) return;
        grand = Own(new SearThreadGrandDrawing(Root, point, forward, distance, appearance));
        Note("烙线起焰梭", point, at, EffectEventKind.WorldResult, target);

        // 燃烧成功后，余火只落到触点正下方可承接的干地。
        Vector2 foot = point;
        if (!OpenTile(Map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y)))) return;
        Note("烙线触身落炭", Point(foot), at, EffectEventKind.WorldResult, target, duration);
        ReportResult(SpellResultKind.GroundContact, foot, forward, target, duration);
    }

    /// <summary>采集附近仍能真正接触的敌对人物。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, NoExcludedBodies, bodies);

    /// <summary>保留下帧用来比较移动的人体前态。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>取实际亮头的横截面，横向点检使用零宽。</summary>
    /// <param name="point">截面中心。</param><param name="halfWidth">截面半宽。</param>
    private AbilityCapsule Front(Vector3 point, float halfWidth) => Front(point, forward, halfWidth);

    internal static AbilityCapsule Front(Vector3 point, Vector2 forward, float halfWidth)
    {
        Vector2 across = new(-forward.y, forward.x);
        Vector3 side = across * halfWidth;
        return new AbilityCapsule(0, point - side, point + side, 0f, null);
    }

    /// <summary>按固定路线取亮头相对地面的坐标。</summary>
    /// <param name="depth">已经走过的距离。</param>
    private Vector3 PointAt(float depth) => Point(origin + forward * depth);

    /// <summary>把地图位置抬到热丝所在的贴地高度。</summary>
    /// <param name="position">实际地图位置。</param>
    private static Vector3 Point(Vector2 position) => new(position.x, position.y, Lift);

    /// <summary>冻结实际触点，画层从确认接触的当帧开始收尾。</summary>
    /// <param name="point">终点或接触面。</param><param name="at">实际到达时点。</param>
    /// <param name="elapsed">确认结果的世界时点。</param><param name="phase">实录事件名。</param>
    /// <param name="kind">实际接触类别。</param><param name="target">实触人物编号。</param>
    private void Stop(Vector3 point, float at, float elapsed, string phase, EffectEventKind kind, long target = 0L)
    {
        stopPoint = point;
        stoppedAt = elapsed;
        endKind = kind;
        retreat = -forward;
        Note(phase, point, at, kind, target);
    }

    /// <summary>用真正结算所用的坐标、朝向及高度记录事件。</summary>
    /// <param name="phase">实录事件名。</param><param name="point">实际位置及高度。</param>
    /// <param name="at">从受理开始量的时间。</param><param name="kind">事件所属阶段。</param>
    /// <param name="target">实触人物编号。</param><param name="strength">可选的实际燃烧时长。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0L,
        float? strength = null) => Report(phase, point, at, forward, target, kind: kind, strength: strength, height: point.z);
}
