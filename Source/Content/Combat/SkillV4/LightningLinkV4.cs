using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LightningLinkCast;
using static Cultiway.Content.Combat.BasicSpells.LightningLinkDrawing;

namespace Cultiway.Content.Combat.SkillV4;

internal static class LightningLinkV4
{
    private static readonly LinkShape shape = new();
    internal static SpellRecipe Recipe { get; } = new(shape)
    {
        Origin = Hand,
        Trajectory = SpellTrajectories.ToAim(.01f),
        Windup = ChargeTime,
        Duration = .01f,
        AfterTravel = GrandArcTime + .08f,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        Effects = [
            WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Lightning),
            new(SpellEventKind.Damage, Jump, SpellRepeat.OncePerPart),
        ],
    };

    private static Vector3 Hand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .23f + Vector3.forward * .34f;

    private static void Jump(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        if (cast.Local != null)
        {
            var next = cast.LocalTargets(hit.Point, JumpRange).Where(actor => actor.Id != hit.Target)
                .OrderBy(actor => (actor.Foot - hit.Point).sqrMagnitude).FirstOrDefault();
            if (next != null) Fork(context, next.Foot, next.Id);
            return;
        }
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        Vector2 point = hit.Point;
        Actor target = CombatTargeting.EnemiesAround(point, JumpRange, enemies)
            .Where(actor => actor.id != hit.Target && cast.Allows(actor.current_position))
            .OrderBy(actor => (actor.current_position - point).sqrMagnitude)
            .ThenBy(actor => actor.id).FirstOrDefault();
        if (target == null) return;
        Fork(context, target.current_position, target.id);
    }

    private static void Fork(SpellEffectContext context, Vector3 foot, long id)
    {
        var hit = context.Result;
        Vector2 axis = ((Vector2)(foot - hit.Point)).normalized;
        context.Spawn(new SpellRecipe(shape)
        {
            Origin = SpellOrigins.AtSource,
            Trajectory = SpellTrajectories.ToAim(.01f),
            Windup = JumpDelay,
            Duration = .01f,
            AfterTravel = GrandArcTime + .08f,
            VisualScale = context.Part.Recipe.VisualScale,
            GrowthSeconds = context.Part.Recipe.GrowthSeconds,
            Contact = Recipe.Contact,
            Effects = [WorldSpellEffects.Damage(BaseDamage * JumpScale, ElementComposition.Static.Lightning)],
        }, new CastAim(hit.Point, foot, axis, id));
    }

    private sealed class LinkShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            var art = Art(cast.Visuals, part.Step.Index, part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            art.Launch = part.Step.Origin;
            art.Jump = part.IsFollowUp;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)Hand)
            {
                Vector2 axis = part.Step.Forward;
                Actor actor = cast.Caster;
                Vector3? aim = null;
                Actor named = World.world.units.get(part.Step.TargetId);
                if (part.Recipe.Count == 1 && named?.data != null && named.isAlive())
                {
                    aim = named.current_position;
                    Vector2 facing = named.current_position - actor.current_position;
                    if (facing.sqrMagnitude > .0001f) axis = facing.normalized;
                }
                Vector3 hand = SpatialActorPose.Hand(actor, axis, SpatialActorPose.Height(actor) * .34f);
                float time = cast.Visuals.Clock - (part.Step.Start - part.Recipe.Windup);
                bool released = time >= part.Recipe.Windup;
                part.MoveOrigin(hand + BodyShift(actor, axis, time, released ? time : -1f), axis, aim);
            }
            LinkArt art = Art(cast.Visuals, part.Step.Index, part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            art.Launch = part.Step.Origin;
            art.Jump = part.IsFollowUp;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .11f, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            LinkArt art = Art(cast.Visuals, next.Seed, part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            if (art.Spent) return SpellEventKind.None;
            art.Spent = true;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            float reach = LightningLinkCast.Range * WorldSpellEffects.GroundScale(next.ContactSize);
            if (art.Jump) reach = JumpRange * WorldSpellEffects.GroundScale(next.ContactSize);
            Vector2 origin = art.Jump ? art.Launch : cast.Caster.current_position;
            Actor target = WorldSpellEffects.ActorAtSlot(part.Step, actor => enemies.Matches(actor) &&
                (actor.current_position - origin).sqrMagnitude <= reach * reach && cast.Allows(actor.current_position));
            if (target == null || ((Vector2)next.Position - target.current_position).sqrMagnitude > .60f * .60f)
                return SpellEventKind.None;
            Vector3 spot = SpatialActorPose.Foot(target) + Vector3.forward * (.54f * SpatialActorPose.Height(target));
            Vector2 direction = ((Vector2)(spot - art.Launch)).normalized;
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, spot, target.id, direction: direction)));
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.FindArt<LinkArt>(frame.Seed) is { Jump: false } art)
                art.Picture.DrawCharge(frame.Position, frame.Forward, frame.Progress * ChargeTime, -1f, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            LinkArt art = world.ContinueArt<LinkArt>(frame.Seed);
            if (art == null) return;
            if (!art.Jump)
                art.Picture.DrawCharge(frame.Position, frame.Forward, frame.Age, 0f, art.Arc != null);
            if (art.Arc != null) art.Picture.DrawArc(art.Arc, world.Clock);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.FindArt<LinkArt>(frame.Seed) is not { } art) return;
            if (result.Kind == SpellEventKind.Actor)
            {
                art.Arc = new Discharge(art.Launch, result.Point, result.Target, world.Clock, art.Jump);
                art.Picture.CreateArc(art.Arc);
            }
            else if (result.Kind is SpellEventKind.Damage or SpellEventKind.Blocked && art.Arc is { } arc)
            {
                arc.ImpactAt = world.Clock;
                arc.Hurt = result.Kind == SpellEventKind.Damage;
            }
        }

        private static LinkArt Art(WorldSpellBrush world, int seed, float scale, float grow) =>
            world.UseArt(seed, root => new LinkArt(new LightningLinkDrawing(root, unchecked((int)world.Cast.Id + seed),
                new SpellAppearance(scale, grow))));
    }

    private sealed class LinkArt(LightningLinkDrawing picture) : IDisposable
    {
        internal readonly LightningLinkDrawing Picture = picture;
        internal Vector3 Launch;
        internal bool Jump { get; set; }
        internal bool Spent;
        internal Discharge Arc;
        public void Dispose() => Picture.Dispose();
    }
}
