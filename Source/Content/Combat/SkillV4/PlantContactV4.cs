using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>直指一株植物的法术只认识受理时原格上的那一株。</summary>
internal static class PlantContactV4
{
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Target>> placements = new();

    internal static bool Pick(WorldSpellCast world, in CastStep step, Predicate<Building> accepts)
    {
        var parts = placements.GetValue(world, static _ => new());
        if (parts.TryGetValue(step.Index, out Target existing)) return existing.StillHere;
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(step.Aim.x), Mathf.FloorToInt(step.Aim.y));
        if (tile?.building is not { data: not null } plant || plant.current_tile != tile || !plant.isAlive() ||
            !accepts(plant)) return false;
        parts.Add(step.Index, new Target(tile, plant));
        return true;
    }

    internal static Target For(WorldSpellCast world, int part) =>
        placements.TryGetValue(world, out var parts) && parts.TryGetValue(part, out var target) ? target : null;

    internal static void Contact(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.TouchObject(context);
            return;
        }
        var world = (WorldSpellCast)context.World;
        Target locked = For(world, context.Part.Step.Index);
        Vector3 touch = context.Result.Point;
        if (locked?.StillHere != true || !world.Allows(locked.Center) ||
            Vector2.Distance(touch, locked.Center) > .60f || touch.z > .64f) return;
        context.Emit(new SpellEvent(SpellEventKind.ObjectContact, touch, locked.Id,
            direction: context.Part.Frame.Forward));
    }

    internal sealed class Target(WorldTile tile, Building plant)
    {
        internal WorldTile Tile { get; } = tile;
        internal Building Plant { get; } = plant;
        internal long Id { get; } = plant.id;
        internal Vector2 Center => Tile.posV3;
        internal bool StillHere => Tile.building == Plant && Plant.data?.id == Id &&
            Plant.current_tile == Tile && Plant.isAlive();
    }
}
