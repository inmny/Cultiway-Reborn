using System;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>原版近身伤害沿原队列完成后的补充结果，对应此前同编号的人物接触。</summary>
public readonly struct ConstructedQueuedDamage
{
    /// <summary>原接触的施放、来源和目标。</summary>
    public readonly long CastId, SourceId, TargetId;

    /// <summary>原接触的构造。</summary>
    public readonly string AbilityId;

    /// <summary>实际部位，负一为身体，及该部位对同一目标的接触次数。</summary>
    public readonly int Node;
    public readonly int TargetContactNumber;
    /// <summary>原接触所属的作用段和反射次数，与接触记录一一对应。</summary>
    public readonly int Stage, Reflections;
    /// <summary>原次接触的真实地图位置及来力方向。</summary>
    public readonly Vector3 Position, Normal;
    /// <summary>仅在实际扣血后才交付的力及世界速度差。</summary>
    public readonly bool ForceApplied;
    public readonly Vector3 VelocityChange;

    /// <summary>原先接触的世界时点，以及队列实际处理的时点。</summary>
    public readonly double ContactWorldTime, WorldTime;

    /// <summary>只含排队这次实际扣除的数值；无有效目标时结算次数为零。</summary>
    public readonly DamageSettlement Damage;

    /// <summary>队列处理后实际读取的生命；原目标已不存在时为空。</summary>
    public readonly int? TargetHealthAfter;

    /// <summary>在原队列实际处理后补全事实。</summary>
    /// <param name="cast">原施放。</param><param name="ability">原构造。</param>
    /// <param name="source">实际来源。</param><param name="target">实际目标。</param><param name="node">实际部位。</param>
    /// <param name="number">原接触次数。</param><param name="contactTime">实际接触时点。</param>
    /// <param name="time">队列处理时点。</param><param name="damage">实际损耗。</param>
    /// <param name="health">队列处理后的生命。</param>
    internal ConstructedQueuedDamage(long cast, string ability, long source, long target, int node, int number,
        double contactTime, double time, DamageSettlement damage, int? health, int stage, int reflections,
        Vector3 point, Vector3 normal, bool applied, Vector3 velocity)
    {
        CastId = cast;
        AbilityId = ability;
        SourceId = source;
        TargetId = target;
        Node = node;
        TargetContactNumber = number;
        Stage = stage;
        Reflections = reflections;
        Position = point;
        Normal = normal;
        ForceApplied = applied;
        VelocityChange = velocity;
        ContactWorldTime = contactTime;
        WorldTime = time;
        Damage = damage;
        TargetHealthAfter = health;
    }
}

public sealed partial class ConstructedAbilityService
{
    /// <summary>近身接触引发的原版伤害实际出队后触发；不会再次发布接触。</summary>
    public static event Action<ConstructedQueuedDamage> QueuedDamageConfirmed;

    /// <summary>用原队列的实际扣血触发效果与取证，换世界时不补发旧接触。</summary>
    /// <param name="running">原施放。</param><param name="node">确认接触的实际部位。</param>
    /// <param name="source">实际来源。</param><param name="target">实际目标。</param><param name="targetId">接触时的目标身份。</param>
    /// <param name="number">原接触次数。</param><param name="time">真实接触时点。</param>
    /// <param name="impact">该次兵器接触的实际作用。</param><param name="strength">确认接触时的实际强度。</param>
    /// <param name="effectCenter">实际接触的形体中心。</param>
    /// <param name="spreadCenter">命中时被击者所在的范围作用中心。</param>
    /// <param name="forceReceiver">接触时的实际承力身体。</param>
    private static DamageObservation ObserveQueuedContact(RunningCast running, int node, long source, Actor target,
        long targetId, int number, double time, CompiledConstructionImpact impact, float strength,
        Vector3 effectCenter, Vector3 spreadCenter, ForceReceiver? forceReceiver, int stage, int reflections,
        Vector3 point, Vector3 normal)
    {
        long generation = worldGeneration;
        ActorData identity = target.data;
        DamageObservation observation = null;
        observation = new DamageObservation(source, targetId, damage =>
        {
            if (generation != worldGeneration) return;
            bool applied = false;
            Vector3 velocity = default;
            if (damage.HealthLost > 0 && target.data == identity)
                velocity = ApplyDamageEffects(running, node, target, targetId, impact, strength, effectCenter, spreadCenter,
                    LogicTime, null, forceReceiver, out applied, observation);
            if (generation != worldGeneration) return;
            int? health = target.data == identity && target.data.id == targetId ? target.data.health : null;
            if (health.HasValue && target.isAlive() && !applied)
                ActorActions.ConfirmQueuedDamage(target, observation, damage, normal, World.world.getCurWorldTime());
            if (source == running.SourceId && damage.HealthLost > 0)
                PublishSpellResult(running, Core.Skills.Spells.SpellEventKind.Damage, point, targetId, damage.HealthLost,
                    velocity: applied ? velocity : default);
            running.ConfirmTargetLift(targetId, applied, velocity);
            QueuedDamageConfirmed?.Invoke(new ConstructedQueuedDamage(running.Id, running.Cast.Plan.Id, source, targetId, node, number,
                time, World.world.getCurWorldTime(), damage, health, stage, reflections, point, normal, applied, velocity));
        })
        {
            ContactPoint = point - Vector3.forward * (simulation.terrain?.Sample(point.x, point.y) ?? 0f),
            TargetIdentity = identity,
            ContactTime = time,
            // 新整身战技的纯硬直也由本段决定；其他命中只有明确施力才接管原版击退。
            ReplacesNativeForce = (node < 0 && running.Cast.Plan.Body.Strike.HasValue) || impact.Impulse.HasValue ||
                impact.Force != 0f || impact.Launch || impact.Knockback?.HasEffect == true
        };
        return observation;
    }
}
