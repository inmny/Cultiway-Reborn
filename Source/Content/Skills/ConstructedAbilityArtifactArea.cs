using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>地面冲击的眩晕停止行动和待机动画，同时允许同次真实外力产生位移。</summary>
    private static readonly BaseStats impactDazeStats = CreateImpactDazeStats();

    /// <summary>这一击仍使用原眩晕状态，仅采用能承受外力的属性。</summary>
    private static BaseStats CreateImpactDazeStats()
    {
        var stats = new BaseStats();
        stats.addTag("frozen_ai");
        stats.addTag("stop_idle_animation");
        return stats;
    }

    /// <summary>圆形接触沿用原法宝的敌我判断，净化也可以接触原有友方。</summary>
    /// <param name="owner">本次真实归属。</param><param name="target">候选人物。</param>
    /// <param name="contact">本击的原作用。</param>
    private static bool MatchesArtifactArea(CastAuthority owner, Actor target, ArtifactAreaContact contact)
    {
        if (!owner.IsLive) return false;
        Actor source = owner.Actor;
        if (contact.RevealsConcealment)
            return CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Friendly) ||
                   source != target && SkillTargetRelationResolver.HasHostileRelation(source, target);
        return CombatTargeting.MatchesDisposition(source, target, contact.Disposition) ||
               contact.Purifies && CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Friendly);
    }

    /// <summary>圆面确认到人物后，兑现原法宝的伤害、震退或实际解除。</summary>
    /// <param name="running">本次施放。</param><param name="node">真正接触的圆面。</param>
    /// <param name="target">真实接触的人物。</param><param name="point">真实接触位置。</param>
    /// <param name="contact">出手时冻结的资料。</param>
    private static ConstructedTargetResponse ApplyArtifactAreaContact(RunningCast running, int node, Actor target,
        Vector3 point, ArtifactAreaContact contact)
    {
        CastAuthority owner = running.Owner(node);
        if (!MatchesArtifactArea(owner, target, contact)) return default;
        Actor source = owner.Actor;
        long generation = worldGeneration, targetId = target.id;
        if (contact.ApplyEffect != null || contact.ApplyStatus != null || contact.ApplyConfirmed != null)
        {
            bool dealsDamage = contact.Damage > 0f;
            if (!contact.DamageFirst)
            {
                running.CompleteArtifactPulse ??= contact.AfterPulse;
                ApplyEffect();
            }
            DamageSettlement settled = dealsDamage && generation == worldGeneration && target.data?.id == targetId
                ? SettleAreaDamage(owner, targetId, contact.Damage) : default;
            Vector3 movement = Vector3.zero;
            bool moved = false;
            if (generation == worldGeneration && target.data?.id == targetId && target.isAlive())
            {
                if (contact.DamageFirst)
                {
                    running.CompleteArtifactPulse ??= contact.AfterPulse;
                    ApplyEffect();
                }
                if (contact.Force != 0f)
                {
                    moved = ApplyArtifactAreaForce(running, node, source, target, contact.Force, out movement);
                    Vector2 applied = movement;
                    if (moved && applied.sqrMagnitude > 0f && contact.Force < 0f)
                        contact.Beat?.Report(new SpellEvent(SpellEventKind.Pulled,
                            ArtifactResultWriter.Body(target), targetId, applied.magnitude, applied.normalized));
                }
            }
            return new ConstructedTargetResponse(targetId, movement, moved, 0f, 0f,
                additionalDamage: dealsDamage, damage: settled);

            void ApplyEffect()
            {
                contact.ApplyEffect?.Invoke(source, target);
                contact.ApplyConfirmed?.Invoke(source, target, new ArtifactResultWriter(contact.Beat,
                    ArtifactResultWriter.Body(target), targetId, (Vector2)running.Direction, running.SpellResult));
                if (contact.ApplyStatus?.Invoke(source, target) is { Changed: true } receipt)
                    ConfirmSectorStatus(running, node, ArtifactSectorHit.Status, point, receipt);
            }
        }

        if (contact.CleanseCount is { } count)
        {
            if (contact.Waves is { } waves) count = waves.CleanseLimit(targetId, count, node);
            if (count <= 0) return default;
            bool friendly = CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Friendly);
            bool hostile = CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Hostile);
            var removed = friendly ? CombatStatusEffects.CleanseResult(target, count) :
                hostile ? CombatStatusEffects.DispelResult(target, count) : default;
            if (removed.Changed)
            {
                if (contact.Waves != null)
                {
                    contact.Waves.RecordCleanse(targetId, removed.Removed);
                    ConfirmSectorStatus(running, node, friendly ? ArtifactSectorHit.Cleansed : ArtifactSectorHit.Dispelled,
                        point, removed);
                }
                else
                {
                    new ArtifactResultWriter(contact.Beat, ArtifactResultWriter.Body(target), targetId,
                        running.Direction, running.SpellResult).Status(removed,
                        friendly ? ArtifactResultMark.Cleanse : ArtifactResultMark.Dispel);
                }
            }
            return default;
        }

        DamageSettlement result = default;
        if (contact.DamageFirst && contact.Damage > 0f)
        {
            result = SettleAreaDamage(owner, targetId, contact.Damage);
            if (generation != worldGeneration || target.data?.id != targetId || !target.isAlive())
                return new ConstructedTargetResponse(targetId, Vector3.zero, false, 0f, 0f,
                    additionalDamage: true, damage: result);
        }

        bool pushed = false;
        float daze = 0f;
        Vector3 change = Vector3.zero;
        if (contact.Waves?.FirstImpact(targetId) != false)
        {
            pushed = ApplyArtifactAreaForce(running, node, source, target, contact.Force, out change);
            var applied = CombatStatusEffects.ApplyContactStatusValues(target, StatusEffects.Daze, contact.Daze, source,
                owner.Damage.AttackerPowerLevel ?? source.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Strongest,
                pushed ? impactDazeStats : null);
            daze = applied.Remaining;
            if (applied.Changed)
            {
                if (contact.Waves != null) ConfirmSectorStatus(running, node, ArtifactSectorHit.Status, point, applied);
                else PublishStatusResult(running, owner, applied, point);
            }
        }
        if (!contact.DamageFirst && contact.Damage > 0f && generation == worldGeneration &&
            target.data?.id == targetId && target.isAlive())
            result = SettleAreaDamage(owner, targetId, contact.Damage);
        return new ConstructedTargetResponse(targetId, change, pushed, daze, 0f,
            additionalDamage: contact.Damage > 0f, damage: result);
    }

    /// <summary>等本轮所有目标确认后再返还，保持原总量和单次取整。</summary>
    private static void ConfirmArtifactAreaPulse(RunningCast running)
    {
        ConfirmArtifactGround(running);
        if (running.ArtifactArea?.Beat is { } beat && !running.Replaced &&
            running.Cast.Phase != AbilityCastPhase.Interrupted && running.Cast.Age >= running.Cast.Plan.Nodes[0].Active.x)
            beat.Confirm();
        if (running.ArtifactArea?.Waves is { } waves && !running.Replaced &&
            running.Cast.Phase != AbilityCastPhase.Interrupted)
            foreach (var sector in waves.Fronts)
                sector.Advance(running.Cast.Age - sector.Delay, running.LastWorldTime, contactsConfirmed: true);
        if (running.CompleteArtifactPulse is not { } complete ||
            !running.Cast.Finished && running.Cast.Age <= running.Cast.Plan.Nodes[0].Active.y) return;
        running.CompleteArtifactPulse = null;
        complete();
    }

    /// <summary>一道真实波前的状态结果同时供波前画面和接续使用。</summary>
    private static void ConfirmSectorStatus(RunningCast running, int node, ArtifactSectorHit kind, Vector3 point,
        StatusReceipt receipt)
    {
        if (running.ArtifactArea?.Waves?.AtNode(node) is not { } sector) return;
        point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
        Vector2 direction = sector.IsRadial ? sector.DirectionAt(point) : sector.Direction;
        var result = receipt.ToSpellResult(point, direction);
        sector.Drawing.Confirm(kind, result.Point, result.Direction, running.Cast.Age - sector.Delay,
            result.Target, result.Amount);
        sector.SubmitContact(result);
    }

    private static void ConfirmSectorResult(RunningCast running, int node, ArtifactSectorHit kind, Vector3 point,
        long target, float amount, Vector2? actualDirection = null, SpellEventKind? spellResult = null)
    {
        if (running.ArtifactArea?.Waves?.AtNode(node) is not { } sector) return;
        point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
        sector.Drawing.Confirm(kind, point, actualDirection ?? sector.DirectionAt(point), running.Cast.Age - sector.Delay,
            target, amount);
        if (spellResult.HasValue) sector.SubmitContact(spellResult.Value, point, target, amount);
    }

    /// <summary>到达真实作用窗口时，地面先收到一次压实结果。空地也会确认。</summary>
    private static void ConfirmArtifactGround(RunningCast running)
    {
        if (running.ArtifactArea is not { } area || running.AppliedGround || running.Replaced ||
            running.Cast.Phase == AbilityCastPhase.Interrupted ||
            running.Cast.Age < running.Cast.Plan.Nodes[0].Active.x) return;
        running.AppliedGround = true;
        if (area.Impact is { } impact && running.WorldScope == null && running.Owner(0).IsLive)
            Combat.SkillV4.WorldInfluence.Apply(impact, Combat.SkillV4.SpellV4Decorations.Earth,
                Mathf.Sqrt(impact.Volume.Half.x), running.Owner(0).Actor);
        if (area.Drawing is { Grounded: false } drawing) drawing.Ground(drawing.Foot);
    }

    /// <summary>按原力度和境界判断，让已经受理的水平力真正沿地移动。</summary>
    private static bool ApplyArtifactAreaForce(RunningCast running, int node, Actor source, Actor target,
        float strength, out Vector3 change)
    {
        Vector3 before = ConstructedActorImpulse.Velocity(target);
        Vector2 away = target.current_position - (Vector2)running.Cast.ContactOrigin(node);
        Vector2 force = (away.sqrMagnitude < .0001f ? Vector2.up : away.normalized) * strength;
        bool moved = ApplyLegacyGroundSlide(target, source, force.x, force.y);
        change = ConstructedActorImpulse.Velocity(target) - before;
        return moved;
    }

    /// <summary>保持该次法宝打击已确认的实际伤害、来源和元素。</summary>
    private static DamageSettlement SettleAreaDamage(CastAuthority owner, long target, float amount)
    {
        var hit = owner.Damage;
        hit.TargetID = target;
        hit.Damage = amount;
        hit.ContactOwnsFeedback = true;
        return GetHitEventSystem.Resolve(hit);
    }
}
