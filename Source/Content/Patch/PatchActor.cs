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
        if (!__instance.isAlive()) return;
        if (__instance.current_tile == null || ModClass.I.SubWorldManager?.IsAway(__instance) == true) return;
        Combat.SkillV4.SpiritFlow.Deposit(__instance.current_tile.tile_id, CultivationResources.DeathDirtyWakanYield, 1);
    }

    internal static void HarvestDeath(ActorExtend dead_ae)
    {
        var __instance = dead_ae.Base;
        var swallowed = YaoBeasts.YaoDigestionService.Swallowed(__instance.id);
        var plant = Crafting.PlantHarvest.Kind(__instance);
        if (plant == null && !dead_ae.HasComponent<YaoCore>() && !dead_ae.HasComponent<CreatureCompositions.Components.CreaturePhenotype>() &&
            (!dead_ae.HasCultisys<Xian>() || !dead_ae.HasComponent<XianBase>())) return;

        IHasInventory receiver = null;
        if (__instance.attackedBy != null)
        {
            if (__instance.attackedBy.isActor())
            {
                receiver = __instance.attackedBy.a.GetExtend();
            }
            else if (__instance.attackedBy.hasCity())
            {
                receiver = __instance.attackedBy.getCity().GetExtend();
            }
        }
        else if (__instance.city != null)
        {
            receiver = __instance.city.GetExtend();
        }
        if (receiver == null) return;

        if (dead_ae.TryGetComponent(out YaoCore core) && !string.IsNullOrEmpty(core.CorePatternId) &&
            YaoBeasts.YaoDigestionService.CoreAvailable(__instance.id, core.CondensationCount))
        {
            DeliverCore(__instance, receiver, core);
            YaoBeasts.YaoDigestionService.CoreDelivered(__instance.id, core.CondensationCount);
        }
        bool primary = true;
        foreach (var part in OrganMaterial.Parts(dead_ae, swallowed).OrderByDescending(part => part.Organ.Priority))
        {
            Deliver(dead_ae, receiver, part.Organ, part.Rank, primary, part.Slot);
            primary = false;
        }
        if (primary && (plant != null || dead_ae.HasCultisys<Xian>() && dead_ae.HasComponent<XianBase>()))
            Deliver(dead_ae, receiver, default, 0, true);
    }

    /// <summary>妖丹独立于器官。裂痕减少实收份量，稳定度和品质随实物进入炼制。</summary>
    private static void DeliverCore(Actor beast, IHasInventory receiver, YaoCore core)
    {
        var lot = MaterialFacts.Harvest(ItemShapes.Ball, $"{MapBox.current_world_seed_id}/{beast.id}", core.CorePatternId);
        lot.Units = Mathf.Clamp(100 - core.Cracks * 15, 10, 100);
        lot.Impurity = Mathf.Clamp01(1 - core.Stability / 100);
        lot.Activity = Mathf.Clamp01(core.Quality / 100);
        lot.Conduction = Mathf.Clamp01(core.Strength / 4);
        lot.Structure = MaterialStructure.Living | MaterialStructure.Grain;
        string name = YaoBeasts.YaoCoreService.GetPatternName(core.CorePatternId);
        var item = SpecialItemUtils.StartBuild(ItemShapes.Ball, beast.data.created_time, beast.getName(), 1e6f, beast.asset.id)
            .AddTag<TagIngredient>().AddComponent(lot).AddComponent(new EntityName(name))
            .AddComponent(ItemLevel.FromValue(Mathf.Max(1, Mathf.RoundToInt(core.Quality * .3f)))).Build();
        IngredientColorService.Apply(item);
        receiver.AddSpecialItem(item);
    }

    /// <summary>完整金丹与仙基只随优先级最高的一件交付。</summary>
    private static void Deliver(ActorExtend dead_ae, IHasInventory receiver, OrganMaterial organ, int rank, bool primary, string slot = null)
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

        SpecialItemUtils.Builder item_builder =
            SpecialItemUtils.StartBuild(shape_asset, __instance.data.created_time, __instance.getName(),
                Mathf.Pow(10, Mathf.Min(power_level, 6)), __instance.asset?.id ?? string.Empty);

        item_builder.AddTag<TagIngredient>();
        string origin = $"{MapBox.current_world_seed_id}/{__instance.id}";
        var lot = mature ? Crafting.PlantHarvest.Harvest(__instance, plant) :
            rank > 0 ? organ.Remaining(dead_ae, origin, rank, slot) : MaterialFacts.Harvest(shape_asset, origin);
        item_builder.AddComponent(lot);
        item_builder.AddComponent(item_level);
        if (element_root_component.HasValue)
        {
            item_builder.AddComponent(element_root_component.Value);
        }
        if (xian_base_component.HasValue)
        {
            item_builder.AddComponent(xian_base_component.Value);
        }
        if (jindan_component.HasValue)
        {
            item_builder.AddComponent(jindan_component.Value);
        }

        var ingredient = item_builder.Build();
        IngredientColorService.Apply(ingredient);
        ingredient.AddComponent(new EntityName(IngredientNameGenerator.GenerateDefaultName(ingredient)));
        receiver.AddSpecialItem(ingredient);
        if (rank > 0) YaoBeasts.YaoDigestionService.Harvested(__instance.id, organ.Id);
    }

}
