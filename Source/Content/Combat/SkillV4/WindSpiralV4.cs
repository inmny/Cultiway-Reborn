using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WindSpiralCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class WindSpiralV4
{
    private const float Hold = .01f;

    internal static SpellRecipe Recipe { get; } = new(new SpiralShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup - Hold,
        Duration = Hold,
        Contact = new ContactRule(SpellEventKind.Ground, SpellEventKind.Ground),
        ContactEvents =
        [
            new(SpellEventKind.Expired | SpellEventKind.Ground, PulseAtStop, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Pulse | SpellEventKind.Ground),
            new(SpellEventKind.Pulse, context => WorldSpellEffects.ContactGroundCircle(context, HeightReach,
                preferSelected: false, relativeHeight: true), SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wind)],
    };

    private static void PulseAtStop(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        var point = context.Result.Point;
        if (!world.Allows(point)) return;
        if (context.Result.Kind == SpellEventKind.Expired && point.z <= .01f &&
            DistrictSpellCast.OpenGround(World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))))
            context.Emit(new SpellEvent(SpellEventKind.Ground, point, direction: context.Result.Direction));
        context.Emit(new SpellEvent(SpellEventKind.Pulse, point, direction: context.Result.Direction));
    }

    private sealed class SpiralShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(world.Caster), part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Gather(frame.Position, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Gather(frame.Position, Mathf.Lerp(.80f, 1f, frame.Progress));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Pulse || brush is not WorldSpellBrush world) return;
            WindSpiralDrawing drawing = Art(world, frame);
            Vector3 point = result.Point;
            world.KeepArt(frame.Seed, drawing.Duration, age =>
            {
                if (age <= .02f) drawing.Pulse(point);
                else drawing.Scatter(age - .02f);
            });
        }

        private static WindSpiralDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            long seed = world.Cast.Id - frame.Seed;
            var art = world.UseArt(frame.Seed, root => new WindSpiralDrawing(root, seed, Radius, default));
            art.FitSize(frame.Size);
            return art;
        }
    }
}
