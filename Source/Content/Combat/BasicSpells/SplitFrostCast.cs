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

/// <summary>向前送出一片厚冰，主叶飞到半程才沿裂缝分为两片。</summary>
/// <param name="order">正式入口传入的目标、倍率和任务边界。</param>
/// <param name="scale">阵位形体倍率，厚冰提早向更外侧裂开。</param>
/// <param name="appearance">巨相的冰脊高度和增长时间。</param>
/// <param name="guidedSide">有选敌的阵位用这一侧裂片对准目标，零表示沿点选方向发出主叶。</param>
internal sealed partial class SplitFrostCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance appearance = default, int guidedSide = 0) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SplitFrost", "element_root/water",
        Cost, Range, 0f, target => new SplitFrostCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#b2e9ff")
        {
            Release = ReleaseAt,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, shape, _) => new SplitFrostCast(aim, part.Slot.Scale, shape,
                part.Selected == 0 ? 0 : part.Slot.Index % 2 == 0 ? 1 : -1)
        },
    };

    /// <summary>技能登记编号、灵力消耗和最大瞄准距离。</summary>
    internal const string AbilityId = "basic.split_frost";
    internal const float Cost = 5f, Range = 8f;

    /// <summary>离手时间、离手处和裂开处的冰叶中心距离。</summary>
    internal const float ReleaseAt = .18f, LaunchLead = .84f, SplitDistance = 3.94f;

    /// <summary>主叶及双片的飞行速度，以及原术的离轴角度。</summary>
    internal const float LeafSpeed = 9f, ShardSpeed = 10.5f, Spread = 13f;

    /// <summary>主叶的半长、半宽和首次触敌送入正常结算的基础冰伤。</summary>
    internal const float LeafHalf = .84f, LeafRadius = .45f, LeafDamage = 22f, ShardDamage = 15f;

    /// <summary>本次冰叶的长宽比例。增厚时仍让主叶从人物前方出手。</summary>
    private readonly float size = Mathf.Sqrt(scale);

    /// <summary>巨相只在实际冰片所在处长出冰脊和余影，最大形体以画布可用边长为限。</summary>
    private readonly SpellAppearance crest = new(Mathf.Min(appearance.Target, 8f), appearance.Seconds);
    private SplitFrostDrawing drawing;

    /// <summary>本次主叶裂成两片的时点，同时供碰撞和画法读取。</summary>
    private float SplitAt => ReleaseAt + (ActualSplitDistance - LaunchLead * size) / LeafSpeed;

    /// <summary>厚叶向更宽的两侧提前裂开。</summary>
    private float ActualSplitDistance => SplitDistance / (1f + .7f * (scale - 1f));
    private float ShardAngle => (Spread + 22f * (scale - 1f)) * Mathf.Deg2Rad;

    /// <summary>主叶和两个独立飞行的裂片。主叶在分裂处退出。</summary>
    private Flight leaf, left, right;

    /// <summary>前后两帧的人体边界和本次已经提交伤害的人物编号。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> noExclusions = new(), damaged = new();

    /// <summary>本次敌我关系和受击资料，离手后沿用原来的攻击归属。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long casterId;
    private GetHitEvent damage;

    /// <summary>瞄准点、实际出手基准和正前方。</summary>
    private Vector2 aim, forward;
    private Vector3 origin;

    /// <summary>上一帧时点、末次飞止、等待的伤害回执和退出状态。</summary>
    private float time;
    private Meeting lastStop;
    private int pending;
    private bool closed;

    /// <summary>离手后即使施术人离场，冰叶仍在同一世界飞完。</summary>
    protected override bool SurvivesSource => leaf != null;

    /// <summary>记录瞄准和初始人体边界，亮出手前将要飞出的冰叶。</summary>
    /// <param name="input">本次实际的来源、瞄准点和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = Source.flip ? Vector2.right : Vector2.left;
        casterId = Source.id;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(casterId, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, LeafDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        FollowSource();
        CaptureBodies();
        RememberBodies();
        drawing = Own(new SplitFrostDrawing(Root, crest, unchecked((int)Id)));
        Note("分霜凝叶", LaunchPoint, 0f, forward, EffectEventKind.Preparing);
        Draw(0f);
    }

    /// <summary>先扫主叶至裂点，再在同一帧推进双片，最后等待碎屑和已提交的伤害。</summary>
    /// <param name="elapsed">从受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (leaf == null)
        {
            FollowSource();
            if (elapsed >= ReleaseAt)
            {
                leaf = new Flight(0, LaunchPoint, forward, ReleaseAt, SplitAt, LeafSpeed, LeafHalf * size, LeafRadius * size);
                Note("分霜出手", LaunchPoint, ReleaseAt, forward, EffectEventKind.Released);
            }
        }

        if (leaf == null || leaf.Flying || left?.Flying == true || right?.Flying == true)
        {
            CaptureBodies();
            if (leaf?.Flying == true)
            {
                if (FindStop(leaf, elapsed) is { } stop) Stop(stop);
                else if (elapsed >= SplitAt) Split();
            }

            if (left != null)
            {
                Meeting? first = FindStop(left, elapsed), second = FindStop(right, elapsed);
                if (first.HasValue && second.HasValue && first.Value.At > second.Value.At)
                    (first, second) = (second, first);
                if (first.HasValue) Stop(first.Value);
                if (second.HasValue) Stop(second.Value);
            }

            RememberBodies();
        }

        time = elapsed;
        if (lastStop.Path != null && elapsed >= lastStop.At + drawing.RecoveryLife &&
            !leaf.Flying && left?.Flying != true && right?.Flying != true && pending == 0)
        {
            Note("分霜散尽", lastStop.Point, elapsed, lastStop.Path.Direction, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw(elapsed);
    }

    /// <summary>离手前跟随原版人物，用当前脚下高度和体高确定冰叶的位置。</summary>
    private void FollowSource()
    {
        origin = SpatialActorPose.Foot(Source);
        origin.z += Mathf.Clamp(SpatialActorPose.Height(Source) * .54f, .25f, .85f);
        Vector2 offset = aim - (Vector2)origin;
        if (offset.sqrMagnitude <= .0001f) return;
        forward = offset.normalized;
        if (guidedSide == 0 || offset.magnitude <= ActualSplitDistance + LeafHalf * size) return;

        // 从裂片离枝的位置反推主叶来向。裂片离手后仍按直线飞行。
        float turn = ShardAngle + Mathf.Asin((.22f * size * Mathf.Cos(ShardAngle) -
            (ActualSplitDistance - .13f * size) * Mathf.Sin(ShardAngle)) / offset.magnitude);
        forward = forward * Mathf.Cos(turn) -
            new Vector2(-forward.y, forward.x) * (guidedSide * Mathf.Sin(turn));
    }

    /// <summary>主叶离手的中心。</summary>
    private Vector3 LaunchPoint => origin + (Vector3)(forward * (LaunchLead * size));

    /// <summary>从主叶两侧放出实体，两个片尖的最大距离都由同一瞄准范围限制。</summary>
    private void Split()
    {
        leaf.EndAt = SplitAt;
        Vector3 centre = leaf.At(SplitAt);
        Note("分霜裂开", centre, SplitAt, forward, EffectEventKind.Active);
        left = LaunchShard(centre, 1, .63f, .24f);
        right = LaunchShard(centre, -1, .58f, .22f);
        Note("分霜左片离枝", left.Start, SplitAt, left.Direction, EffectEventKind.Released);
        Note("分霜右片离枝", right.Start, SplitAt, right.Direction, EffectEventKind.Released);
    }

    /// <summary>由裂缝一侧的位置和实际离轴角度，求出裂片到射程边缘的时间。</summary>
    /// <param name="centre">母叶裂开的中心。</param>
    /// <param name="side">沿施术方向左侧为一，右侧为负一。</param>
    /// <param name="half">该片的半长。</param>
    /// <param name="radius">该片的半宽。</param>
    private Flight LaunchShard(Vector3 centre, int side, float half, float radius)
    {
        Vector2 lateral = new(-forward.y, forward.x);
        float angle = ShardAngle;
        Vector2 direction = forward * Mathf.Cos(angle) + lateral * (side * Mathf.Sin(angle));
        Vector3 start = centre + (Vector3)((lateral * (.22f * side) - forward * .13f) * size);
        half *= size;
        radius *= size;
        Vector2 tip = (Vector2)(start - origin) + direction * half;
        float projection = Vector2.Dot(tip, direction);
        float travel = Mathf.Sqrt(Range * Range - tip.sqrMagnitude + projection * projection) - projection;
        return new Flight(side, start, direction, SplitAt, SplitAt + travel / ShardSpeed, ShardSpeed, half, radius);
    }

    /// <summary>已经受伤的敌人仍能挡住另一片，因此人体采集不跳过他们。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(origin, Range, enemies, noExclusions, bodies);

    /// <summary>保存本帧边界，下一帧与冰叶一起求实际的移动接触。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>结束该条轨迹，在真实触点碎裂。两片撞到同一人时，两片都停，只有先到的一片提交伤害。</summary>
    /// <param name="meeting">已经选出的首个触点或飞行终点。</param>
    private void Stop(Meeting meeting)
    {
        Flight path = meeting.Path;
        path.EndAt = meeting.At;
        path.Stop = meeting;
        lastStop = meeting;
        string part = path.Side == 0 ? "主叶" : path.Side > 0 ? "左片" : "右片";
        string resultName = meeting.Target != 0 ? "触敌" : meeting.Kind == EffectEventKind.Clash ? "撞墙" : "飞尽";
        Note("分霜" + part + resultName, meeting.Point, meeting.At, path.Direction, meeting.Kind, meeting.Target);
        if (meeting.Target == 0 || !damaged.Add(meeting.Target)) return;

        if (CombatDamageEffects.QueueContact(damage, meeting.Target, meeting.Point,
                path.Side == 0 ? 1f : ShardDamage / LeafDamage, result =>
                {
                    pending--;
                    if (closed || Map != World.world || result.SettledCount == 0 ||
                        result.HealthLost <= 0 && result.ShieldAbsorbed <= 0f) return;
                    bool hurt = result.HealthLost > 0;
                    if (hurt)
                        ReportResult(SpellResultKind.Damage, meeting.Point, path.Direction, meeting.Target,
                            result.HealthLost, height: meeting.Point.z);
                    Report(hurt ? "分霜伤害结算" : "分霜护盾吸收", meeting.Point, meeting.At, path.Direction,
                        meeting.Target, result.HealthLost, result.ShieldAbsorbed,
                        hurt ? EffectEventKind.Damage : EffectEventKind.Clash, height: meeting.Point.z);
                }))
            pending++;
    }

    /// <summary>离场后不再向本次施放写入结算回执。</summary>
    protected override void OnCancel() => closed = true;

    /// <summary>把实际来向和高度写进实机事件。</summary>
    /// <param name="phase">固定的可查事件名称。</param>
    /// <param name="point">实际世界触点，包括离地高度。</param>
    /// <param name="at">从受理以来的世界秒数。</param>
    /// <param name="direction">冰叶来向。</param>
    /// <param name="kind">事件所属的动作。</param>
    /// <param name="target">相碰人物的编号，其他情况为零。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 direction, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, direction, target, kind: kind, height: point.z);

    /// <summary>一片实体共用的轨迹、停止时间和厚度。</summary>
    /// <param name="side">主叶为零，左右片用对应横向符号。</param>
    /// <param name="start">实际出现时的中心。</param>
    /// <param name="direction">本片的实际来向。</param>
    /// <param name="startAt">本片开始飞行的时点。</param>
    /// <param name="reachAt">本片飞到射程边缘或主叶裂点的时点。</param>
    /// <param name="speed">每世界秒推进的地块数。</param>
    /// <param name="half">沿路径方向的半长。</param>
    /// <param name="radius">该片的半宽。</param>
    internal sealed class Flight(int side, Vector3 start, Vector2 direction, float startAt, float reachAt, float speed,
        float half, float radius)
    {
        /// <summary>所属侧、出发位置和实际来向。</summary>
        internal readonly int Side = side;
        internal readonly Vector3 Start = start;
        internal Vector2 Direction = direction;
        internal Func<float, Vector3> Route;

        /// <summary>轨迹起止时点和用于绘制及扫掠的半长、半宽。</summary>
        internal readonly float StartAt = startAt, ReachAt = reachAt, Half = half, Radius = radius;

        /// <summary>实际停止飞行的时间和原因。主叶自然裂开时没有撞点。</summary>
        internal float EndAt = float.PositiveInfinity;
        internal Meeting Stop;

        /// <summary>实体仍在运行。</summary>
        internal bool Flying => float.IsPositiveInfinity(EndAt);

        /// <summary>取实际飞行中心。</summary>
        /// <param name="at">要取样的施放时点。</param>
        internal Vector3 At(float at) => Route?.Invoke(at) ?? Start + (Vector3)(Direction * ((at - StartAt) * speed));

        /// <summary>以带圆边的厚实体覆盖叶尖和两侧。</summary>
        /// <param name="at">要取样的施放时点。</param>
        internal AbilityCapsule Boundary(float at)
        {
            Vector3 centre = At(at), inset = Direction * (Half - Radius);
            return new AbilityCapsule(0, centre - inset, centre + inset, Radius, null);
        }
    }

    /// <summary>一次飞止的轨迹、时点、表面触点和结算归属。</summary>
    /// <param name="path">停止飞行的这一片。</param>
    /// <param name="at">实际停止时点。</param>
    /// <param name="point">实际接触或结束位置。</param>
    /// <param name="target">碰到的人物编号，墙或空处为零。</param>
    /// <param name="kind">是触敌、碰墙还是飞尽。</param>
    internal readonly struct Meeting(Flight path, float at, Vector3 point, long target, EffectEventKind kind)
    {
        /// <summary>发生接触的那一片及其实际时点。</summary>
        internal readonly Flight Path = path;
        internal readonly float At = at;

        /// <summary>实际接触点、目标人物和结果类别。</summary>
        internal readonly Vector3 Point = point;
        internal readonly long Target = target;
        internal readonly EffectEventKind Kind = kind;
    }

    private void Draw(float at) =>
        drawing.Draw(origin, LaunchPoint, forward, size, at, SplitAt, leaf, left, right, left != null);
}
