using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.EmberStar;

/// <summary>烬星的独立入口。继续承认旧世界已经达到的领悟门槛。</summary>
internal sealed class EmberStarSkills : ICanInit, IActiveAbilityProvider
{
    internal const string Provider = "content.ember_star";
    internal const string Definition = "ember_star";
    private const float Cost = 27f;
    private const float Range = 19f;
    public string Id => Provider;

    /// <summary>词条使用原烬星的学习门槛、冷却和生效支付。多核必须逐拍各自出手。</summary>
    internal static BasicSpellDefinition PatternRegistration => new(Definition, "Cultiway.EmberStar", "element_root/fire",
        Cost, Range, EmberStarCast.BlastRadius, target => new EmberStarCast(target), ActiveAbilityTargetMode.Point)
    {
        PayOnEffect = true,
        Ready = actor => CooldownRemaining(actor.GetExtend()) <= 0f,
        Pattern = new("#f4a05f")
        {
            MaxParts = 2,
            Sequential = true,
            AimAtEnemies = true,
            DistinctTiles = true,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            CanLearn = Learned,
            Effect = EmberStarCast.PullStart,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, appearance, _) => new EmberStarCast(aim,
                part.Slot.Power * part.Slot.Scale, part.Slot.Scale, appearance),
        },
    };

    public void Init()
    {
        ActiveAbilityService.Register(this);
        PixelWorldCast.Algorithms.Register(Definition,
            input => input.Options is ActiveAbilityTarget target ? new EmberStarCast(target) : null);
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

    /// <summary>独立施放和词条共用存档保留的剩余冷却。</summary>
    private static float CooldownRemaining(ActorExtend caster) =>
        caster.TryGetComponent(out Recovery state) ? (float)Math.Max(0d, state.Ready - Now) : 0f;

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
        float cooldown = CooldownRemaining(caster);
        if (cooldown > 0f)
            return new(ActiveAbilityControlBlockReason.Cooldown, cooldown);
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
        if (!((point - caster.Base.current_position).sqrMagnitude <= Range * Range)) return false;
        WorldTile tile = World.world.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && target.WorldScope?.Allows(Definition, tile) != false;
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
    /// <param name="caster">实际施术者。</param>
    /// <param name="costScale">本次主位对原费用的倍率，独立施放使用一倍。</param>
    internal static bool Pay(ActorExtend caster, float costScale)
    {
        using var payment = ConstructionResources.TryBegin(caster, "wakan", Cost * costScale);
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
