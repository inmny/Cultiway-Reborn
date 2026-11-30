using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先送出一枚锐晶，在短直线上断成三块。晶体碰墙即停，同一次施放只伤每名敌人一回。</summary>
/// <param name="order">正式入口提供的瞄准、倍率、攻击归属和任务边界。</param>
internal sealed partial class ChaosSplintersCast(ActiveAbilityTarget order) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChaosSplinters", "element_root/entropy",
        Cost, Range, 0f, target => new ChaosSplintersCast(target))
    {
        Pattern = new("#ADA0C5")
        {
            Release = ReleaseAt,
            Power = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, target, part, appearance, _) =>
                new ChaosSplintersCast(target, part.Slot.Scale, appearance, part.Slot.Primary, part.Slot.Index,
                    part.Selected),
            Results = [SpellResultKind.Damage]
        },
    };

    /// <summary>技能栏登记用的编号、灵力和瞄准距离。</summary>
    internal const string AbilityId = "basic.chaos_splinters";
    internal const float Cost = 6f, Range = 6f;

    /// <summary>母晶在起点前方离手，按实际距离分裂。子晶沿固定射线各自飞完。</summary>
    internal const float ReleaseAt = .10f, LaunchLead = .57f, MainSpeed = 10f, ShardSpeed = 13.5f;
    internal const float SplitDistance = 2.05f, DefaultSpread = 19f;

    /// <summary>默认在近处裂成窄扇，延迟裂晶的组合把开口留到远端，在那里向两侧分飞。</summary>
    private readonly float splitAt = ReleaseAt + (SplitDistance - LaunchLead) / MainSpeed;
    private readonly float spread = DefaultSpread;

    /// <summary>本阵位的巨相只决定绘制和余形回收，实体仍沿真实短线接触。</summary>
    private readonly SpellAppearance appearance;
    private bool HasGrandForm => appearance.Target > 1f;

    /// <summary>从开阵顺序区分左右两翼，供碎晶巨相选择外翻的一列。</summary>
    private readonly int wingSide;

    /// <summary>主位在瞄准线旁锁定可达的首个敌人，其余阵位沿排定方向出手。</summary>
    private readonly bool seekPrimaryTarget;

    /// <summary>共用阵位搜索在受理时指定的人物。普通点地和主位窄准星保持各自的规则。</summary>
    private readonly long assignedTarget;

    /// <summary>从正式组合取裂晶几何，绘制与碰撞使用同一条实际飞行路线。</summary>
    /// <param name="order">正式受理的施放资料。</param>
    /// <param name="scale">组合选择的裂晶距离与张角。</param>
    /// <param name="appearance">阵位的巨相大小及长成时间。</param>
    /// <param name="primary">该阵位是否负责沿中轴选敌。</param>
    /// <param name="slotIndex">阵位在阵式中的位置。</param>
    /// <param name="assignedTarget">阵位受理时真正选中的敌人编号。</param>
    private ChaosSplintersCast(ActiveAbilityTarget order, float scale, SpellAppearance appearance, bool primary,
        int slotIndex, long assignedTarget)
        : this(order)
    {
        this.appearance = appearance;
        seekPrimaryTarget = primary;
        wingSide = slotIndex == 0 ? -1 : 1;
        this.assignedTarget = assignedTarget;
        float late = Mathf.Clamp01(scale - 1f);
        splitAt = ReleaseAt + (Mathf.Lerp(SplitDistance, 3.65f, late) - LaunchLead) / MainSpeed;
        spread = Mathf.Lerp(DefaultSpread, 50f, late);
    }

    /// <summary>母晶尺寸及单次接触送入普通减伤、护盾和受击结算的混沌伤害。</summary>
    internal const float MainLength = 1.10f, MainRadius = .29f, BaseDamage = 16f;

    /// <summary>母晶在首位，三块子晶按左、中、右追加。同一名单去除整招的重复命中。</summary>
    private readonly List<Flight> flights = new(4);
    private readonly HashSet<long> touched = new();

    /// <summary>相邻两帧的人体边界和这一段内即将发生的碰撞。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly List<Meeting> meetings = new();
    private readonly List<Meeting> flashes = new();
    private Meeting? grandWingContact;
    private ChaosSplintersDrawing drawing;

    /// <summary>出手时固定的原点、高度、方向、敌我和伤害。</summary>
    private Vector3 origin;
    private Vector2 aim, forward;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>最后停止飞行的结果、上帧时点及还在飞行或等待结算的数量。</summary>
    private Meeting lastStop;
    private float time;
    private int flying = 1, pending;
    private bool stopped;

    /// <summary>离手后晶体能在本世界继续走完。</summary>
    protected override bool SurvivesSource => flights.Count != 0;

    /// <summary>建立画层，取得蓄势位置和第一帧的人体边界。</summary>
    /// <param name="input">已受理的来源、瞄准点和敌对关系。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = Source.flip ? Vector2.right : Vector2.left;
        FollowSource();
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        if (seekPrimaryTarget && assignedTarget == 0) LockPrimaryTarget();
        if (assignedTarget != 0)
            Note("乱晶阵位锁敌", LaunchPoint, 0f, forward, EffectEventKind.Preparing, assignedTarget);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            new ElementComposition(entropy: 1f), damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        drawing = Own(new ChaosSplintersDrawing(Root, appearance, unchecked((int)Id), wingSide, seekPrimaryTarget));
        Note("乱晶凝锋", LaunchPoint, 0f, forward, EffectEventKind.Preparing);
    }

    /// <summary>只在窄准星内找最近的可达敌人，找不到时仍朝原瞄点出手。</summary>
    private void LockPrimaryTarget()
    {
        Actor selected = null;
        float nearest = float.PositiveInfinity;
        Vector2 side = new(-forward.y, forward.x);
        var start = new AbilityCapsule(0, origin, origin, 0f, null);
        foreach (Actor candidate in CombatTargeting.EnemiesAround(origin, Range, enemies))
        {
            Vector2 foot = SpatialActorPose.Foot(candidate);
            Vector2 offset = foot - (Vector2)origin;
            float along = Vector2.Dot(forward, offset);
            if (along < LaunchLead || Mathf.Abs(Vector2.Dot(side, offset)) > .48f ||
                along > nearest || along == nearest && candidate.id >= selected.id)
                continue;

            Vector3 point = new(foot.x, foot.y, origin.z);
            var end = new AbilityCapsule(0, point, point, 0f, null);
            if (FirstBlock(start, end, out _, out _) <= 1f) continue;
            nearest = along;
            selected = candidate;
        }
        if (selected == null) return;
        aim = SpatialActorPose.Foot(selected);
        FollowSource();
        Note("乱晶主位锁敌", LaunchPoint, 0f, forward, EffectEventKind.Preparing, selected.id);
    }

    /// <summary>先推进母晶，再在同一帧推进已裂开的子晶，最后画出飞行与退场。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (flights.Count == 0)
        {
            FollowSource();
            if (elapsed >= ReleaseAt)
            {
                flights.Add(new Flight(0, LaunchPoint, forward, MainLength, MainRadius, MainSpeed, ReleaseAt, splitAt));
                Note("乱晶出手", LaunchPoint, ReleaseAt, forward, EffectEventKind.Released);
            }
        }

        if (flying > 0)
        {
            CaptureBodies();
            if (flights.Count == 1)
            {
                Sweep(flights[0], elapsed);
                ResolveMeetings();
                if (flying > 0 && elapsed >= splitAt) Split();
            }

            if (flights.Count > 1)
            {
                for (int index = 1; index < flights.Count; index++) Sweep(flights[index], elapsed);
                ResolveMeetings();
            }
            if (flying > 0) RememberBodies();
        }

        time = elapsed;
        if (flying == 0 && elapsed >= lastStop.At + (HasGrandForm ? ChaosSplintersDrawing.GrandWake : ChaosSplintersDrawing.WakeLife)
            && pending == 0)
        {
            Note("乱晶散尽", lastStop.Point, elapsed, lastStop.Flight.Direction, EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(origin, LaunchPoint, forward, elapsed, splitAt, flights, flashes, grandWingContact);
    }

    /// <summary>出手前从施术人的实际位置更新手前晶体和瞄准方向。</summary>
    private void FollowSource()
    {
        origin = SpatialActorPose.Foot(Source);
        Vector2 offset = aim - (Vector2)origin;
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
        origin.z += Mathf.Clamp(SpatialActorPose.Height(Source) * .50f, .23f, .88f);
    }

    /// <summary>母晶离手时的中心。</summary>
    private Vector3 LaunchPoint => origin + (Vector3)(forward * LaunchLead);

    /// <summary>在同一时点沿三个方向放出实体。尖端的终点都距起点六格。</summary>
    private void Split()
    {
        Flight main = flights[0];
        main.EndAt = splitAt;
        Vector3 point = main.At(splitAt);
        Note("乱晶裂开", point, splitAt, forward, EffectEventKind.Active);
        if (HasGrandForm) Note("乱晶翻晶脊", point, splitAt, forward, EffectEventKind.Active);
        Vector2 left = new(-forward.y, forward.x);
        for (int lane = 1; lane >= -1; lane--)
        {
            int index = 2 - lane;
            float angle = lane * spread * Mathf.Deg2Rad;
            Vector2 direction = forward * Mathf.Cos(angle) + left * Mathf.Sin(angle);
            float length = lane == 0 ? .70f : lane > 0 ? .53f : .58f;
            float radius = lane == 0 ? .125f : .105f;
            Vector3 start = point + (Vector3)(lane == 0 ? forward * .17f : left * (.22f * lane) - forward * .16f);
            Vector2 offset = (Vector2)(start - origin) + direction * (length * .5f);
            float along = Vector2.Dot(offset, direction);
            float journey = Mathf.Sqrt(Range * Range - offset.sqrMagnitude + along * along) - along;
            flights.Add(new Flight(index, start, direction, length, radius, ShardSpeed,
                splitAt, splitAt + journey / ShardSpeed));
            Note(ShardPhase(index - 1), start, splitAt, direction, EffectEventKind.Released);
        }
        flying = 3;
    }

    /// <summary>给实录分别标记左、中、右子晶的真实起点。</summary>
    /// <param name="index">从左到右的子晶序号。</param>
    private static string ShardPhase(int index) => index switch
    {
        0 => "左晶飞出",
        1 => "中晶飞出",
        _ => "右晶飞出"
    };

    /// <summary>复用共用选敌入口，已经命中的人物不再参与下一帧的查找。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, touched, bodies);

    /// <summary>保存人物的本帧边界，下一帧和晶体一道做连续扫掠。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>先找到挡路格，再收集挡点之前与移动人体实际相交的触点。</summary>
    /// <param name="flight">母晶或一块子晶的独立飞行。</param>
    /// <param name="elapsed">本帧时点，用于截取同一段人物位移。</param>
    private void Sweep(Flight flight, float elapsed)
    {
        if (flight.EndAt < float.PositiveInfinity) return;
        float start = Mathf.Max(time, flight.StartAt), end = Mathf.Min(elapsed, flight.ReachAt);
        var first = flight.Boundary(start);
        var last = flight.Boundary(end);
        float block = FirstBlock(first, last, out Vector3 surface, out bool wall);
        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var before = previous.At(current, frameStart);
            var after = previous.At(current, frameEnd);
            if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, block,
                    out float fraction, out Vector3 point, out _)) continue;

            Vector3 bodyAxis = Vector3.Lerp(before.A, after.A, fraction);
            bodyAxis.z = point.z;
            if (FirstBlock(new AbilityCapsule(0, point, point, 0f, null),
                    new AbilityCapsule(0, bodyAxis, bodyAxis, 0f, null), out _, out _) <= 1f) continue;
            meetings.Add(new Meeting(flight, Mathf.Lerp(start, end, fraction), point, body.Id, EffectEventKind.Contact));
        }

        if (block <= 1f)
            meetings.Add(new Meeting(flight, Mathf.Lerp(start, end, block), surface, 0,
                wall ? EffectEventKind.Clash : EffectEventKind.Recovering));
        else if (flight.Index != 0 && end >= flight.ReachAt)
            meetings.Add(new Meeting(flight, end, flight.Tip(end), 0, EffectEventKind.Recovering));
    }

    /// <summary>用共用扫掠检查实际方格，返回首个格面及其是否为实体墙或山地阻挡。</summary>
    /// <param name="first">晶体或视线的前态。</param>
    /// <param name="last">同一轨迹的后态。</param>
    /// <param name="point">格面上实际相交的位置。</param>
    /// <param name="wall">挡路的是实体格，而非地图或任务边界。</param>
    private float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, out Vector3 point, out bool wall)
        => FirstBlock(first, last, Map, tile => order.WorldScope?.Allows(AbilityId, tile) != false, out point, out wall);

    internal static float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, MapBox map,
        Func<WorldTile, bool> allowed, out Vector3 point, out bool wall)
    {
        point = default;
        wall = false;
        float nearest = float.PositiveInfinity;
        float radius = first.Radius;
        Vector3 min = Vector3.Min(Vector3.Min(first.A, first.B), Vector3.Min(last.A, last.B));
        Vector3 max = Vector3.Max(Vector3.Max(first.A, first.B), Vector3.Max(last.A, last.B));
        int left = Mathf.CeilToInt(min.x - radius) - 1, right = Mathf.FloorToInt(max.x + radius);
        int bottom = Mathf.CeilToInt(min.y - radius) - 1, top = Mathf.FloorToInt(max.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool solid = tile?.Type.block == true || tile?.Type.wall == true || tile?.top_type?.wall == true;
            if (!solid && tile != null && allowed(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) ||
                at > nearest || at == nearest && (wall || !solid)) continue;
            AbilityBoxContact.Distance(first, last, cell, cell, at, out _, out point);
            if (solid && at == 0f && point.x > column && point.x < column + 1f &&
                point.y > row && point.y < row + 1f)
            {
                Vector3 direction = first.B - first.A;
                float across = direction.x == 0f ? float.PositiveInfinity :
                    (point.x - column - (direction.x < 0f ? 1f : 0f)) / direction.x;
                float along = direction.y == 0f ? float.PositiveInfinity :
                    (point.y - row - (direction.y < 0f ? 1f : 0f)) / direction.y;
                float back = Mathf.Min(across, along);
                if (!float.IsPositiveInfinity(back)) point -= direction * back;
            }
            nearest = at;
            wall = solid;
        }
        return nearest;
    }

    /// <summary>按真实时点处理同帧的所有路径，同一敌人只保留最早触点。</summary>
    private void ResolveMeetings()
    {
        meetings.Sort(static (left, right) =>
        {
            int when = left.At.CompareTo(right.At);
            if (when != 0) return when;
            int shard = left.Flight.Index.CompareTo(right.Flight.Index);
            return shard != 0 ? shard : left.Target.CompareTo(right.Target);
        });
        foreach (Meeting meeting in meetings)
        {
            if (meeting.Target != 0)
            {
                if (touched.Add(meeting.Target)) Strike(meeting);
                continue;
            }

            meeting.Flight.EndAt = meeting.At;
            lastStop = meeting;
            flying--;
            bool wall = meeting.Kind == EffectEventKind.Clash;
            if (wall) flashes.Add(meeting);
            Note(wall ? "乱晶撞墙" : "乱晶飞止", meeting.Point, meeting.At, meeting.Flight.Direction, meeting.Kind);
        }
        meetings.Clear();
    }

    /// <summary>触身处只亮一次，扣血或护盾吸收由正式队列确认。</summary>
    /// <param name="meeting">整招对这一名敌人的首次实体接触。</param>
    private void Strike(Meeting meeting)
    {
        flashes.Add(meeting);
        if (HasGrandForm && !seekPrimaryTarget && grandWingContact == null)
        {
            grandWingContact = meeting;
            Note("乱晶触点开翼", meeting.Point, meeting.At, meeting.Flight.Direction, EffectEventKind.WorldResult,
                meeting.Target);
        }
        Vector2 direction = meeting.Flight.Direction;
        Note("乱晶触敌", meeting.Point, meeting.At, direction, EffectEventKind.Contact, meeting.Target);
        if (CombatDamageEffects.QueueContact(damage, meeting.Target, meeting.Point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0 ||
                    result.HealthLost <= 0 && result.ShieldAbsorbed <= 0f) return;
                bool hurt = result.HealthLost > 0;
                if (hurt && meeting.Target == assignedTarget)
                    Note("乱晶锁敌受伤", meeting.Point, meeting.At, direction, EffectEventKind.WorldResult, meeting.Target);
                if (hurt) ReportResult(SpellResultKind.Damage, meeting.Point, direction, meeting.Target,
                    result.HealthLost, height: meeting.Point.z);
                Report(hurt ? "乱晶受伤" : "乱晶护盾吸收", meeting.Point, meeting.At, direction,
                    meeting.Target, result.HealthLost, result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : EffectEventKind.Clash,
                    strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: meeting.Point.z);
            }))
            pending++;
    }

    /// <summary>把实际高度和来向一同交给录制入口。</summary>
    /// <param name="phase">供实录识别的阶段名。</param>
    /// <param name="point">实际位置和高度。</param>
    /// <param name="at">本次施放内的时点。</param>
    /// <param name="direction">这一块晶体的来向。</param>
    /// <param name="kind">事件的用途。</param>
    /// <param name="target">有接触时为人物编号。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 direction, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, direction, target, kind: kind, height: point.z);

    /// <summary>停止后忽略迟到的受击结果。同一世界内的提前退出记一次中止。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Note("乱晶中止", LaunchPoint, time, forward, EffectEventKind.Interrupted);
    }

    /// <summary>一块实体的固定直线、大小和出现时点。</summary>
    /// <param name="index">母晶为零，三个碎晶依次为一至三。</param>
    /// <param name="start">首次出现的实际中心。</param>
    /// <param name="direction">固定的飞行方向。</param>
    /// <param name="length">尖端到后缘的全长。</param>
    /// <param name="radius">扫掠和绘制共用的半宽。</param>
    /// <param name="speed">每世界秒飞过的地块数。</param>
    /// <param name="startAt">出现时点。</param>
    /// <param name="reachAt">无遮挡时飞完的时点。</param>
    internal sealed class Flight(int index, Vector3 start, Vector2 direction, float length, float radius,
        float speed, float startAt, float reachAt)
    {
        /// <summary>飞行的顺序、方向、外形和时间窗口。</summary>
        internal readonly int Index = index;
        internal Vector2 Direction = direction;
        internal Func<float, Vector3> Route;
        internal readonly float Length = length, Radius = radius, StartAt = startAt, ReachAt = reachAt;

        /// <summary>撞墙、到头或裂开后记录实际停止时点。</summary>
        internal float EndAt = float.PositiveInfinity;

        /// <summary>沿固定方向取晶体中心。</summary>
        /// <param name="at">施放内的时点。</param>
        internal Vector3 At(float at) => Route?.Invoke(at) ?? start + (Vector3)(Direction * ((at - StartAt) * speed));

        /// <summary>晶体在指定时点的最前尖端。</summary>
        /// <param name="at">施放内的时点。</param>
        internal Vector3 Tip(float at) => At(at) + (Vector3)(Direction * (Length * .5f));

        /// <summary>沿晶体长轴放置用于持续扫掠的窄边界。</summary>
        /// <param name="at">施放内的时点。</param>
        internal AbilityCapsule Boundary(float at)
        {
            Vector3 centre = At(at), half = Direction * (Length * .5f - Radius);
            return new AbilityCapsule(0, centre - half, centre + half, Radius, null);
        }
    }

    /// <summary>同一小段飞行中确认的触敌、撞墙或飞止。</summary>
    /// <param name="flight">发生结果的晶体。</param>
    /// <param name="at">第一次接触或飞尽的时点。</param>
    /// <param name="point">实际相交的位置，飞尽时取尖端。</param>
    /// <param name="target">碰到的人物编号。</param>
    /// <param name="kind">事件类别。</param>
    internal readonly struct Meeting(Flight flight, float at, Vector3 point, long target, EffectEventKind kind)
    {
        /// <summary>实际触点所属的晶体、相交时间和位置。</summary>
        internal readonly Flight Flight = flight;
        internal readonly float At = at;
        internal readonly Vector3 Point = point;

        /// <summary>本次事件的类别，以及碰到的人物编号。</summary>
        internal readonly long Target = target;
        internal readonly EffectEventKind Kind = kind;
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && ChaosSplintersDrawing.PaintPose(actor, renderer, forward, time);
}
