using System;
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

    internal bool IsOpen => !used && !cancelled;
    internal void Cancel() => cancelled = true;

    private bool IsValid() => !cancelled && map == World.world && map.getCurWorldTime() >= started &&
        owner.Base.data == identity && owner.Base.isAlive() && !context.artifact.IsNull &&
        !context.artifact.Tags.Has<TagRecycle>() && order.WorldScope?.IsValid() != false &&
        owner.E.TryGetRelation<EquippedArtifactRelation, Entity>(context.artifact, out var relation) &&
        relation.state >= ArtifactControlState.Ready;

    /// <summary>只在实际伤害后，从驾驭者已经学会且能在触点独立执行的基础术选取后招。</summary>
    internal void Submit(SpellEvent result, Vector2 forward, ArtifactCombatDrawing.Motion drawing = null)
    {
        if (result.Kind != SpellEventKind.Damage || !IsOpen || !IsValid() ||
            ActiveAbilityService.IsSilenced(SkillCasterContextService.Resolve(owner))) return;

        foreach (var skill in owner.GetLearnedSkillsInOrder())
        {
            if (!skill.TryGetComponent(out SkillContainer container) ||
                !SpellV4Catalog.IsBasis(container.SkillEntityAssetID) ||
                !SpellV4Catalog.TryGet(container.SkillEntityAssetID, out var definition) ||
                definition.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control)) continue;
            var rule = SpellV4Catalog.ContactFollow(definition.Id, result.Kind, directional: false);
            if (rule == null && forward.sqrMagnitude > .0001f)
                rule = SpellV4Catalog.ContactFollow(definition.Id, result.Kind, directional: true);
            if (rule == null) continue;
            string resource = SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Mana)
                ? SkillCastResources.Mana.id : SkillCastResources.Wakan.id;
            if (!ConstructionResources.CanPay(owner, resource, definition.Cost)) continue;

            var recipe = ExternalSpellFollow.Build(result.Kind, rule, () =>
                IsValid() ? ConstructionResources.TryBegin(owner, resource, definition.Cost) : null);
            used = true;
            var follow = new ExternalSpellFollow(ability, owner.Base, order, recipe, result.Kind,
                ability, definition.Id, open: false, onReleased: drawing == null ? null : release => drawing.Follow(result, release));
            follow.Submit(result, forward);
            return;
        }
    }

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
