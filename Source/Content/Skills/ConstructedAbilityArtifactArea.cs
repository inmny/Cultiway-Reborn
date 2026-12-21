using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.SubWorlds.Runtime;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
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
        return ResolveArea(running, node, target, point, contact, owner, null, null, null, default, default, null);
    }

    /// <summary>格网只提供命中的身份、方向和写入点，借用原件者走相同的效果、净化、力道和伤害顺序。</summary>
    internal static ConstructedTargetResponse ApplyField(SubWorldCombat scene, Fighter source, Fighter body,
        Vector3 point, Vector2 direction, ArtifactAreaContact contact, ElementComposition element,
        int node, System.Action<SpellEvent, Vector2> publish) =>
        ResolveArea(null, node, body.Person, point, contact, null, scene, source, body, direction, element, publish);

    private static ConstructedTargetResponse ResolveArea(RunningCast running, int node, Actor target, Vector3 point,
        ArtifactAreaContact contact, CastAuthority owner, SubWorldCombat scene, Fighter holder, Fighter body,
        Vector2 forward, ElementComposition element, System.Action<SpellEvent, Vector2> publish)
    {
        Actor source = holder == null ? owner.Actor : holder.Person;
        long generation = worldGeneration, id = body?.Id ?? target.id;
        bool Live() => scene == null ? generation == worldGeneration && target.data?.id == id && target.isAlive() :
            scene.Owns(body) && body.Alive && scene.Owns(holder);
        bool scripted = contact.ApplyConfirmed != null || contact.ApplyStatus != null;
        var writer = new ArtifactResultWriter(contact.Beat, body == null ? ArtifactResultWriter.Body(target) : point,
            id, running == null ? forward : (Vector2)running.Direction, publish ?? running?.SpellResult, body, scene, holder);
        if (contact.CleanseCount is { } limit)
        {
            limit = contact.Waves?.CleanseLimit(id, limit, node) ?? limit;
            if (limit <= 0) return default;
            bool friendly = body?.Allied(holder) ?? CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Friendly);
            if (target == null)
            {
                if (body.Clear("poison", scene.Time))
                {
                    contact.Waves?.RecordCleanse(id, 1);
                    publish(new SpellEvent(SpellEventKind.StatusCleared, point, id, 1, forward), forward);
                }
                return default;
            }
            bool hostile = body != null ? !friendly : CombatTargeting.MatchesDisposition(source, target, CombatTargeting.TargetDisposition.Hostile);
            var removed = friendly ? CombatStatusEffects.CleanseResult(target, limit) :
                hostile ? CombatStatusEffects.DispelResult(target, limit) : default;
            if (!removed.Changed) return default;
            contact.Waves?.RecordCleanse(id, removed.Removed);
            if (contact.Waves != null && running != null)
                ConfirmSectorStatus(running, node, friendly ? ArtifactSectorHit.Cleansed : ArtifactSectorHit.Dispelled, point, removed);
            else writer.Status(removed, friendly ? ArtifactResultMark.Cleanse : ArtifactResultMark.Dispel);
            return default;
        }

        bool dealsDamage = contact.Damage > 0f;
        DamageSettlement result = default;
        Vector3 change = default;
        float daze = 0;
        bool pushed = false;
        if (dealsDamage && contact.DamageFirst) Damage();
        if (Live() && scripted)
        {
            if (running != null) running.CompleteArtifactPulse ??= contact.AfterPulse;
            contact.ApplyConfirmed?.Invoke(source, target, writer);
            if (contact.ApplyStatus?.Invoke(source, target, writer) is { Changed: true } status)
            {
                if (running != null) ConfirmSectorStatus(running, node, ArtifactSectorHit.Status, point, status);
                else writer.Status(status, ArtifactResultMark.Ordinary);
            }
        }
        if (dealsDamage && !contact.DamageFirst && scripted && Live()) Damage();
        if (Live() && (scripted || contact.Waves?.FirstImpact(id) != false))
        {
            if (contact.Force != 0f)
            {
                if (body == null) pushed = ApplyArtifactAreaForce(running, node, source, target, contact.Force, out change);
                else
                {
                    change = forward * contact.Force;
                    body.Push(scene.Time, change, 0, .24f);
                    pushed = true;
                }
                if (pushed && change.sqrMagnitude > 0f && contact.Force < 0f)
                {
                    var pull = new SpellEvent(SpellEventKind.Pulled, body?.Foot ?? ArtifactResultWriter.Body(target),
                        id, change.magnitude, change.normalized);
                    if (body == null) contact.Beat?.Report(pull);
                    else publish(pull, change.normalized);
                }
            }
            if (!scripted && contact.Daze > 0f)
            {
                if (target != null)
                {
                    var status = CombatStatusEffects.ApplyContactStatusValues(target, StatusEffects.Daze, contact.Daze, source,
                        holder?.Power ?? owner?.Damage.AttackerPowerLevel ?? source.GetExtend().GetPowerLevel(),
                        ConstructionStatusApplication.Strongest, pushed ? impactDazeStats : null);
                    daze = status.Remaining;
                    if (status.Changed)
                    {
                        if (body != null) writer.Status(status, ArtifactResultMark.Bind);
                        else if (contact.Waves != null) ConfirmSectorStatus(running, node, ArtifactSectorHit.Status, point, status);
                        else PublishStatusResult(running, owner, status, point);
                    }
                }
                else if (body.Apply("stagger", scene.Time, contact.Daze) != null)
                {
                    daze = contact.Daze;
                    publish(SpellOperations.Applied(body, "stagger", daze), forward);
                }
            }
        }
        if (dealsDamage && !contact.DamageFirst && !scripted && Live()) Damage();
        return new ConstructedTargetResponse(id, change, pushed, daze, 0f, additionalDamage: dealsDamage, damage: result);

        void Damage()
        {
            if (scene == null) result = SettleAreaDamage(owner, id, contact.Damage);
            else
            {
                result = WorldSpellCast.ResolveLocal(scene, body, contact.Damage, element, holder.Power, point, holder);
                var touch = new SpellEvent(SpellEventKind.Actor, point, id, direction: forward);
                publish(WorldSpellEffects.DamageResult(touch, forward, result, body.Foot), forward);
            }
        }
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
