using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LightningLinkCast;
using Cultiway.Core.Visuals.Forms;

namespace Cultiway.Content.Combat.SkillV4;

internal static class LightningLinkV4
{
    /// <summary>保留真实放电后的反应与接续窗口，单位为世界秒。</summary>
    private const float Recovery = .64f;
    private static readonly LinkShape shape = new();
    internal static SpellRecipe Recipe { get; } = new(shape)
    {
        Origin = Hand,
        Trajectory = SpellTrajectories.ToAim(.01f),
        Windup = ChargeTime,
        Duration = .01f,
        AfterTravel = Recovery,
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
        Vector2 point = hit.Point;
        var target = cast.Opponents(point, JumpRange)
            .Where(actor => actor.Id != hit.Target && cast.Allows(actor.Foot))
            .OrderBy(actor => ((Vector2)actor.Foot - point).sqrMagnitude)
            .ThenBy(actor => actor.Id).FirstOrDefault();
        if (target.Id != 0) Fork(context, target.Foot, target.Id);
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
            AfterTravel = Recovery,
            Allocated = true,
            GrowthSeconds = context.Part.Recipe.GrowthSeconds,
            Contact = Recipe.Contact,
            Effects = [WorldSpellEffects.Damage(BaseDamage * JumpScale, ElementComposition.Static.Lightning)],
        }, new CastAim(hit.Point, foot, axis, id));
    }

    private sealed class LinkShape : SpellShape, IInkBody, ISpellShadowArt, IWorldSpellLaunch, ISceneContacts
    {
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
                float time = cast.FormationTime - (part.Step.Start - part.Recipe.Windup);
                bool released = time >= part.Recipe.Windup;
                part.MoveOrigin(hand + (Vector3)axis * (SpatialActorPose.Height(actor) *
                    (released ? .19f : -Mathf.SmoothStep(0f, .16f, time / ChargeTime))), axis, aim);
            }
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .11f, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            if (cast.Motion<Discharge>(next.Seed) != null) return SpellEventKind.None;
            var arc = cast.StartMotion(next.Seed, new Discharge(part.Step.Origin, part.IsFollowUp));
            float reach = (arc.Jump ? JumpRange : LightningLinkCast.Range) * WorldSpellEffects.GroundScale(next.ContactSize);
            Vector2 origin = arc.Jump ? arc.Launch : cast.Foot;
            var step = part.Step;
            Vector2 tip = next.Position;
            var target = cast.Opponents(origin, reach, step.TargetId)
                .Where(actor => ((Vector2)actor.Foot - tip).sqrMagnitude <= .36f && cast.Allows(actor.Foot))
                .OrderByDescending(actor => actor.Id == step.TargetId)
                .ThenBy(actor => ((Vector2)actor.Foot - tip).sqrMagnitude).ThenBy(actor => actor.Id).FirstOrDefault();
            if (target.Id == 0) return SpellEventKind.None;
            Vector3 spot = target.Foot + Vector3.forward * (.54f * target.Height);
            Vector2 direction = ((Vector2)(spot - arc.Launch)).normalized;
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, spot, target.Id, direction: direction)));
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                world.Paint(InkPatterns.Gather, new(InkPose.Project(frame.Position), frame.Forward, frame.Side,
                    frame.Age, frame.Progress, frame.DetailScale, world.Seed + frame.Seed), Pigment.Arc);
        }

        /// <summary>没有持续实体。电路只由确认触点产生。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                world.Cast.Motion<Discharge>(frame.Seed) is not { } arc) return;
            Vector2 start = InkPose.Project(arc.Launch), end = InkPose.Project(result.Point);
            Vector2 path = end - start;
            int seed = world.Seed + frame.Seed;
            if (result.Kind == SpellEventKind.Actor)
                world.After(InkPatterns.Branch, new(start, path, Vector2.Perpendicular(path.normalized),
                    0, 0, frame.DetailScale, seed), Pigment.Arc, .31f, 1.8f);
            if (result.Kind is SpellEventKind.Damage or SpellEventKind.Blocked)
                world.After(InkPatterns.Sparks, new(end, path.normalized, default, 0, 0, frame.DetailScale, seed),
                    result.Kind == SpellEventKind.Damage ? Pigment.Arc : Pigment.Spirit, .19f);
        }
    }

    /// <summary>本段已尝试放电，记录正式出口，落空也不重试。</summary>
    private sealed class Discharge(Vector3 launch, bool jump)
    {
        internal readonly Vector3 Launch = launch;
        internal readonly bool Jump = jump;
    }
}
