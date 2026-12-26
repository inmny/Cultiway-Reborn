using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>本步有可用格挡面时才为来招查询额外候选。</summary>
    private bool hasBodyGuardShapes;

    /// <summary>共用空间查询，但不覆盖正在迭代的其他候选。</summary>
    private readonly List<int> bodyGuardCandidates = new();
    private readonly List<AbilityCapsule> arrowGuardShapes = new();

    /// <summary>投射物按持物的实际作用面，返回到目前为止最早的接触。</summary>
    internal static bool SweepGuard(in AbilityCapsule start, in AbilityCapsule end, List<AbilityCapsule> faces,
        ref float limit, out Vector3 contact)
    {
        contact = default;
        bool found = false;
        foreach (var face in faces)
        {
            if (!AbilityPairSweep.Find(start, end, face, face, out float at, out Vector3 point, out _) || at >= limit) continue;
            found = true;
            limit = at;
            contact = point;
        }
        return found;
    }

    /// <summary>只对确认的交锋结算一次剩余容量。</summary>
    internal static float SpendGuard(AbilityCast guard, ref float remaining, Vector3 point, float force)
    {
        float spent = Mathf.Min(remaining, force);
        if (spent <= 0f) return 0f;
        remaining -= spent;
        guard.ConfirmClash(-1, point, spent);
        return spent;
    }

    /// <summary>离手箭与已架起的真实盾面交锋。先找到挡点，确认它先于人物命中后再扣承力。</summary>
    internal static bool FindArrowGuard(Vector3 from, Vector3 to, float radius, Kingdom kingdom, long source,
        float force, float limit, out Vector3 point, out Action confirm)
    {
        point = default;
        confirm = null;
        if (simulation?.hasBodyGuardShapes != true) return false;
        var enemies = new Combat.CombatTargeting.CastEnemies(source, kingdom);
        Vector3 direction = (from - to).normalized;
        Vector3 start = BarrierWorldPoint(from), end = BarrierWorldPoint(to);
        var a = new AbilityCapsule(-1, start, start, radius, null);
        var b = new AbilityCapsule(-1, end, end, radius, null);
        RunningCast winner = null;
        Vector3 touch = default;
        var shapes = simulation.arrowGuardShapes;
        foreach (RunningCast guard in casts)
        {
            if (!guard.BodyControlled || guard.BodyGuardRemaining < force || !guard.Cast.BodyContactEnabled ||
                guard.Cast.Role(-1) != ConstructionContactRole.Barrier || guard.Body.Weapon?.getAsset()?.group_id != "shield" ||
                !enemies.Matches(guard.Source) || !guard.Body.IsWeaponCurrent(guard.Source) ||
                guard.Cast.BodyPose is not BodyPose pose ||
                Vector2.Distance(guard.Source.current_position, (start + end) * .5f) > 2.1f + Vector2.Distance(start, end) * .5f ||
                Vector3.Dot(direction, guard.Body.GuardNormal(pose)) < guard.Cast.Plan.Body.Guard.MinimumDot)
                continue;
            guard.Body.AppendWeaponObstacleShapes(pose, shapes);
            if (!SweepGuard(a, b, shapes, ref limit, out var meet)) continue;
            winner = guard;
            touch = meet;
        }
        if (winner == null) return false;
        point = Vector3.Lerp(from, to, limit);
        confirm = () =>
        {
            float before = winner.BodyGuardRemaining;
            if (SpendGuard(winner.Cast, ref winner.BodyGuardRemaining, touch, force) <= 0) return;
            ConfirmBodyFeedback(winner, touch);
            ActorActions.Pulse(winner.Source, ActorReactionKind.Guard, direction, LogicTime,
                Mathf.Clamp(force / before, .25f, 1f));
            RespondToBodyResult(winner, winner.BodyGuardRemaining <= 0f ? BodyActionResult.Blocked : BodyActionResult.Contact);
            PublishSpellResult(winner, Core.Skills.Spells.SpellEventKind.Blocked, touch, source, force,
                Core.Skills.Spells.SpellSubject.Actor, direction, winner.BodyGuardRemaining > 0f);
        };
        return true;
    }

    /// <summary>没有空间碰撞面的来击，共用真实守势、距离和迎击方向。</summary>
    /// <param name="cast">防守动作。</param><param name="body">实际持物。</param><param name="incoming">来敌相对位置。</param>
    /// <param name="forward">起手朝向。</param><param name="shield">是否以盾面承力。</param><param name="melee">是否近战来击。</param>
    internal static bool FacesStrike(AbilityCast cast, BodyActionBinding body, Vector2 incoming, Vector2 forward, bool shield, bool melee)
    {
        if (!cast.BodyContactEnabled || cast.Role(-1) != ConstructionContactRole.Barrier ||
            cast.BodyPose is not BodyPose pose || !shield && (!melee || incoming.sqrMagnitude > 6.25f)) return false;
        Vector2 facing = shield ? (Vector2)body.GuardNormal(pose) : forward;
        return Vector2.Dot(incoming.normalized, facing.normalized) >= cast.Plan.Body.Guard.MinimumDot;
    }

    /// <summary>原版近战没有空间来袭面时，用有效时段里的盾、枪杆或剑刃接住正面的一击。</summary>
    internal static void AbsorbNativeGuardedHit(Actor defender, BaseSimObject source, ref float damage)
    {
        string group = defender.getWeaponAsset()?.group_id;
        if (!ActorActionControl.IsBusy(defender.id) || group is not ("shield" or "spear" or "sword" or "axe" or "hammer") ||
            Core.Combat.DamageResolutionContext.ForAttack(source.getID(), defender.id)?.ContactPoint != null) return;
        var guard = casts.Find(value => value.Source == defender && value.BodyControlled &&
            value.BodyGuardRemaining > 0f && value.Cast.BodyContactEnabled &&
            value.Cast.Role(-1) == ConstructionContactRole.Barrier && value.Body.IsWeaponCurrent(defender));
        if (guard == null || guard.Cast.BodyPose is not BodyPose pose) return;
        Vector2 direction = source.current_position - defender.current_position;
        if (!FacesStrike(guard.Cast, guard.Body, direction, guard.Direction, group == "shield",
                source.isActor() && source.a.getWeaponAsset()?.group_id != "bow")) return;
        float before = guard.BodyGuardRemaining;
        float spent = Mathf.Min(damage, before);
        guard.BodyGuardRemaining -= spent;
        damage -= spent;
        var matrix = guard.Cast.Plan.Body.WeaponForm == null ? default : guard.Cast.Plan.Body.HeldWeaponMatrix(pose);
        Vector3 point = guard.Body.StrokePoint(matrix, pose.Hand, guard.Cast.Age) ?? pose.EffectorPoint;
        Combat.CombatContactFeedback.ClashSound(point, AbilityMatters.Resolve("physical", null, "body guard"));
        guard.Cast.ConfirmClash(-1, point, spent);
        ConfirmBodyFeedback(guard, point);
        ActorActions.Pulse(defender, ActorReactionKind.Guard, direction, LogicTime,
            Mathf.Clamp(spent / before, .25f, 1f));
        if (spent > 0f) RespondToBodyResult(guard, guard.BodyGuardRemaining <= 0f
            ? BodyActionResult.Blocked : BodyActionResult.Contact);
        if (spent > 0f)
            PublishSpellResult(guard, Core.Skills.Spells.SpellEventKind.Blocked, point,
                source.getID(), spent, source.isActor() ? Core.Skills.Spells.SpellSubject.Actor : Core.Skills.Spells.SpellSubject.Object,
                direction, damage <= 0f && guard.BodyGuardRemaining > 0f);
    }

    /// <summary>从真实运动与动作窗口中，选择来向正确的敌对防御面。</summary>
    /// <param name="attack">已经具备攻击作用的真实部位。</param><param name="touchFrom">来势可用的真实攻击路径起点。</param><param name="step">共同预测秒数。</param>
    /// <param name="include">把成立的候选交给共同时间排序。</param>
    private void FindBodyGuards(in ShapeMotion attack, float step, float touchFrom, Action<ContactChoice> include)
    {
        if (singleActingNode) return;
        RunningCast striker = attack.Running;
        bool body = attack.To.Node < 0;
        if (body && (!striker.Cast.Plan.Body.Construction.HasTouchRelations ||
                     striker.WeaponConstraint?.Active == true || striker.Connection?.Active == true && striker.Connection.WeaponOnly)) return;
        bool attackChanged = body && striker.Cast.ContactScopeChanged(-1);
        shapeIndex.Query(attack.Bounds, bodyGuardCandidates);
        CastAuthority owner = attack.Running.Owner(attack.To.Node);
        foreach (int index in bodyGuardCandidates)
        {
            ShapeMotion defense = shapes[index];
            RunningCast guard = defense.Running;
            if (defense.To.Node >= 0 || guard.BodyGuardRemaining <= 0f || guard == attack.Running ||
                !guard.BodyControlled || !owner.IsHostileTo(guard.Owner(-1)) && !guard.Owner(-1).IsHostileTo(owner) ||
                !TouchPath(defense, step, out float defenseFrom)) continue;
            var cast = guard.Cast;
            bool changed = cast.ContactScopeChanged(-1);
            for (int a = attackChanged ? 1 : 0; a >= 0; a--)
            {
                int attackStage = a == 1 ? striker.Cast.PreviousBodyStage : striker.Cast.BodyStage;
                float from = 0f, until = 1f;
                if (body && (!striker.Cast.Plan.Body.Stages[attackStage].Attacks || BodyStrikeForce(striker, attackStage) <= 0f ||
                             !striker.Cast.ContactInterval(-1, attackStage, out from, out until))) continue;
                from = Mathf.Max(from, Mathf.Max(touchFrom, defenseFrom));
                if (attackChanged && a == 0) from = 1f;
                if (changed) AddBodyGuardCandidate(attack, defense, cast.PreviousBodyStage, attackStage, step, from, until,
                    true, a == 1, include);
                AddBodyGuardCandidate(attack, defense, cast.BodyStage, attackStage, step, changed ? 1f : from, until,
                    false, a == 1, include);
            }
        }
    }

    /// <summary>仅在限定的动作时段内扫掠真实形状，并用接触处的真实来向核对正面。</summary>
    /// <param name="attack">来袭形状。</param><param name="defense">格挡形状。</param><param name="stage">实际防御阶段。</param>
    /// <param name="step">本步长度。</param><param name="first">来势可接触的起点。</param>
    /// <param name="last">来势可接触的终点。</param><param name="oldGuard">动作边界前的旧格挡。</param>
    /// <param name="oldAttack">动作边界前的旧来招。</param><param name="include">共同候选入口。</param>
    private static void AddBodyGuardCandidate(in ShapeMotion attack, in ShapeMotion defense, int stage, int attackStage, float step,
        float first, float last, bool oldGuard, bool oldAttack, Action<ContactChoice> include)
    {
        RunningCast guard = defense.Running;
        if (guard.Cast.Plan.Body.Stages[stage].Attacks ||
            !guard.Cast.ContactInterval(-1, stage, out float from, out float until)) return;
        from = Mathf.Max(first, from);
        until = Mathf.Min(last, until);
        if (!defense.Continuous || !attack.Continuous) from = 1f;
        if (from > until) return;
        if (!GuardPair(attack.Running.Cast, attack.Running.Direction, attack.From, attack.To, attack.Continuous,
            defense.From, defense.To, guard.BeforeGuardNormal, guard.Body.GuardNormal(guard.Cast.BodyPose.Value),
            guard.Cast.Plan.Body.Guard.MinimumDot, from, until, out var fraction, out var point, out var normal,
            out var facing) || (oldGuard || oldAttack) && fraction >= 1f) return;
        include(new ContactChoice(attack, default, defense, fraction, point, normal, step, bodyGuardFacing: facing,
            guardAttackStage: attackStage));
    }

    /// <summary>格挡与攻击都可以移动。把精确碰撞裁到共同窗口，再用接触点的运动复核正反面。</summary>
    internal static bool GuardPair(AbilityCast cast, Vector3 direction, in AbilityCapsule start, in AbilityCapsule end,
        bool continuous, in AbilityCapsule guardStart, in AbilityCapsule guardEnd, Vector3 normalStart, Vector3 normalEnd,
        float minimumDot, float from, float until, out float fraction, out Vector3 point, out Vector3 normal, out Vector3 facing)
    {
        fraction = 0;
        facing = default;
        if (!AbilityPairSweep.Find(Slice(start, end, from), end, Slice(guardStart, guardEnd, from), guardEnd,
                out float at, out point, out normal)) return false;
        fraction = Mathf.Lerp(from, 1f, at);
        if (fraction > until) return false;
        facing = Vector3.Slerp(normalStart, normalEnd, fraction).normalized;
        Vector3 incoming = GuardIncoming(cast, direction, start, end, continuous, fraction, point);
        return Vector3.Dot(facing, -incoming.normalized) >= minimumDot;
    }

    /// <summary>射线读沿线朝向，移动或转动的形体读接触点的运动。</summary>
    private static Vector3 GuardIncoming(AbilityCast cast, Vector3 direction, in AbilityCapsule from,
        in AbilityCapsule to, bool continuous, float at, Vector3 point)
    {
        var shape = Slice(from, to, at);
        if (cast.IsRay(to.Node)) return shape.B - shape.A;
        if (to.Node < 0 && cast.Plan.Body.Strike.HasValue) return direction;
        if (!continuous) return Vector3.zero;
        var turn = new AbilitySweepTurn(from.SweepPose, to.SweepPose);
        if (turn.Active)
        {
            var pose = shape.SweepPose.Value;
            var start = from.SweepPose.Value;
            var end = to.SweepPose.Value;
            Vector3 local = Quaternion.Inverse(pose.Rotation) * (point - pose.Pivot);
            return turn.Velocity(start.Pivot + start.Rotation * local, end.Pivot + end.Rotation * local, at);
        }
        Vector3 axis = shape.B - shape.A;
        float along = axis.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(point - shape.A, axis) / axis.sqrMagnitude) : 0f;
        return Vector3.Lerp(to.A - from.A, to.B - from.B, along);
    }

    /// <summary>近身来势使用当前动作实际伤害倍率，再扣除这段已经被拦掉的比例。</summary>
    /// <param name="running">具备可用接触面的真实近身来招。</param><param name="stage">实际攻击段。</param>
    private static float BodyStrikeForce(RunningCast running, int stage) => BodyCorrespondenceForce(running) *
        running.Cast.ImpactAtStage(-1, stage).DamageScale * running.Cast.BodyStrikeScale(stage);

    /// <summary>只对真正拦住的来招扣除双方余量；不伪造人物命中。</summary>
    /// <param name="hit">共同时间选出的真实格挡。</param>
    private static void ResolveBodyGuard(in ContactChoice hit)
    {
        var attack = hit.Left.Running;
        int node = hit.Left.To.Node;
        var defense = hit.Right.Value;
        var guard = defense.Running;
        if (!guard.BodyControlled || !guard.Body.IsValid(guard.Source) || node < 0 && !attack.BodyControlled) return;
        int stage = hit.GuardAttackStage;
        float before = node < 0 ? BodyStrikeForce(attack, stage) : attack.Cast.RemainingForce(node);
        float guardBefore = guard.BodyGuardRemaining;
        float spent = SpendGuard(guard.Cast, ref guard.BodyGuardRemaining, hit.Point, before);
        if (spent <= 0f) return;
        if (attack.Exchange is { } exchange && exchange.Stage == stage && attack.Cast.UsesBodyWindow(node))
            exchange.Result |= Core.Combat.Tactical.CombatExchangeResult.Blocked;
        if (hit.LeftRayLength >= 0f && spent >= before) attack.Cast.ClipRay(node, hit.LeftRayLength);
        attack.Cast.ConfirmClash(node, hit.Point, spent);
        float after;
        if (node < 0)
        {
            after = Mathf.Max(0f, before - spent);
            attack.Cast.ReduceBodyStrike(stage, after / before);
            ConfirmBodyFeedback(attack, hit.Point);
            if (after == 0f && stage == attack.Cast.BodyStage && !RespondToBodyResult(attack, BodyActionResult.Blocked))
                attack.Cast.ExhaustBodyStage();
        }
        else
        {
            attack.Cast.ConsumeForceAtBodyGuard(node, spent);
            after = attack.Cast.RemainingForce(node);
        }
        ConfirmBodyFeedback(guard, hit.Point);
        if (spent > 0f) RespondToBodyResult(guard, guard.BodyGuardRemaining <= 0f
            ? BodyActionResult.Blocked : BodyActionResult.Contact);
        Combat.CombatContactFeedback.ClashSound(hit.Point,
            node < 0 ? AbilityMatters.Resolve("physical", null, "body guard") : attack.Cast.Matter(node));
        if (guard.Source.data?.id == guard.SourceId && spent > 0f)
            ActorActions.Pulse(guard.Source, ActorReactionKind.Guard, hit.Normal, LogicTime,
                Mathf.Clamp(spent / guardBefore, .25f, 1f));
        if (spent > 0f)
            PublishSpellResult(guard, Core.Skills.Spells.SpellEventKind.Blocked, hit.Point,
                attack.Owner(node).Id, spent, Core.Skills.Spells.SpellSubject.Actor,
                (Vector2)((hit.Left.To.A + hit.Left.To.B) * .5f) - guard.Source.current_position,
                after <= 0f && guard.BodyGuardRemaining > 0f);
        ClashConfirmed?.Invoke(new ConstructedClash(attack.Id, guard.Id, attack.Owner(node).Id, guard.Owner(-1).Id,
            node, -1, hit.Point, hit.Normal, LogicTime, attack.Cast.Age, guard.Cast.Age, spent,
            after, guard.BodyGuardRemaining, attack.SourceId, guard.SourceId, before - after,
            guardBefore - guard.BodyGuardRemaining, ContactPartPresent(attack, node), guard.BodyControlled,
            attack.Cast.Role(node), guard.Cast.Role(-1), hit.BodyGuardFacing, defense.To.Shape));
    }
}
