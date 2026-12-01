using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Core.Components;
using Cultiway.Content.Visuals;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using NeoModLoader.api.attributes;
using strings;
using UnityEngine;

namespace Cultiway.Content.Systems.Render;

public class RealmAuraRenderSystem : QuerySystem<ActorBinder, RealmVisual>, IWorldStateClearable
{
    /// <summary>同层境界画面共用一次着色器提交。</summary>
    private readonly MapSpriteEffects drawing = new(-5);

    void IWorldStateClearable.ClearWorldState() => drawing.Clear();

    [Hotfixable]
    protected override void OnUpdate()
    {
        var manager = RealmVisualManager.Instance;
        if (manager == null || !manager.AuraEnabled)
        {
            drawing.Clear();
            return;
        }

        drawing.Begin();
        if (!MapBox.isRenderMiniMap())
        {
            Query.ForEachEntity((ref ActorBinder binder, ref RealmVisual visual, Entity entity) =>
            {
                if (!visual.HasDefinition) return;
                var actor = binder.Actor;
                if (actor == null || !actor.isAlive() || !actor.is_visible) return;

                var definition = manager.GetDefinition(visual.definition_index);
                if (definition == null || definition.AuraSprite == null) return;

                var baseColor = definition.AuraColor;
                var breathPhase = (float)World.world.getCurWorldTime() * definition.BreathSpeed;
                var t = (Mathf.Sin(breathPhase) + 1f) * 0.5f;
                var alpha = Mathf.Lerp(definition.AlphaMin, definition.AlphaMax, t);
                if (visual.visual_state == RealmVisual.VisualStateBreakthrough)
                {
                    alpha = Mathf.Min(alpha * 1.2f, 1f);
                }
                // 战斗主体由具体招式承担，降低持续白雾，保留人物和攻击方向的对比。
                baseColor.a = alpha * (actor.has_attack_target ? .18f : .4f);

                var scale = Mathf.Max(actor.stats[S.scale], 0.1f) * Mathf.Max(definition.ScaleMultiplier, 0.1f);
                var breathScale = 1f + Mathf.Sin(breathPhase) * definition.BreathAmplitude;
                if (visual.visual_state == RealmVisual.VisualStateBreakthrough)
                {
                    scale *= 1.15f;
                }

                drawing.Add(definition.AuraSprite, actor.cur_transform_position, scale * breathScale, baseColor);
            });
        }

        drawing.Publish();
    }
}
