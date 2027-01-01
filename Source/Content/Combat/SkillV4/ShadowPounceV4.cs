using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShadowPounceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShadowPounceV4
{
    internal static SpellRecipe Recipe { get; } = new(new BasinShape(Radius, FadeAfter, Brushwork.PouncingShade, Pigment.Moon))
    {
        Windup = RiseAt,
        Duration = CloseAt - RiseAt,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, TouchAround, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Neg)],
    };

    private static void TouchAround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        Vector2 point = context.Result.Point;
        foreach (var actor in cast.Opponents(point, context.Part.Volume.Half.x, context.Part.Step.TargetId))
        {
            Vector2 foot = actor.Foot;
            if (!cast.Allows(foot)) continue;
            Vector2 inward = (point - foot).normalized;
            context.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.Id, direction: inward));
        }
    }
}
