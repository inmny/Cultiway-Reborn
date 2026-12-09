using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.ActorActions;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>一次主动运器共用的接续额度。器身、伤害及回收仍归原执行器管理。</summary>
internal sealed class ArtifactSpellFollow(string ability, ArtifactAbilityExecutionContext context, ActiveAbilityTarget order)
{
    private readonly ActorExtend owner = context.controller.GetComponent<ActorBinder>().AE;
    private readonly ActorData identity = context.controller.GetComponent<ActorBinder>().Actor.data;
    private readonly MapBox map = World.world;
    private readonly double started = World.world.getCurWorldTime();
    private bool used, cancelled;
    /// <summary>已有一笔伤害回报排入四代队列。</summary>
    private bool pending;
    /// <summary>同一轮实际落区的伤害在接续运行之前交齐。</summary>
    private WorldSpellCast groundBatch;
    private Action completeGround;

    internal bool IsOpen => !used && !pending && !cancelled;
    internal void Cancel() => cancelled = true;

    private bool IsValid() => !cancelled && map == World.world && map.getCurWorldTime() >= started &&
        owner.Base.data == identity && owner.Base.isAlive() && !context.artifact.IsNull &&
        !context.artifact.Tags.Has<TagRecycle>() && order.WorldScope?.IsValid() != false &&
        owner.E.TryGetRelation<EquippedArtifactRelation, Entity>(context.artifact, out var relation) &&
        relation.state >= ArtifactControlState.Ready;

    /// <summary>按真实的攻击、防护或援助结果，从已学成品挑出能接的一招。</summary>
    internal void Submit(SpellEvent result, Vector2 forward, ArtifactCombatDrawing.Motion drawing = null,
        Action<SpellEvent, SpellEvent> showFollow = null, bool pointOnly = false, bool areaOnly = false)
    {
        if (used || !IsValid() || !Accepts(result)) return;
        if (pending)
        {
            if (result.Ground.HasValue) groundBatch?.SubmitExternal(result);
            return;
        }
        Entity selected = default;
        pending = true;
        var source = ExternalSpellFollow.BuildSelection(result.Kind, effect =>
        {
            pending = false;
            groundBatch = null;
            if (!IsValid() || ActiveAbilityService.IsSilenced(SkillCasterContextService.Resolve(owner))) return;
            selected = Select(effect, pointOnly, areaOnly);
            used = !selected.IsNull;
            var complete = completeGround;
            completeGround = null;
            if (!used) complete?.Invoke();
        });
        var cast = WorldSpellCast.StartExternal(ability, source, owner.Base, order, result, forward,
            externalOpen: false, ability, scopeFollow: null, onReleased: release =>
            {
                drawing?.Follow(result, release);
                showFollow?.Invoke(result, release);
                if (selected.IsNull) return;
                var runtime = order.RuntimeData;
                runtime.Origin = ActiveAbilityUseOrigin.Reaction;
                LearnedSpellV4Abilities.NotifyRelease(owner, selected, runtime);
            });
        if (cast == null) pending = false;
        else if (result.Ground.HasValue) groundBatch = cast;
    }

    /// <summary>波前收齐后，以同一份实际落区和各笔真实触点尝试接续。</summary>
    internal void SubmitArea(IReadOnlyList<SpellEvent> results, SpellGroundFootprint ground, Vector2 direction,
        Action<SpellEvent, SpellEvent> showFollow)
    {
        if (used || results.Count == 0) return;
        if (pending)
        {
            completeGround = () => SubmitArea(results, ground, direction, showFollow);
            return;
        }
        foreach (var result in results) Submit(result.OnGround(ground), direction, showFollow: showFollow, areaOnly: true);
    }

    /// <summary>优先试已学成品，同类条件保留学习顺序。排程成功的招式才需要付费。</summary>
    private Entity Select(SpellEffectContext effect, bool pointOnly, bool areaOnly)
    {
        foreach (var skill in owner.GetLearnedSkillsInOrder()
                     .Where(skill => skill.TryGetComponent<SpecializedActiveAbility>(out var entry) &&
                                     entry.ProviderId == LearnedSpellV4Abilities.Provider)
                     .OrderBy(skill => SpellV4Catalog.IsBasis(skill.GetComponent<SpecializedActiveAbility>().EntryId)))
        {
            string id = skill.GetComponent<SpecializedActiveAbility>().EntryId;
            if (!SpellV4Catalog.TryGet(id, out var definition) ||
                !AcceptsRole(effect.Result.Kind, definition.Role) ||
                !SkillCastRequirements.Check(owner, skill, SkillCastFundingSource.CasterResources)) continue;
            var rule = SpellV4Catalog.ResultFollow(id, effect.Result.Kind);
            if (rule == null) continue;
            string resource = SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Mana)
                ? SkillCastResources.Mana.id : SkillCastResources.Wakan.id;
            var recipe = SpellV4Catalog.RecipeFor(id);
            if (pointOnly && rule.NeedsGround(recipe) || areaOnly && !rule.NeedsGround(recipe)) continue;
            if (!ConstructionResources.CanPay(owner, resource, recipe.UpfrontCost + recipe.EffectCost)) continue;
            Func<SkillCastPayment> pay = recipe.UpfrontCost > 0f
                ? () => IsValid() ? ConstructionResources.TryBegin(owner, resource, recipe.UpfrontCost) : null
                : null;
            if (rule.TryCast(effect, recipe, definition, pay, resource: resource)) return skill;
        }
        return default;
    }

    /// <summary>主动器身从结算回执接招，攻击被防住时按挡住的一方处理。</summary>
    internal static bool Accepts(in SpellEvent result) => result.Kind switch
    {
        SpellEventKind.Damage or SpellEventKind.Healed or SpellEventKind.StatusCleared or SpellEventKind.Intercepted =>
            result.Amount > 0f,
        SpellEventKind.Blocked => result.GuardHeld == true,
        _ => false,
    };

    /// <summary>选择与本次结果相符的攻击、防御或援助用途。</summary>
    private static bool AcceptsRole(SpellEventKind kind, BasicSpellRole role) => kind switch
    {
        SpellEventKind.Healed or SpellEventKind.StatusCleared => role is BasicSpellRole.Support or BasicSpellRole.Guard,
        SpellEventKind.Intercepted or SpellEventKind.Blocked => role is BasicSpellRole.Attack or BasicSpellRole.Control or BasicSpellRole.Guard,
        _ => role is BasicSpellRole.Attack or BasicSpellRole.Control,
    };

    /// <summary>独立飞刃只转发本击的伤害回执。阵剑取阵体的同一额度。</summary>
    internal static Action<DamageSettlement> ObserveBlade(Entity execution, Vector2 flightDirection,
        in WorldObjectContact hit, ArtifactCombatDrawing.Motion drawing = null)
    {
        bool actor = hit.Target.isActor();
        ArtifactSpellFollow follow = actor && execution.TryGetComponent(out ArtifactBladeFollow state) && state.Follow.IsOpen
            ? state.Follow : null;
        if (follow == null && drawing == null) return null;
        MapBox world = World.world;
        Vector3 point = hit.Point;
        Vector2 normal = (Vector2)hit.Normal;
        Vector2 forward = flightDirection.sqrMagnitude > .0001f ? flightDirection : normal;
        long id = hit.Target.getID();
        Actor victim = actor ? hit.Target.a : null;
        ActorData victimData = victim?.data;
        return settled =>
        {
            if (World.world != world) return;
            var result = new SpellEvent(SpellEventKind.Damage, point, id, settled.HealthLost, forward,
                actor ? SpellSubject.Actor : SpellSubject.Object);
            drawing?.Settled(result, settled);
            if (drawing != null && victim?.data != null && victim.data == victimData && victim.isAlive())
                ActorActions.ShowDamage(victim, settled, forward, world.getCurWorldTime());
            if (settled.HealthLost > 0)
                follow?.Submit(result, forward, drawing);
        };
    }
}

/// <summary>只附着在当前飞行或剑阵上，随执行实体回收。</summary>
internal struct ArtifactBladeFollow : IComponent
{
    internal ArtifactSpellFollow Follow;
}
