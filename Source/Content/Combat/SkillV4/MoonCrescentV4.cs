using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MoonCrescentCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class MoonCrescentV4
{
    internal static SpellRecipe Recipe { get; } = new(new CrescentShape())
    {
        Windup = PulseAt,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchCrescent, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Actor | SpellEventKind.Ground),
        ],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Neg)],
    };

    private static bool OnLand(WorldSpellCast cast, Vector2 point) => cast.Local != null
        ? cast.DryFoot(point, false) : IsLand(TileAt(World.world, point), cast.Order);

    private static bool Exposed(WorldSpellCast cast, Vector2 centre, Vector2 point) =>
        cast.Allows(point) && OnLand(cast, point) && (cast.Local != null
            ? cast.Local.ClearPath(centre, point) && !cast.FindScreen(centre, point, 0f, out _)
            : ClearPath(World.world, centre, point, cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id, cast.Order));

    private static MoonCrescentShape Band(in SpellFrame frame, float scale) =>
        new(frame.Position, frame.Forward, scale);

    private static void TouchCrescent(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        Vector2 centre = frame.Position;
        if (frame.Position.z > .03f || !cast.Allows(centre) || !OnLand(cast, centre))
            return;
        if (context.Part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still &&
            !Exposed(cast, cast.Foot, centre))
            return;

        float scale = WorldSpellEffects.GroundScale(frame.Size);
        MoonCrescentShape band = Band(frame, scale);
        Vector2 spine = band.Edge(0f, 0f);
        var circle = SpellGroundFootprint.Circle(centre, MoonCrescentShape.Reach * scale, band.Forward);
        var ground = GroundCoverageV4.Resolve(cast, circle, context.Part.Step.FollowPermission, GroundCoverageV4.Surface.Ground,
            point => band.TrySample(point, out _, out _) && Exposed(cast, centre, point));
        if (Exposed(cast, centre, spine))
            context.Emit(new SpellEvent(SpellEventKind.Ground, spine, cast.Local?.Site(spine) ?? TileAt(World.world, spine).tile_id,
                direction: band.Forward, ground: ground));
        else WorldInfluence.Contact(context, ground);
        foreach (var target in cast.Opponents(centre, MoonCrescentShape.Reach * scale))
        {
            Vector3 foot = target.Foot;
            if (foot.z <= GroundReach && (cast.Local != null || !target.Person.isInAir()) && band.TrySample(foot, out _, out _) &&
                Exposed(cast, centre, foot) && WorldSpellEffects.IncludesGround(ground, foot))
                context.Emit(new SpellEvent(SpellEventKind.Actor, foot, target.Id, direction: band.Forward, ground: ground));
        }
    }

    private sealed class CrescentShape : SpellShape, ISpellShadowArt, IWorldSpellPlacement
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            step.Aim.z <= .03f && IsLand(TileAt(World.world, step.Aim),
                new ActiveAbilityTarget(null, step.Aim, worldScope: cast.Order.WorldScope));

        public override float ContactOffset(Vector3 size) => MoonCrescentShape.SpineRadius * WorldSpellEffects.GroundScale(size);

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, MoonCrescentShape.Reach);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Draw(frame, brush, frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Draw(frame, brush, 1f);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            CrescentArt art = Art(world, frame.Seed);
            if (result.Kind == SpellEventKind.Damage) art.MarkHit(result.Point);
            if (result.Kind != SpellEventKind.Expired) return;
            SpellFrame finished = frame;
            float fade = frame.Size.z > 1f ? MoonCrescentGrandDrawing.FadeFor : MoonCrescentDrawing.FadeFor;
            world.KeepArt(frame.Seed, fade, age => art.Draw(finished, 1f, age));
        }

        private static void Draw(in SpellFrame frame, ISpellBrush brush, float gather)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, gather, -1f);
        }

        private static CrescentArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new CrescentArt(world.Cast, root));
    }

    private sealed class CrescentArt(WorldSpellCast cast, Transform root) : IDisposable
    {
        private MoonCrescentDrawing small;
        private MoonCrescentGrandDrawing large;
        private Vector3 position;
        private Vector2 facing;
        private float width, height;

        internal void MarkHit(Vector2 point) => large?.MarkHit(point);

        internal void Draw(in SpellFrame frame, float gather, float age)
        {
            float scale = WorldSpellEffects.GroundScale(frame.ContactSize);
            bool rebuild = Mathf.Abs(width - scale) > .02f || Mathf.Abs(height - frame.Size.z) > .02f;
            if (rebuild)
            {
                Dispose();
                width = scale;
                height = frame.Size.z;
                if (height > 1f || !Mathf.Approximately(scale, 1f))
                    large = new MoonCrescentGrandDrawing(root, Band(frame, scale), new SpellAppearance(height, 0f),
                        Visible);
                else
                    small = new MoonCrescentDrawing(root, Band(frame, scale));
            }
            bool moved = frame.Position != position || frame.Forward != facing;
            position = frame.Position;
            facing = frame.Forward;
            if (moved || rebuild)
            {
                MoonCrescentShape band = Band(frame, scale);
                small?.Place(band, position.z);
                large?.Place(band, position.z);
            }
            if (moved || rebuild || age < 0f && position.z <= .03f)
            {
                small?.Refresh(Visible);
                large?.Refresh();
            }
            small?.Draw(gather, age);
            large?.Draw(gather, age);
        }

        private bool Visible(Vector2 point) => position.z > .03f || Exposed(cast, position, point);

        public void Dispose()
        {
            small?.Dispose();
            large?.Dispose();
            small = null;
            large = null;
        }
    }
}
