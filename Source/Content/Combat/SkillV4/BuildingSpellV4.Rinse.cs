using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RinseTimberCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class BuildingSpellV4
{
    internal static SpellRecipe RinseTimber { get; } = new(new RinseShape())
    {
        Origin = WaterHand,
        Windup = GatherTime,
        Duration = TravelTime,
        Trajectory = FlowRinse,
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchEave, SpellRepeat.OncePerPart, emits: SpellEventKind.ObjectContact),
        ],
        Effects =
        [
            new(SpellEventKind.ObjectContact, PutOutHouse, SpellRepeat.OncePerPart, emits: SpellEventKind.Extinguished),
        ],
    };

    private static Vector3 WaterHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .48f;

    private static Vector3 FlowRinse(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / TravelTime);
        Vector3 point = Vector3.Lerp(step.Origin, step.Aim, progress * (.72f + .28f * progress));
        point.z += .34f * Mathf.Sin(Mathf.PI * progress);
        return point;
    }

    internal static bool CanRinseUnburnedHouse(Actor caster, ActiveAbilityTarget target)
    {
        if (caster?.data == null || !caster.isAlive() || target.Object != null) return false;
        WorldTile tile = Tile(target.Position);
        return CanReach(caster, tile, tile?.building, target.WorldScope);
    }

    private static bool CanReachHouse(WorldSpellCast world, WorldTile tile) =>
        CanReach(world.Caster, tile, tile?.building, world.Order.WorldScope);

    private static void TouchEave(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.TouchObject(context);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        if (!sites.GetValue(cast, static _ => new()).TryGetValue(part.Step.Index, out TimberSite site) ||
            !site.StillHere || !CanReachHouse(cast, site.Tile)) return;
        RinseArt art = RinseShape.Art(cast.Visuals, part.Frame, site);
        Vector3 point = context.Result.Point;
        bool reaches = site.OnRoute ? point.z <= .05f && Tile(point)?.building == site.Building :
            (point - art.Eave).sqrMagnitude <= .14f * .14f;
        if (reaches && cast.Allows(art.Eave))
            context.Emit(new SpellEvent(SpellEventKind.ObjectContact, art.Eave, site.Building.getID(),
                direction: part.Frame.Forward));
    }

    private static void PutOutHouse(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellOperations.ChangeObject(context, SpellEventKind.Extinguished, 1, () =>
        {
            return sites.GetValue(cast, static _ => new()).TryGetValue(context.Part.Step.Index, out var site) &&
                site.StillHere && site.Building.getID() == context.Result.Target && CanReachHouse(cast, site.Tile) &&
                ActiveBurn(site.Building) is { } burn && Extinguish(site.Building, burn) ? 1 : 0;
        });
    }

    private sealed class RinseShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            Bind(cast, step, CanReachHouse);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            TimberSite site = sites.GetValue(cast, static _ => new())[part.Step.Index];
            if (!site.StillHere) return;
            site.OnRoute = part.Recipe.Trajectory != (TrajectoryRule)FlowRinse;
            Vector2 delta = (Vector2)site.Building.current_tile.posV3 - cast.Caster.current_position;
            Vector2 forward = delta.sqrMagnitude > .00001f ? delta.normalized : part.Step.Forward;
            Vector3 origin = part.Step.Origin;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)WaterHand)
                origin = SpatialActorPose.Hand(cast.Caster, forward,
                    Mathf.Clamp(cast.BodyHeight * .27f, .20f, .48f));
            Vector3? aim = site.OnRoute ? null : Art(cast.Visuals, part.Frame, site).Eave;
            part.MoveOrigin(origin, forward, aim);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.30f, .26f, .22f), frame.Size), frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, 0f, frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, 1f);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Expired or SpellEventKind.Extinguished) ||
                !sites.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out TimberSite site) ||
                !site.StillHere) return;
            RinseArt art = Art(world, frame, site);
            bool stoppedFire = result.Kind == SpellEventKind.Extinguished;
            float duration = stoppedFire ? Size(frame) > 1f ? 1.15f : SettleTime : EmptyTime;
            world.KeepArt(frame.Seed, duration, age => art.End(age / duration, stoppedFire));
        }

        private static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float travel, float gather)
        {
            if (brush is WorldSpellBrush { Cast.Local.Structure: { } building } local)
            {
                var axis = frame.Forward;
                var art = local.UseArt(frame.Seed, root => new RinseArt(root, axis, local.Seed));
                art.Eave = building.Foot + Vector3.forward * .9f;
                art.Draw(frame.Position, axis, travel, gather, Size(frame));
                return;
            }
            if (brush is not WorldSpellBrush world ||
                !sites.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out TimberSite site) ||
                !site.StillHere) return;
            Art(world, frame, site).Draw(frame.Position, frame.Forward, travel, gather, Size(frame));
        }

        internal static RinseArt Art(WorldSpellBrush world, in SpellFrame frame, TimberSite site)
        {
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            Vector2 forward = frame.Forward;
            RinseArt art = world.UseArt(frame.Seed, root => new RinseArt(root, forward, seed));
            art.Track(site.Building);
            return art;
        }
    }

    private sealed class RinseArt(Transform root, Vector2 forward, int seed) : IDisposable
    {
        private readonly RinseTimberDrawing drawing = new(root, -forward.x, seed);
        private RinseTimberCanopy canopy;
        private float lastSize;
        internal Vector3 Eave { get; set; }

        internal void Track(Building building) => Eave = drawing.ReadContact(building);

        internal void Draw(Vector3 point, Vector2 direction, float travel, float gather, float size)
        {
            if (size > 1f)
            {
                if (canopy == null || Mathf.Abs(size - lastSize) > .01f)
                {
                    canopy?.Dispose();
                    canopy = new RinseTimberCanopy(root, direction, seed, new SpellAppearance(size, 0f));
                    lastSize = size;
                }
                canopy.Flight(point, Eave, 0f, gather, TravelTime);
                return;
            }
            canopy?.Dispose();
            canopy = null;
            drawing.Flight(point, Eave, direction, travel, gather, point);
        }

        internal void End(float progress, bool extinguished)
        {
            if (canopy != null)
            {
                if (extinguished) canopy.Runoff(Eave, progress);
                else canopy.Withdraw(progress);
            }
            else if (extinguished) drawing.Runoff(Eave, progress);
            else drawing.Withdraw(progress);
        }

        public void Dispose()
        {
            drawing.Dispose();
            canopy?.Dispose();
        }
    }
}
