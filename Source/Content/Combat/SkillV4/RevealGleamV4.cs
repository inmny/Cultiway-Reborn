using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RevealGleamCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RevealGleamV4
{
    internal static SpellRecipe Recipe { get; } = new(new GleamShape())
    {
        Windup = GatherFor,
        Duration = .01f,
        AfterTravel = .95f + .62f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground, SpellEventKind.None),
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(ClearConcealed, SpellOperations.Clear("concealed")), SpellRepeat.OncePerTarget, emits: SpellEventKind.StatusCleared),
        ],
    };

    private static void ClearConcealed(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(touch.Point)) return;
        context.EmitStatus(Reveal(actor));
    }

    private static float SweepTime(float scale) => Mathf.Lerp(SweepFor, .95f, Mathf.InverseLerp(1f, 1.8f, scale));
    private static float RecoverTime(float scale) => Mathf.Lerp(RecoverFor, .62f, Mathf.InverseLerp(1f, 1.8f, scale));
    private static float Front(float time, float scale)
    {
        float reach = Radius * scale;
        return Mathf.Lerp(-reach, reach + BandWidth * Mathf.Sqrt(scale), time / SweepTime(scale));
    }

    private static bool Exposed(WorldSpellCast cast, Vector2 centre, Vector2 point) =>
        cast.Local != null ? GroundCoverageV4.Clear(cast, centre, point) :
            cast.Allows(point) && IsExposed(World.world, centre, point, cast.Order,
            cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id);

    private sealed class GleamShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            cast.Allows(step.Aim) && CanShineAt(cast.Caster, step.Aim, cast.Order);

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f || next.Position.z > .01f || !CanShineAt(cast.Caster, next.Position, cast.Order))
                return SpellEventKind.None;
            float scale = WorldSpellEffects.GroundScale(next.Size);
            float elapsed = next.LandedAge;
            float previous = part.Frame.Age - part.Duration;
            if (previous >= SweepTime(scale)) return SpellEventKind.None;
            Vector2 centre = next.Position;
            Vector2 forward = next.Forward;
            float reach = Radius * scale;
            float back = Front(previous, scale), ahead = Front(elapsed, scale);
            float tail = back - BandWidth * Mathf.Sqrt(scale);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, reach, enemies))
            {
                Vector3 foot = SpatialActorPose.Foot(actor);
                Vector2 offset = (Vector2)foot - centre;
                float depth = Vector2.Dot(offset, forward);
                if (depth < tail || depth > ahead || offset.sqrMagnitude > reach * reach ||
                    !Exposed(cast, centre, foot)) continue;
                contacts.Add(new SpellContact(Mathf.InverseLerp(back, ahead, depth),
                    new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: forward)));
            }
            Vector2 edge = centre + forward * reach;
            if (back < reach && ahead >= reach && IsLand(TileAt(World.world, edge), cast.Order) &&
                Exposed(cast, centre, edge))
                contacts.Add(new SpellContact(Mathf.InverseLerp(back, ahead, reach),
                    new SpellEvent(SpellEventKind.Ground, edge, direction: forward)));
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, frame.Progress);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, 1f);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && result.Kind == SpellEventKind.StatusCleared)
                Art(world, frame.Seed).Gleams.Add((result.Point, GatherFor + Mathf.Max(0f, frame.LandedAge)));
        }

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float gather)
        {
            if (brush is not WorldSpellBrush world) return;
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            if (frame.LandedAge >= SweepTime(scale) + RecoverTime(scale) ||
                frame.LandedAge >= 0f && (frame.Position.z > .01f ||
                    world.Cast.Local == null && !CanShineAt(world.Cast.Caster, frame.Position, world.Cast.Order))) return;
            Art(world, frame.Seed).Draw(world.Cast, frame, scale, gather);
        }

        private static GleamArt Art(WorldSpellBrush world, int part) => world.UseArt(part, root => new GleamArt(root));
    }

    private sealed class GleamArt(Transform root) : IDisposable
    {
        private readonly List<(Vector2 Foot, float At)> gleams = new();
        private RevealGleamDrawing drawing;
        private RevealGleamGrandDrawing grand;
        private WorldSpellCast cast;
        private Vector2 centre;
        private float drawScale, grandScale, grandHeight;
        internal List<(Vector2 Foot, float At)> Gleams => gleams;

        internal void Draw(WorldSpellCast world, in SpellFrame frame, float scale, float gather)
        {
            cast = world;
            Vector2 point = frame.Position;
            float reach = Radius * scale;
            float band = BandWidth * Mathf.Sqrt(scale);
            float sweep = Mathf.Max(0f, frame.LandedAge);
            float time = frame.LandedAge < 0f ? gather * GatherFor : GatherFor + sweep;
            float recovery = Mathf.Clamp01((sweep - SweepTime(scale)) / RecoverTime(scale));
            float front = Front(sweep, scale);
            float height = frame.Size.z;
            if (frame.LandedAge >= 0f && height > 1f)
            {
                if (grand == null || centre != point || Mathf.Abs(grandScale - scale) > .025f ||
                    Mathf.Abs(grandHeight - height) > .025f)
                {
                    grand?.Dispose();
                    centre = point;
                    grandScale = scale;
                    grandHeight = height;
                    grand = new RevealGleamGrandDrawing(root, point, frame.Forward, reach, band, ShinesOn,
                        new SpellAppearance(height, 0f));
                }
                grand.Draw(gather, front, recovery, time, gleams);
                return;
            }
            centre = point;
            if (drawing == null || Mathf.Abs(drawScale - scale) > .025f)
            {
                drawing?.Dispose();
                drawScale = scale;
                drawing = new RevealGleamDrawing(root, point, frame.Forward, ShinesOn, PassesTile, reach, band, cast.Local != null);
            }
            drawing.Place(point, frame.Position.z);
            drawing.Draw(gather, front, recovery, time, gleams);
        }

        private bool ShinesOn(Vector2 point) => Exposed(cast, centre, point);
        private bool PassesTile(int column, int row) => cast.Local != null
            ? !cast.Local.Wall(new Vector2Int(column, row)) : Passes(World.world.GetTile(column, row), cast.Order);

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
