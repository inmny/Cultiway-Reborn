using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一枚金属半环沿固定起手点绕出一圈，出回两程共用命中名单。</summary>
/// <param name="order">正式受理的目标、倍率和任务边界。</param>
/// <param name="curveScale">回旋路线的侧向宽度倍率。</param>
/// <param name="appearance">铜轮长成巨相的大小与时长。</param>
internal sealed partial class ReturningDiscCast(ActiveAbilityTarget order, float curveScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReturningDisc", "element_root/iron",
        Cost, Range, 0f, target => new ReturningDiscCast(target))
    {
        Pattern = new("#F8D68C")
        {
            Release = ReleaseAt,
            Power = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, look, _) => new ReturningDiscCast(target, part.Slot.Scale, look),
        },
    };

    /// <summary>登记使用的法术编号、灵力和瞄准距离。</summary>
    internal const string AbilityId = "basic.returning_disc";
    internal const float Cost = 6f, Range = 5f;

    /// <summary>半环的接触半径、掌前距离、弯道侧向幅度与单次基础伤害。</summary>
    internal const float RimRadius = .44f, HandLead = .36f, CurveWidth = 1.65f, BaseDamage = 16f;

    /// <summary>离手、姿态回正、飞行、折返和抵达的世界秒数。</summary>
    internal const float ReleaseAt = .17f, RecoverAt = .34f, FlightTime = 1.10f,
        TurnAt = ReleaseAt + FlightTime * .5f, ReturnAt = ReleaseAt + FlightTime;

    /// <summary>弧线分段的最长时间，以及轮缘抵达后的收拢时间。</summary>
    internal const float SweepStep = .025f, CloseTime = .14f;

    /// <summary>本帧和前帧的人体边界、整次飞行已命中的人物及本段接触。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> hit = new();
    private readonly List<(long Target, float Fraction, Vector3 Point)> contacts = new();

    /// <summary>在实际触点播放的短闪和碎屑。屏障和地形会将碎屑偏向碰撞面外。</summary>
    /// <param name="point">离地的接触点。</param>
    /// <param name="direction">碎屑主要飞离的方向。</param>
    /// <param name="time">碰撞发生的世界秒数。</param>
    /// <param name="blocked">半环是否在此处被拦下。</param>
    internal readonly struct Spark(Vector3 point, Vector2 direction, float time, bool blocked)
    {
        /// <summary>实际触点和飞屑方向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;

        /// <summary>接触时点及是否被拦下。</summary>
        internal readonly float Time = time;
        internal readonly bool Blocked = blocked;
    }

    /// <summary>尚在显示中的接触火星。</summary>
    private readonly List<Spark> sparks = new();

    /// <summary>本次画法的目标大小和长成时间。</summary>
    private ReturningDiscDrawing drawing;

    /// <summary>实际归属、敌我筛选和走正常减伤的单笔伤害。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;
    private long casterId;

    /// <summary>冻结的脚点、实际结束位置、起手方向与该方向左侧。</summary>
    private Vector3 origin, endPoint;
    private Vector2 forward, side;

    /// <summary>施放进度、结束时点、未回执的伤害和飞行状态。</summary>
    private float time, endAt = -1f;
    private int pendingDamage;
    private bool released, returned, cancelled;

    /// <summary>离手后的半环独立飞完，起手坐标始终固定。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>冻结瞄准、立足点及归属，并建立地面与空中画层。</summary>
    /// <param name="input">正式受理提供的施术人、所指位置和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = SpatialActorPose.Foot(Source);
        Vector2 aim = input.Target - (Vector2)origin;
        forward = aim.sqrMagnitude > .0001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        casterId = Source.id;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(casterId, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Iron, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        drawing = Own(new ReturningDiscDrawing(Root, origin, forward, unchecked((int)Id), appearance, CentreAt, DirectionAt));
        Observe("回金轮蓄势", CentreAt(ReleaseAt), 0f, forward, EffectEventKind.Preparing);
    }

    /// <summary>推进真实飞行，处理接触，再按相同状态绘制并回收画层。</summary>
    /// <param name="elapsed">受理以来的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (endAt < 0f)
        {
            CaptureBodies();
            if (!released && elapsed >= ReleaseAt)
            {
                released = true;
                Observe("回金轮出手", CentreAt(ReleaseAt), ReleaseAt, forward, EffectEventKind.Released);
            }
            if (released) AdvanceFlight(elapsed);
            if (endAt < 0f) RememberBodies();
        }

        time = elapsed;
        sparks.RemoveAll(spark => elapsed - spark.Time >= ReturningDiscDrawing.SparkTime);
        if (endAt >= 0f && elapsed >= Mathf.Max(endAt + drawing.Linger, RecoverAt) &&
            sparks.Count == 0 && pendingDamage == 0)
        {
            Observe("回金轮收束", endPoint, elapsed, DirectionAt(endAt), EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(elapsed, released, endAt, endPoint, returned, sparks);
    }

    /// <summary>将曲线切成短段，精确经过折返点和固定的收轮点。</summary>
    /// <param name="elapsed">当前帧的世界秒数。</param>
    private void AdvanceFlight(float elapsed)
    {
        float limit = Mathf.Min(elapsed, ReturnAt);
        float start = Mathf.Max(time, ReleaseAt);
        while (start < limit)
        {
            float end = Mathf.Min(limit, start + SweepStep);
            if (start < TurnAt) end = Mathf.Min(end, TurnAt);
            if (Sweep(start, end, elapsed)) return;
            if (start < TurnAt && end == TurnAt)
                Observe("回金轮折返", CentreAt(TurnAt), TurnAt, DirectionAt(TurnAt), EffectEventKind.Marker);
            start = end;
        }

        if (limit < ReturnAt) return;
        returned = true;
        endAt = ReturnAt;
        endPoint = CentreAt(ReturnAt);
        Observe("回金轮回到起手处", endPoint, endAt, DirectionAt(endAt), EffectEventKind.Recovering);
    }

    /// <summary>平抛先直送，两个半程沿前向轴分开，最后落回原先掌前。</summary>
    /// <param name="at">取样的世界秒数。</param>
    private Vector3 CentreAt(float at) => CentreAt(origin, forward, curveScale, Mathf.InverseLerp(ReleaseAt, ReturnAt, at));

    internal static Vector3 CentreAt(Vector3 origin, Vector2 forward, float curveScale, float progress)
    {
        float angle = progress * Mathf.PI;
        float stretch = progress < 1f ? Mathf.Sin(angle) : 0f;
        float along = HandLead + (Range - RimRadius - HandLead) * stretch;
        float cross = CurveWidth * curveScale * stretch * Mathf.Sin(angle * 2f);
        float height = .63f + (.69f - .92f * progress) * progress;
        return origin + (Vector3)(forward * along + new Vector2(-forward.y, forward.x) * cross) + Vector3.forward * height;
    }

    /// <summary>求轮心在这一刻的来向，折返点也保持连续。</summary>
    /// <param name="at">取样的世界秒数。</param>
    private Vector2 DirectionAt(float at)
    {
        float angle = Mathf.InverseLerp(ReleaseAt, ReturnAt, at) * Mathf.PI;
        float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
        return (forward * ((Range - RimRadius - HandLead) * cosine) +
            side * (2f * CurveWidth * curveScale * sine * (2f * cosine * cosine - sine * sine))).normalized;
    }

    /// <summary>只采集出回两程还未命中的敌人。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, hit, bodies);

    /// <summary>为下一帧估算轮和人物同时移动时的接触位置。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>沿本段真实路径找出第一处阻挡，再按先后结算阻挡之前的敌体。</summary>
    /// <param name="start">本段起始时点。</param>
    /// <param name="end">本段结束时点。</param>
    /// <param name="elapsed">当前原版帧时点，用来对齐敌人移动。</param>
    private bool Sweep(float start, float end, float elapsed)
    {
        Vector3 from = CentreAt(start), to = CentreAt(end);
        var first = new AbilityCapsule(0, from, from, RimRadius, null);
        var last = new AbilityCapsule(0, to, to, RimRadius, null);
        float stop = FirstWall(first, last, out Vector3 point, out Vector2 away);
        string blocked = "回金轮遇阻";
        Vector3 boundary = Vector3.Lerp(from, to, stop);
        if (ConstructedAbilityService.InterceptFireOrb(from, boundary, RimRadius, kingdom, casterId,
                damage.Damage, false, out var barrier, out Vector3 orbit))
        {
            Vector3 centre = barrier?.Centre ?? orbit;
            Vector2 step = (Vector2)(to - from);
            stop = Mathf.Min(Mathf.InverseLerp(0f, step.sqrMagnitude, Vector2.Dot((Vector2)(centre - from), step)), stop);
            point = barrier?.Point ?? orbit;
            away = barrier == null ? Vector2.zero : (Vector2)barrier.Normal;
            blocked = barrier == null ? "回金轮遭环火拦截" : "回金轮撞屏障";
        }

        contacts.Clear();
        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in bodies)
        {
            if (hit.Contains(body.Id)) continue;
            AbilityCapsule latest = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = latest;
            AbilityCapsule before = prior.At(latest, frameStart), after = prior.At(latest, frameEnd);
            if (AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 touch, out _) &&
                fraction < stop && Allows(TileAt(touch)) && Allows(TileAt(Vector3.Lerp(before.A, after.A, fraction))))
                contacts.Add((body.Id, fraction, touch));
        }
        contacts.Sort(static (left, right) => left.Fraction == right.Fraction ?
            left.Target.CompareTo(right.Target) : left.Fraction.CompareTo(right.Fraction));
        foreach (var contact in contacts)
            Strike(contact.Target, contact.Point, Mathf.Lerp(start, end, contact.Fraction));

        if (stop > 1f) return false;
        endAt = Mathf.Lerp(start, end, stop);
        endPoint = point;
        Vector2 incoming = DirectionAt(endAt);
        Vector2 eject = away.sqrMagnitude > .01f ? Vector2.Reflect(incoming, away.normalized) : -incoming;
        sparks.Add(new Spark(point, eject, endAt, true));
        Observe(blocked, point, endAt, incoming, EffectEventKind.Clash);
        return true;
    }

    /// <summary>用轮缘宽度找到墙格、地图边缘或任务边界的第一个接触点。</summary>
    /// <param name="first">半环在本段起点的边界。</param><param name="last">半环在终点的边界。</param>
    /// <param name="point">实际接触的格面。</param><param name="away">从墙面指向外侧的方向。</param>
    private float FirstWall(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out Vector2 away) =>
        FirstWall(first, last, Map, Allows, out point, out away);

    internal static float FirstWall(in AbilityCapsule first, in AbilityCapsule last, MapBox map, Func<WorldTile, bool> allows,
        out Vector3 point, out Vector2 away)
    {
        float nearest = float.PositiveInfinity;
        point = default;
        away = default;
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x, last.A.x) - RimRadius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x, last.A.x) + RimRadius);
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y, last.A.y) - RimRadius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y, last.A.y) + RimRadius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (allows(tile) && !tile.Type.block && !tile.Type.wall && tile.top_type?.wall != true) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, RimRadius));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) || fraction >= nearest)
                continue;

            Vector3 wheel = Vector3.Lerp(first.A, last.A, fraction);
            Vector3 surface = new(Mathf.Clamp(wheel.x, column, column + 1f), Mathf.Clamp(wheel.y, row, row + 1f), wheel.z);
            Vector2 outward = wheel - surface;
            if (fraction == 0f && outward.sqrMagnitude >= RimRadius * RimRadius - .00001f &&
                Vector2.Dot(outward, last.A - first.A) >= 0f) continue;
            nearest = fraction;
            point = surface;
            away = outward.normalized;
        }
        return nearest;
    }

    /// <summary>同一敌人整次施放只记录一次接触，并交给正常受击队列一次。</summary>
    /// <param name="target">敌人编号。</param><param name="point">实际触点。</param><param name="at">实际时点。</param>
    private void Strike(long target, Vector3 point, float at)
    {
        hit.Add(target);
        Vector2 incoming = DirectionAt(at);
        sparks.Add(new Spark(point, incoming, at, false));
        Observe("回金轮命中", point, at, incoming, EffectEventKind.Contact, target);
        if (CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pendingDamage--;
                if (cancelled || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("回金轮伤害", point, at, incoming, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: point.z);
                    ReportResult(SpellResultKind.Damage, point, incoming, target, result.HealthLost, height: point.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("回金轮护盾吸收", point, at, incoming, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: point.z);
            }))
            pendingDamage++;
    }

    /// <summary>以地图平面坐标查询轮和敌人的实际接触格。</summary>
    /// <param name="point">实际位置。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>地图外或超出任务许可的格子会拦下半环。</summary>
    /// <param name="tile">要经过或要作用的格子。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>平面位置和离地高度分别写入录制事件。</summary>
    /// <param name="name">事件名。</param><param name="point">实际位置。</param><param name="at">实际时点。</param>
    /// <param name="direction">运动方向。</param><param name="kind">事件类型。</param><param name="target">受击人物。</param>
    private void Observe(string name, Vector3 point, float at, Vector2 direction, EffectEventKind kind, long target = 0) =>
        Report(name, point, at, direction, target, kind: kind, height: point.z);

    /// <summary>提前退出时归还画布，在原世界记录中止。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (Finished || Map != World.world) return;
        Vector3 point = endAt < 0f ? CentreAt(time) : endPoint;
        Observe("回金轮中止", point, time, DirectionAt(time), EffectEventKind.Interrupted);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && ReturningDiscDrawing.PaintPose(actor, renderer, forward, time);
}
