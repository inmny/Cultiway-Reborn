using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

public static partial class WorldInfluence
{
    /// <summary>根据已有作用和投送方式挂接。材料在实际施放时读取，兼容派生的阵位。</summary>
    internal static void Bind(SpellRecipe recipe)
    {
        var available = RecipeComposer.AvailableEvents(recipe);
        if (recipe.TerrainOperation != null || recipe.HasEffectPayment || recipe.WornProtection) return;
        bool field = recipe.Shape is GroundAreaV4.AreaShape;
        bool pushes = (available & SpellEventKind.Arrived) != 0 && (recipe.Contact.Query & SpellEventKind.Actor) != 0;
        if (!field && !pushes && (available & (SpellEventKind.Damage | SpellEventKind.Pulled)) == 0) return;
        var listen = available & SpellEventKind.Ground;
        if (field) listen = SpellEventKind.Released | SpellEventKind.Pulse;
        else if (recipe.Shape is IWorldSpellGroundBurst && listen == 0) listen = SpellEventKind.Expired;
        else if (recipe.Extent == SpellExtent.Body && recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still)
        {
            if (recipe.Material is Metal or Wind or Ice or Fire) listen |= SpellEventKind.Travelled;
            // 飞行物碰到人物或水面时可直接落地。由落区再找出的人物和借水结果不能各炸一遍。
            listen |= recipe.Contact.Query & (SpellEventKind.Actor | SpellEventKind.WaterReached);
        }
        if (listen == 0) return;
        if (!field) recipe.ResolveGround = ResolveGround;
        var results = SpellEventKind.TileBatch;
        if (recipe.Material == Fire) results |= SpellEventKind.Ignited;
        if (recipe.Material is Water or Wood or Yang || recipe.Shape is GroundAreaV4.AreaShape area && area.Provides(Water))
            results |= SpellEventKind.Extinguished;
        recipe.Effects = new List<EffectRule>(recipe.Effects) { new(listen, Observe, emits: results) };
    }

    /// <summary>先用实际作用面。爆炸用打击半径，未另行声明落区的物体保留触地时的横纵尺度和方向。</summary>
    private static SpellGroundFootprint? ResolveGround(SpellInstance part, SpellEvent hit)
    {
        if (part.InTransit || part.AwaitingPenetration || part.Step.World is not WorldSpellCast world ||
            hit.Ground is { Cells: not null } or { Pieces: not null }) return null;
        if (hit.Ground is { } given) return GroundCoverageV4.Resolve(world, given, part.Step.FollowPermission);
        if (hit.Kind == SpellEventKind.Expired)
        {
            if ((part.Recipe.Contact.Query & SpellEventKind.Ground) != 0 ||
                part.Step.Shape is not (IWorldSpellGroundBurst or GroundBurstV4.Placed)) return null;
            if (part.Step.Shape is GroundBurstV4.Placed burst && !burst.Fits(hit.Point, part.Volume.Half.x)) return null;
        }
        var frame = part.Frame;
        if (part.Recipe.BlastRadius != null && hit.Kind != SpellEventKind.Expired)
        {
            float radius = part.Recipe.BlastRadius(frame);
            if (hit.Point.z > radius) return null;
            return GroundCoverageV4.Resolve(world, SpellGroundFootprint.Circle(hit.Point, radius, frame.Forward),
                part.Step.FollowPermission);
        }
        if (hit.Kind == SpellEventKind.Actor) return null;
        var volume = part.Volume;
        var footprint = new SpellGroundFootprint(new SpellVolume((Vector2)hit.Point,
            new Vector3(volume.Half.x, volume.Half.y, .04f), volume.Forward, volume.Round), hit.Point);
        return GroundCoverageV4.Resolve(world, footprint, part.Step.FollowPermission);
    }

    /// <summary>持续场取这一拍已经裁出的活跃地格。飞行时沿低空经过的格子留下轻触。</summary>
    private static void Observe(SpellEffectContext effect)
    {
        var part = effect.Part;
        var world = (WorldSpellCast)effect.World;
        if (world.Local != null && world.Local.Runtime == null || part.InTransit || world.Order.WorldScope != null) return;
        var hit = effect.Result;
        var frame = part.Frame;
        if (part.Step.Shape is GroundAreaV4.AreaShape)
        {
            var field = world.Ground(part.Step.Index);
            if (field?.Active.Count > 0 && frame.Age >= part.NextSurfaceAt)
            {
                if (world.Local == null && part.Step.Shape is GroundAreaV4.AreaShape surface && surface.Provides(Water) && !surface.Friendly &&
                    hit.Kind == SpellEventKind.Released && Allows(WorldImpact.Wet | WorldImpact.Surface))
                    PlaceWater(field, world);
                Contact(effect, field.Footprint, field.Active);
                part.NextSurfaceAt = frame.Age + .4f;
            }
            return;
        }
        if (hit.Kind == SpellEventKind.Travelled && hit.From is { } from)
        {
            float height = Min(1.4f, part.Volume.Half.z + .22f);
            if (Min(from.z, hit.Point.z) > height) return;
            int steps = Clamp(CeilToInt(Vector2.Distance(from, hit.Point) * 1.5f), 1, 32);
            for (int i = 1; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, hit.Point, (float)i / steps);
                var cell = Vector2Int.FloorToInt(point);
                if (point.z > height || part.LastSurface == cell) continue;
                part.LastSurface = cell;
                Contact(effect, SpellGroundFootprint.Circle(point, .16f, frame.Forward), skim: true);
            }
            return;
        }
        if (hit.Kind == SpellEventKind.Expired && hit.Ground == null) return;
        if (hit.Kind == SpellEventKind.Actor && (part.AwaitingPenetration || part.Recipe.PulseInterval > 0 ||
            hit.Ground.HasValue && part.Recipe.BlastRadius == null)) return;
        if (hit.Ground is { } actual)
        {
            Contact(effect, actual);
            return;
        }
        // 只剩未引爆的飞行物擦地和直接触水。空中爆炸没有地面交面时不退回弹体尺寸。
        if (part.Recipe.BlastRadius != null && hit.Kind == SpellEventKind.Actor) return;
        var body = part.Volume;
        float halfHeight = Max(.01f, body.Half.z);
        if (hit.Point.z > halfHeight) return;
        float scale = body.Round ? Sqrt(Clamp01(1f - hit.Point.z * hit.Point.z / (halfHeight * halfHeight))) : 1f;
        var footprint = new SpellVolume((Vector2)hit.Point, new Vector3(body.Half.x * scale, body.Half.y * scale, .04f),
            body.Forward, body.Round);
        Contact(effect, new SpellGroundFootprint(footprint, hit.Point));
    }

    /// <summary>只在成片铺开时交付一份真实浅水。离散远片分开生成，保留中空与墙后空隙。</summary>
    private static void PlaceWater(GroundCoverageV4.Field field, WorldSpellCast world)
    {
        if (field.Pieces != null)
        {
            foreach (var piece in field.Pieces) PlaceWater(piece, world);
            return;
        }
        var wet = new List<Vector2Int>();
        Vector2Int low = new(int.MaxValue, int.MaxValue), high = new(int.MinValue, int.MinValue);
        foreach (var site in field.Active)
        {
            if (WorldMaterialService.HasGroundSpellWater(site.Cell)) continue;
            var tile = GroundCoverageV4.At(site.Point);
            if (Protected(tile) || tile.hasBuilding() || tile.Type.road || tile.Type.farm_field) continue;
            wet.Add(site.Cell);
            low = Vector2Int.Min(low, site.Cell);
            high = Vector2Int.Max(high, site.Cell);
        }
        if (wet.Count == 0) return;
        int side = Max(16, Max(high.x - low.x, high.y - low.y) + 1);
        if (side <= 48) WorldMaterialService.PlaceSpellWater(World.world, low, wet, side, world.Caster.id,
            World.world.getCurWorldTime(), world.Id, world.Definition, out _);
    }

    /// <summary>地表接触与纯视觉扰动读取同一片浅水和湿地。</summary>
    internal static bool IsWet(WorldTile tile) => tile.Type.liquid && !tile.Type.lava || WetSurface.Contains(World.world, tile) ||
            WorldMaterialService.HasGroundSpellWater(tile.pos);

    /// <summary>实际地表变化只由一次世界接触产生，处于保护范围时不请求原版副作用。</summary>
    private static string React(WorldTile tile, string material, float power, Vector2 delta, Vector2 axis, Actor source)
    {
        Contacts++;
        if (tile.Type.wall || tile.top_type?.wall == true) return null;
        bool water = IsWet(tile);
        Vector2 direction = material switch
        {
            Metal => axis,
            Wind => new(-delta.y, delta.x),
            SpellV4Decorations.Space => -delta,
            _ => delta
        };
        SurfaceAftermath.Record(tile, material, power, direction, water);
        power *= Rules.Strength;
        if (!Allows(WorldImpact.Surface) || power <= 0f || tile.Type.road && !Allows(WorldImpact.Roads) ||
            tile.Type.farm_field && !Allows(WorldImpact.Crops)) return null;
        double now = World.world.getCurWorldTime();
        if (Relieve(tile, material == Fire, material is Wood or Water or Yang, false))
            return material == Fire ? "thaw" : "extinguish";
        if (material is Wood or Water or Yang)
        {
            if (material == Wood && power >= .75f && Repair(tile)) return "restore";
            if (material == Wood && LivingPlantRestoration.CanApply(tile))
            {
                int before = tile.building.getHealth();
                LivingPlantRestoration.Apply(new(tile, source?.id ?? 0, "plant.restore", 0, now));
                if (tile.building.getHealth() > before) return "grow";
            }
            if (material == Wood && tile.burned_stages > 0) { tile.removeBurn(); return "clean"; }
            if (!water && Allows(WorldImpact.Wet) && GroundCoverageV4.OpenGround(tile) && WetSurface.Mark(World.world, tile))
                return "wet";
            return null;
        }
        if (material is (Fire or Lightning) && water)
        {
            if (material == Fire && WorldMaterialService.HasGroundSpellWater(tile.pos))
                ActionSimulation.AddSteam(GroundCoverageV4.Centre(tile), .035f * power, now);
            if (material == Fire && WetSurface.Remove(World.world, tile)) return "steam";
            return null;
        }
        if (material == Ice && Allows(WorldImpact.Freeze) && power >= .56f && !tile.hasBuilding() && !tile.isOnFire())
        {
            if (WorldMaterialService.HasGroundSpellWater(tile.pos) && WorldMaterialService.ChangeSpellWater(source?.id ?? 0,
                new[] { WorldMaterialService.GroundProbe(tile.pos) }, true, now, 0, "freeze")) return "frost";
            if (FreezeSingle(tile)) return "frost";
        }
        if (material is (Earth or Metal) && tile.isTemporaryFrozen() && power >= .83f && !tile.Type.fast_freeze)
        {
            tile.unfreeze(tile.health);
            if (!tile.isFrozen()) return "shatter";
        }
        if (material is (Poison or Yin) && Allows(WorldImpact.Pollution) && !water)
        {
            if (WorldWakanService.IsInitialized && Allows(WorldImpact.Energy) &&
                WorldWakanService.AddDirty(tile.data.tile_id, power * .2f) > 0) return "pollute";
        }
        if (material is not (Metal or Earth or Lightning or Fire or Wind or SpellV4Decorations.Space or Chaos)) return null;
        if (power >= .65f && Allows(WorldImpact.Energy) && WorldWakanService.IsInitialized)
            WorldWakanService.WithdrawClean(tile.data.tile_id, Min(power * .12f, WorldWakanService.GetClean(tile) * .025f));
        if (power >= .8f && Allows(WorldImpact.Devices)) DamageDevices(tile, source);
        if (power >= .75f && Allows(WorldImpact.Herbs))
            tile.doUnits(actor =>
            {
                if (actor.asset == Actors.Plant && actor.isAlive()) actor.getHit(Clamp(power * 4, 1, 24), true, AttackType.Other, source);
            });
        if (tile.building is { } building && building.isAlive())
        {
            if (building.asset.flora && !building.asset.wheat)
            {
                if (!Allows(WorldImpact.Trees) || power < .32f || !TerrainWeathering.CanWither(tile)) return null;
                TerrainWeathering.Wither(new(tile, source?.id ?? 0, "nature.wither", 0f, now));
                return "wither";
            }
            if (building.asset.wheat && !Allows(WorldImpact.Crops) || building.current_tile != tile ||
                !CanDamage(building, source, false) || power < 1f || material == Lightning) return null;
            int before = building.getHealth();
            building.getHit(StructureDamage(power), pAttacker: source);
            return !building.isAlive() || building.getHealth() < before ? "damage" : null;
        }
        if (material is (Metal or Earth or Chaos or SpellV4Decorations.Space) && delta.sqrMagnitude <= Rules.Radius * Rules.Radius &&
            power >= Rules.Threshold && Break(tile, power, now)) return "fracture";
        if (water || tile.Type.lava || tile.isFrozen()) return null;
        if (material == Lightning && !tile.Type.block && power >= .18f &&
            CombatScorches.Mark(tile, Clamp(RoundToInt(3f * power), 2, 8)) > 0) return "scorch";
        if (material == Fire && tile.Type.burnable && !tile.hasBuilding() && power > .26f)
        {
            if (power >= .9f && Ignite(tile, now)) return "ignite";
            if (CombatScorches.Mark(tile, Clamp(RoundToInt(4 * power), 2, 10)) > 0) return "scorch";
        }
        return null;
    }

    /// <summary>只提交确认的灭火或解冻。异象沿用地块权限，不进入破坏分支。</summary>
    internal static bool Relieve(WorldTile tile, bool hot, bool wet, bool respectRules = true)
    {
        if (respectRules && (!Allows(WorldImpact.Recover | WorldImpact.Surface) ||
            tile.Type.wall || tile.top_type?.wall == true || tile.Type.road && !Allows(WorldImpact.Roads) ||
            tile.Type.farm_field && !Allows(WorldImpact.Crops))) return false;
        if (hot && (!respectRules || Allows(WorldImpact.Freeze)) && tile.isTemporaryFrozen() &&
            !tile.Type.fast_freeze && tile.canBeUnFrozen())
        {
            tile.unfreeze(tile.health);
            return !tile.isFrozen();
        }
        if (!wet || respectRules && !Allows(WorldImpact.Wet) || !tile.isOnFire() && !burning.ContainsKey(tile)) return false;
        tile.stopFire();
        burning.Remove(tile);
        return !tile.isOnFire();
    }

    /// <summary>只冻实际覆盖的水格。原版快速冻结会递归扩到相邻地块。</summary>
    private static bool FreezeSingle(WorldTile tile)
    {
        if (!tile.canBeFrozen()) return false;
        if (!tile.Type.fast_freeze) return tile.freeze();
        tile.data.frozen = true;
        tile.health = 10;
        World.world.setTileDirty(tile);
        MapAction.checkTileState(tile, tile.main_type, pForceMapChunk: true);
        tile.updateStats();
        return tile.isFrozen();
    }

    /// <summary>只有允许全部连带影响时才把火势交给原版扩散。</summary>
    internal static bool NativeFire => Allows(WorldImpact.Surface | WorldImpact.Fire | WorldImpact.Spread |
        WorldImpact.Collateral | WorldImpact.Allies | WorldImpact.Trees | WorldImpact.Herbs | WorldImpact.Crops |
        WorldImpact.Roads | WorldImpact.Relief | WorldImpact.Coast | WorldImpact.Biomes);

    internal static bool Ignite(WorldTile tile, double now)
    {
        if (!Allows(WorldImpact.Fire | WorldImpact.Surface) || Protected(tile) || tile.isOnFire() || !tile.Type.burnable ||
            ActionSimulation.PreventsNewFire(tile) || tile.hasBuilding()) return false;
        if (NativeFire) return tile.startFire() && tile.isOnFire();
        if (burning.ContainsKey(tile)) return false;
        CombatScorches.Mark(tile, 6);
        burning.Add(tile, now + 3.2 / Rules.Recovery);
        return true;
    }

    /// <summary>法体接触后的附带结构损伤在两种地图按同一强度计算。</summary>
    private static float StructureDamage(float power) => Clamp(4f * power, 1f, 32f);

    /// <summary>当地建筑还没有王国身份，只有允许波及非敌方建筑时才结算。每次作用只算一座建筑一次。</summary>
    internal static bool ContactBuilding(Core.SubWorlds.Runtime.SubWorldRuntime space, int tile, float power,
        string material, ref System.Collections.Generic.HashSet<int> visited)
    {
        if (power < 1f || material == Lightning || !Allows(WorldImpact.Collateral | WorldImpact.Allies) ||
            !space.Buildings.TryGetAtTile(tile, out var entity)) return false;
        var id = entity.GetComponent<Core.SubWorlds.Objects.SubWorldBuilding>().LocalObjectId.Value;
        if (!(visited ??= new()).Add(id)) return false;
        return space.ChangeDurability(tile, RoundToInt(StructureDamage(power)), false) > 0;
    }

    internal static bool CanDamage(Building building, Actor actor, bool direct) =>
        Allows(direct ? WorldImpact.Direct : WorldImpact.Collateral) && !Protected(building?.current_tile) &&
        (Allows(WorldImpact.Allies) || actor?.kingdom?.isEnemy(building.kingdom) == true);

    /// <summary>阵器沿原耐久规则损耗，下一次组网自然排除断路节点。</summary>
    private static void DamageDevices(WorldTile tile, Actor source)
    {
        foreach (var item in Crafting.InscribedDevices.Active)
        {
            if (item.IsNull || !item.TryGetComponent(out Crafting.InscribedDevice device) || device.Mobile || device.Wear == null) continue;
            var owner = World.world.units.get(device.Owner);
            if (!Allows(WorldImpact.Allies) && (owner?.kingdom == null || source?.kingdom?.isEnemy(owner.kingdom) != true)) continue;
            for (int i = 0; i < device.Nodes.Length; i++)
                if (device.Nodes[i].Tile() == tile.pos && device.Standing(i)) device.Wear[i]++;
        }
    }
}
