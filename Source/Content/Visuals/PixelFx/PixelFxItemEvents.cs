using System;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Libraries;
using Cultiway.Core.Components;
using Cultiway.Core.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

public sealed partial class PixelFxPresentation
{
    /// <summary>把法宝已经确认的信号原样交给作者画法和录像。</summary>
    internal static void ArtifactEvent(in ArtifactAbilityVisualContext context, double time)
    {
        EffectEventKind kind = context.channel switch
        {
            ArtifactVisualChannels.Trigger => EffectEventKind.Released,
            ArtifactVisualChannels.Guard => EffectEventKind.Clash,
            ArtifactVisualChannels.Reflect => EffectEventKind.Reflected,
            ArtifactVisualChannels.Hit or ArtifactVisualChannels.Impact => EffectEventKind.Contact,
            ArtifactVisualChannels.End => EffectEventKind.Ended,
            ArtifactVisualChannels.Tick => EffectEventKind.Active,
            _ => EffectEventKind.WorldResult
        };
        Actor controller = !context.controller.IsNull && context.controller.TryGetComponent(out ActorBinder binder)
            ? binder.Actor
            : null;
        Vector3 point = context.contact_point ?? context.position;
        string marker = context.resource_depleted ? context.channel + ":depleted" : context.channel;
        PresentItemEvent(context.ability.ability_id, context.artifact.Id, kind, point, context.direction,
            context.theme.primary, time, controller?.id ?? 0, context.target?.id ?? 0, context.intensity, marker);
    }

    /// <summary>符箓真正进入施放时给出独立的启用和纸符挂点。</summary>
    internal static void TalismanEvent(string skill, int item, BaseSimObject caster, Vector3 point, Vector3 direction,
        Color32 tint) =>
        PresentItemEvent(skill, item, EffectEventKind.Released, point, direction, tint, World.world.getCurWorldTime(),
            caster.id, 0, 1, "talisman");

    private static void PresentItemEvent(string ability, int item, EffectEventKind kind, Vector3 point,
        Vector3 direction, Color32 tint, double time, long source, long target, float strength, string marker)
    {
        var value = new EffectEvent(kind, time, PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(direction),
            strength, -1, 0, source, target, marker);
        PixelFxExport.Note(ability, -(long)item, in value);
        string key = "event:" + ability;
        if (failed.Contains(key) || !runtime.Registry.TryFactory(key, out var factory)) return;
        try
        {
            runtime.Play(factory, new EffectStart(value, Rgba(tint),
                unchecked(item * 31 + (int)(time * 997)), marker));
        }
        catch (Exception error)
        {
            if (failed.Add(key)) UnityEngine.Debug.LogException(error);
        }
    }
}
