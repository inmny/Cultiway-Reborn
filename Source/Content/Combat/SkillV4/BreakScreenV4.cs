using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BreakScreenCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BreakScreenV4
{
    private const float PressTime = .01f;

    internal static SpellRecipe Recipe { get; } = new(new WedgeShape())
    {
        Origin = SpellOrigins.AboveSlot(TopHeight),
        Windup = GatherTime - PressTime,
        Trajectory = SpellTrajectories.ToAim(PressTime),
        Duration = PressTime,
        Contact = new ContactRule(SpellEventKind.Obstacle, SpellEventKind.Obstacle),
        Effects = [new(SpellEventKind.Obstacle, PressBarrier, SpellRepeat.OncePerPart, emits: SpellEventKind.Blocked)],
    };

    private static Kingdom Opponents(WorldSpellCast world) => world.AttackKingdom ?? world.Caster.kingdom;

    private static void PressBarrier(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        if (world.Local != null)
        {
            if (context.Result.Amount > 0f) context.Emit(new SpellEvent(SpellEventKind.Blocked, context.Result.Point, amount: context.Result.Amount));
            return;
        }
        WedgeArt art = world.Visuals.FindArt<WedgeArt>(context.Part.Step.Index);
        if (art == null || !world.Allows(context.Result.Point)) return;
        ConstructedAbilityService.ConductAlong(art.From, art.To, Opponents(world), world.Caster.id, Force,
            (point, absorbed) =>
            {
                art.Contacts.Add((point, absorbed));
                context.Emit(new SpellEvent(SpellEventKind.Blocked, point, amount: absorbed,
                    direction: context.Result.Direction));
            });
    }

    private sealed class WedgeShape : SpellShape, ISpellShadowArt, IWorldSpellPlacement, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            (step.IsFollowUp || ((Vector2)step.Aim - world.Caster.current_position).sqrMagnitude <=
                BreakScreenCast.Range * BreakScreenCast.Range) &&
            AllowsLand(World.world, step.Aim, world.Order, world.WorldAbility);

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Vector3 from = part.Frame.Position, to = next.Position;
            if ((to - from).sqrMagnitude <= .000001f ||
                !ConstructedAbilityService.ReadConductionContact(from, to, Opponents(world), world.Caster.id,
                    out float at, out Vector3 point) || !world.Allows(point)) return SpellEventKind.None;
            WedgeArt art = Art(world.Visuals, part.Frame);
            art.From = from;
            art.To = to;
            contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, direction: next.Forward)));
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .16f, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            WedgeArt art = Art(world, frame);
            art.Drawing.Place(frame.Position);
            art.Drawing.Gather(frame.Progress, frame.Position.z + .56f * (1f - frame.Progress * frame.Progress));
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            WedgeArt art = Art(world, frame);
            art.Drawing.Place(frame.Position);
            art.Drawing.Gather(1f, frame.Position.z);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind is not (SpellEventKind.Obstacle or SpellEventKind.Expired) ||
                brush is not WorldSpellBrush world) return;
            WedgeArt art = Art(world, frame);
            art.Drawing.Place(result.Point);
            world.KeepArt(frame.Seed, SettleTime, age => art.Drawing.Settle(age / SettleTime, art.Contacts));
        }

        private static WedgeArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            Vector2 centre = frame.Position;
            float height = Mathf.Max(TopHeight, frame.Position.z);
            var art = world.UseArt(frame.Seed, root => new WedgeArt(new BreakScreenDrawing(root, centre, seed, height, default)));
            art.Drawing.Fit(frame.Size);
            return art;
        }
    }

    private sealed class WedgeArt(BreakScreenDrawing drawing) : IDisposable
    {
        internal Vector3 From, To;
        internal readonly List<(Vector3 Point, float Absorbed)> Contacts = new();
        internal BreakScreenDrawing Drawing { get; } = drawing;
        public void Dispose() => Drawing.Dispose();
    }
}
