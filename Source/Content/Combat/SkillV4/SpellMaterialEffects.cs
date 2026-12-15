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

    /// <summary>持续地表在第一次真正覆盖地格时导电。飞行法体则等到真实触地。</summary>
    private static readonly EffectRule ConductField = new(SpellEventKind.Released, ConductGround, SpellRepeat.OncePerPart,
        emits: SpellEventKind.WaterReached | SpellEventKind.Damage | SpellEventKind.Blocked);

    internal static EffectRule ConductionFor(SpellRecipe recipe)
    {
        if (recipe.Shape is GroundAreaV4.AreaShape) return ConductField;
        return (RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Ground) != 0 ? Conduct : null;
    }

    /// <summary>雷借水时沿用真实水路的最低导电深度。</summary>
    internal static float ConductingDepth => settings.MinimumDepth;

    /// <summary>真实水面和已落实到世界格的法术水都可以熄灭火体。</summary>
    internal static bool IsWater(Vector2 point)
    {
        var cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        var tile = World.world.GetTile(cell.x, cell.y);
        return WorldMaterialService.IsNativeWater(tile) || WorldMaterialService.HasGroundSpellWater(cell);
    }

    /// <summary>由主材质和实际落地能力选取反应，位置和派生法术均沿用原回执。</summary>
    internal static void Assign(SpellRecipe recipe, string material)
    {
        recipe.Material = material;
        if (material == SpellV4Decorations.Lightning && (RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Ground) != 0)
        {
            foreach (var rule in recipe.Effects) if (rule == Polarize) return;
            recipe.Effects = new List<EffectRule>(recipe.Effects) { Polarize };
        }
        if (material != SpellV4Decorations.Fire || (RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Ground) == 0) return;
        foreach (var rule in recipe.Effects)
            if (rule == Heat) return;
        recipe.Effects = new List<EffectRule>(recipe.Effects) { Heat };
    }

    /// <summary>雷术实际落地才给触点的矿体和节环充电。演武中的虚拟地格不能改变主世界。</summary>
    private static readonly EffectRule Polarize = new(SpellEventKind.Ground, effect =>
    {
        if (!WorldInfluence.Allows(WorldImpact.Minerals) || effect.World is not WorldSpellCast { Local: null } cast) return;
        if (effect.Result.Ground is { Cells: { } cells })
        {
            foreach (var cell in cells) Charge(World.world.GetTile(cell.x, cell.y));
        }
        else Charge(GroundCoverageV4.At(effect.Result.Point));

        void Charge(WorldTile tile)
        {
            if (!WorldInfluence.Protected(tile) && cast.Allows(tile, effect.Part.Step.FollowPermission))
                Crafting.MineralDeposits.ChargeCell(tile);
        }
    }, SpellRepeat.OncePerPart);

    private static readonly EffectRule Heat = new(SpellEventKind.Ground, HeatGround, SpellRepeat.OncePerPart,
        emits: SpellEventKind.TileChanged);

    /// <summary>火体真正落地才传热。只处理触点所在格，遇冰先融冰，干地上的木料共用有限余力。</summary>
    /// <param name="effect">已经确认的落地接触。</param>
    internal static void HeatGround(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector3 point = effect.Result.Point;
        if (world.Local is { } local)
        {
            if (world.Allows(point) && effect.Part.ContactForce > 0 && local.Frozen.Remove(local.Site(point)))
            {
                local.Changes++;
                effect.Emit(new SpellEvent(SpellEventKind.TileChanged, point, local.Site(point), subject: SpellSubject.Tile));
            }
            return;
        }
        WorldTile tile = GroundCoverageV4.At(point);
        if (!WorldInfluence.Allows(WorldImpact.Surface)) return;
        double heat = effect.Part.ContactForce * world.EffectScale;
        if (heat <= 0 || !world.Allows(tile, effect.Part.Step.FollowPermission)) return;

        if (tile.main_type.ocean && tile.canBeUnFrozen())
        {
            // 原版浅水解冻可能连带邻格，有地块权限限制时不能越界解冻。
            if (world.Order.WorldScope == null || tile.main_type?.fast_freeze == false)
            {
                tile.unfreeze(tile.health);
                if (!tile.isFrozen() && WorldMaterialService.IsNativeWater(tile)) ReportThaw();
            }
            return;
        }
        if (WorldMaterialService.Count == 0) return;
        var contact = WorldMaterialService.GroundProbe(tile.pos);
        double now = World.world.getCurWorldTime();
        if (WorldMaterialService.HasGroundMatter(tile.pos, "water", "solid") &&
            WorldMaterialService.ChangeSpellWater(world.Caster.id, new[] { contact }, false, now, world.Id, world.Definition))
        {
            if (WorldMaterialService.HasGroundMatter(tile.pos, "water", "liquid")) ReportThaw();
            return;
        }

        if (!WorldMaterialService.HasGroundMatter(tile.pos, "wood")) return;
        var wood = new List<WorldThermalContact>();
        WorldMaterialService.QueryWood(AbilityContactIndex.Swept(contact, contact), false, wood);
        foreach (var candidate in wood)
        {
            double taken = WorldMaterialService.HeatWood(candidate.Id, contact, heat, world.Caster.id, point);
            if (taken <= 0) continue;
            heat -= taken;
            if (WorldMaterialService.ReadWood(candidate.Id, contact, out var row))
                WorldMaterialService.ReportBurning(row, "heat", point, now, taken, sourceCast: world.Id);
            if (heat <= 0) break;
        }

        void ReportThaw() => effect.Emit(new SpellEvent(SpellEventKind.TileChanged, point,
            direction: effect.Result.Direction, subject: SpellSubject.Tile));
    }

    private static void ConductGround(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector3 point = effect.Result.Point;
        point.z = 0f;
        if (!world.Allows(point)) return;
        var starts = new List<AbilityCapsule>();
        if (effect.Result.Kind == SpellEventKind.Released)
        {
            // 只取阵面真正覆盖的水格。空心、断地和墙后的部分均由原覆盖查询剔除。
            if (world.Ground(effect.Part.Step.Index) is not { } field) return;
            AddWater(field);
            if (starts.Count == 0) return;
        }
        else
        {
            if (effect.Result.Ground is { Cells: { } cells })
            {
                // 保留实际触点与小于一格的水体相交的机会。
                if (WorldSpellEffects.IncludesGround(effect.Result.Ground.Value, point))
                    starts.Add(new AbilityCapsule(0, point, point, .025f, null));
                foreach (var cell in cells)
                {
                    var site = (Vector2)cell + Vector2.one * .5f;
                    if (world.Local?.Wet(cell) ?? IsWater(site)) starts.Add(new AbilityCapsule(0, site, site, .025f, null));
                }
            }
            else if (effect.Result.Ground is { } footprint)
            {
                var field = world.Local == null
                    ? new GroundCoverageV4.Field(footprint, tile => world.Allows(tile), GroundCoverageV4.Surface.OpenAir)
                    : new GroundCoverageV4.Field(world, footprint, effect.Part.Step.FollowPermission);
                field.Refresh();
                AddWater(field);
            }
            else starts.Add(new AbilityCapsule(0, point, point, .025f, null));
            if (starts.Count == 0) return;
        }

        void AddWater(GroundCoverageV4.Field field)
        {
            foreach (var site in field.Active)
            {
                Vector2 cell = site.Point;
                if (!(world.Local?.Wet(Vector2Int.FloorToInt(cell)) ?? IsWater(cell))) continue;
                starts.Add(new AbilityCapsule(0, cell, cell, .025f, null));
            }
        }
        float cellSize = WorldMaterialService.ConductingCell;
        var source = world.Local == null ? WorldMaterialService.ConductingWater(starts, settings.Range) : LocalWater();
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
        var enemies = world.Local != null ? default : new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom);
        for (int beat = 0; beat < waves.Count; beat++)
        {
            List<int> cells = waves[beat];
            if (beat == 0) Advance(effect, cells);
            else effect.Delay(beat * Interval, next => Advance(next, cells));
        }

        List<ConductingWater> LocalWater()
        {
            var result = new List<ConductingWater>();
            var scene = world.Local;
            int span = Mathf.CeilToInt(settings.Range + effect.Part.Volume.Reach);
            for (int y = (int)point.y - span; y <= (int)point.y + span; y++)
            for (int x = (int)point.x - span; x <= (int)point.x + span; x++)
                if (scene.Wet(new Vector2Int(x,y)))
                    result.Add(new ConductingWater(x, y, 0, 0, new Rect(x,y,1,1), -1, scene.Grid.GetIndex(x,y)));
            return result;
        }

        bool Conducts(ConductingWater cell, float depthNeeded, out ConductingWater actual)
        {
            if (world.Local == null) return WorldMaterialService.StillConducting(cell, depthNeeded, out actual);
            actual = cell;
            return world.Local.Wet(new Vector2Int(cell.X, cell.Y));
        }

        void Advance(SpellEffectContext next, List<int> cells)
        {
            var visible = new List<ConductingWater>(cells.Count);
            foreach (int index in cells)
            {
                int parent = trace.Parents[index];
                if (parent >= 0 && (!reached[parent] || !Conducts(trace.Route[parent],
                        settings.MinimumDepth, out var previous) || !Open(world, previous.Footprint(cellSize).center))) continue;
                if (!Conducts(trace.Route[index], settings.MinimumDepth, out var actual)) continue;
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
                if (world.Local != null)
                {
                    foreach (var target in world.LocalTargets(area.center, area.size.magnitude + .2f)) Strike(target.Foot, target.Id);
                }
                else foreach (Actor target in CombatTargeting.EnemiesAround(area.center, area.size.magnitude + .2f, enemies))
                    Strike(SpatialActorPose.Foot(target), target.id);

                void Strike(Vector3 foot, long targetId)
                {
                    if (hit.Count >= settings.MaximumTargets || power < settings.DamagePerTarget ||
                        foot.z > actual.Bottom + actual.Depth + .28f || !area.Contains(foot) || !hit.Add(targetId)) return;
                    power -= settings.DamagePerTarget;
                    var touch = new SpellEvent(SpellEventKind.Actor, foot, targetId, direction: next.Result.Direction);
                    WorldSpellEffects.ApplyDamage(next.WithResult(touch), settings.DamagePerTarget, ElementComposition.Static.Lightning);
                }
            }
            if (world.Local == null) WorldMaterialService.PulseConduction(visible, World.world.getCurWorldTime());
        }
    }

    private static bool Open(WorldSpellCast world, Vector2 point) => world.Allows(point) &&
        (world.Local != null ? !world.Local.Wall(Vector2Int.FloorToInt(point)) :
            GroundCoverageV4.At(point)?.Type is { block: false, wall: false } &&
            GroundCoverageV4.At(point).top_type?.wall != true);
}
