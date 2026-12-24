using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DowndraftCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class DowndraftV4
{
    private const float PressTime = .14f;
    private const SpellEventKind Events = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Ground |
        SpellEventKind.Expired;

    internal static SpellRecipe Recipe { get; } = new(new CloudShape())
    {
        Gesture = SpellGesture.Press,
        Windup = Windup,
        NeedsHeight = true,
        Duration = .01f,
        AfterTravel = PressTime + LandingWatch + .02f,
        Contact = new ContactRule(Events, SpellEventKind.Expired),
        Effects = [new(SpellEventKind.Actor, Press, SpellRepeat.OncePerPart)],
    };

    private static void Press(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Lift(context, 0f, PressTime);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        CloudArt cloud = cast.Visuals.FindArt<CloudArt>(context.Part.Step.Index);
        Actor target = World.world.units.get(context.Result.Target);
        if (cloud == null || target?.data == null || !CanReceiveForce(target)) return;
        float change = PressDown(World.world, cast.Caster, target, cast.Order, context.Result.Point, 0f, out _);
        if (change > 0f) cloud.DownSpeed = change;
    }

    private static ActiveAbilityTarget Order(WorldSpellCast world, Actor target) =>
        new(target, target.current_position, attackKingdom: world.AttackKingdom,
            runtimeData: world.Order.RuntimeData);

    private sealed class CloudShape : SpellShape, ISpellShadowArt, IWorldSpellContacts, IWorldSpellLaunch
    {
        private static bool Eligible(WorldSpellCast cast, Actor actor) =>
            cast.Allows(actor.current_position) && CanTarget(cast.Caster, Order(cast, actor));

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            CloudArt cloud = Art(cast.Visuals, part.Step.Index);
            if (cloud.Target == null)
            {
                Actor target = WorldSpellEffects.ActorAtSlot(part.Step, actor => Eligible(cast, actor));
                if (target == null) return;
                cloud.Track(target);
            }
            if (!cloud.Present) return;
            Vector3 foot = SpatialActorPose.Foot(cloud.Target);
            Vector3 origin = part.Step.Origin;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSlot)
                origin = foot;
            part.MoveOrigin(origin, part.Step.Forward, foot, cloud.Target.id);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            CloudArt cloud = Art(cast.Visuals, part.Step.Index);
            float now = cast.Visuals.Clock;
            if (cloud.Resolved)
            {
                cloud.Observe(cast, now, part.Step.Forward, contacts);
                return SpellEventKind.None;
            }
            MapBox map = World.world;
            Vector3 start = cloud.Travel ?? part.Frame.Position;
            bool native = part.Recipe.Origin == (OriginRule)SpellOrigins.AtSlot &&
                part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still;
            if (native) start = cast.Foot + Vector3.forward * (cast.BodyHeight * .55f);
            Vector3 end = native && cloud.Present ? SpatialActorPose.Foot(cloud.Target) : next.Position;
            if (!native && cloud.Present && part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still)
                end += (SpatialActorPose.Foot(cloud.Target) - part.Step.Aim) * next.Progress;
            cloud.Travel = end;
            if (FirstWall(map, start, end, out Vector3 obstruction))
            {
                cloud.Resolve(obstruction, now);
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, obstruction)));
                return SpellEventKind.None;
            }
            if (next.LandedAge < 0f) return SpellEventKind.None;
            if (!cloud.Present || !Eligible(cast, cloud.Target))
            {
                cloud.Resolve(end, now);
                return SpellEventKind.None;
            }
            Vector3 foot = SpatialActorPose.Foot(cloud.Target);
            float push = Mathf.Clamp01(next.LandedAge / PressTime);
            float roof = end.z + .92f;
            float lower = end.z + Mathf.Lerp(.92f, -1.32f, push);
            cloud.Front = new Vector3(end.x, end.y, Mathf.Max(0f, lower));
            if (native || Vector2.Distance(end, foot) <= .39f * next.Size.x &&
                foot.z <= roof + .08f && foot.z >= lower - .08f)
            {
                cloud.Resolve(foot, now);
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, foot, cloud.Target.id,
                    direction: part.Step.Forward)));
            }
            else if (push >= 1f) cloud.Resolve(cloud.Front.Value, now);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.39f, .39f, .30f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Gather(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            CloudArt cloud = Art(world, frame.Seed);
            if (cloud.Resolved) cloud.Settle(frame, world.Clock - cloud.ResolvedAt);
            else cloud.Gather(frame, frame.LandedAge < 0f ? .82f : .98f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world ||
                world.FindArt<CloudArt>(frame.Seed) is not { Resolved: true } cloud) return;
            SpellFrame stopped = frame;
            float spent = world.Clock - cloud.ResolvedAt;
            if (spent < CloudArt.Tail(frame.Size.z))
                world.KeepArt(frame.Seed, CloudArt.Tail(frame.Size.z) - spent, age => cloud.Settle(stopped, spent + age));
        }

        private static CloudArt Art(WorldSpellBrush world, int index) => world.UseArt(index, static root => new CloudArt(root));
    }

    private sealed class CloudArt(Transform root) : IWorldSpellSurface
    {
        internal Actor Target { get; private set; }
        internal bool Present => Target?.data != null && Target.data == identity && Target.isAlive();
        public bool IsPresent => DownSpeed > 0f && Present;
        internal bool Resolved => ResolvedAt >= 0f;
        internal float ResolvedAt = -1f, DownSpeed;
        internal Vector3? Front, Travel;
        private ActorData identity;
        private DowndraftDrawing drawing;
        private Vector3 contact;
        private float width = .72f;

        internal void Track(Actor actor)
        {
            Target = actor;
            identity = actor.data;
            width = Mathf.Clamp(SpatialActorPose.Height(actor) * .62f, .63f, .90f);
        }

        internal void Resolve(Vector3 point, float time)
        {
            contact = point;
            ResolvedAt = time;
        }

        internal void Observe(WorldSpellCast cast, float now, Vector2 direction, List<SpellContact> contacts)
        {
            float age = now - ResolvedAt;
            if (DownSpeed > 0f && Present && !Target.under_forces && Target.position_height == 0f)
            {
                Vector3 point = SpatialActorPose.Foot(Target);
                if (cast.Allows(point))
                    contacts.Add(new SpellContact(1f,
                        new SpellEvent(SpellEventKind.Ground, point, Target.id, DownSpeed, direction)));
            }
            else if (DownSpeed > 0f && Present && age < LandingWatch) return;
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, contact)));
        }

        internal static float Tail(float size) => size >= 4f ? BankFade : Fade;

        internal void Gather(in SpellFrame frame, float progress) =>
            Use(frame.Size.z).Gather(Front ?? Travel ?? frame.Position, width, progress);

        internal void Settle(in SpellFrame frame, float age) =>
            Use(frame.Size.z).Settle(contact, width, DownSpeed > 0f, Mathf.Clamp01(age / Tail(frame.Size.z)), Vector2.zero);

        private DowndraftDrawing Use(float visual) => drawing ??= new DowndraftDrawing(root, new SpellAppearance(visual, 0f));

        public void Dispose() => drawing?.Dispose();
    }
}
