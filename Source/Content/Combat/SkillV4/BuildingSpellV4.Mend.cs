using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MendTimberCast;
using static Cultiway.Content.Combat.BasicSpells.MendTimberDrawing;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class BuildingSpellV4
{
    private const float PlaceFor = .01f;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, TimberSite>> sites = new();

    internal static SpellRecipe MendTimber { get; } = new(new TimberShape())
    {
        Windup = ContactTime - PlaceFor,
        Duration = PlaceFor,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(TouchTimber, SpellOperations.TouchObject), SpellRepeat.OncePerPart, emits: SpellEventKind.ObjectContact),
        ],
        Effects =
        [
            new(SpellEventKind.ObjectContact, SpellOperations.Bind(Mend, SpellOperations.Structure(SpellEventKind.Repaired, MendTimberCast.RepairLimit)), SpellRepeat.OncePerPart, emits: SpellEventKind.Repaired),
        ],
    };

    internal static bool CanTouchHealthyTimber(Actor caster, ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && target.Object == null &&
        CanReachTimber(caster, Tile(target.Position), target.WorldScope);

    private static WorldTile Tile(Vector2 point) =>
        World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    private static void TouchTimber(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        if (!sites.GetValue(cast, static _ => new()).TryGetValue(part.Step.Index, out TimberSite site) ||
            !site.StillHere || context.Result.Point.z > .05f ||
            Tile(context.Result.Point)?.building != site.Building ||
            !CanReachTimber(cast.Caster, site.Tile, cast.Order.WorldScope)) return;

        TimberArt art = TimberShape.Art(cast.Visuals, part.Frame, site);
        Vector2 face = art.Drawing.Contact;
        Vector3 point = new(face.x, art.Drawing.Foot.y, Mathf.Max(0f, face.y - art.Drawing.Foot.y));
        context.Emit(new SpellEvent(SpellEventKind.ObjectContact, point, site.Building.getID(),
            direction: part.Frame.Forward));
    }

    private static void Mend(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        if (!sites.GetValue(cast, static _ => new()).TryGetValue(context.Part.Step.Index, out TimberSite site) ||
            !site.StillHere || !CanRepair(cast.Caster, site.Tile, cast.Order.WorldScope)) return;
        int repaired = Repair(site.Building, RepairLimit);
        if (repaired > 0)
            context.Emit(new SpellEvent(SpellEventKind.Repaired, context.Result.Point, site.Building.getID(), repaired,
                context.Result.Direction));
    }

    private static bool Bind(WorldSpellCast cast, in CastStep step, Func<WorldSpellCast, WorldTile, bool> canReach)
    {
        var all = sites.GetValue(cast, static _ => new());
        if (all.TryGetValue(step.Index, out TimberSite existing))
            return existing.StillHere && canReach(cast, existing.Tile);
        WorldTile tile = Tile(step.Aim);
        if (!canReach(cast, tile)) return false;
        all.Add(step.Index, new TimberSite(tile, tile.building));
        return true;
    }

    private sealed class TimberSite(WorldTile tile, Building building)
    {
        private readonly BuildingData identity = building.data;
        internal WorldTile Tile { get; } = tile;
        internal Building Building { get; } = building;
        internal bool OnRoute { get; set; }
        internal bool StillHere => Tile.building == Building && Building.data == identity && Building.isUsable();
    }

    private sealed class TimberShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            Bind(cast, step, static (world, tile) => CanReachTimber(world.Caster, tile, world.Order.WorldScope));

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
            sites.GetValue(cast, static _ => new())[part.Step.Index].OnRoute =
                part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still;

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.32f * frame.Size.x, .32f * frame.Size.y, .28f * frame.Size.z),
                frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress * ContactTime);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, Mathf.Lerp(.075f, ContactTime, frame.Progress));

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Expired or SpellEventKind.Repaired) ||
                !sites.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out TimberSite site) ||
                !site.StillHere) return;
            TimberArt art = Art(world, frame, site);
            bool repaired = result.Kind == SpellEventKind.Repaired;
            float size = Scale(frame);
            float duration = repaired ? size > 1f ? GrandSettleTime : SettleTime : EmptyTime;
            world.KeepArt(frame.Seed, duration, age => art.Draw(ContactTime + age, repaired ? -1f : age, null,
                size, repaired, age));
        }

        private static float Scale(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is WorldSpellBrush { Cast.Local.Structure: { } building } local)
            {
                var axis = frame.Forward;
                var art = local.UseArt(frame.Seed, root => new TimberArt(root, -1f, axis));
                art.Drawing.Track(building.Foot);
                art.Draw(time, -1f, null, Scale(frame), false, -1f);
                return;
            }
            if (brush is not WorldSpellBrush world ||
                !sites.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out TimberSite site) ||
                !site.StillHere) return;
            Art(world, frame, site).Draw(time, -1f, site.OnRoute ? frame.Position : null, Scale(frame), false, -1f);
        }

        internal static TimberArt Art(WorldSpellBrush world, in SpellFrame frame, TimberSite site)
        {
            float side = world.Cast.Foot.x - site.Building.current_position.x;
            if (Mathf.Abs(side) < .15f) side = frame.Forward.x >= 0f ? -1f : 1f;
            Vector2 approach = frame.Forward;
            TimberArt art = world.UseArt(frame.Seed, root => new TimberArt(root, Mathf.Sign(side), approach));
            art.Track(site.Building);
            return art;
        }
    }

    private sealed class TimberArt(Transform root, float side, Vector2 approach) : IDisposable
    {
        internal MendTimberDrawing Drawing { get; } = new(root, side);
        private MendTimberGrandDrawing grand;
        private Vector2 foundation;

        internal void Track(Building building)
        {
            Drawing.Track(building);
            foundation = building.current_tile.posV3;
        }

        internal void Draw(float time, float empty, Vector3? route, float size, bool repaired, float age)
        {
            Drawing.Draw(time, empty, route);
            if (size <= 1f) return;
            grand ??= new MendTimberGrandDrawing(root, foundation, approach);
            grand.Draw(route is { } position ? (Vector2)position + Vector2.up * position.z : Drawing.Contact,
                time, age < 0f ? -1f : ContactTime, repaired, size, GrandSettleTime);
        }

        public void Dispose()
        {
            Drawing.Dispose();
            grand?.Dispose();
        }
    }
}
