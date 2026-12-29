using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using ai;
using Cultiway.Abstract;
using Cultiway.Content;
using Cultiway.Content.AIGC;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Sects;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Core.Coordination;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using HarmonyLib;
using NeoModLoader.api.attributes;
using NeoModLoader.General;
using strings;
using UnityEngine;

namespace Cultiway.Content.Patch;

internal static class PatchActor
{
    [Hotfixable, HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.endJob))]
    private static void endJob_postfix(Actor __instance)
    {
        SectJobService.Release(__instance);
        CollectiveProjectService.ReleaseAssignment(__instance.GetExtend());
        CoordinatedActivityService.NotifyJobEnded(__instance);
    }

    [Hotfixable, HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.nextJobActor))]
    private static void nextJobActor_postfix(ref string __result, Actor pActor)
        => Autonomy.DailyWork.Select(pActor, ref __result);

    [Hotfixable]
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    private static void killHimself_prefix(Actor __instance)
    {
        if (__instance.data != null) Autonomy.PersonalPlans.Main.Depart(__instance.id);
    }

    /// <summary>仍能读到身体时提取实物资料，正式死亡和独占权确认后才创建物件。</summary>
    internal static List<Remains.Part> PrepareParts(ActorExtend dead)
    {
        var plant = Crafting.PlantHarvest.Kind(dead.Base);
        bool cultivated = dead.HasCultisys<Xian>() && dead.HasComponent<XianBase>();
        if (plant == null && !cultivated && !dead.HasComponent<YaoCore>() &&
            !dead.HasComponent<CreatureCompositions.Components.CreaturePhenotype>()) return null;
        var parts = new List<Remains.Part>();
        if (dead.TryGetComponent(out YaoCore core) && !string.IsNullOrEmpty(core.CorePatternId) &&
            YaoBeasts.YaoDigestionService.CoreAvailable(dead.Base.id, core.CondensationCount))
            parts.Add(PrepareCore(dead.Base, core));
        bool primary = true;
        foreach (var part in OrganMaterial.Parts(dead, null).OrderByDescending(part => part.Organ.Priority))
        {
            parts.Add(PreparePart(dead, part.Organ, part.Rank, primary, part.Slot));
            primary = false;
        }
        if (primary && (plant != null || cultivated)) parts.Add(PreparePart(dead, default, 0, true));
        return parts;
    }

    /// <summary>妖丹独立于器官。裂痕减少实收份量，稳定度和品质随实物进入炼制。</summary>
    private static Remains.Part PrepareCore(Actor beast, YaoCore core)
    {
        var lot = MaterialFacts.Harvest(ItemShapes.Ball, $"{MapBox.current_world_seed_id}/{beast.id}", core.CorePatternId);
        lot.Units = Mathf.Clamp(100 - core.Cracks * 15, 10, 100);
        lot.Impurity = Mathf.Clamp01(1 - core.Stability / 100);
        lot.Activity = Mathf.Clamp01(core.Quality / 100);
        lot.Conduction = Mathf.Clamp01(core.Strength / 4);
        lot.Structure = MaterialStructure.Living | MaterialStructure.Grain;
        string name = YaoBeasts.YaoCoreService.GetPatternName(core.CorePatternId);
        return new Remains.Part
        {
            Shape = ItemShapes.Ball.id, Lot = lot, Name = name, CoreCycle = core.CondensationCount,
            Level = ItemLevel.FromValue(Mathf.Max(1, Mathf.RoundToInt(core.Quality * .3f))), Lifetime = 1e6f
        };
    }

    /// <summary>完整金丹与仙基只随优先级最高的一件交付。</summary>
    private static Remains.Part PreparePart(ActorExtend dead_ae, OrganMaterial organ, int rank, bool primary, string slot = null)
    {
        var __instance = dead_ae.Base;
        List<string> param = new();
        var type = "修士";
        if (LM.Has(dead_ae.Base.asset.name_locale))
        {
            type = LM.Get(dead_ae.Base.asset.name_locale);
        }
        param.Add(type);
        ElementRoot? element_root_component = null;
        if (dead_ae.TryGetComponent(out ElementRoot er))
        {
            element_root_component = er;
            param.Add(er.Type.GetName());
        }
        XianBase? xian_base_component = null;
        if (primary && dead_ae.TryGetComponent(out XianBase xian_base))
        {
            xian_base_component = xian_base;
        }
        Jindan? jindan_component = null;
        if (primary && dead_ae.TryGetComponent(out Jindan jindan))
        {
            jindan.formation = jindan.formation.DeepClone();
            jindan_component = jindan;
            param.Add(jindan.GetName());
        }
        var shape_asset = rank > 0 ? organ.Shape : IngredientShapeGenerator.ResolveShapeAsset(__instance, dead_ae, param.ToArray()) ?? ItemShapes.ElementRoot;
        var plant = rank == 0 ? Crafting.PlantHarvest.Kind(__instance) : null;
        bool mature = plant != null && Crafting.PlantHarvest.Ready(__instance);
        if (plant != null) shape_asset = mature ? plant.Shape : ItemShapes.Root;
        var shape_name = LM.Has(shape_asset.id) ? LM.Get(shape_asset.id) : shape_asset.id;
        param.Add(shape_name);
        var power_level = dead_ae.GetPowerLevel();
        var xian_level = dead_ae.TryGetComponent(out Xian xian) ? xian.CurrLevel : 0;
        var item_level = NamingRuleUtils.CalculateQuality(
            power_level,
            xian_level,
            element_root_component.HasValue ? element_root_component.Value.GetStrength() : 0f,
            jindan_component.HasValue ? jindan_component.Value.strength : 0f);

        string origin = $"{MapBox.current_world_seed_id}/{__instance.id}";
        var lot = mature ? Crafting.PlantHarvest.Harvest(__instance, plant) :
            rank > 0 ? organ.Remaining(dead_ae, origin, rank, slot) : MaterialFacts.Harvest(shape_asset, origin);
        return new Remains.Part
        {
            Shape = shape_asset.id, Organ = rank > 0 ? organ.Id : null, Lot = lot, Level = item_level,
            Lifetime = Mathf.Pow(10, Mathf.Min(power_level, 6)),
            Root = element_root_component is { } root ? Enumerable.Range(0, 8).Select(i => root[i]).ToArray() : null,
            Foundation = xian_base_component?.DeepClone(), Core = jindan_component
        };
    }
}
