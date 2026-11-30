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

/// <summary>固定脚下和瞄准方向，从身体一侧扫出一记低位阳光刃。</summary>
/// <param name="order">正式入口受理的目标、倍率与任务边界。</param>
/// <param name="spread">开扇程度，超过一时以短刃换取更宽的扫角。</param>
/// <param name="appearance">阵位赐予光刃的外观和成形时长。</param>
internal sealed partial class SweepRayCast(ActiveAbilityTarget order, float spread = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SweepRay", "element_root/pos",
        Cost, Range, 0f, target => new SweepRayCast(target))
    {
        Pattern = new("#ffd479")
        {
            Release = ReleaseAt,
            Scale = true,
            Power = true,
            Sequential = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, look, _) => new SweepRayCast(target, part.Slot.Scale, look),
        },
    };

    /// <summary>正式编号、灵力消耗和从脚下算起的最远触点。</summary>
    internal const string AbilityId = "basic.sweep_ray";
    internal const float Cost = 6f, Range = 4.6f;

    /// <summary>转角、光刃根部距离、刃缘半宽与基础阳伤。</summary>
    internal const float HalfAngle = 17.5f, StartAt = .68f, EdgeRadius = .115f, BaseDamage = 20f;

    /// <summary>横展的光刃扫得更开更短，收束时则更窄；两者都遵守原术最远触点。</summary>
    private readonly float sweepHalfAngle = HalfAngle * spread * spread;
    private readonly float sweepReach = Range / Mathf.Sqrt(Mathf.Max(1f, spread));

    /// <summary>出刃、扫完及收光结束的世界秒数。</summary>
    internal const float ReleaseAt = .18f, RecoverAt = .35f, FinishAt = .54f;
    internal const float GrandRecover = .64f, GrandFinish = .94f;

    /// <summary>巨相用较长的转刃和回身拍子，让远景看清每次扫动的来向。</summary>
    private bool Grand => appearance.Target > 1f;
    private float recovery => Grand ? GrandRecover : RecoverAt;
    private float finish => Grand ? GrandFinish : FinishAt;

    /// <summary>一帧跨过较长的弧时，按这段时长重取沿刃遮挡；段内连续计算接触。</summary>
    internal const float OcclusionStep = .012f;

    /// <summary>接触的真实人物、位置、刃向和时点。</summary>
    /// <param name="target">被扫到的人物编号，墙或屏障为零。</param>
    /// <param name="point">实际接触点。</param>
    /// <param name="direction">接触时的刃向。</param>
    /// <param name="time">实际触及的时点。</param>
    internal readonly struct Contact(long target, Vector3 point, Vector2 direction, float time)
    {
        /// <summary>接触者编号、实际位置、刃向和时点。</summary>
        internal readonly long Target = target;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;
        internal readonly float Time = time;
    }

    /// <summary>某一时刻的光刃方向和裁短后的终点距离。</summary>
    /// <param name="direction">这一拍的刃向。</param>
    /// <param name="reach">脚下到刃尖的距离。</param>
    internal readonly struct Edge(Vector2 direction, float reach)
    {
        /// <summary>刃向及从脚下算起的实际长度。</summary>
        internal readonly Vector2 Direction = direction;
        internal readonly float Reach = reach;
    }

    /// <summary>除已接触人物外，保留前后两帧的真实身体边界。</summary>
    private readonly HashSet<long> touched = new();
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();

    /// <summary>当前短弧上的候选接触，以及已确认供画面使用的接触。</summary>
    private readonly List<Contact> contacts = new();
    private readonly List<Contact> flashes = new();

    /// <summary>原地站姿、固定脚下转轴与瞄准。扫向按人物左右镜像。</summary>
    private BodyControlLease stance;
    private Vector3 foot, pivot;
    private Vector2 forward;
    private float sweepSide;

    /// <summary>这帧扫完后留下的实际刃向和裁短范围。</summary>
    private Edge finalEdge;
    private SweepRayDrawing drawing;

    /// <summary>使用正式的敌我关系和标准伤害入口。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom attackKingdom;
    private GetHitEvent damage;

    /// <summary>正式受理时钟、前一帧时点、待结算数和本次是否已报告过挡光。</summary>
    private double started;
    private float time;
    private int pending;
    private bool reportedBlock, retired;

    /// <summary>原地短蓄光，瞄准的位置只读一次。</summary>
    /// <param name="input">正式施放的来向与敌我资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        pivot = new Vector3(foot.x, foot.y, .22f);
        forward = (input.Target - (Vector2)foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        sweepSide = (Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip) ? 1f : -1f;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        attackKingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, attackKingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            new ElementComposition(pos: 1f), damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new SweepRayDrawing(Root, foot, pivot, forward, sweepSide, sweepHalfAngle, recovery,
            appearance, Map, TileAllows, (anchor, axis, reach) =>
                ObstructedReach(anchor, axis, reach, Map, TileAllows, attackKingdom, Source.id), sweepReach));
        CaptureBodies();
        RememberBodies();
        drawing.Draw(foot, pivot, 0f, finalEdge, flashes);
        Report("转辉蓄光", drawing.ChargePoint(0f), 0f, Axis(-sweepHalfAngle), kind: EffectEventKind.Preparing,
            height: drawing.ChargeHeight(0f));
    }

    /// <summary>蓄光期间记录身体前态，出刃期间连续判定，扫完后只让已经发生的画面和结果收尾。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance?.IsHeld != true || order.WorldScope?.IsValid() == false ||
            (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .12f * .12f)
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (time < recovery)
        {
            CaptureBodies();
            if (elapsed >= ReleaseAt)
                AdvanceEdge(Mathf.Max(ReleaseAt, time), Mathf.Min(elapsed, recovery), elapsed);
            if (elapsed < recovery)
                RememberBodies();
            else
            {
                if (touched.Count == 0)
                    Report("转辉落空", At(finalEdge), recovery, finalEdge.Direction, height: pivot.z);
                Report("转辉收光", At(finalEdge), recovery, finalEdge.Direction,
                    kind: EffectEventKind.Recovering, height: pivot.z);
            }
        }

        time = elapsed;
        if (elapsed >= finish && pending == 0)
        {
            Report("转辉散尽", foot, elapsed, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(foot, pivot, elapsed, finalEdge, flashes);
    }

    /// <summary>取用和其他专属招式一致的敌对人物身体。</summary>
    private void CaptureBodies() => CombatTargeting.CaptureBodies(foot, sweepReach, enemies, touched, bodies);

    /// <summary>下帧沿人物真正走过的位置一同求交。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>按时间推进同一道刃。每段在实际扫边上检查遮挡，并在确定的时点留下余光。</summary>
    /// <param name="start">本帧实际扫动的起点。</param>
    /// <param name="end">本帧实际扫动的终点。</param>
    /// <param name="elapsed">人物本帧位置对应的时间。</param>
    private void AdvanceEdge(float start, float end, float elapsed)
    {
        Edge before = EdgeAt(start);
        if (time < ReleaseAt)
            Report("转辉出刃", (Vector2)pivot + before.Direction * StartAt, ReleaseAt, before.Direction,
                kind: EffectEventKind.Released, height: pivot.z);
        ReportBlock(before, start);

        do
        {
            float next = Mathf.Min(end, start + OcclusionStep);
            float stampAt = drawing.NextWakeTime;
            if (stampAt <= next) next = stampAt;
            Edge after = EdgeAt(next);
            Sweep(start, next, elapsed, before, after);
            ReportBlock(after, next);
            if (next == stampAt) drawing.RememberWake(pivot, after, next);
            start = next;
            before = after;
        } while (start < end);

        finalEdge = before;
    }

    /// <summary>用共用旋转扫边比较光刃和移动的身体，再在相交当刻核对真实刃长。</summary>
    /// <param name="start">本段时间起点。</param>
    /// <param name="end">本段时间终点。</param>
    /// <param name="elapsed">本帧世界时点，用于切取人物运动。</param>
    /// <param name="before">本段光刃前态。</param>
    /// <param name="after">本段光刃后态。</param>
    private void Sweep(float start, float end, float elapsed, Edge before, Edge after)
    {
        if (Mathf.Max(before.Reach, after.Reach) <= StartAt) return;
        AbilityCapsule first = Boundary(before), last = Boundary(after);
        Bounds swept = AbilityContactIndex.MeasureSweep(first, last, out float speed);
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        contacts.Clear();
        foreach (var body in bodies)
        {
            if (touched.Contains(body.Id)) continue;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = body.Boundary;
            AbilityCapsule a = previous.At(body.Boundary, from), b = previous.At(body.Boundary, until);
            if (!swept.Intersects(AbilityContactIndex.Swept(a, b)) ||
                !AbilityPairSweep.FindMeasured(first, last, a, b, 0f, 1f, float.PositiveInfinity,
                    speed, float.NaN, out float fraction, out _, out _)) continue;

            float at = Mathf.Lerp(start, end, fraction);
            if (TryContact(body.Id, at, a.At(b, fraction), out Contact contact) ||
                fraction < 1f && TryContact(body.Id, end, b, out contact))
                contacts.Add(contact);
        }
        contacts.Sort(static (left, right) => left.Time == right.Time
            ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
        foreach (Contact contact in contacts) Strike(contact);
    }

    /// <summary>只接纳当时的实体光刃确实碰到且仍有通路的身体。</summary>
    /// <param name="id">人物的稳定编号。</param>
    /// <param name="at">求出的接触时点。</param>
    /// <param name="body">当时的身体边界。</param>
    /// <param name="contact">复核后的触点。</param>
    private bool TryContact(long id, float at, in AbilityCapsule body, out Contact contact)
    {
        Edge edge = EdgeAt(at);
        return TryContact(id, body, at, pivot, edge, sweepReach, Map, TileAllows,
            (anchor, axis, reach) => ObstructedReach(anchor, axis, reach, Map, TileAllows, attackKingdom, Source.id),
            out contact);
    }

    internal static bool TryContact(long id, in AbilityCapsule body, float at, Vector3 pivot, Edge edge,
        float sweepReach, MapBox map, Func<WorldTile, bool> allowed, Func<Vector3, Vector2, float, float> clip,
        out Contact contact)
    {
        contact = default;
        if (edge.Reach <= StartAt) return false;
        AbilityCapsule blade = Boundary(pivot, edge);
        if (!AbilityPairSweep.Find(blade, blade, body, body, out _, out Vector3 point, out _)) return false;
        if (((Vector2)(point - pivot)).sqrMagnitude > sweepReach * sweepReach || !allowed(TileAt(map, point)) ||
            !allowed(TileAt(map, body.A))) return false;

        Vector2 toward = (Vector2)(body.A - pivot);
        float distance = toward.magnitude;
        if (distance > 0f && clip(pivot, toward / distance, distance) < distance) return false;
        contact = new Contact(id, point, edge.Direction, at);
        return true;
    }

    /// <summary>每个人物只提交一次，扣血和护盾事件取自真实回执。</summary>
    /// <param name="contact">刚确认的首次接触。</param>
    private void Strike(Contact contact)
    {
        Vector3 point = contact.Point;
        if (!CombatDamageEffects.QueueContact(damage, contact.Target, point, 1f, result =>
        {
            pending--;
            if (retired || Map != World.world || result.SettledCount == 0) return;
            float settledAt = (float)(Map.getCurWorldTime() - started);
            if (result.HealthLost > 0)
            {
                Report("转辉受伤", point, settledAt, contact.Direction, contact.Target, result.HealthLost,
                    result.ShieldAbsorbed, EffectEventKind.Damage, height: point.z);
                ReportResult(SpellResultKind.Damage, point, contact.Direction, contact.Target, result.HealthLost,
                    height: point.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("转辉护盾吸收", point, settledAt, contact.Direction, contact.Target, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: point.z);
        })) return;

        pending++;
        touched.Add(contact.Target);
        flashes.Add(contact);
        Report("转辉接触", point, contact.Time, contact.Direction, contact.Target,
            kind: EffectEventKind.Contact, height: point.z);
    }

    /// <summary>一道刃只报告首次遮挡，其他方向照常扫完。</summary>
    /// <param name="edge">该时点已经裁短的刃。</param>
    /// <param name="at">当时的世界时点。</param>
    private void ReportBlock(Edge edge, float at)
    {
        if (reportedBlock || edge.Reach >= sweepReach) return;
        reportedBlock = true;
        Vector2 point = At(edge);
        if (edge.Reach > StartAt)
            flashes.Add(new Contact(0, new Vector3(point.x, point.y, pivot.z), edge.Direction, at));
        Report("转辉挡光", point, at, edge.Direction, kind: EffectEventKind.Clash, height: pivot.z);
    }

    /// <summary>一次自然结束或中断即归还本次站姿和画层。</summary>
    protected override void OnCancel()
    {
        retired = true;
        if (!Finished && stance != null && Map == World.world)
            Report("转辉中断", foot, (float)(Map.getCurWorldTime() - started), forward, kind: EffectEventKind.Interrupted);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && stance?.IsHeld == true &&
        SweepRayDrawing.PaintPose(renderer, forward, sweepSide, time, recovery, finish, Grand);
}
