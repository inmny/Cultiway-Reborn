using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.SpiritVeins;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>生境保存的实际食物。地貌面积和生机决定补充，按营养缺口分配。</summary>
    private static void Feed(SubWorldRuntime space)
    {
        var layer = space.Layer;
        var plan = layer.Layout;
        int size = plan.Size;
        var forage = layer.Forage ??= new float[plan.Parts.Length];
        float area = 0;
        for (int i = 0; i < plan.Parts.Length; i++)
        {
            float beds = global::Cultiway.Content.SubWorlds.Habitat.Capacity(plan, i);
            area += beds;
            forage[i] = Mathf.Min(beds * 3, forage[i] + beds * .11f);
        }
        layer.Capacity = Mathf.Max(2, Mathf.RoundToInt(area));
        var animals = space.Animals.OrderBy(pair => pair.Key).ToArray();
        for (int n = 0; n < animals.Length; n++)
        {
            var pair = animals[(n + layer.Months) % animals.Length];
            if (!space.TryGetActor(pair.Key, out var entity)) continue;
            var activity = pair.Value;
            var resident = entity.GetComponent<SubWorldActor>();
            var tile = entity.GetComponent<SubWorldMovement>().CurrentTileIndex;
            int i = Habitat(space, tile);
            var climate = new WonderEnvironment(plan.Composition, i);
            var asset = AssetManager.actor_library.get(resident.ActorAssetId);
            var actor = resident.SourceActorId > 0 ? World.world.units.get(resident.SourceActorId) : null;
            float poison = asset.traits?.Contains("poison_immune") == true || actor?.hasTrait("poison_immune") == true
                ? 0 : climate.Poison;
            bool hunter = Core.ActorAI.Wildlife.Hunts(asset, actor);
            activity.AgeMonths++;
            if (activity.AgeMonths == 24) layer.Matured++;
            if (activity.RestMonths > 0) activity.RestMonths--;
            activity.Nutrition -= .052f + .12f * poison;
            int cost = global::Cultiway.Content.SubWorlds.Habitat.Cost(asset);
            float portion = Mathf.Min(hunter ? .044f : .095f, Mathf.Min(forage[i] / cost, 1 - activity.Nutrition));
            activity.Nutrition += portion;
            forage[i] -= portion * cost;
            if (hunter && activity.Nutrition < .6f && activity.AgeMonths >= 24)
            {
                foreach (var prey in animals)
                {
                    if (!space.TryGetActor(prey.Key, out var animal)) continue;
                    var victim = animal.GetComponent<SubWorldActor>();
                    if (victim.SourceActorId != 0 || victim.ActorAssetId == resident.ActorAssetId) continue;
                    int there = animal.GetComponent<SubWorldMovement>().CurrentTileIndex;
                    if (Habitat(space, there) != i) continue;
                    var range = (space.GetTileCenter(there) - space.GetTileCenter(tile)).sqrMagnitude;
                    if (range > 3f) { activity.Home = there; break; }
                    space.RemoveActor(animal);
                    layer.Hunts++;
                    layer.Deaths++;
                    activity.Nutrition = 1;
                    break;
                }
            }
            // 原版有些物种由亚种赋予寿限，资产上的零表示尚未生成亚种寿限。
            float lifespan = asset.base_stats["lifespan"];
            if (lifespan <= 0) lifespan = 24 + RegionLayout.Fork(space.Seed, (int)pair.Key) % 18;
            if (activity.Nutrition <= 0 || resident.SourceActorId == 0 && activity.AgeMonths > 12 * lifespan)
            {
                if (actor != null && actor.isAlive())
                {
                    // 正式身份沿用伤害、死亡和撤离回执，保留器官和契约的处理机会。
                    var harm = new Core.ElementComposition(earth:1f);
                    actor.GetExtend().ResolveHit(Mathf.Max(1, actor.data.health * .15f), ref harm, null, AttackType.Other, false, null);
                    if (actor.data != null && actor.isAlive() && actor.data.health > 0) continue;
                    ModClass.I.SubWorldManager.ReleaseFallen(resident.SourceActorId);
                }
                else space.RemoveActor(entity);
                layer.Deaths++;
                forage[i] += .25f;
                continue;
            }
            if (activity.Nutrition > .48f && poison < .5f || layer.Months % 3 != 0) continue;
            float best = forage[i] - 2 * poison;
            int destination = activity.Home;
            foreach (var source in space.Resources)
            {
                int region = source.Value.Region - 1;
                if ((uint)region >= forage.Length || region == i) continue;
                var other = new WonderEnvironment(plan.Composition, region);
                float score = forage[region] - 2 * other.Poison;
                if (score < best + .1f || !space.TryGetUseTile(source.Key, out int landing)) continue;
                best = score;
                destination = landing;
            }
            if (destination == activity.Home) continue;
            activity.Home = destination;
            activity.NextAt = space.Clock.LocalTime;
            layer.Migrations++;
        }
    }

    /// <summary>地表取样、动物和资源共享同一分区。</summary>
    private static int Habitat(SubWorldRuntime space, int tile)
    {
        var layout = space.Layer.Layout;
        int center = layout.Size / 2;
        return WonderField.Nearest(layout, (space.Grid.GetX(tile) - center) / (center - 4f),
            (space.Grid.GetY(tile) - center) / (center - 4f));
    }

    /// <summary>先按双方相同的条件建候选，再对同物种选择近亲以外的伴侣。成功后才扣营养。</summary>
    private static void Breed(SubWorldManager manager, SubWorldRuntime space)
    {
        var layer = space.Layer;
        if (layer.Months % 12 != 0) return;
        int occupied = 0;
        var pool = new List<(SubWorldActor Resident, SubWorldAnimalActivity Life, int Tile)>();
        foreach (var pair in space.Animals.OrderBy(p => RegionLayout.Fork(space.Seed ^ layer.Months, p.Value.Home)).ThenBy(p=>p.Key))
        {
            var life = pair.Value;
            if (!space.TryGetActor(pair.Key, out var entity)) continue;
            var resident = entity.GetComponent<SubWorldActor>();
            occupied += global::Cultiway.Content.SubWorlds.Habitat.Cost(AssetManager.actor_library.get(resident.ActorAssetId));
            if (life.RestMonths > 0 || life.AgeMonths < 24) continue;
            if (resident.SourceActorId > 0)
            {
                var actor = World.world.units.get(resident.SourceActorId);
                if (actor == null || !actor.isAlive() || actor.isBaby() || !actor.canProduceBabies()) continue;
            }
            if (life.Nutrition < .54f) { layer.Hungry++; continue; }
            life.RememberOrigin(space.InstanceId, pair.Key);
            pool.Add((resident, life, entity.GetComponent<SubWorldMovement>().CurrentTileIndex));
        }
        for (int i = 0; i < pool.Count; i++)
        {
            var a = pool[i];
            if (a.Life.RestMonths > 0) continue;
            int choice = -1;
            float nearest = float.MaxValue;
            for (int j = i + 1; j < pool.Count; j++)
            {
                var b = pool[j];
                if (b.Life.RestMonths > 0 || a.Resident.ActorAssetId != b.Resident.ActorAssetId ||
                    a.Life.Related(b.Life)) continue;
                float distance = (space.GetTileCenter(a.Tile) - space.GetTileCenter(b.Tile)).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                choice = j;
            }
            if (choice < 0) { layer.Unpaired++; continue; }
            var mate = pool[choice];
            layer.PairAttempts++;
            int cost = global::Cultiway.Content.SubWorlds.Habitat.Cost(AssetManager.actor_library.get(a.Resident.ActorAssetId));
            if (occupied + cost > layer.Capacity) { layer.TooFull++; continue; }
            if (!manager.Offspring(space, a.Tile, a.Resident, mate.Resident)) continue;
            a.Life.RestMonths = mate.Life.RestMonths = 24;
            a.Life.Nutrition -= .28f;
            mate.Life.Nutrition -= .28f;
            occupied += cost;
            layer.Births++;
        }
    }
}
