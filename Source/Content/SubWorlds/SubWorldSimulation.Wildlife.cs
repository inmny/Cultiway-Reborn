using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.SpiritVeins;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Progression;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>真实到账的生境供养支持启灵与成长，未启灵的动物只保存原有活动和积累。</summary>
    internal static void SustainAnimals(SubWorldManager manager, SubWorldRuntime space, float paid)
    {
        var layer = space.Layer;
        if (layer == null || space.Clock.IsPaused || space.Animals.Count == 0 || paid <= 0) return;
        var plan = layer.Layout;
        int capacity = plan.Composition.Nodes.Length;
        int living = space.Animals.Count(pair => space.TryGetActor(pair.Key, out var e) &&
            e.GetComponent<SubWorldActor>().SourceActorId > 0);
        float share = paid / space.Animals.Count;
        var residents = space.Animals.ToArray();
        foreach (var pair in residents)
        {
            if (!space.TryGetActor(pair.Key, out var entity)) continue;
            var movement = entity.GetComponent<SubWorldMovement>();
            int tile = movement.CurrentTileIndex;
            int center = plan.Size / 2;
            int part = WonderField.Nearest(plan, (space.Grid.GetX(tile) - center) / (center - 4f),
                (space.Grid.GetY(tile) - center) / (center - 4f));
            var climate = new WonderEnvironment(plan.Composition, part);
            var resident = entity.GetComponent<SubWorldActor>();
            var state = pair.Value;
            float food = Mathf.Clamp01(share * 100) * (.4f + climate.Growth + climate.Spirit) * (1 - .5f * climate.Poison);
            if (resident.SourceActorId == 0)
            {
                if (!YaoSetting.AwakeningSpeciesIds.Contains(resident.ActorAssetId)) continue;
                state.Exposure += YaoSetting.ExposureMaxGainPerEvaluation * food;
                if (state.Exposure < YaoSetting.AwakeningMinScore || living >= capacity) continue;
                if (manager.Awaken(space, entity, state.Exposure))
                {
                    living++;
                    layer.Awakened++;
                }
                continue;
            }
            var beast = World.world.units.get(resident.SourceActorId);
            if (beast == null || !beast.isAlive() || !beast.TryGetExtend(out var owner) || !owner.HasCultisys<Yao>()) continue;
            ref var yao = ref owner.GetCultisys<Yao>();
            YaoResourceService.Gain(owner, ref yao, food);
            if (Cultisyses.Yao.CanScheduleProgression(owner))
            {
                if (yao.CurrLevel >= 2)
                {
                    // 渡劫需要真实的天空与落雷，沿安全出口回地表继续。
                    if (space.TryWithdraw(pair.Key)) space.Animals.Remove(pair.Key);
                    continue;
                }
                var result = Cultisyses.Yao.TryAdvanceNaturally(owner);
                if (result.Code is ProgressionResultCode.MinorAdvanced or ProgressionResultCode.MajorAdvanced)
                {
                    layer.Improvements++;
                    beast.setStatsDirty();
                    beast.updateStats();
                }
            }
            // 一对亲代每年只尝试一次补群，亲代双方都必须在同一空间。
            if (layer.Months % 12 != 0 || space.Animals.Count >= plan.Parts.Length * 3 || food < .25f) continue;
            foreach (var other in residents)
            {
                if (other.Key >= pair.Key || !space.TryGetActor(other.Key, out var mate)) continue;
                var partner = mate.GetComponent<SubWorldActor>();
                if (partner.SourceActorId == 0 || partner.ActorAssetId != resident.ActorAssetId) continue;
                var second = World.world.units.get(partner.SourceActorId);
                if (second == null || !second.isAlive() || second.isBaby() || beast.isBaby()) continue;
                if (manager.Offspring(space, tile, beast, second)) layer.Births++;
                break;
            }
        }
    }
}
