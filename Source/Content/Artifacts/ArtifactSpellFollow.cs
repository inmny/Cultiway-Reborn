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
internal sealed class ArtifactSpellFollow(string ability, ArtifactAbilityExecutionContext context, ActiveAbilityTarget order, ArtifactPattern pattern)
{
    private readonly ActorExtend owner = context.controller.GetComponent<ActorBinder>().AE;
    private readonly ActorData identity = context.controller.GetComponent<ActorBinder>().Actor.data;
    private readonly MapBox map = World.world;
    private readonly double started = World.world.getCurWorldTime();
    // 本轮所有剑影共用同一档。运器途中提高祭炼熟练度从下次起生效。
    private readonly SpellDamageGate damage = new(FrequencyFor(context.artifact, context.controller.GetComponent<ActorBinder>().Actor.id));
    private readonly Queue<Action<SpellEffectContext>> submitted = new();
    private readonly List<SpellGroundFootprint> transferred = new();
    private WorldSpellCast cast;
    private bool cancelled, finished, usedOtherResult;
    /// <summary>已出手的法球仍有可能返回实伤，直到各自结束才关掉接续入口。</summary>
    private int projectiles;

    internal bool IsOpen => !cancelled && cast?.Ended != true;
    internal ActiveAbilityTarget Order => order;
    /// <summary>器物收势或所有权改变时撤回仍在候发的投射物。</summary>
    internal bool CanRelease() => (!finished || order.Space != null && projectiles > 0) && IsValid();

    internal static SpellDamageFrequency FrequencyFor(Entity artifact, long ownerId)
    {
        if (!artifact.TryGetComponent(out ArtifactAttunement attunement) || attunement.owner_actor_id != ownerId)
            return SpellDamageFrequency.First;
        return attunement.mastery >= 80f ? SpellDamageFrequency.Every :
            attunement.mastery >= 40f ? SpellDamageFrequency.FirstPerTarget : SpellDamageFrequency.First;
    }

    internal void Finish()
    {
        finished = true;
        if (projectiles == 0 || cancelled) cast?.FinishExternal();
    }

    /// <summary>原件收势后仍接收已经发出的一轮法球的真实结果。</summary>
    internal void TrackProjectile(WorldSpellCast projectile, Action released = null)
    {
        projectile.Outlet = OutletMotion.Orbit;
        projectile.OnPrimaryResult = (result, forward) =>
        {
            if (result.Kind == SpellEventKind.Released) released?.Invoke();
            else if (IsValid())
            {
                if (pattern?.Capture == true && result.Amount > 0 &&
                    result.Kind == (ArtifactPattern.Port(pattern.Spell).Recipe.Reflects ? SpellEventKind.Reflected : SpellEventKind.Intercepted))
                    ArtifactStorageOperations.Store(ref context.artifact.GetComponent<ArtifactStorageState>(),
                        ArtifactStorageOperations.AbsorbedPower, result.Amount * .5f);
                if (!Accepts(result)) return;
                if (pattern?.Spell != null && order.Space == null)
                    SpellInsights.Observe(owner.Base, SpellV4Catalog.FamilyOf(pattern.Spell));
                Submit(result, forward);
            }
        };
        projectiles++;
        projectile.OnEnded += () =>
        {
            projectiles--;
            if (finished && projectiles == 0) cast?.FinishExternal();
        };
    }

    internal void Cancel()
    {
        cancelled = true;
        Finish();
    }

    private bool IsValid() => !cancelled && map == World.world && map.getCurWorldTime() >= started &&
        (order.Space == null ? ModClass.I.SubWorldManager?.IsAway(owner.Base) != true :
            order.Space.Scene.Owns(order.Space.Source) && order.Space.Source.Person == owner.Base) &&
        owner.Base.data == identity && owner.Base.isAlive() && !context.artifact.IsNull &&
        !context.artifact.Tags.Has<TagRecycle>() && order.WorldScope?.IsValid() != false &&
        owner.E.TryGetRelation<EquippedArtifactRelation, Entity>(context.artifact, out var relation) &&
        relation.state >= ArtifactControlState.Ready;

    /// <summary>同一次主动运器的回执依次进入同一个四代执行实例。</summary>
    internal void Submit(SpellEvent result, Vector2 forward, ArtifactCombatDrawing.Motion drawing = null,
        Action<SpellEvent, SpellEvent> showFollow = null, List<SpellEvent> waveCandidates = null)
    {
        bool pointOnly = waveCandidates != null;
        if (!IsOpen || !IsValid() || !Accepts(result)) return;
        bool isDamage = result.Kind == SpellEventKind.Damage;
        bool eligibleDamage = !isDamage || damage.Accept(result);
        Enqueue(result, forward, effect =>
        {
            if (!eligibleDamage || !isDamage && usedOtherResult) return;
            if (Select(effect, true, !pointOnly && result.Ground.HasValue, drawing, showFollow, pointOnly: pointOnly))
            {
                if (!isDamage) usedOtherResult = true;
            }
            else if (pointOnly) waveCandidates.Add(result);
        });
    }

    /// <summary>波前收齐后才交接完整地面，逐脚编排仍可读取这一轮所有实际受术者。</summary>
    internal void SubmitArea(IReadOnlyList<SpellEvent> results, SpellGroundFootprint ground, Vector2 direction,
        Action<SpellEvent, SpellEvent> showFollow, List<SpellEvent> waveCandidates)
    {
        if (!IsOpen || !IsValid() || results.Count == 0) return;
        var hits = results.Where(result => result.Subject == SpellSubject.Actor && result.Target > 0 && result.Amount > 0f)
            .GroupBy(result => result.Target).Select(group => group.First())
            .Select(result => result.RecipientFoot ?? (Vector2)result.Point).ToArray();
        Enqueue(results[0].OnGround(ground), direction, effect =>
        {
            foreach (var result in waveCandidates)
            {
                if (result.Kind != SpellEventKind.Damage && usedOtherResult) continue;
                if (!Select(effect.WithResult(result.OnGround(ground)), false, true, null, showFollow, hits)) continue;
                if (result.Kind != SpellEventKind.Damage) usedOtherResult = true;
                break;
            }
            waveCandidates.Clear();
        });
    }

    private void Enqueue(SpellEvent result, Vector2 forward, Action<SpellEffectContext> receive)
    {
        submitted.Enqueue(receive);
        if (cast != null)
        {
            cast.SubmitExternal(result);
            return;
        }
        const SpellEventKind results = SpellEventKind.Damage | SpellEventKind.Healed | SpellEventKind.StatusCleared | SpellEventKind.StatusApplied |
            SpellEventKind.Intercepted | SpellEventKind.Blocked;
        var source = ExternalSpellFollow.BuildSelection(results, effect =>
        {
            var handle = submitted.Dequeue();
            if (IsValid() && !ActiveAbilityService.IsSilenced(SkillCasterContextService.Resolve(owner))) handle(effect);
        });
        if (order.Space is { } space)
        {
            cast = WorldSpellCast.ExternalLocal(space.Scene, space.Root, source, new LocalSpellModels(),
                space.Source, space.Target);
            cast.SubmitExternal(result);
            if (finished && projectiles == 0) cast.FinishExternal();
        }
        else cast = WorldSpellCast.StartExternal(ability, source, owner.Base, order, result, forward,
            externalOpen: !finished || projectiles > 0, ability, scopeFollow: null);
        if (cast == null) submitted.Clear();
    }

    /// <summary>优先试已学成品，同类条件保留学习顺序。排程成功的招式才需要付费。</summary>
    private bool Select(SpellEffectContext effect, bool allowPoint, bool allowArea, ArtifactCombatDrawing.Motion drawing,
        Action<SpellEvent, SpellEvent> showFollow, IReadOnlyList<Vector2> hits = null, bool pointOnly = false)
    {
        var result = effect.Result;
        ((WorldSpellCast)effect.World).OriginArtifact = context.artifact;
        // 刻入的后招归实物所有，不再从主人所学中另外挑一次后招。
        if (pattern?.Follow != null)
        {
            if (pattern.On != result.Kind) return false;
            var next = ArtifactPattern.Port(pattern.Follow);
            var link = SpellV4Catalog.ResultFollow(pattern.Follow, result.Kind);
            if (link == null) return false;
            bool ground = link.NeedsGround(next.Recipe);
            if (ground ? pointOnly || !allowArea || !result.Ground.HasValue ||
                    transferred.Exists(p => p.SameArea(result.Ground.Value)) : !allowPoint) return false;
            if (!link.TryCast(effect, next.Recipe, next.Spell, null, hits, payOnSchedule: true,
                resource: SkillCastResources.Wakan.id, onReleased: release =>
                {
                    drawing?.Follow(result, release);
                    showFollow?.Invoke(result, release);
                    if (order.Space == null && pattern.Spell != null)
                        SpellInsights.Link(owner.Base, pattern.Spell, result.Kind, pattern.Follow);
                })) return false;
            if (ground) transferred.Add(result.Ground.Value);
            return true;
        }
        if (pattern?.Spell != null) return false;
        var candidates = Candidates(owner);
        var item = context.artifact;
        bool connected = item.TryGetComponent(out ArtifactInlay inlay) && inlay.Connected;
        // 通路只改变合格后招的先后顺序。资格、支付与真实接触仍按原术执行。
        if (connected) candidates = candidates.OrderByDescending(skill =>
            inlay.Match(SpellV4Catalog.RecipeFor(skill.GetComponent<SpecializedActiveAbility>().EntryId)?.Material).Remaining > 0);
        foreach (var skill in candidates)
        {
            string id = skill.GetComponent<SpecializedActiveAbility>().EntryId;
            if (!SpellV4Catalog.TryGet(id, out var definition) ||
                !AcceptsRole(result.Kind, definition.Role) ||
                !SkillCastRequirements.Check(owner, skill, SkillCastFundingSource.CasterResources)) continue;
            var rule = SpellV4Catalog.ResultFollow(id, result.Kind);
            if (rule == null) continue;
            var recipe = SpellV4Catalog.RecipeFor(id);
            var path = connected ? inlay.Match(recipe.Material) : default;
            bool needsGround = rule.NeedsGround(recipe);
            if (pointOnly && needsGround) continue;
            bool area = needsGround && result.Ground.HasValue;
            if (area ? !allowArea : !allowPoint) continue;
            if (area && result.Ground is { } footprint && transferred.Exists(previous => previous.SameArea(footprint)))
                return false;
            string resource = SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Mana)
                ? SkillCastResources.Mana.id : SkillCastResources.Wakan.id;
            if (!ConstructionResources.CanPay(owner, resource, recipe.UpfrontCost + recipe.EffectCost)) continue;
            if (!rule.TryCast(effect, recipe, definition, null, hits, payOnSchedule: true, resource: resource,
                    onReleased: release =>
                    {
                        if (path.Remaining > 0) ArtifactInlay.Released(item, path.Source, recipe.Material);
                        drawing?.Follow(result, release);
                        showFollow?.Invoke(result, release);
                        if (skill.IsNull) return;
                        var runtime = order.RuntimeData;
                        runtime.Origin = ActiveAbilityUseOrigin.Reaction;
                        LearnedSpellV4Abilities.NotifyRelease(owner, skill, runtime);
                    })) continue;
            if (area && result.Ground is { } accepted) transferred.Add(accepted);
            return true;
        }
        return false;
    }

    /// <summary>主动器身从结算回执接招，攻击被防住时按挡住的一方处理。</summary>
    internal static bool Accepts(in SpellEvent result) => result.Kind switch
    {
        SpellEventKind.Damage => SpellDamageGate.IsDamage(result),
        SpellEventKind.Healed or SpellEventKind.StatusCleared or SpellEventKind.StatusApplied or SpellEventKind.Intercepted =>
            result.Amount > 0f,
        SpellEventKind.Blocked => result.GuardHeld == true,
        _ => false,
    };

    /// <summary>实战和演武都优先取已学成品，同类仍按学习顺序查找。</summary>
    internal static IEnumerable<Entity> Candidates(ActorExtend owner) =>
        owner.GetLearnedSkillsInOrder()
            .Where(skill => skill.TryGetComponent<SpecializedActiveAbility>(out var entry) &&
                            entry.ProviderId == LearnedSpellV4Abilities.Provider)
            .OrderBy(skill => SpellV4Catalog.IsBasis(skill.GetComponent<SpecializedActiveAbility>().EntryId));

    internal static bool AcceptsRole(SpellEventKind kind, BasicSpellRole role) => kind switch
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
