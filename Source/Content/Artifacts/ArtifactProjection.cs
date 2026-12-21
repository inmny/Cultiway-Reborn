using Friflo.Engine.ECS;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Artifacts;

/// <summary>原件提供发射口，投射物保留原术的形体、编排、射程和作用倍率。</summary>
internal readonly struct ArtifactProjection(string id, SpellRecipe recipe, float range, float scale)
{
    internal readonly string Id = id;
    internal readonly SpellRecipe Recipe = recipe;
    internal readonly float Range = range;
    internal readonly float Scale = scale;

    /// <summary>已随身入场的投送能力保留冷却余量，主图专属部署继续使用原世界时钟。</summary>
    internal static void ShiftCooldowns(Core.ActorExtend actor, double delta)
    {
        foreach (var link in actor.E.GetRelations<EquippedArtifactRelation>())
        {
            var item = link.artifact;
            if (item.IsNull || !item.TryGetComponent(out ArtifactAbilitySet set) ||
                !item.TryGetComponent(out ArtifactAbilityRuntime state) || state.abilities == null) continue;
            for (int i = 0; i < set.abilities.Length && i < state.abilities.Length; i++)
            {
                ref var entry = ref state.abilities[i];
                var asset = Libraries.Manager.ArtifactAbilityLibrary.get(set.abilities[i].ability_id);
                if (asset?.active_use?.Spatial == true && entry.cooldown_until > 0)
                    entry.cooldown_until = System.Math.Max(0d, entry.cooldown_until + delta);
            }
        }
    }

    /// <summary>同一份器物编排可交给演武副本或实际访客。费用在启动器物时已经预留。</summary>
    internal WorldSpellCast Cast(SubWorldCombat scene, Fighter owner, Fighter target, Transform root,
        Vector3 outlet, LocalSpellModels models = null)
    {
        Vector2 forward = ((Vector2)(target.Foot - outlet)).normalized;
        var aim = new CastAim(outlet, target.Foot, forward, target.Id);
        var shot = WorldSpellCast.StartLocal(scene, owner, root, Recipe, aim, Id, scene.Casts.Fields,
            prepaid: true, models: models);
        if (shot != null) shot.SetProjection(Scale, Range);
        return shot;
    }

    /// <summary>实际在场的驾驭者从装备挂点出手，整批投射物共享原物件的接续额度。</summary>
    internal static bool Launch(ArtifactProjection[] plans, ArtifactAbilityExecutionContext source,
        in ActiveAbilityTarget target, string ability)
    {
        var order = target.Space;
        if (plans.Length == 0 || !source.artifact.TryGetComponent(out ArtifactAppearance appearance)) return false;
        var models = new LocalSpellModels();
        var asset = Libraries.Manager.ArtifactAbilityLibrary.get(ability);
        if (!models.Load(appearance, asset.area_body?.Outlet ?? ArtifactBodyAnchorRef.ForwardTip)) return false;
        Vector3 Outlet(float elapsed, PixelWorldCanvas ground) => models.Artifact(order.Source.Foot, true, elapsed, -1, 1f, ground);
        bool started = false;
        foreach (var plan in plans)
        {
            var cast = plan.Cast(order.Scene, order.Source, order.Target, order.Root, Outlet(0, null), started ? null : models);
            if (cast == null) continue;
            cast.ProjectFrom(source.Follow.CanRelease, Outlet, !started);
            source.Follow.TrackProjectile(cast);
            started = true;
        }
        if (started) order.ReadyAt = order.Scene.Time + SpellRingFormation.FirstRelease;
        return started;
    }
}
