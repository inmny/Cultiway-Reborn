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
    {/*
        if (pActor.asset == Actors.ConstraintSpirit)
        {
            pActor.data.get(ContentActorDataKeys.ConstraintSpiritJob_string, out __result);
            pActor.data.get(ContentActorDataKeys.ConstraintSpiritCitizenJob_string, out var citizen_job_id, "");
            if (!string.IsNullOrEmpty(citizen_job_id))
            {
                var citizen_job = AssetManager.citizen_job_library.get(citizen_job_id);
                if (citizen_job != null)
                {
                    if (pActor.city != null)
                    {
                        pActor.city.jobs.takeJob(citizen_job);
                    }
                    pActor.citizen_job = citizen_job;
                }
            }
            return;
        }*/
        var canUseCultiwayJobSelection = CanUseCultiwayJobSelection(pActor);
        if (!canUseCultiwayJobSelection &&
            CoordinatedActivityService.TryContinueAssignedJob(pActor, ref __result))
            return;
        if (canUseCultiwayJobSelection && ActorJobSelectionRegistry.TrySelect(pActor, ref __result)) return;
        if (Randy.randomChance(0.4f)) return;
        if (canUseCultiwayJobSelection)
        {
            var ae = (pActor as Actor).GetExtend();
            using var pool = new ListPool<string>();

            var use_cultivator_job = Randy.randomChance(pActor.hasTrait(ActorTraits.Cultivator.id) ? 0.8f : 0.2f);

            // 魔法事务只在本轮主动选中时覆盖原版工作；双体系单位未选中时继续参与仙道工作选择。
            if (ae.HasCultisys<Magic>())
            {
                if (use_cultivator_job) 
                {
                    pool.Add(ActorJobs.MagicCultivator.id);
                }
                else
                {
                    if (MagicScrollStudyService.ShouldStudy(ae))
                    {
                        pool.Add(ActorJobs.MagicScrollStudent.id);
                    }
                    if (MagicWebStudyPlanner.ShouldStudy(ae))
                    {
                        pool.Add(ActorJobs.MagicWebResearcher.id);
                    }
                    if (MagicSpellProgressionService.ShouldImprove(ae))
                    {
                        pool.Add(ActorJobs.MagicSpellResearcher.id);
                    }
                    pool.Add(ActorJobs.MagicScrollCrafter.id);
                }
            }

            // 城市和平时，沿用训练假人工作来操练已学战技或积累斗气。
            if (use_cultivator_job && (ae.HasCultisys<Knight>() ||
                Skills.ConstructedAbilityService.HasPracticeConstruction(ae)))
            {
                pool.Add(ActorJobs.KnightCultivator.id);
            }

            if (ae.TryGetComponent(out Xian xian))
            {
                var cultivate_method = ae.GetMainCultibook()?.GetCultivateMethod() ?? CultivateMethods.Standard;
                var can_cultivate = cultivate_method.CanCultivate?.Invoke(ae) ?? true;
                var scheduled_cultivation_job = false;
                if (can_cultivate && use_cultivator_job)
                {
                    var cultivator_job = cultivate_method.GetBehaviourJobId?.Invoke(ae);
                    if (!string.IsNullOrEmpty(cultivator_job))
                    {
                        pool.Add(cultivator_job);
                        scheduled_cultivation_job = true;
                    }
                }
                if (!scheduled_cultivation_job)
                {
                    if (Randy.randomChance(pActor.hasTrait(ActorTraits.OpenSource) ? 0.5f : 0.1f))
                    {
                        pool.Add(ActorJobs.BookWriter.id);
                    }
                    if (xian.CurrLevel >= XianLevels.Jindan && GeneralSettings.EnableElixirSystems)
                    {
                        pool.Add(ActorJobs.ElixirCrafter.id);
                        if (Randy.randomChance(0.9f))
                        {
                            pool.Add(ActorJobs.ElixirFinder.id);
                        }
                    }
                    if (xian.CurrLevel >= XianLevels.XianBase && GeneralSettings.EnableTalismanSystems) pool.Add(ActorJobs.TalismanCrafter.id);
                    if (xian.CurrLevel >= XianLevels.Yuanying && GeneralSettings.EnableArtifactSystems) pool.Add(ActorJobs.ArtifactCrafter.id);
                    if (xian.CurrLevel >= XianLevels.Yuanying && GeneralSettings.EnableCultibookSystems) pool.Add(ActorJobs.CultibookResearcher.id);
                    if (GeneralSettings.EnableCultibookSystems && SectRules.CanFoundSect(pActor) && Randy.randomChance(0.35f))
                    {
                        pool.Add(ActorJobs.SectBuilder.id);
                    }
                    if (GeneralSettings.EnableCultibookSystems
                        && Randy.randomChance(0.3f)
                        && SectPersonnelEvaluator.CanManageSectPersonnel(pActor))
                    {
                        pool.Add(ActorJobs.SectDuty.id);
                    }

                    Sect sect = ae.sect;
                    float sectStudyJobChance = sect == null ? SectConst.SectStudyJobChance : SectTraitRules.GetSectStudyJobChance(sect);
                    float sectAffairJobChance = sect == null ? SectConst.SectAffairJobChance : SectTraitRules.GetSectAffairJobChance(sect);
                    if (GeneralSettings.EnableCultibookSystems
                        && Randy.randomChance(sectStudyJobChance)
                        && SectScriptureStudyPlanner.CanPlan(pActor))
                    {
                        pool.Add(ActorJobs.SectStudy.id);
                    }
                    if (GeneralSettings.EnableCultibookSystems
                        && Randy.randomChance(sectAffairJobChance)
                        && SectAffairExecutionPolicy.CanExecuteAny(pActor))
                    {
                        pool.Add(ActorJobs.SectAffair.id);
                    }
                    if (sect != null
                        && Randy.randomChance(SectConst.SectTreasureJobChance)
                        && SectTreasurePlanner.CanPlanAny(pActor))
                    {
                        pool.Add(ActorJobs.SectTreasure.id);
                    }
                    
                    // ========== 师徒系统工作添加到pool ==========
                    // 1. 师傅工作：元婴期及以上才会主动收徒和教导弟子
                    if (xian.CurrLevel >= XianLevels.Yuanying && GeneralSettings.EnableAMSystems)
                    {
                        var apprentices = ae.GetApprentices();
                        // 如果有弟子，或者可以收徒，添加到pool
                        if (apprentices.Count > 0 || ae.CanRecruit())
                        {
                            // 有弟子的师傅更倾向于执行师傅工作
                            float masterJobChance = apprentices.Count > 0 ? 0.8f : 0.5f;
                            if (Randy.randomChance(masterJobChance))
                            {
                                pool.Add(ActorJobs.MasterDuty.id);
                            }
                        }
                    }
                    
                    // 2. 弟子工作：有师傅的角色
                    // 弟子有一定概率执行弟子工作（跟随师傅、寻师等）
                    if (Randy.randomChance(0.3f) && GeneralSettings.EnableAMSystems) // 30%概率添加到pool
                    {
                        pool.Add(ActorJobs.ApprenticeDuty.id);
                    }
                }
            }
                        
            if (pool.Any())
            {
                __result = pool.GetRandom();
            }
        }
    }

    private static bool CanUseCultiwayJobSelection(Actor actor)
    {
        if (!actor.isSapient() || actor.city == null) return false;
        if (!actor.isProfession(UnitProfession.Warrior)) return true;

        var city = actor.city;
        if (city.hasAttackZoneOrder() || city.isInDanger()) return false;

        return true;    
    }

    [Hotfixable]
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    private static void killHimself_prefix(Actor __instance)
    {
        if (!__instance.isAlive()) return;
        var tile_pos = __instance.current_tile.pos;
        WorldWakanService.AddDirty(
            WorldWakanService.GetTileId(tile_pos.x, tile_pos.y),
            CultivationResources.DeathDirtyWakanYield);
    }

    internal static void HarvestDeath(ActorExtend dead_ae)
    {
        var __instance = dead_ae.Base;
        var swallowed = YaoBeasts.YaoDigestionService.Swallowed(__instance.id);
        var organ = OrganMaterial.Select(dead_ae, out int rank, swallowed);
        if (rank == 0 && (!dead_ae.HasCultisys<Xian>() || !dead_ae.HasComponent<XianBase>())) return;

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
        if (dead_ae.TryGetComponent(out XianBase xian_base))
        {
            xian_base_component = xian_base;
        }
        Jindan? jindan_component = null;
        if (dead_ae.TryGetComponent(out Jindan jindan))
        {
            jindan.formation = jindan.formation.DeepClone();
            jindan_component = jindan;
            param.Add(jindan.GetName());
        }
        var shape_asset = rank > 0 ? organ.Shape : IngredientShapeGenerator.ResolveShapeAsset(__instance, dead_ae, param.ToArray()) ?? ItemShapes.ElementRoot;
        // 留根采收后的莲株只能留下根部，死亡不会再生成已经摘走的花。
        if (Crafting.LotusHarvest.IsLotus(__instance))
            shape_asset = Crafting.LotusHarvest.Ready(__instance) ? ItemShapes.Lotus : ItemShapes.Root;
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
        item_builder.AddComponent(rank > 0 ? organ.Harvest(origin, rank) : MaterialFacts.Harvest(shape_asset, origin));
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
