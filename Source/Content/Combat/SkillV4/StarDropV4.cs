using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StarDropCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class StarDropV4
{
    internal static SpellRecipe Recipe { get; } = new(new StarShape())
    {
        Origin = SpellOrigins.AboveSlot(StartHeight),
        Trajectory = Fall,
        Windup = WarnFor,
        Duration = FallFor,
        Contact = new ContactRule(SpellEventKind.Ground, SpellEventKind.Ground),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, context => WorldSpellEffects.ContactGroundCircle(context, GroundReach,
                preferSelected: false), emits: SpellEventKind.Actor),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, new ElementComposition(entropy: 1f))],
    };

    private static Vector3 Fall(in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, FallDistance(Mathf.Clamp01(age / FallFor)));

    private sealed class StarShape : SpellShape, IWorldSpellContactFollow, ISpellRemoteDrop
    {
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Travel(frame.Aim, frame.Position, frame.Progress, 0f, false,
                    Footprint(frame.Size), frame.Size);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Travel(frame.Aim, frame.Position, 1f, frame.Progress, true,
                    Footprint(frame.Size), frame.Size);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world) return;
            StarDropDrawing drawing = Art(world, frame.Seed);
            Vector2 point = result.Point, ground = Footprint(frame.Size);
            Vector3 size = frame.Size;
            world.KeepArt(frame.Seed, SettleAfter, age => drawing.Impact(point, age, ground, size));
        }

        private static Vector2 Footprint(Vector3 size) => Vector2.one * WorldSpellEffects.GroundScale(size);

        private static StarDropDrawing Art(WorldSpellBrush world, int index)
        {
            int seed = unchecked((int)world.Cast.Id - index);
            return world.UseArt(index, root => new StarDropDrawing(root, seed,
                allows: world.Cast.Order.WorldScope == null ? null : world.Cast.Allows));
        }
    }
}
