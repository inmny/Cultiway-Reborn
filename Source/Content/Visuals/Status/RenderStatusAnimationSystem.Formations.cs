using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Visuals.Status;

/// <summary>形成被动使用的画法，可随实际储备或实际回复绘制。</summary>
internal static class FormationPassiveVisuals
{
    /// <summary>实际回血的显示与录像编号。</summary>
    internal const string RecoveryId = "formation.vital";

    /// <summary>有实际灵气储备时的连续显示编号。</summary>
    internal const string ReserveId = "formation.reservoir";

    /// <summary>真实回血出现的短暂叶光。</summary>
    internal static readonly StatusSpatialSettings Recovery = new()
    {
        Form = StatusSpatialForm.Recovery, Color = new Color(.6f, 1f, .52f, .96f),
        RadiusRatio = .65f, ShowWhileActive = false, ResultDuration = .52f
    };

    /// <summary>确实持有储备灵气时跟随人物的浅绿护持。</summary>
    internal static readonly StatusSpatialSettings Reserve = new()
    {
        Form = StatusSpatialForm.Reserve, Color = new Color(.3f, .8f, .65f, .25f), RadiusRatio = .45f
    };
}

public sealed partial class RenderStatusAnimationSystem
{
    /// <summary>从人物的真实储备采样，复用同一套贴身定位、成形和收势。</summary>
    private void CollectFormationReserves(double now)
    {
        using var effects = new ListPool<CoreFormationResolvedEffect>();
        foreach (Entity entity in formationReserves.Entities)
        {
            var binder = entity.GetComponent<ActorBinder>();
            Actor actor = binder.Actor;
            if (actor == null || !actor.isAlive() || entity.GetComponent<FormationSpiritReserve>().Wakan <= 0f ||
                !SpatialVisualEffects.IsRelevant(actor.GetSimPos(), 12f)) continue;
            CoreFormationEffectResolver.Resolve(binder.AE, effects);
            foreach (CoreFormationResolvedEffect effect in effects)
            {
                if (effect.Definition.family_id != CoreFormationEffectFamilies.Reservoir) continue;
                var key = (actor.id, FormationPassiveVisuals.ReserveId);
                double started = previous.TryGetValue(key, out Cue cue) ? cue.Started : now;
                current[key] = new Cue(actor, actor.id, FormationPassiveVisuals.Reserve, effect.Potency,
                    started, double.PositiveInfinity, default, default, 0d);
                break;
            }
        }
    }
}
