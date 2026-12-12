using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ReturnMirrorCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ReturnMirrorV4
{
    internal static SpellRecipe Recipe { get; } = new(new MirrorShape())
    {
        ConstructedBarrier = ConstructedAbilityService.ReturnMirrorCapacity,
        Reflects = true,
        Origin = AtReach,
        Duration = .01f,
        AfterTravel = Lifetime + Tail,
        Contact = new ContactRule(SpellEventKind.Ground | SpellEventKind.Intercepted | SpellEventKind.Reflected |
            SpellEventKind.Interrupted, SpellEventKind.Interrupted),
    };

    private static Vector3 AtReach(in CastAim aim, Vector3 slot) => (Vector2)aim.Source + aim.Forward * Reach;

    private sealed class MirrorShape : SpellShape, IWorldSpellContacts
    {
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + Vector3.forward * Middle, Vector3.Scale(new Vector3(HalfWidth, Surface, HalfHeight),
                frame.Size), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            MirrorArt art = Art(cast.Visuals, next);
            if (!art.Raised && !art.Raise(next, part.Step.Forward, part.Recipe.VisualScale, part.Recipe.GrowthSeconds))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            art.Deliver(contacts);
            return SpellEventKind.None;
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Draw(frame);
        }

        private static MirrorArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = frame.Seed;
            float scale = WorldSpellEffects.GroundScale(frame.ContactSize);
            return world.UseArt(seed, root => new MirrorArt(root, world.Cast, seed, scale));
        }
    }

    private sealed class MirrorArt(Transform root, WorldSpellCast cast, int seed, float size) : IWorldSpellSurface
    {
        private readonly List<SpellContact> pending = new();
        private readonly List<(Vector3 Point, Vector3 Velocity, float At)> reflected = new(1);
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private ReturnMirrorDrawing picture;
        private Vector2 centre, facing;
        private long barrier;
        private double opened, closed = -1d;
        internal bool Raised => barrier != 0;
        public bool IsPresent => Raised && closed < 0d;

        internal bool Raise(in SpellFrame frame, Vector2 axis, float visual, float growth)
        {
            centre = frame.Position;
            facing = axis;
            if (frame.Position.z > .035f || !FitsFace(centre, facing, scope, cast.WorldAbility, size)) return false;
            var target = new ActiveAbilityTarget(null, centre, attackKingdom: cast.AttackKingdom,
                runtimeData: cast.Order.RuntimeData, worldScope: scope);
            PixelFxPresentation.RegisterReturnMirrorPainter();
            float rise = RiseTime(size);
            if (!ConstructedAbilityService.StartReturnMirror(cast.Caster, target, centre, facing, size, rise,
                    out barrier, out opened, allowMultiple: true)) return false;
            picture ??= new ReturnMirrorDrawing(root, centre, facing, unchecked((int)cast.Id + seed), size, rise,
                new SpellAppearance(visual, growth));
            picture.Place(centre, facing);
            ConstructedAbilityService.ActionConfirmed += Observe;
            ConstructedAbilityService.ReflectionConfirmed += ReflectConstruction;
            WorldSpellCast.FireReflected += ReflectFire;
            pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, centre, direction: facing)));
            return true;
        }

        private void Observe(ConstructedActionEvent action)
        {
            if (action.CastId != barrier || action.Fact.Node != 0 || closed >= 0d) return;
            AbilityActionEvent fact = action.Fact;
            if (fact.Kind is AbilityActionEventKind.Completed or AbilityActionEventKind.Interrupted)
                closed = opened + fact.Age;
            else if (fact.Kind == AbilityActionEventKind.Contact && fact.ContactKind == AbilityActionContactKind.Ability)
            {
                Vector3 point = ConstructedAbilityService.ReturnMirrorContactPoint(fact.Point);
                picture.Strike(point, fact.Age);
                Vector2 side = Vector2.Dot((Vector2)point - centre, facing) < 0f ? -facing : facing;
                pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Intercepted, point, amount: 1f, direction: side)));
            }
        }

        private void ReflectConstruction(ConstructedReflection shot)
        {
            if (shot.BarrierNode != 0) return;
            ReflectFire(shot.BarrierCast, ConstructedAbilityService.ReturnMirrorContactPoint(shot.Position),
                shot.OutgoingVelocity, shot.WorldTime, shot.PreviousOwner, shot.Force);
        }

        private void ReflectFire(long id, Vector3 point, Vector3 velocity, double now, long previousOwner, float force)
        {
            if (id != barrier || closed >= 0d) return;
            reflected.Add((point, velocity.normalized, (float)(now - opened)));
            pending.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Reflected, point, previousOwner, force,
                ((Vector2)velocity).normalized)));
            closed = now;
            ConstructedAbilityService.Cancel(barrier);
        }

        internal void Deliver(List<SpellContact> contacts)
        {
            contacts.AddRange(pending);
            pending.Clear();
        }

        internal void Draw(in SpellFrame frame)
        {
            if (!Raised)
            {
                Vector2 seen = (Vector2)frame.Position + Vector2.up * frame.Position.z;
                picture ??= new ReturnMirrorDrawing(root, seen, frame.Forward, unchecked((int)cast.Id + seed),
                    size, RiseTime(size), new SpellAppearance(frame.Size.z / frame.ContactSize.z, 0f));
                picture.Place(seen, frame.Forward);
                picture.Draw(cast.Local == null ? Mathf.Lerp(.014f, .068f, frame.Progress) : frame.Age, -1f, reflected);
                return;
            }
            double now = World.world.getCurWorldTime();
            picture.Draw((float)(now - opened), closed < 0d ? -1f : (float)(now - closed), reflected);
        }

        public void Dispose()
        {
            ConstructedAbilityService.ActionConfirmed -= Observe;
            ConstructedAbilityService.ReflectionConfirmed -= ReflectConstruction;
            WorldSpellCast.FireReflected -= ReflectFire;
            if (IsPresent) ConstructedAbilityService.Cancel(barrier);
            picture?.Dispose();
        }
    }
}
