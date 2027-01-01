using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UndertowCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class UndertowV4
{
    internal static SpellRecipe Recipe { get; } = new(new BasinShape(Radius, AfterTime, Brushwork.Undercurl, Pigment.Rain))
    {
        Windup = PrepareTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, TouchFeet, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, PullInward, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Pulled | SpellEventKind.Blocked) { Meaning = new("Pull") },
        ],
    };

    private static void TouchFeet(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        WorldSpellEffects.ContactGroundCircle(context, .01f, preferSelected: false,
            accepts: actor => CanPull(World.world, cast.Order.WorldScope, actor));
    }

    private static void PullInward(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        if (!cast.Allows(hit.Point) || !TryPull(cast, cast.Order.WorldScope, hit.Target,
                context.Part.Frame.Position, out PullResult result)) return;
        if (result.Distance >= MinPull)
            context.Emit(new SpellEvent(SpellEventKind.Pulled, result.Stop, hit.Target, result.Distance, result.Direction, from: result.Start));
        if (result.Blocked)
            context.Emit(new SpellEvent(SpellEventKind.Blocked, result.Stop, hit.Target, direction: result.Direction, from: result.Start));
    }
}
