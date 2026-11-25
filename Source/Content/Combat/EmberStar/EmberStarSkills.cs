using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat.Fireball;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV3.Usage;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.EmberStar;

/// <summary>烬星的独立入口。继续承认旧世界已经达到的领悟门槛。</summary>
internal sealed class EmberStarSkills : ICanInit, IActiveAbilityProvider
{
    internal const string Provider = "content.ember_star";
    internal const string Definition = "ember_star";
    private const float Cost = 27f;
    private const float Range = 19f;
    public string Id => Provider;

    public void Init()
    {
        ActiveAbilityService.Register(this);
        PixelWorldCast.Algorithms.Register(Definition,
            input => input.Options is ActiveAbilityTarget target ? new EmberStarCast(target) : null);
        ActorExtend.HealthLossConfirmed += (actor, _, lost, _) =>
        {
            if (actor != null && lost > 0) PixelWorldCast.Find<EmberStarCast>(actor)?.Interrupt();
        };
        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, RecoverySave>(
            "ember_star", "烬星恢复时间", 1,
            actor => actor.TryGetComponent(out Recovery state)
                ? new RecoverySave { Remaining = (float)Math.Max(0, state.Ready - Now) }
                : null,
            (actor, state) => actor.AddComponent(new Recovery { Ready = Now + state.Remaining }),
            state =>
            {
                if (!(state.Remaining >= 0f && state.Remaining <= 5f))
                    throw new System.IO.InvalidDataException("烬星恢复时间无效");
            }));
    }

    private static double Now => World.world.getCurWorldTime();
    private static bool Learned(ActorExtend caster) => FireballSkills.Holds(caster, 14, 1);

    public void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output)
    {
        if (Learned(caster)) output.Add(new ActiveAbilityHandle(Id, caster.E, Definition));
    }

    public ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle) => ActiveAbilityChannel.Combat;

    public ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle) =>
        new("Cultiway.EmberStar".Localize(), EmberStarDrawing.Icon, ActiveAbilityChannel.Combat,
            ActiveAbilityTargetMode.ObjectOrPoint, ActiveAbilityActivationMode.Instant,
            castMobility: ActiveAbilityCastMobility.StationaryDuringRecovery, targetRelation: SkillUseTargetRelation.Hostile);

    public ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle)
    {
        if (handle.Source != caster.E || handle.EntryId != Definition || !Learned(caster) ||
            PixelWorldCast.IsBusy(caster.Base) || BodyControlState.IsBusy(caster.Base.id))
            return new(ActiveAbilityControlBlockReason.Unavailable);
        if (caster.TryGetComponent(out Recovery state) && state.Ready > Now)
            return new(ActiveAbilityControlBlockReason.Cooldown, (float)(state.Ready - Now));
        return ConstructionResources.CanPay(caster, "wakan", Cost)
            ? ActiveAbilityControlState.Ready : new(ActiveAbilityControlBlockReason.InsufficientResource);
    }

    public bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        ResolveControlState(caster, handle).CanUse &&
        (target == null || SkillTargetRelationResolver.IsHostile(caster.Base, target));

    private static Vector2 Position(in ActiveAbilityTarget target) => target.Object?.current_position ?? (Vector2)target.Position;

    public bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target)
    {
        if (!CanPrepare(caster, handle, target.Object) || target.WorldScope?.IsValid() == false) return false;
        Vector2 point = Position(target);
        return (point - caster.Base.current_position).sqrMagnitude <= Range * Range &&
            World.world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) != null;
    }

    public bool TryUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, ActiveAbilityUseOrigin origin) =>
        CanUse(caster, handle, target) &&
        PixelWorldCast.Start(Definition, new PixelWorldCastInput(caster.Base, Position(target),
            opponents: target.AttackKingdom, options: target)) != null;

    public int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        target != null && (target.current_position - caster.Base.current_position).sqrMagnitude > 36f ? 15 : 4;

    public float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target = null) => Range;
    public float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle) => EmberStarCast.BlastRadius;
    public ActiveAbilityTacticalProfile ResolveTacticalProfile(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target) =>
        new(2.5f, 0f, 0f, 2f, 2.5f, Cost, 2f);

    /// <summary>开始实际牵引时结清本招的费用及恢复时间。</summary>
    internal static bool Pay(ActorExtend caster)
    {
        using var payment = ConstructionResources.TryBegin(caster, "wakan", Cost);
        if (payment == null) return false;
        payment.Commit();
        caster.AddComponent(new Recovery { Ready = Now + 5d });
        return true;
    }

    private struct Recovery : IComponent
    {
        internal double Ready;
    }

    private sealed class RecoverySave
    {
        public float Remaining;
    }
}
