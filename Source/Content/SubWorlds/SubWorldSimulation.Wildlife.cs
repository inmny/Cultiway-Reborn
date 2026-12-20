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
        if (layer == null || space.Clock.IsPaused || space.Animals.Count == 0) return;
        var plan = layer.Layout;
        Feed(space);
        if (space.Animals.Count == 0) return;
        Breed(manager, space);
        int capacity = Mathf.Max(plan.Composition.Nodes.Length, Mathf.CeilToInt(layer.Capacity * .35f));
        int living = space.Animals.Count(pair => space.TryGetActor(pair.Key, out var e) &&
            e.GetComponent<SubWorldActor>().SourceActorId > 0 &&
            World.world.units.get(e.GetComponent<SubWorldActor>().SourceActorId)?.GetExtend().HasCultisys<Yao>() == true);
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
            var beast = resident.SourceActorId > 0 ? World.world.units.get(resident.SourceActorId) : null;
            if (beast == null || !beast.GetExtend().HasCultisys<Yao>())
            {
                if (state.AgeMonths < 24 || beast?.isBaby() == true || !YaoSetting.AwakeningSpeciesIds.Contains(resident.ActorAssetId)) continue;
                // 暴露取当地已付供给比例。妖力恢复与启灵分别按自己的上限计算。
                state.Exposure += YaoSetting.ExposureMaxGainPerEvaluation * Mathf.Clamp01(food / (.002f * 100));
                if (state.Exposure < YaoSetting.AwakeningMinScore || living >= capacity) continue;
                if (manager.Awaken(space, entity, state.Exposure))
                {
                    living++;
                    layer.Awakened++;
                }
                continue;
            }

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
        }
    }
}
