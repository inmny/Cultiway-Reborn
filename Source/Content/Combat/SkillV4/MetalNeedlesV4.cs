using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MetalNeedlesCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class MetalNeedlesV4 : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
{
    internal static SpellRecipe Recipe { get; } = new(new MetalNeedlesV4())
    {
        Origin = AtHand,
        Layout = SpellLayout.Fan,
        Count = 3,
        Spacing = Spread,
        Windup = ReleaseAt,
        PoseOncePerFormation = true,
        Duration = ReachAt - ReleaseAt,
        Trajectory = SpellTrajectories.Advance(Speed),
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.Actor),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron, repeat: SpellRepeat.OncePerFormationTarget)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * LaunchLead + Vector3.forward * .54f;

    public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
    {
        if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
        {
            Actor actor = cast.Caster;
            Vector3 hand = SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .53f);
            part.MoveOrigin(hand + (Vector3)part.Step.Forward * LaunchLead, part.Step.Forward);
        }
        Art(cast.Visuals, part);
    }

    public bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
        MetalNeedlesDrawing.PaintPose(actor, renderer, forward, elapsed);

    public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
    {
        Art(cast.Visuals, part).Sweep(next, results);
        return SpellEventKind.None;
    }

    private static NeedlePicture Art(WorldSpellBrush world, SpellInstance part) =>
        world.UseArt(part.Step.Index, root => new NeedlePicture(root, world.Cast, part));

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position - (Vector3)frame.Forward * (Length * .5f),
            Vector3.Scale(new Vector3(Length * .5f, HalfWidth, HalfWidth), frame.Size), frame.Forward, true);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
            world.ContinueArt<NeedlePicture>(frame.Seed)?.Draw(frame.Progress * ReleaseAt, false);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
            world.ContinueArt<NeedlePicture>(frame.Seed)?.Draw(ReleaseAt + frame.Age, true);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (result.Kind is not (SpellEventKind.Actor or SpellEventKind.Expired) || brush is not WorldSpellBrush world ||
            world.FindArt<NeedlePicture>(frame.Seed) is not { } needle) return;
        float at = ReleaseAt + frame.Age;
        needle.Finish(result, at);
        world.KeepArt(frame.Seed, needle.Linger, age => needle.Draw(at + age, true));
    }

    private sealed class NeedlePicture(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        private readonly bool nativeGrip = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;
        private readonly float lane = part.Recipe.Layout == SpellLayout.Fan ?
            part.Step.FormationIndex - (part.Recipe.Count - 1) * .5f : 0f;
        private readonly Needle needle = new(0)
        {
            Route = at => part.Recipe.Trajectory(part.Step, Mathf.Clamp(at - ReleaseAt, 0f, part.Duration)),
        };
        private Needle[] blades;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly MetalNeedlesDrawing drawing = new(root,
            new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds), cast.Allows);
        internal float Linger => part.Recipe.VisualScale > 1f ? MetalNeedlesDrawing.GrandHold + MetalNeedlesDrawing.GrandFade : FadeTime;

        internal void Sweep(in SpellFrame next, List<SpellContact> results)
        {
            Vector2 axis = (Vector2)(next.Position - part.Frame.Position);
            axis = axis.sqrMagnitude > .000001f ? axis.normalized : part.Step.Forward;
            var first = Boundary(axis, part.Frame.Position);
            var last = Boundary(axis, next.Position);
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                cast.Order.Object?.getID() ?? 0L);
            CombatTargeting.CaptureBodies(part.Step.Origin, MetalNeedlesCast.Range, enemies, NoExcludedBodies, bodies);
            float nearest = float.PositiveInfinity;
            long target = 0L;
            Vector3 contact = default;
            foreach (var member in bodies)
            {
                var before = previous.TryGetValue(member.Id, out var old) ? old : member.Boundary;
                if (!AbilityPairSweep.Find(first, last, before, member.Boundary, out float at, out Vector3 hit, out _) ||
                    at > nearest || at == nearest && member.Id >= target || !cast.Allows(hit) ||
                    !cast.Allows(Vector3.Lerp(before.A, member.Boundary.A, at))) continue;
                nearest = at;
                target = member.Id;
                contact = hit;
            }
            previous.Clear();
            foreach (var member in bodies) previous[member.Id] = member.Boundary;
            if (target != 0L)
                results.Add(new SpellContact(nearest, new SpellEvent(SpellEventKind.Actor, contact, target, direction: axis)));
        }

        internal void Finish(in SpellEvent hit, float at)
        {
            needle.EndAt = at;
            needle.EndPoint = hit.Point;
            needle.Target = hit.Target;
            if (hit.Direction != Vector2.zero) needle.Direction = hit.Direction;
        }

        internal void Draw(float at, bool released)
        {
            Vector2 forward = Quaternion.AngleAxis(-lane * part.Recipe.Spacing, Vector3.forward) * (Vector3)part.Step.Forward;
            Vector3 origin = part.Step.Origin - (nativeGrip ? (Vector3)part.Step.Forward * LaunchLead : Vector3.zero);
            if (needle.EndAt < 0f)
                needle.Direction = released ? part.Frame.Forward : part.Step.Forward;
            needle.Lane = (int)Mathf.Clamp(lane, -1f, 1f);
            drawing.Draw(origin, forward, at, released, blades ??= [needle], lane == 0f || lane == -.5f);
        }

        public void Dispose() => drawing.Dispose();
    }
}
