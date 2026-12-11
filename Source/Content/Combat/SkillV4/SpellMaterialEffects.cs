using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>把实际触水、接地及余力交给材质规则。轨迹和画面分别读取同一个已确认足迹。</summary>
internal static class SpellMaterialEffects
{
    internal const string ConductionId = "conduct_through_water";
    private const float Interval = .075f;
    private static readonly CompiledConduction settings = new(new ConstructionConduction
    {
        Range = 7f, TravelCost = .2f, DamagePerTarget = 4f, MaximumCells = 80, MaximumTargets = 8,
    }, "法术水路");

    internal static readonly EffectRule Extinguish = new(SpellEventKind.WaterReached, effect =>
        effect.Emit(new SpellEvent(SpellEventKind.Extinguished, effect.Result.Point, direction: effect.Result.Direction,
            subject: SpellSubject.Tile)), SpellRepeat.OncePerPart, emits: SpellEventKind.Extinguished);

    internal static readonly EffectRule Conduct = new(SpellEventKind.Ground, ConductGround, SpellRepeat.OncePerPart,
        emits: SpellEventKind.WaterReached | SpellEventKind.Damage | SpellEventKind.Blocked);

    /// <summary>真实水面和已落实到世界格的法术水都可以熄灭火体。</summary>
    internal static bool IsWater(Vector2 point)
    {
        var cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        var tile = World.world.GetTile(cell.x, cell.y);
        return tile?.Type is { liquid: true, lava: false } || WorldMaterialService.HasGroundSpellWater(cell);
    }

    private static void ConductGround(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector3 point = effect.Result.Point;
        point.z = 0f;
        if (!world.Allows(point)) return;
        var seed = new AbilityCapsule(0, point, point, .025f, null);
        var starts = new List<AbilityCapsule> { seed };
        if (effect.Result.Ground is { } footprint)
        {
            var field = new GroundCoverageV4.Field(footprint, tile => world.Allows(tile), GroundCoverageV4.Surface.OpenAir);
            field.Refresh();
            foreach (var site in field.Active)
            {
                Vector2 cell = site.Point;
                if (!IsWater(cell)) continue;
                starts.Add(new AbilityCapsule(0, cell, cell, .025f, null));
            }
        }
        float cellSize = WorldMaterialService.ConductingCell;
        var source = WorldMaterialService.ConductingWater(starts, settings.Range);
        source.RemoveAll(water => !Open(world, water.Footprint(cellSize).center));
        float power = (effect.Result.Amount > 0f ? Mathf.Clamp01(effect.Result.Amount) : 1f) * 14f;
        var trace = new AbilityConduction(source, starts, [], settings, cellSize, power);
        if (trace.Route.Count == 0) return;
        var reached = new bool[trace.Route.Count];
        var depth = new int[trace.Route.Count];
        var waves = new List<List<int>>();
        for (int index = 0; index < trace.Route.Count; index++)
        {
            int parent = trace.Parents[index];
            int beat = parent < 0 ? 0 : depth[parent] + 1;
            depth[index] = beat;
            while (waves.Count <= beat) waves.Add(new List<int>());
            waves[beat].Add(index);
        }
        var hit = new HashSet<long>();
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom);
        for (int beat = 0; beat < waves.Count; beat++)
        {
            List<int> cells = waves[beat];
            if (beat == 0) Advance(effect, cells);
            else effect.Delay(beat * Interval, next => Advance(next, cells));
        }

        void Advance(SpellEffectContext next, List<int> cells)
        {
            var visible = new List<ConductingWater>(cells.Count);
            foreach (int index in cells)
            {
                int parent = trace.Parents[index];
                if (parent >= 0 && (!reached[parent] || !WorldMaterialService.StillConducting(trace.Route[parent],
                        settings.MinimumDepth, out var previous) || !Open(world, previous.Footprint(cellSize).center))) continue;
                if (!WorldMaterialService.StillConducting(trace.Route[index], settings.MinimumDepth, out var actual)) continue;
                Rect area = actual.Footprint(cellSize);
                float travelCost = settings.TravelCost * Mathf.Max(area.width, area.height);
                if (!Open(world, area.center) || power < travelCost) continue;
                power -= travelCost;
                reached[index] = true;
                visible.Add(actual);
                Vector3 contact = new(area.center.x, area.center.y, actual.Bottom + actual.Depth);
                Vector3? from = parent < 0 ? null : (Vector3)trace.Route[parent].Footprint(cellSize).center;
                next.Emit(new SpellEvent(SpellEventKind.WaterReached, contact, amount: area.width,
                    subject: SpellSubject.Tile, from: from));
                foreach (Actor target in CombatTargeting.EnemiesAround(area.center, area.size.magnitude + .2f, enemies))
                {
                    Vector3 foot = SpatialActorPose.Foot(target);
                    if (hit.Count >= settings.MaximumTargets || power < settings.DamagePerTarget ||
                        foot.z > actual.Bottom + actual.Depth + .28f || !area.Contains(foot) || !hit.Add(target.id)) continue;
                    power -= settings.DamagePerTarget;
                    var touch = new SpellEvent(SpellEventKind.Actor, foot, target.id, direction: next.Result.Direction);
                    WorldSpellEffects.ApplyDamage(next.WithResult(touch), settings.DamagePerTarget, ElementComposition.Static.Lightning);
                }
            }
            WorldMaterialService.PulseConduction(visible, World.world.getCurWorldTime());
        }
    }

    private static bool Open(WorldSpellCast world, Vector2 point) => world.Allows(point) &&
        GroundCoverageV4.At(point)?.Type is { block: false, wall: false } &&
        GroundCoverageV4.At(point).top_type?.wall != true;
}
