using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneWallCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class StoneWallV4
{
    internal static SpellRecipe Recipe { get; } = new(new WallShape())
    {
        Gesture = SpellGesture.Wall,
        Origin = SpellOrigins.AtSlot,
        ConstructedBarrier = Resistance,
        Windup = Warning,
        Duration = .01f,
        AfterTravel = Lifetime + DustTime,
        Contact = new ContactRule(SpellEventKind.Ground | SpellEventKind.Intercepted | SpellEventKind.Interrupted,
            SpellEventKind.Interrupted),
    };

    private sealed class WallShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) => step.IsFollowUp ||
            (step.Aim - (Vector3)cast.Caster.current_position).sqrMagnitude <= StoneWallCast.Range * StoneWallCast.Range;

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position + Vector3.forward * .52f,
            Vector3.Scale(new Vector3(HalfLength, HalfWidth, .52f), frame.Size), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            WallArt art = Art(cast.Visuals, next);
            if (!art.Raised && !art.Raise(next, part.Step.Forward, part.Recipe.ArtScale, part.Recipe.GrowthSeconds))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            art.Deliver(contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Draw(frame, brush);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (world.Cast.Local != null && frame.LandedAge >= 0f)
            {
                var half = Measure(frame).Half;
                half.z *= Mathf.Clamp01(frame.LandedAge / Rise);
                var centre = frame.Position + Vector3.forward * half.z;
                var pose = new PixelFx.EffectPose(new(centre.x, centre.y, centre.z), new(frame.Forward.x, frame.Forward.y, 0),
                    new(half.x * 2, half.y * 2, half.z * 2), default, 1f, world.Clock, true);
                StoneWallDrawing.DrawWall(pose, world.Cast.Models.Draws);
                return;
            }
            Art(world, frame).Draw(frame);
        }

        private static WallArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = frame.Seed;
            float size = WorldSpellEffects.GroundScale(frame.ContactSize);
            return world.UseArt(seed, root => new WallArt(root, world.Cast, seed, size));
        }
    }

    private sealed class WallArt(Transform root, WorldSpellCast cast, int seed, float size) : IWorldSpellSurface
    {
        private readonly List<SpellContact> pending = new();
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private StoneWallDrawing drawing;
        private Vector2 centre, normal, outward;
        private Vector3 clash;
        private float clashTime = -100f;
        private long barrier;
        private bool terraced, cleared;

        internal bool Raised => barrier != 0;
        public bool IsPresent { get; private set; }

        internal bool Raise(in SpellFrame frame, Vector2 axis, float visualScale, float growthSeconds)
        {
            centre = frame.Position;
            normal = axis;
            if (frame.Position.z > .035f || !FootprintAllows(World.world, centre, normal, scope, size)) return false;
            var target = new ActiveAbilityTarget(null, centre, attackKingdom: cast.AttackKingdom,
                runtimeData: cast.Order.RuntimeData, worldScope: scope);
            var appearance = new SpellAppearance(visualScale, growthSeconds);
            PixelFxPresentation.RegisterStoneWallPainter();
            if (!RaiseTracked(cast.Caster, target, normal, size, appearance, true, out barrier)) return false;
            terraced = appearance.Target >= 3f;
            IsPresent = true;
            ActionSimulation.ActionConfirmed += Observe;
            pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, centre, direction: normal)));
            return true;
        }

        private void Observe(ConstructedActionEvent action)
        {
            if (action.CastId != barrier || action.Fact.Node != 0) return;
            AbilityActionEvent fact = action.Fact;
            if (fact.Kind is AbilityActionEventKind.Completed or AbilityActionEventKind.Interrupted)
                IsPresent = false;
            if (fact.Kind != AbilityActionEventKind.Contact || fact.ContactKind != AbilityActionContactKind.Ability)
                return;
            clash = ActionSimulation.StoneWallContactHeight(fact.Point);
            outward = Vector2.Dot((Vector2)clash - centre, normal) >= 0f ? normal : -normal;
            clashTime = cast.Visuals.Clock;
            if (terraced) SpatialCombatFeedback.Sound(CombatContactFeedback.Stone, clash);
            pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Intercepted, clash, amount: 1f, direction: outward)));
        }

        internal void Deliver(List<SpellContact> contacts)
        {
            contacts.AddRange(pending);
            pending.Clear();
        }

        internal void Draw(in SpellFrame frame)
        {
            Vector2 point = Raised ? centre : (Vector2)frame.Position + Vector2.up * frame.Position.z;
            Vector2 axis = Raised ? normal : frame.Forward;
            drawing ??= new StoneWallDrawing(root, point, axis, unchecked((int)cast.Id + seed), size);
            drawing.Place(point, axis);
            float clashAge = cast.Visuals.Clock - clashTime;
            if (!Raised) drawing.DrawWarning(frame.Progress);
            else if (clashAge < DustTime)
            {
                drawing.DrawClash(clash, outward, clashAge, terraced);
                cleared = false;
            }
            else if (frame.LandedAge < DustTime) drawing.DrawDust(frame.LandedAge);
            else if (!cleared)
            {
                drawing.ClearDust();
                cleared = true;
            }
        }

        public void Dispose()
        {
            ActionSimulation.ActionConfirmed -= Observe;
            drawing?.Dispose();
        }
    }
}
