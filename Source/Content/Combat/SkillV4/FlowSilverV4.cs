using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlowSilverCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlowSilverV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle;
    internal static SpellRecipe Recipe { get; } = new(new RibbonShape())
    {
        SurfaceBound = true,
        Origin = AtFoot,
        Trajectory = Slide,
        Duration = OpenAt + (FlowSilverCast.Range - OpenLead) / Speed,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Obstacle, NoteWallFoot, emits: SpellEventKind.Ground)],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) =>
        (Vector2)aim.Source + aim.Forward * LaunchLead;

    private static Vector3 Slide(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward *
        (Mathf.Lerp(0f, OpenLead - LaunchLead, age / OpenAt) + Mathf.Max(0f, age - OpenAt) * Speed));

    private static void NoteWallFoot(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.AtGround(context);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        RibbonArt art = cast.Visuals.FindArt<RibbonArt>(context.Part.Step.Index);
        if (art?.Block.Phase != "流银撞墙") return;
        Vector2 foot = art.Block.Point + art.Block.Away * .5f;
        if (art.Dry(TileAt(World.world, foot)))
            context.Emit(new SpellEvent(SpellEventKind.Ground, foot, direction: context.Part.Frame.Forward));
    }

    private sealed class RibbonShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFoot)
                part.MoveOrigin(cast.Caster.current_position + part.Step.Forward * LaunchLead, part.Step.Forward);
            Art(cast.Visuals, part);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position - (Vector3)frame.Forward * (.83f * frame.Size.y) + Vector3.forward * HalfThickness,
                Vector3.Scale(new Vector3(.44f, .84f, HalfThickness), frame.Size), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Art(cast.Visuals, part).Sweep(part.Frame, next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Draw(frame, brush);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<RibbonArt>(frame.Seed) is { } art)
                art.Draw(frame, frame.Age, -1f, default);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.FindArt<RibbonArt>(frame.Seed) is not { } art) return;
            if (result.Kind == SpellEventKind.Damage) art.Hurt = true;
            if ((result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            SpellFrame stop = frame;
            Vector3 point = result.Point;
            float time = frame.Age;
            float fade = frame.DetailScale > 1f ? FlowSilverDrawing.GrandFade :
                result.Kind == SpellEventKind.Obstacle ? ObstacleFade : FoldFade;
            world.KeepArt(frame.Seed, fade, age => art.Draw(stop, time + age, time, point));
        }

        private static RibbonArt Art(WorldSpellBrush world, SpellInstance part) =>
            world.UseArt(part.Step.Index, root => new RibbonArt(root, world.Cast, part));
    }

    private sealed class RibbonArt(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        internal Obstruction Block;
        internal bool Hurt;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> prior = new();
        private readonly Dictionary<long, AbilityCapsule> sampled = new();
        private readonly HashSet<long> excluded = new();
        private readonly FlowSilverDrawing picture = new(root, unchecked((int)cast.Id + part.Step.Index),
            new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds));

        internal bool Dry(WorldTile tile) => IsDry(tile, cast.Order.WorldScope, cast.WorldAbility);

        private static RibbonPose Pose(in SpellFrame frame)
        {
            float opened = Mathf.InverseLerp(0f, OpenAt, frame.Age);
            return new RibbonPose(frame.Position, Mathf.Lerp(.035f, 1f, opened) * frame.ContactSize.y,
                Mathf.Lerp(.38f, 1f, opened) * frame.ContactSize.x, Mathf.Lerp(.50f, 1f, opened) * frame.ContactSize.z,
                frame.Position.z);
        }

        internal void Draw(in SpellFrame frame, float time, float stopped, Vector3 hit)
        {
            picture.Place(part.Step.Origin, frame.Forward);
            picture.Draw(Pose(frame), time, stopped, hit, Block.Away, Hurt);
        }

        internal void Sweep(in SpellFrame first, in SpellFrame next, List<SpellContact> contacts)
        {
            MapBox map = World.world;
            AbilityCapsule from = Solid(Pose(first), first.Forward);
            AbilityCapsule to = Solid(Pose(next), next.Forward);
            Bounds swept = AbilityContactIndex.Swept(from, to);
            float speed = from.TravelTo(to);
            Block = FirstObstruction(map, from, to, swept, speed, next.Forward, Dry);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CombatTargeting.CaptureBodies(next.Position, 3f, enemies, excluded, bodies);
            sampled.Clear();
            float earliest = Block.At;
            Vector3 point = Block.Point;
            long target = 0;
            foreach (var body in bodies)
            {
                Actor actor = map.units.get(body.Id);
                if (actor == null || !HasFeet(actor)) continue;
                Vector3 foot = actor.current_position;
                foot.z = FootHeight(actor);
                AbilityCapsule last = ActorHitBoundary.Create(foot, body.Height, Vector3.zero);
                sampled[body.Id] = last;
                AbilityCapsule before = prior.TryGetValue(body.Id, out AbilityCapsule existing) ? existing : last;
                if (!swept.Intersects(AbilityContactIndex.Swept(before, last)) ||
                    !AbilityPairSweep.FindMeasured(from, to, before, last, 0f, 1f, earliest, speed, float.NaN,
                        out float at, out Vector3 touch, out _) || at > earliest || at == earliest &&
                        (target == 0 || body.Id >= target) || !CanTouchFoot(map, touch, Vector3.Lerp(before.A, last.A, at),
                            next.Forward, Dry)) continue;
                earliest = at;
                point = touch;
                target = body.Id;
            }
            if (target != 0 || Block.At <= 1f)
                contacts.Add(new SpellContact(earliest, new SpellEvent(target == 0 ? SpellEventKind.Obstacle :
                    SpellEventKind.Actor, point, target, direction: next.Forward)));
            if (target != 0) Block = default;
            prior.Clear();
            foreach (var body in sampled) prior[body.Key] = body.Value;
        }

        public void Dispose() => picture.Dispose();
    }
}
