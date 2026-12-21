using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ShadowShearsCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ShadowShearsV4
{
    private const SpellEventKind Stops = SpellEventKind.Obstacle | SpellEventKind.Actor;
    internal static SpellRecipe Recipe { get; } = new(new ShearsShape())
    {
        Origin = SpellOrigins.AtSource,
        Trajectory = SpellTrajectories.ToAim(Travel),
        Windup = Gather,
        Duration = Travel,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, SnipHaste, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared)],
    };

    internal static bool CanAim(Actor source, ActiveAbilityTarget order) =>
        order.Object is Actor target && CanReach(source, target, order);

    private static void SnipHaste(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        var art = cast.Visuals.FindArt<ShearsArt>(context.Part.Step.Index);
        SpellOperations.Affect(context, "haste", 0, actor =>
        {
            if (cast.Local != null) return CombatStatusEffects.RemoveStatusResult(actor, StatusEffects.HasteBlessing);
            if (art == null || art.Identity != actor.data || !HasOriginalHaste(actor, art.Haste)) return default;
            return CombatStatusEffects.RemoveInstanceResult(actor, art.Haste);
        });
    }

    private sealed class ShearsShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index, part.Recipe.ArtScale, part.Recipe.GrowthSeconds).Axis = part.Step.Forward;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            ShearsArt art = Art(cast.Visuals, part.Step.Index, part.Recipe.ArtScale, part.Recipe.GrowthSeconds);
            if (!art.Picked)
            {
                art.Picked = true;
                art.Target = WorldSpellEffects.ActorAtSlot(part.Step, actor => CanReach(cast.Caster, actor, cast.Order));
                if (art.Target != null)
                {
                    art.Identity = art.Target.data;
                    CombatStatusEffects.TryGetActiveStatus(art.Target, StatusEffects.HasteBlessing, out art.Haste);
                }
            }
            bool onFeet = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource;
            Vector3 origin = onFeet ? cast.Foot : part.Step.Origin;
            Vector3 aim = art.Target?.data != null && art.Target.data == art.Identity
                ? SpatialActorPose.Foot(art.Target) : part.Step.Aim;
            Vector2 axis = (Vector2)(aim - origin);
            part.MoveOrigin(origin, axis.sqrMagnitude > .0001f ? axis.normalized : part.Step.Forward, aim);
            art.Axis = part.Step.Forward;
            art.Foot = aim;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.29f, .21f, .13f), frame.Size), frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            int seed = next.Seed;
            var art = Art(cast.Visuals, seed, part.Recipe.ArtScale, part.Recipe.GrowthSeconds);
            art.Sweep(cast, part.Frame, next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.ContinueArt<ShearsArt>(frame.Seed) is not { } art) return;
            art.Place(frame.Position, 0f, WorldSpellEffects.GroundScale(frame.ContactSize));
            art.Draw(frame.Progress, 0f, frame.Progress * Gather);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<ShearsArt>(frame.Seed) is { } art)
                art.Draw(1f, 0f, frame.Age + Gather);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.FindArt<ShearsArt>(frame.Seed) is not { } art) return;
            if (result.Kind == SpellEventKind.StatusCleared) art.Cut = true;
            else if ((result.Kind & (Stops | SpellEventKind.Expired)) != 0)
            {
                art.End = result.Point;
                float clock = frame.Age + Gather;
                float fade = art.Appearance.Target > 1f ? .44f : Settle;
                world.KeepArt(frame.Seed, fade, age => art.Draw(1f, age / fade, clock));
            }
        }

        private static ShearsArt Art(WorldSpellBrush world, int seed, float visualScale, float grow) =>
            world.UseArt(seed, root => new ShearsArt(new ShadowShearsDrawing(root, visualScale > 1f),
                new SpellAppearance(visualScale, grow)));
    }

    private sealed class ShearsArt(ShadowShearsDrawing picture, SpellAppearance appearance) : IDisposable
    {
        internal readonly SpellAppearance Appearance = appearance;
        internal Actor Target;
        internal ActorData Identity;
        internal Entity Haste;
        internal Vector2 Axis;
        internal Vector3 Foot, End;
        internal bool Picked, Cut;
        private Vector3 lead, follow;
        private float size = 1f, progress;

        internal void Place(Vector3 centre, float travel, float scale)
        {
            lead = Tip(centre, Axis, travel, false, scale);
            follow = Tip(centre, Axis, travel, true, scale);
            progress = travel;
            size = scale;
        }

        internal void Sweep(WorldSpellCast cast, in SpellFrame first, in SpellFrame next, List<SpellContact> results)
        {
            float scale = WorldSpellEffects.GroundScale(next.ContactSize);
            Place(first.Position, first.Progress, scale);
            Vector3 endLead = Tip(next.Position, Axis, next.Progress, false, scale);
            Vector3 endFollow = Tip(next.Position, Axis, next.Progress, true, scale);
            float block = float.PositiveInfinity;
            Vector3 blocked = default;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            bool Allowed(WorldTile tile) => cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false;
            FindBlock(World.world, lead, endLead, kingdom, cast.Caster.id, Allowed, ref block, ref blocked);
            FindBlock(World.world, follow, endFollow, kingdom, cast.Caster.id, Allowed, ref block, ref blocked);
            if (next.Progress >= CloseFrom && Target?.data != null && Target.data == Identity &&
                CanReach(cast.Caster, Target, cast.Order))
            {
                Vector3 foot = SpatialActorPose.Foot(Target);
                float start = Mathf.InverseLerp(first.Progress, next.Progress, CloseFrom);
                if (AbilityPairSweep.Find(ShadowShearsCast.Point(Vector3.Lerp(follow, endFollow, start)),
                    ShadowShearsCast.Point(endFollow), ShadowShearsCast.Point(Vector3.Lerp(Foot, foot, start), FootReach * scale),
                    ShadowShearsCast.Point(foot, FootReach * scale),
                    out float at, out _, out _) && Mathf.Lerp(start, 1f, at) < block)
                {
                    float hit = Mathf.Lerp(start, 1f, at);
                    Advance(endLead, endFollow, next.Progress, hit);
                    results.Add(new SpellContact(hit, new SpellEvent(SpellEventKind.Actor,
                        Vector3.Lerp(Foot, foot, hit), Target.id, direction: Axis)));
                    return;
                }
                Foot = foot;
            }
            else if (Target?.data != null) Foot = SpatialActorPose.Foot(Target);
            Advance(endLead, endFollow, next.Progress, Mathf.Min(block, 1f));
            if (block <= 1f)
                results.Add(new SpellContact(block, new SpellEvent(SpellEventKind.Obstacle, blocked, direction: Axis)));
        }

        private void Advance(Vector3 endLead, Vector3 endFollow, float to, float fraction)
        {
            lead = Vector3.Lerp(lead, endLead, fraction);
            follow = Vector3.Lerp(follow, endFollow, fraction);
            progress = Mathf.Lerp(progress, to, fraction);
        }

        internal void Draw(float load, float after, float clock) => picture.Draw(lead, follow, Axis, progress,
            load, after, Cut, End, size, Appearance.At(clock, Appearance.Seconds));
        public void Dispose() => picture.Dispose();
    }
}
