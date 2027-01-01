using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using ai;
using ai.behaviours;
using Cultiway.Content.Systems.Logic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.ExternalPotions;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

internal static class PatchAboutFly
{
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.setFlying))]
    private static bool setFlying_prefix(Actor __instance, bool pVal)
    {
        __instance._flying = pVal;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(BehFindRandomTile), nameof(BehFindRandomTile.execute))]
    private static bool BehFindRandomTile_execute_prefix(Actor pActor, ref BehResult __result)
    {
        var ae = pActor.GetExtend();
        if (!ae.TryGetComponent(out Xian xian) || xian.CurrLevel < XianSetting.WeaponFlyLevel)
        {
            return true;
        }

        WorldTile tile = null;
        var island_calculator = World.world.islands_calculator;
        if (island_calculator.islands.Any())
        {
            TileIsland ground_island = null;

            if (island_calculator.islands_ground.Count != 0)
            {
                int[] weights = new int[island_calculator.islands_ground.Count];
                var last_weight = 0;
                for (int i = 0; i < weights.Length; i++)
                {
                    weights[i] = last_weight + island_calculator.islands_ground[i].getTileCount();
                    last_weight = weights[i];
                }

                ground_island = island_calculator.islands_ground[RdUtils.RandomIndexWithAccumWeight(weights)];
            }

            if (ground_island != null && ground_island.regions.Count > 0)
            {
                tile = ground_island.getRandomTile();
            }
        }

        if (tile == null)
        {
            tile = World.world.tiles_list.GetRandom();
        }

        pActor.beh_tile_target = tile;
        __result = BehResult.Continue;
        return false;
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(Actor), nameof(Actor.calculateMainSprite))]
    private static IEnumerable<CodeInstruction> checkSpriteToRender_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();

        var insert_idx = list.FindIndex(x => x.opcode == OpCodes.Call &&
                                             (x.operand as MethodInfo)?.Name == "get_is_moving") - 1;
        var jmp_idx = insert_idx;
        var jmp_label = new Label();
        list[jmp_idx].labels.Add(jmp_label);

        var end_idx = list.FindIndex(x => x.opcode == OpCodes.Ldloc_2);
        var end_label = list[end_idx].labels.First();

        list.InsertRange(insert_idx, [
            // var tmp = check_is_flying(this);
            new(OpCodes.Ldarg_0),
            new(OpCodes.Call, AccessTools.Method(typeof(PatchAboutFly), nameof(check_is_flying))),
            // if (!tmp) goto label;
            new(OpCodes.Brfalse, jmp_label),
            // actorAnimation = this.animationContainer.idle;
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldfld, AccessTools.Field(typeof(Actor), nameof(Actor.animation_container))),
            new(OpCodes.Ldfld, AccessTools.Field(typeof(AnimationContainerUnit), nameof(AnimationContainerUnit.idle))),
            new(OpCodes.Stloc_2),
            new(OpCodes.Br, end_label)
        ]);

        //ModClass.LogInfo($"\n{list.Join(x => x.ToString(), "\n")}");
        return list;
    }

    /// <summary>按真实距离和落脚能力选择远行方式，消费时再次确认资格。</summary>
    internal static MovementMethod TravelMode(Actor actor, WorldTile goal)
    {
        if (actor?.current_tile == null || goal?.Type == null || actor.asset.is_boat ||
            actor.has_attack_target || actor.hasTask() && actor.ai.task.in_combat ||
            actor.under_forces ||
            goal.Type.block || goal.Type.lava || goal.isOnFire() && !actor.isImmuneToFire())
            return MovementMethod.Walk;

        if (actor.GetExtend().HasComponent<Riding>()) return MovementMethod.Walk;
        if (PotionFlight.Eligible(actor) && (!PotionFlight.CanLand(actor, goal) ||
            actor.current_tile.isSameIsland(goal) && !check_is_flying(actor) &&
            (actor.current_position - (Vector2)goal.posV3).sqrMagnitude < ContentSetting.MinFlyDist * ContentSetting.MinFlyDist))
            return MovementMethod.Walk;
        if (actor.GetExtend().TryGetComponent(out Xian xian) && xian.CurrLevel >= XianSetting.TransportLevel)
            return MovementMethod.Transport;
        return CanStartCultiwayFlight(actor) ? MovementMethod.Flight : MovementMethod.Walk;
    }

    public static bool CanStartCultiwayFlight(Actor actor)
    {
        if (actor?.data == null || !actor.isAlive() || ModClass.I.SubWorldManager?.IsAway(actor) == true) return false;
        if (RidingSystem.HoldsHeight(actor) || actor.TryGetExtend(out var person) &&
            (person.HasComponent<Riding>() || person.HasComponent<ArtifactVehiclePassenger>())) return false;
        if (PotionFlight.Eligible(actor) || ArtifactVehicleService.TryResolve(actor, out _)) return true;
        var ae = actor.GetExtend();
        if (!ae.TryGetComponent(out Xian xian)) return false;
        if (xian.CurrLevel < XianSetting.WeaponFlyLevel) return false;
        if (!actor.hasWeapon() && xian.CurrLevel < XianSetting.CloudFlyLevel) return false;
        return true;
    }

    public static bool StartCultiwayFlight(Actor actor)
    {
        if (!CanStartCultiwayFlight(actor)) return false;

        actor.data.addFlag(ContentActorDataKeys.IsFlying_flag);
        actor.setFlying(true);
        TravelFlightSystem.Start(actor);
        ArtifactVehicleService.SyncFlightRelation(actor);
        ArtifactVehicleService.BoardNearbyPassengers(actor);
        actor.precalcMovementSpeed(true);
        return true;
    }

    /// <summary>原版每拍先清除行为标记。并行行为开始时只读承载身份，阻止坐骑另行觅食、睡觉和寻路。
    /// 外力、伤害与状态更新仍由原版处理，骑手的交战请求由同行系统提交。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.b1_checkUnderForce))]
    private static void Carrying(Actor __instance)
    {
        if (__instance.data != null && RidingSystem.Carrying(__instance.id)) __instance.skipBehaviour();
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(Actor), nameof(Actor.b1_checkUnderForce))]
    private static IEnumerable<CodeInstruction> b1_checkUnderForce_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();

        var idx = list.FindLastIndex(x => x.opcode == OpCodes.Brfalse);
        var ret_label = list[idx].operand;
        list.InsertRange(idx + 1, [
            new(OpCodes.Ldarg_0), new(OpCodes.Call, AccessTools.Method(typeof(PatchAboutFly), nameof(check_is_flying))),
            new(OpCodes.Brtrue, ret_label)
        ]);
        return list;
    }

    /// <summary>在人物更新中排除已接管高度的动作，其他人物继续按原版下落。</summary>
    /// <param name="codes">原版人物更新指令。</param><param name="generator">为跳过下落创建独立目标。</param>
    [HarmonyTranspiler, HarmonyPatch(typeof(Actor), nameof(Actor.updateParallelChecks))]
    private static IEnumerable<CodeInstruction> updateParallelChecks(IEnumerable<CodeInstruction> codes,
        ILGenerator generator)
    {
        var list = codes.ToList();

        var insert_idx = list.FindIndex(x =>
            x.opcode == OpCodes.Ldfld && (x.operand as FieldInfo)?.Name == nameof(ActorAsset.update_z)) - 2;
        var fall_idx = list.FindIndex(x =>
            x.opcode == OpCodes.Callvirt && (x.operand as MethodInfo)?.Name == nameof(Actor.updateFall));
        Label afterFall = generator.DefineLabel();
        list[fall_idx + 1].labels.Add(afterFall);

        list.InsertRange(insert_idx, new[]
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PatchAboutFly), nameof(HandleSpecialFall))),
            new CodeInstruction(OpCodes.Brtrue, afterFall),
        });

        return list;
    }

    /// <summary>原版并行检查只让出高度，远行在本世界的逻辑轮推进。</summary>
    private static bool HandleSpecialFall(Actor actor)
    {
        if (!actor.under_forces && (RidingSystem.HoldsHeight(actor) || Combat.CombatFlight.Active(actor) ||
            ActorActionControl.ControlsHeight(actor.id))) return true;
        if (Skills.ConstructedActorImpulse.UpdateSurface(actor) || Skills.ConstructedActorImpulse.Owns(actor)) return true;
        if (actor.under_forces) return false;
        return check_is_flying(actor) || actor.isFlying() && actor.TryReadExtend(out var owner) &&
            owner.HasComponent<ArtifactVehiclePassenger>();
    }

    /// <summary>其他动作接管身体时，远行不得改写高度或清除速度。</summary>
    internal static bool HeightReserved(Actor actor) =>
        actor.under_forces || RidingSystem.HoldsHeight(actor) || Combat.CombatFlight.Active(actor) ||
        ActorActionControl.ControlsHeight(actor.id) || Skills.ConstructedActorImpulse.Owns(actor) ||
        actor.isFlying() && actor.GetExtend().HasComponent<ArtifactVehiclePassenger>();

    private static bool check_is_flying(Actor actor)
    {
        return actor.isAlive() && actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag);
    }

    public static void StopCultiwayFlight(Actor actor, bool resetHeight)
    {
        if (actor?.data == null) return;
        TravelFlightSystem.Forget(actor);
        actor.data.removeFlag(ContentActorDataKeys.ManualControlledFlight_flag);
        ArtifactVehicleService.ClearFlightRelation(actor);
        if (!actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag)) return;

        actor.data.removeFlag(ContentActorDataKeys.IsFlying_flag);
        bool taken = HeightReserved(actor);
        if (!RidingSystem.HoldsHeight(actor) && !Combat.CombatFlight.Active(actor) &&
            !actor.GetExtend().HasComponent<ArtifactVehiclePassenger>())
            actor.setFlying(actor.asset.flying);
        if (resetHeight && !actor.asset.flying && !taken)
        {
            actor.position_height = 0f;
            actor.velocity = Vector3.zero;
            actor.under_forces = false;
        }

        actor.precalcMovementSpeed(true);
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(Actor), nameof(Actor.precalcMovementSpeed))]
    private static IEnumerable<CodeInstruction> precalcMovementSpeed_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();

        // 原版陆地分支只对有适应标签的格子取倍率。保留液体、飞行、任务和临近目标减速。
        var tag = AccessTools.Field(typeof(TileTypeBase), nameof(TileTypeBase.ignore_walk_multiplier_if_tag));
        var multiplier = AccessTools.Field(typeof(TileTypeBase), nameof(TileTypeBase.walk_multiplier));
        int first = list.FindIndex(code => code.LoadsField(tag));
        int last = list.FindIndex(code => code.LoadsField(multiplier));
        if (first < 0 || last < first) throw new InvalidOperationException("无法定位地形步速计算");
        list.RemoveRange(first, last - first + 1);
        list.InsertRange(first, [
            new(OpCodes.Ldarg_0),
            new(OpCodes.Call, AccessTools.Method(typeof(GroundTravel), nameof(GroundTravel.WalkMultiplier)))
        ]);

        var insert_idx = list.FindIndex(x => x.opcode == OpCodes.Stloc_3) + 1;
        list.InsertRange(insert_idx, [
            new(OpCodes.Ldloc_3),
            new(OpCodes.Ldarg_0),
            new(OpCodes.Call, AccessTools.Method(typeof(PatchAboutFly), nameof(GetTravelMultiplier))),
            new(OpCodes.Mul),
            new(OpCodes.Stloc_3)
        ]);
        return list;
    }

    /// <summary>用对应的速度修正行走或飞行。</summary>
    /// <param name="actor">本轮计算速度的单位。</param>
    private static float GetTravelMultiplier(Actor actor)
    {
        return actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag)
            ? ArtifactVehicleService.ResolveFlightSpeedMultiplier(actor, ContentSetting.FlySpeedMod)
            : Cultiway.Core.Pathfinding.RoadTravelSpeed.MovementModifier(actor);
    }
}
