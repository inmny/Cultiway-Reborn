using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>生成并强化由法器活动维持的真实召唤生物。</summary>
public static class ArtifactSummonService
{
    public static void Init()
    {
        ActorExtend.RegisterCachedStatsBuilder(ContributeSummonStats);
        SkillCasterContextService.RegisterResolver(ArtifactCastingLink.ResolveOwnContext,
            Friflo.Engine.ECS.ComponentTypes.Get<ArtifactSummon, ArtifactSpiritAvatar>());
    }

    public static int SummonSpirits(
        ArtifactAbilityExecutionContext context,
        string abilityInstanceId,
        Vector2 position,
        BaseSimObject target,
        int count,
        float duration,
        float strength,
        Action<Actor> appeared = null)
    {
        strength *= context.effect_scale;
        Vector2 center = new(Mathf.Floor(position.x) + .5f, Mathf.Floor(position.y) + .5f);
        if (context.Battle != null)
            return context.Battle.Summon(center, Actors.GhostFire.id, count, duration, strength);
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
        if (tile == null) return 0;

        Actor controller = context.controller.GetComponent<ActorBinder>().Actor;
        double expiresAt = World.world.getCurWorldTime() + duration;
        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            Actor spirit = World.world.units.spawnNewUnit(Actors.GhostFire.id, tile, pSpawnHeight: 0f);
            if (spirit == null) continue;
            spirit.current_position = Position(center, count, i);
            spirit.updatePos();
            spirit.joinKingdom(controller.kingdom);
            if (target != null && SkillTargetRelationResolver.IsHostile(controller, target))
            {
                spirit.setAttackTarget(target);
            }

            ActorExtend extend = spirit.GetExtend();
            extend.AddComponent(new ArtifactSummon
            {
                artifact = context.artifact,
                controller = context.controller,
                ability_instance_id = abilityInstanceId,
                expires_at = expiresAt,
                damage_ratio = DamageShare(strength),
                health_ratio = HealthShare(strength),
                armor_bonus = ArmorBonus(strength),
            });
            extend.MarkCultiwayStatsDirty();
            spirit.restoreHealth(Mathf.RoundToInt(controller.stats[S.health] * HealthShare(strength)));
            Visuals.ActorManifestationVisual.Show(spirit, true);
            appeared?.Invoke(spirit);
            spawned++;
        }
        return spawned;
    }

    internal static float DamageShare(float strength) => .12f * strength;
    internal static float ArmorBonus(float strength) => .5f * strength;
    internal static float HealthShare(float strength) => .18f * strength;

    internal static Vector2 Position(Vector2 center, int count, int index)
    {
        if (count == 1) return center;
        float angle = index * (2f * Mathf.PI / count);
        return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .34f;
    }

    public static bool IsMaintained(in ArtifactSummon summon)
    {
        if (!summon.artifact.IsAvailable() || !summon.controller.IsAvailable() ||
            !summon.controller.TryGetComponent(out ActorBinder binder) ||
            binder.Actor == null || binder.Actor.isRekt() || !binder.Actor.isAlive() ||
            !summon.artifact.TryGetComponent(out ArtifactAbilityRuntime runtime) ||
            !runtime.attached || runtime.controller != summon.controller) return false;
        for (int i = 0; i < runtime.abilities.Length; i++)
        {
            ArtifactAbilityRuntimeEntry entry = runtime.abilities[i];
            if (entry.instance_id == summon.ability_instance_id)
            {
                return entry.activity_kind != ArtifactAbilityActivityKind.None;
            }
        }
        return false;
    }

    private static void ContributeSummonStats(ActorExtend extend, BaseStats stats)
    {
        if (!extend.TryGetComponent(out ArtifactSummon summon) || !summon.controller.IsAvailable() ||
            !summon.controller.TryGetComponent(out ActorBinder binder) ||
            binder.Actor == null || binder.Actor.isRekt()) return;
        stats[S.damage] += binder.Actor.stats[S.damage] * summon.damage_ratio;
        stats[S.health] += binder.Actor.stats[S.health] * summon.health_ratio;
        stats[S.armor] += summon.armor_bonus;
    }
}
