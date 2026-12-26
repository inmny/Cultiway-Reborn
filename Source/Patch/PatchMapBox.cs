using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using ai;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content;
using Cultiway.Content.Patch;
using Cultiway.Content.Systems.Logic;
using Cultiway.Content.WeaponControl;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.GeoRegions;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using HarmonyLib;
using UnityEngine;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Cultiway.UI;

namespace Cultiway.Patch;

internal static class PatchMapBox
{
    private static Action _actionOnClearWorld;

    /// <summary>在原版攻击结算期间进入由投射物资产声明的伤害倍率作用域。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(MapBox), nameof(MapBox.applyAttack))]
    private static void applyAttack_damage_scale_prefix(AttackData pData, BaseSimObject pTargetToCheck,
        out AttackScopeState __state)
    {
        float previousMultiplier = AttackDamageScaleContext.Enter(pData);
        bool weaponControlProjectile = IsControlledProjectile(pData);
        DamageObservation arrow = PatchKnightArrowFollows.Observe(in pData, pTargetToCheck);
        DamageResolutionContext.Scope damageScope = weaponControlProjectile
            ? DamageResolutionContext.Enter(DamageOrigin.Primary, long.MinValue)
            : arrow == null ? default : DamageResolutionContext.Enter(DamageOrigin.Primary, observer: arrow);
        __state = new AttackScopeState(previousMultiplier, weaponControlProjectile || arrow != null, damageScope);
    }

    /// <summary>无论原版攻击是否抛出异常，都恢复调用线程进入前的伤害倍率。</summary>
    [HarmonyFinalizer, HarmonyPatch(typeof(MapBox), nameof(MapBox.applyAttack))]
    private static Exception applyAttack_damage_scale_finalizer(Exception __exception, AttackScopeState __state)
    {
        if (__state.HasDamageScope) __state.DamageScope.Dispose();
        AttackDamageScaleContext.Restore(__state.PreviousMultiplier);
        return __exception;
    }

    /// <summary>仅替换原版攻击检查里的两处击中显示，攻击结果仍由原版返回。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(MapBox), nameof(MapBox.checkAttackFor))]
    private static IEnumerable<CodeInstruction> checkAttackFor_visual_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var spawn = AccessTools.Method(typeof(EffectsLibrary), nameof(EffectsLibrary.spawnAt),
            new[] { typeof(string), typeof(Vector3), typeof(float) });
        var feedback = AccessTools.Method(typeof(PatchMapBox), nameof(SpawnAttackFeedback));
        foreach (var instruction in codes)
        {
            if (!instruction.Calls(spawn))
            {
                yield return instruction;
                continue;
            }
            yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Call, feedback);
        }
    }

    /// <summary>战技和御器击中人物时使用实际扣血反馈；普通攻击和建筑保留原版显示。</summary>
    /// <param name="id">原版普通或暴击预制件。</param>
    /// <param name="position">原版落点。</param>
    /// <param name="scale">原版大小。</param>
    /// <param name="attack">真实攻击及来源。</param>
    /// <param name="target">原版结算对象。</param>
    private static BaseEffect SpawnAttackFeedback(string id, Vector3 position, float scale, AttackData attack,
        BaseSimObject target)
    {
        if (id is "fx_hit" or "fx_hit_critical" && target.isActor())
        {
            bool controlled = attack.is_projectile ? IsControlledProjectile(attack) :
                attack.attack_type == AttackType.Weapon && DamageResolutionContext.CurrentSourceScopeId != 0;
            if (controlled) return null;
        }
        return EffectsLibrary.spawnAt(id, position, scale);
    }

    /// <summary>确认原版投射物是否来自御器自己的代理。</summary>
    /// <param name="attack">当前原版攻击。</param>
    private static bool IsControlledProjectile(AttackData attack) => attack.is_projectile &&
        WeaponControlProjectileProxyLibrary.IsProxy(attack.projectile_id);

    private readonly struct AttackScopeState
    {
        public readonly float PreviousMultiplier;
        public readonly bool HasDamageScope;
        public readonly DamageResolutionContext.Scope DamageScope;

        public AttackScopeState(
            float previousMultiplier,
            bool hasDamageScope,
            DamageResolutionContext.Scope damageScope)
        {
            PreviousMultiplier = previousMultiplier;
            HasDamageScope = hasDamageScope;
            DamageScope = damageScope;
        }
    }

    /// <summary>
    /// 注册原版世界清理完成后需要执行的模块清理行为。
    /// </summary>
    public static void RegisterActionOnClearWorld(Action action)
    {
        _actionOnClearWorld += action;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(MapBox), nameof(MapBox.applyAttack))]
    private static IEnumerable<CodeInstruction> applyAttack_transpiler(IEnumerable<CodeInstruction> codes, ILGenerator il)
    {
        var list = new List<CodeInstruction>(codes);
        var nativeForce = AccessTools.Method(typeof(ActorTool), nameof(ActorTool.applyForceToUnit));
        var hitForce = AccessTools.Method(typeof(PatchMapBox), nameof(ApplyHitForce));
        foreach (var instruction in list)
            if (instruction.Calls(nativeForce)) instruction.operand = hitForce;

        var add_exp_idx = list.FindIndex(x =>
            x.opcode == OpCodes.Callvirt && (x.operand as MemberInfo)?.Name == nameof(Actor.addExperience));

        CodeInstruction start_call_gethit = list[add_exp_idx + 1];
        var float_local = il.DeclareLocal(typeof(float));

        list[add_exp_idx + 2].operand = float_local.LocalIndex;
        list[add_exp_idx + 3].opcode = OpCodes.Nop;

        list.InsertRange(add_exp_idx + 1, new CodeInstruction[]
        {
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldfld, AccessTools.Field(typeof(AttackData), nameof(AttackData.initiator))),
            new(OpCodes.Ldloc_S, 5),
            new(OpCodes.Conv_R4),
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldfld, AccessTools.Field(typeof(AttackData), nameof(AttackData.attack_type))),
            new(OpCodes.Call, AccessTools.Method(typeof(PatchMapBox), nameof(recalc_damage))),
            new(OpCodes.Stloc_S, float_local.LocalIndex)
        });

        start_call_gethit.MoveLabelsTo(list[add_exp_idx + 1]);

        return list;
    }

    /// <summary>构造招式自行结算原目标的明确推力，其余命中沿用原版击退。</summary>
    private static void ApplyHitForce(AttackData attack, BaseSimObject target, float mod, bool cancelOnLand)
    {
        if (DamageResolutionContext.ForAttack(attack.initiator.getID(), target.getID())?.ReplacesNativeForce == true)
            return;
        ActorTool.applyForceToUnit(attack, target, mod, cancelOnLand);
    }
    private static float recalc_damage(BaseSimObject attacker, float damage, AttackType attack_type)
    {
        if (!attacker.isActor()) return damage;

        ElementComposition damage_composition = EnumUtils.DamageCompositionFromDamageType(attack_type);
        for (var i = 0; i < 8; i++)
            damage += (0.125f + damage_composition[i]) * attacker.stats[WorldboxGame.BaseStats.MasterStats[i]];

        return damage;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.finishMakingWorld))]
    private static void finishMakingWorld_postfix(MapBox __instance)
    {
        PerformanceSettings.ApplyParallelBudget(__instance);
        SimulationTime.BindWorld(__instance);
        PathNavigationGridService.BuildForCurrentWorld();
        EventSystemHub.Resume();
        ModClass.I.TileExtendManager.BeginFitNewWorld(
            MapBox.current_world_seed_id,
            MapBox.width,
            MapBox.height);
        ModClass.I.CustomMapModeManager.FinishWorldCreation();
    }

    [HarmonyPrefix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void clearWorld_prefix()
    {
        Core.ActorAI.MainWorldActorTasks.Instance.Clear();
        ModClass.I?.SubWorldStories.Clear();
        ModClass.I?.SubWorldManager?.Clear();
        EventSystemHub.PauseAndClear();
        ModClass.I.CommandBuffer.Clear();
        ScrollWindow.hideAllEvent(false);
        WindowHistory.clear();
        WorldboxGame.I.ClearWorldReferences();
        ControlledPossessionMiniMap.ClearWorldState();
        ControlledSkillTargetSelection.ClearWorldState();
        ControlledCultivatorSkillControls.ClearWorldState();
        ControlledTaskTargetSelection.ClearWorldState();
        ControlledTaskCommandPalette.ClearWorldState();
        ModClass.I.CustomMapModeManager.BeginWorldClear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void clearWorld_postfix()
    {
        foreach (var library in AssetManager._instance._list)
        {
            if (library is IDynamicAssetLibrary dynamic_asset_library)
            {
                dynamic_asset_library.ClearDynamicAssets();
            }
        }
        PathFinder.Instance.Clear();
        PortalRegistry.Instance.Clear();
        KnightBloodline.ClearWorldState();
        SpecialItemIconVfx.ClearWorldState();
        WorldSystemLifecycle.ClearWorldState();
        InvokeClearWorldActions();
        ModClass.I.ActorExtendManager.Clear();
        ModClass.I.BookExtendManager.Clear();
        ModClass.I.CityExtendManager.Clear();
        ModClass.I.WorldRecord.ClearWorldState();
        ModClass.I.CommandBuffer.Clear();
        EventSystemHub.ClearQueuedEvents();
        PatchStatusActionWait.Clear();
        WorldEntityLifecycle.ClearWorldState();
        ModClass.I.CommandBuffer.Clear();
        EventSystemHub.ClearQueuedEvents();
    }

    private static void InvokeClearWorldActions()
    {
        var actions = _actionOnClearWorld;
        if (actions == null) return;
        foreach (Action action in actions.GetInvocationList())
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModClass.LogErrorConcurrent(e.ToString());
            }
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), "updateSimulation")]
    private static void updateSimulation_pathfinding_postfix()
    {
        PathFinder.Instance.Tick();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), "Update")]
    private static void update_geo_region_repartition_postfix()
    {
        GeoRegionRepartitionCoordinator.Tick();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTileType), new[] { typeof(TileType), typeof(bool) })]
    private static void setTileType_geo_region_prefix(WorldTile __instance, out GeoRegionTerrainState __state)
    {
        __state = GeoRegionTerrainState.Capture(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTileType), new[] { typeof(TileType), typeof(bool) })]
    private static void setTileType_pathfinding_postfix(WorldTile __instance, GeoRegionTerrainState __state)
    {
        __state.RefreshWallPaths(__instance);
        PathNavigationGridService.MarkDirty(__instance);
        NotifyGeoRegionTerrainChanged(__instance, __state);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTopTileType), new[] { typeof(TopTileType), typeof(bool) })]
    private static void setTopTileType_geo_region_prefix(WorldTile __instance, out GeoRegionTerrainState __state)
    {
        __state = GeoRegionTerrainState.Capture(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setTopTileType), new[] { typeof(TopTileType), typeof(bool) })]
    private static void setTopTileType_pathfinding_postfix(WorldTile __instance, bool pUpdateStats, GeoRegionTerrainState __state)
    {
        if (pUpdateStats) __state.RefreshWallPaths(__instance);
        PathNavigationGridService.MarkDirty(__instance);
        NotifyGeoRegionTerrainChanged(__instance, __state);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.setFireData))]
    private static void setFireData_pathfinding_postfix(WorldTile __instance)
    {
        PathNavigationGridService.MarkDirty(__instance);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.freeze))]
    private static void freeze_geo_region_prefix(WorldTile __instance, out GeoRegionTerrainState __state)
    {
        __state = GeoRegionTerrainState.Capture(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.freeze))]
    private static void freeze_pathfinding_postfix(WorldTile __instance, GeoRegionTerrainState __state)
    {
        PathNavigationGridService.MarkDirty(__instance);
        NotifyGeoRegionTerrainChanged(__instance, __state);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.unfreeze))]
    private static void unfreeze_geo_region_prefix(WorldTile __instance, out GeoRegionTerrainState __state)
    {
        __state = GeoRegionTerrainState.Capture(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WorldTile), nameof(WorldTile.unfreeze))]
    private static void unfreeze_pathfinding_postfix(WorldTile __instance, GeoRegionTerrainState __state)
    {
        PathNavigationGridService.MarkDirty(__instance);
        NotifyGeoRegionTerrainChanged(__instance, __state);
    }

    private static void NotifyGeoRegionTerrainChanged(WorldTile tile, GeoRegionTerrainState previousState)
    {
        if (previousState.Matches(tile)) return;
        CityStreetSystem.TerrainChanged(tile, previousState.WasRoad);
        WorldGeneratedPartitionGeoRegionsEventSystem.RecordTerrainMutation(tile);
        GeoRegionRepartitionCoordinator.NotifyTerrainChanged(tile);
    }

    private readonly struct GeoRegionTerrainState
    {
        private readonly TileType mainType;
        private readonly TopTileType topType;
        private readonly TileTypeBase currentType;
        private readonly bool frozen;
        /// <summary>地形变更之前是否存在有效道路。</summary>
        internal readonly bool WasRoad;

        private GeoRegionTerrainState(
            TileType mainType,
            TopTileType topType,
            TileTypeBase currentType,
            bool frozen, bool wasRoad)
        {
            this.mainType = mainType;
            this.topType = topType;
            this.currentType = currentType;
            this.frozen = frozen;
            WasRoad = wasRoad;
        }

        internal static GeoRegionTerrainState Capture(WorldTile tile)
        {
            return new GeoRegionTerrainState(
                tile?.main_type,
                tile?.top_type,
                tile?.Type,
                tile?.data?.frozen == true,
                RoadConstruction.HasRoadBed(tile));
        }

        /// <summary>城墙改变通行条件时，按原版规则重算本区块，并更新相邻区块的出入口。</summary>
        /// <param name="tile">刚完成铺墙、拆墙或开门的地块。</param>
        internal void RefreshWallPaths(WorldTile tile)
        {
            if (currentType?.wall != true && tile.Type?.wall != true) return;
            if (tile.region == null || currentType?.layer_type == tile.Type.layer_type) return;

            MapChunk chunk = tile.chunk;
            MapChunkManager chunks = World.world.map_chunk_manager;
            chunks.setDirty(chunk);
            foreach (MapChunk neighbour in chunk.neighbours_all)
                chunks.setDirty(neighbour, pRegions: false);
        }

        internal bool Matches(WorldTile tile)
        {
            return tile != null &&
                   ReferenceEquals(mainType, tile.main_type) &&
                   ReferenceEquals(topType, tile.top_type) &&
                   ReferenceEquals(currentType, tile.Type) &&
                   frozen == (tile.data?.frozen == true);
        }
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(MapBox), nameof(MapBox.checkDirtyUnits))]
    private static IEnumerable<CodeInstruction> checkDirtyUnits_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();
        var insert_idx = -1;

        for (var i = 0; i < list.Count - 1; i++)
        {
            if (list[i].opcode != OpCodes.Ldfld) continue;
            if ((list[i].operand as FieldInfo)?.Name != nameof(MapBox.kingdoms_wild)) continue;

            for (var j = i + 1; j < Mathf.Min(i + 4, list.Count); j++)
            {
                if (list[j].opcode != OpCodes.Call && list[j].opcode != OpCodes.Callvirt) continue;
                if ((list[j].operand as MethodInfo)?.Name != nameof(MetaSystemManager<Kingdom, KingdomData>.beginChecksUnits)) continue;

                insert_idx = j + 1;
                break;
            }

            if (insert_idx >= 0) break;
        }

        if (insert_idx < 0)
        {
            ModClass.LogError("Failed to patch MapBox.checkDirtyUnits for Cultiway dirty units");
            return list;
        }

        list.Insert(insert_idx, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PatchMapBox), nameof(check_cultiway_dirty_units))));
        return list;
    }

    private static void check_cultiway_dirty_units()
    {
        WorldboxGame.I.Sects.beginChecksUnits();
        WorldboxGame.I.Sects.beginChecksBuildings();
        WorldboxGame.I.GeoRegions.beginChecksUnits();
    }
}
