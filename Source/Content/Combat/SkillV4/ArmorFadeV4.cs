using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>蚀甲的薄影只认所选人物，破甲跟随真正附上的状态而收去。</summary>
internal static class ArmorFadeV4
{
    private const float Flight = ArmorFadeCast.ContactAt - ArmorFadeCast.LiftAt;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Person>> targets = new();

    internal static SpellRecipe Recipe { get; } = new(new FadeShape())
    {
        Origin = AtTarget,
        Windup = ArmorFadeCast.LiftAt,
        Trajectory = FollowFoot,
        Duration = Flight,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, BreakArmor, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied) { Meaning = new("Hinder","armor_break",ArmorFadeCast.Duration,true) }],
    };

    private static Vector3 AtTarget(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 FollowFoot(in CastStep step, float age) =>
        WorldSpellEffects.NativeTarget(step) is { data: not null } actor ? SpatialActorPose.Foot(actor) : step.Origin;

    private static Person Find(WorldSpellCast world, int seed) =>
        targets.TryGetValue(world, out var slots) && slots.TryGetValue(seed, out Person person) ? person : null;

    private static void BreakArmor(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Person person = Find(world, context.Part.Frame.Seed);
        if (world.Local == null && (person?.StillHere != true || !person.CanTarget(world))) return;
        float scale = world.Local == null ? SkillCasterContextService.Resolve(world.Caster.GetExtend()).EffectScale : world.EffectScale;
        float duration = ArmorFadeCast.Duration * scale;
        SpellOperations.Affect(context, "armor_break", duration, actor =>
            CombatStatusEffects.ApplyConfirmedResult(actor, StatusEffects.ArmorBreak,
                duration, world.PresentAuthor, world.CasterPower));
    }

    private sealed class Person(Actor actor, Actor caster)
    {
        private readonly ActorData data = actor.data;
        internal Actor Actor { get; } = actor;
        internal bool StillHere => Actor.data == data && Actor.isAlive() && !Actor.isRekt();
        internal readonly float Side = Mathf.Sign(Mathf.Abs(caster.current_position.x - actor.current_position.x) > .01f
            ? caster.current_position.x - actor.current_position.x : actor.flip ? 1f : -1f);
        internal AbilityCapsule Body = ReadBody(actor);

        internal bool CanTarget(WorldSpellCast world) => StillHere &&
            ArmorFadeCast.CanTarget(world.Caster, new ActiveAbilityTarget(Actor, Actor.current_position,
                attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope));
    }

    private static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    private sealed class FadeShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, IInkBody, ISpellShadowArt
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            var slots = targets.GetValue(world, static _ => new());
            if (slots.TryGetValue(step.Index, out Person found)) return found.CanTarget(world);
            Actor actor = WorldSpellEffects.NativeTarget(step);
            if (actor?.data == null) return false;
            var person = new Person(actor, world.Caster);
            if (!person.CanTarget(world)) return false;
            slots.Add(step.Index, person);
            return true;
        }

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Person person = Find(world, part.Step.Index);
            if (person?.StillHere != true) return;
            person.Body = ReadBody(person.Actor);
            if (part.Recipe.Origin == (OriginRule)AtTarget && !part.IsFollowUp)
                part.MoveOrigin(SpatialActorPose.Foot(person.Actor), part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Person person = Find(world, part.Step.Index);
            if (person?.CanTarget(world) != true)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }

            AbilityCapsule current = ReadBody(person.Actor);
            if (part.Recipe.Trajectory == (TrajectoryRule)FollowFoot)
            {
                if (next.Progress >= 1f)
                {
                    Vector3 point = next.Position + new Vector3(person.Side*.37f,-.1f,.54f)*Height(person.Actor);
                    contacts.Add(new SpellContact(1f,
                        new SpellEvent(SpellEventKind.Actor, point, person.Actor.id, direction: next.Forward)));
                }
            }
            else if (AbilityPairSweep.Find(Tip(part.Frame), Tip(next), person.Body, current, out float at,
                         out Vector3 touch, out _) && world.Allows(touch))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, touch, person.Actor.id,
                    direction: next.Forward)));

            person.Body = current;
            return SpellEventKind.None;
        }

        private static AbilityCapsule Tip(in SpellFrame frame) => new(0, frame.Position, frame.Position,
            .15f * WorldSpellEffects.GroundScale(frame.Size), null);
        private static float Height(Actor actor) => Mathf.Clamp(SpatialActorPose.Height(actor), .55f, 2.25f);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .25f, frame.Forward, true);

        private static readonly Pigment Ink=new("#211833","#3c264f","#7a476b","#d4807b","#fbddc4","#bc8cd5");

        public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>Lift(frame,brush,frame.Progress*.21f);
        public override void Draw(in SpellFrame frame,ISpellBrush brush)=>Lift(frame,brush,.21f+frame.Progress*.79f);

        private static void Lift(in SpellFrame frame,ISpellBrush brush,float reach)
        {
            if(brush is not WorldSpellBrush world)return;
            var person=Find(world.Cast,frame.Seed);
            float side=person?.Side??(frame.Forward.x>0?-1:1);
            float body=person?.StillHere==true?Height(person.Actor):1;
            float scale=Mathf.Clamp(Mathf.Sqrt(frame.DetailScale),.8f,2.78f);
            var pose=new InkPose(InkPose.Project(frame.Position),Vector2.right*side,Vector2.up,frame.Age,
                reach,scale,world.Seed+frame.Seed,ground:frame.Position.y,working:Mathf.Clamp01(reach*6),
                section:new(body,0),tension:frame.Tension);
            world.Paint(Brushwork.LiftScales,pose,Ink,2.41f*scale);
        }

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world)return;
            float side=Find(world.Cast,frame.Seed)?.Side??(frame.Forward.x>0?-1:1);
            world.FollowStatus(frame,result,Brushwork.LiftScales,Ink,Vector2.right*side,ArmorFadeCast.RetractTime);
        }
    }
}
