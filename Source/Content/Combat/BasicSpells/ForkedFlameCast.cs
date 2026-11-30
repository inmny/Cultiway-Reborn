using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短蓄后同时沿两条斜路送出矮火，每次施放只给同一敌人结算一次火伤。</summary>
/// <param name="order">正式施放提供的倍率、攻击阵营和地块许可。</param>
/// <param name="appearance">本阵位的火脊外观倍率和生长时间。</param>
/// <param name="selected">该阵位选中的敌人。零表示原术按地点瞄准。</param>
/// <param name="aimOffset">以一支火舌对准所选敌人时，身体朝向的偏角。</param>
/// <param name="primary">当前阵位是否承担远景主相。</param>
internal sealed partial class ForkedFlameCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    long selected = 0L, float aimOffset = 0f, bool primary = false) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ForkedFlame", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#ff8952")
        {
            Release = ReleaseAt,
            Sequential = true,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, part, look, _) => Open(input, aim, look, part),
        },
    };

    /// <summary>登记编号、实际灵力、从脚下量起的最远距离和基础火伤。</summary>
    internal const string AbilityId = "basic.forked_flame";
    internal const float Cost = 4f, Range = 3.25f, BaseDamage = 18f;

    /// <summary>两支的偏角与厚度。距离上限包含舌尖的圆端。</summary>
    internal const float HalfAngle = 21f, Radius = .22f, RootReach = .26f;
    internal const float Lift = .29f;

    /// <summary>从起手量起的出焰、回身时点，以及每支停下后的散尽时长。</summary>
    internal const float ReleaseAt = .165f, Fade = .20f;
    internal const float RecoverAt = .48f;

    /// <summary>单支的地图方向、到梢时间及实测伸展长度。</summary>
    /// <param name="axis">以施放朝向为准的斜向。</param>
    /// <param name="reachAt">畅通时完整伸展的世界秒数。</param>
    internal sealed class Branch(Vector2 axis, float reachAt)
    {
        internal readonly Vector2 Axis = axis;
        internal readonly float ReachAt = reachAt;
        internal float PreviewReach, Reach;
        internal float StopAt = float.PositiveInfinity;

        /// <summary>被实际挡面截断时，高处火脊也停在挡点以内。</summary>
        internal bool Clipped;

        /// <summary>该时刻未考虑阻挡时，火舌圆端的中心距离。</summary>
        /// <param name="time">从起手经过的世界秒数。</param>
        internal float TipAt(float time, float reach = Range, float radius = Radius) =>
            Mathf.Lerp(RootReach, reach - radius, Mathf.InverseLerp(ReleaseAt, ReachAt, time));
    }

    /// <summary>一支火的实际触点及事件，目标为零时表示遇挡或到梢。</summary>
    /// <param name="time">触点发生的施放秒数。</param>
    /// <param name="point">带离地高度的真实位置。</param>
    /// <param name="axis">火舌来向。</param>
    /// <param name="target">接触的人物编号。</param>
    /// <param name="phase">该支遇挡或到梢的名称。</param>
    internal readonly struct Meeting(float time, Vector3 point, Vector2 axis, long target, string phase = null)
    {
        internal readonly float Time = time;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Axis = axis;
        internal readonly long Target = target;
        internal readonly string Phase = phase;
    }

    /// <summary>固定的脚位、真实方向和原版整身动作。</summary>
    private Vector3 foot;
    private Vector2 forward;
    private bool facingRight, interrupted;

    /// <summary>记录本阵位是否已有一支实际卷起巨相。</summary>
    private bool ridgeStarted;
    private BodyControlLease stance;
    private ForkedFlameDrawing drawing;
    private Branch[] branches;

    /// <summary>本次选敌和标准受击资料，以及帧间人物边界。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> touched = new();

    /// <summary>按两支共同的时间线处理接触，火星只读实际记录。</summary>
    private readonly List<Meeting> meetings = new();
    private readonly List<Meeting> sparks = new();
    private float time;
    private int pending;

    /// <summary>供基础法术登记。身体已经被占用时，受理入口会退回本次支付。</summary>
    /// <param name="input">实际施术者和瞄准方向。</param>
    /// <param name="order">正式选点请求。</param>
    internal static ForkedFlameCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Open(input, order, default, default);

    /// <summary>普通施放和阵位都在同一个身体占用检查之后创建。</summary>
    /// <param name="input">实际施术者和瞄准方向。</param>
    /// <param name="order">正式选点请求。</param>
    /// <param name="look">本阵位选中的外观。</param>
    /// <param name="part">原阵位顺序和选中的敌人。</param>
    private static ForkedFlameCast Open(PixelWorldCastInput input, ActiveAbilityTarget order, SpellAppearance look,
        SpellPatternPart part)
    {
        if (BodyControlState.IsBusy(input.Source.id, BodyOccupancy.Stance)) return null;
        // 人物落在一支火路上，另一支朝相邻外侧扫。原来的地点瞄准仍沿两支中线。
        float aimOffset = part.Selected == 0L ? 0f : (part.Slot.Index % 2 == 0 ? -HalfAngle : HalfAngle);
        return new ForkedFlameCast(order, look, part.Selected, aimOffset, part.Slot.Primary);
    }

    /// <summary>锁定脚位与两条斜路，开始蓄势和显示受真实挡面限制的预警。</summary>
    /// <param name="input">正式入口提供的瞄准点和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(Source);
        forward = (input.Target - (Vector2)foot).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        if (aimOffset != 0f)
        {
            float turn = aimOffset * Mathf.Deg2Rad;
            forward = forward * Mathf.Cos(turn) + new Vector2(-forward.y, forward.x) * Mathf.Sin(turn);
        }
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        branches = CreateBranches(forward);
        foreach (Branch branch in branches)
            branch.PreviewReach = FirstObstruction(branch.Axis, Range - Radius, out _, out _, out float tip)
                ? EdgeAt(tip) : Range;

        drawing = Own(new ForkedFlameDrawing(Root, foot, forward, unchecked((int)Id), appearance, primary));
        CombatTargeting.CaptureBodies(foot, Range, enemies, touched, bodies);
        RememberBodies();
        Note("岔火蓄势", foot, 0f, forward, EffectEventKind.Preparing);
    }

    internal static Branch[] CreateBranches(Vector2 forward)
    {
        Vector2 side = new(-forward.y, forward.x);
        float angle = HalfAngle * Mathf.Deg2Rad;
        Vector2 ahead = forward * Mathf.Cos(angle), spread = side * Mathf.Sin(angle);
        return [new Branch(ahead + spread, .375f), new Branch(ahead - spread, .355f)];
    }

    /// <summary>扫过两支实际路径，按先后提交接触，再更新画面和回身。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false || time < RecoverAt &&
            (stance?.IsHeld != true || (SpatialActorPose.Foot(Source) - foot).sqrMagnitude > .0225f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (float.IsPositiveInfinity(branches[0].StopAt) || float.IsPositiveInfinity(branches[1].StopAt))
        {
            CombatTargeting.CaptureBodies(foot, Range, enemies, touched, bodies);
            if (elapsed >= ReleaseAt)
            {
                if (time < ReleaseAt)
                    Note("岔火分焰", foot + Vector3.forward * Lift, ReleaseAt, forward, EffectEventKind.Released);
                meetings.Clear();
                foreach (Branch branch in branches)
                    if (float.IsPositiveInfinity(branch.StopAt)) Sweep(branch, elapsed);
                meetings.Sort(static (left, right) => left.Time == right.Time
                    ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
                foreach (Meeting meeting in meetings) Meet(meeting);
            }
            RememberBodies();
        }

        if (time < RecoverAt && elapsed >= RecoverAt)
        {
            stance.Dispose();
            Note("岔火回身", foot, RecoverAt, forward, EffectEventKind.Recovering);
        }
        time = elapsed;
        float finish = Mathf.Max(RecoverAt, Mathf.Max(branches[0].StopAt, branches[1].StopAt) + drawing.TailTime);
        if (elapsed >= finish && pending == 0)
        {
            Note("岔火散尽", foot, finish, forward, EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(branches, sparks, elapsed);
        if (!ridgeStarted && appearance.Target > 1f && elapsed >= ReleaseAt + .04f)
        {
            foreach (Branch branch in branches)
            {
                if (branch.Reach <= Range * .13f) continue;
                ridgeStarted = true;
                Note("岔火巨相起脊", At(branch.Axis, branch.Reach * .13f), elapsed,
                    branch.Axis, EffectEventKind.Active);
                break;
            }
        }
    }

    /// <summary>保留未触及人物的上一帧身体，下一帧与火舌同时推进。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies)
            if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>本支先取真实的挡面，再扫挡点前的敌身；另一支独立处理。</summary>
    /// <param name="branch">要沿自己的方向查询的火舌。</param>
    /// <param name="elapsed">当前帧时间，用来截取同段的人物移动。</param>
    private void Sweep(Branch branch, float elapsed)
    {
        float start = Mathf.Max(time, ReleaseAt), end = Mathf.Min(elapsed, branch.ReachAt);
        float first = branch.TipAt(start), last = branch.TipAt(end);
        bool blocked = FirstObstruction(branch.Axis, last, out Vector3 stop, out string phase, out float limit);
        float cutoff = blocked ? Mathf.InverseLerp(first, last, limit) : float.PositiveInfinity;
        branch.Reach = blocked ? EdgeAt(limit) : last + Radius;
        if (blocked || end >= branch.ReachAt)
        {
            branch.Clipped = blocked;
            branch.StopAt = blocked ? Mathf.Lerp(start, end, cutoff) : end;
            meetings.Add(new Meeting(branch.StopAt, blocked ? stop : At(branch.Axis, Range), branch.Axis, 0, phase));
        }
        if (cutoff <= 0f) return;

        AbilityCapsule before = Shape(branch.Axis, first), after = Shape(branch.Axis, last);
        Bounds area = AbilityContactIndex.Swept(before, after);
        float from = Mathf.InverseLerp(time, elapsed, start), until = Mathf.InverseLerp(time, elapsed, end);
        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
            AbilityCapsule bodyFrom = prior.At(current, from), bodyTo = prior.At(current, until);
            if (!area.Intersects(AbilityContactIndex.Swept(bodyFrom, bodyTo)) ||
                !AbilityPairSweep.FindWithin(before, after, bodyFrom, bodyTo, 0f, 1f, cutoff,
                    out float fraction, out Vector3 point, out _) ||
                !Allows(TileAt(point)) || !Allows(TileAt(Vector3.Lerp(bodyFrom.A, bodyTo.A, fraction)))) continue;

            meetings.Add(new Meeting(Mathf.Lerp(start, end, fraction), point, branch.Axis, body.Id));
        }
    }

    /// <summary>记录每支实际停下的位置，或把人物首次接触送入正式火伤队列。</summary>
    /// <param name="meeting">已经按发生时点排好顺序的碰触。</param>
    private void Meet(Meeting meeting)
    {
        if (meeting.Target == 0)
        {
            Note(meeting.Phase ?? "岔火到梢", meeting.Point, meeting.Time, meeting.Axis,
                meeting.Phase == null ? EffectEventKind.WorldResult : EffectEventKind.Clash);
            if (meeting.Phase != null) sparks.Add(meeting);
            return;
        }
        if (touched.Contains(meeting.Target) ||
            !CombatDamageEffects.QueueContact(damage, meeting.Target, meeting.Point, 1f, result => Settle(meeting, result)))
            return;

        touched.Add(meeting.Target);
        pending++;
        sparks.Add(meeting);
        Report("岔火触敌", meeting.Point, meeting.Time, meeting.Axis, meeting.Target,
            kind: EffectEventKind.Contact, height: meeting.Point.z);
    }

    /// <summary>从真实受击回执记录扣血、护盾或未伤。</summary>
    /// <param name="meeting">对应的实际触身。</param>
    /// <param name="result">正式受击系统给回的结果。</param>
    private void Settle(Meeting meeting, DamageSettlement result)
    {
        pending--;
        if (interrupted || Map != World.world || result.SettledCount == 0) return;
        bool hurt = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
        if (hurt)
            ReportResult(SpellResultKind.Damage, meeting.Point, meeting.Axis, meeting.Target, result.HealthLost,
                height: meeting.Point.z);
        if (hurt && meeting.Target == selected)
            Report("岔火选敌火伤", meeting.Point, meeting.Time, meeting.Axis, meeting.Target, result.HealthLost,
                kind: EffectEventKind.Damage, height: meeting.Point.z, strength: result.HealthLost);
        Report(hurt ? "岔火火伤" : shielded ? "岔火护盾吸收" : "岔火触而未伤",
            meeting.Point, meeting.Time, meeting.Axis, meeting.Target, result.HealthLost, result.ShieldAbsorbed,
            hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
            height: meeting.Point.z, strength: hurt ? result.HealthLost : result.ShieldAbsorbed);
    }

    /// <summary>沿锁定方向收身、送肩和回正，始终使用原版整身贴图。</summary>
    /// <param name="actor">原版当前正在画的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;
        return PaintPose(renderer, forward, facingRight, time);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool right, float time)
    {
        if (renderer.sprite == null) return false;
        float tuck = Mathf.SmoothStep(0f, 1f, time / ReleaseAt) *
            (1f - Mathf.SmoothStep(0f, 1f, (time - ReleaseAt) / .07f));
        float push = Mathf.SmoothStep(0f, 1f, (time - ReleaseAt) / .08f) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, RecoverAt, time)));
        Vector2 lean = forward * (.20f * push - .13f * tuck);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.07f * tuck),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: right);
        return true;
    }

    /// <summary>中断由共用施放回收身体和画层。</summary>
    protected override void OnCancel()
    {
        interrupted = !Finished;
        if (interrupted && drawing != null && Map == World.world)
            Note("岔火中断", foot, time, forward, EffectEventKind.Interrupted);
    }

    /// <summary>沿指定支路取得有真实离地高度的点。</summary>
    /// <param name="axis">单支火舌的地图方向。</param>
    /// <param name="reach">从脚下向前量的距离。</param>
    private Vector3 At(Vector2 axis, float reach) => At(foot, axis, reach);

    internal static Vector3 At(Vector3 foot, Vector2 axis, float reach) =>
        foot + (Vector3)(axis * reach) + Vector3.forward * Lift;

    /// <summary>有限长度的矮火实体，从固定窄根延伸到这一帧的舌尖。</summary>
    /// <param name="axis">单支火舌的方向。</param>
    /// <param name="tip">舌尖圆端的中心距离。</param>
    private AbilityCapsule Shape(Vector2 axis, float tip) => Shape(foot, axis, tip, Radius);

    internal static AbilityCapsule Shape(Vector3 foot, Vector2 axis, float tip, float radius) =>
        new(0, At(foot, axis, RootReach), At(foot, axis, tip), radius, null);

    /// <summary>读实际外缘。窄根已在挡面里面时，整支收住。</summary>
    /// <param name="tip">触及挡面时圆端的中心距离。</param>
    internal static float EdgeAt(float tip, float radius = Radius) => tip > RootReach ? tip + radius : 0f;

    /// <summary>把施放转折写入原版观测。</summary>
    /// <param name="phase">阶段名称。</param>
    /// <param name="point">事件发生的世界位置。</param>
    /// <param name="at">本次施放已经经过的秒数。</param>
    /// <param name="axis">当时的火向或人物朝向。</param>
    /// <param name="kind">事件类别。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 axis, EffectEventKind kind) =>
        Report(phase, point, at, axis, kind: kind, height: point.z);
}
