using strings;
using System;
using System.Collections.Generic;
using Cultiway.Content.SpiritVeins;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds.Generation;
using UnityEngine;

namespace Cultiway.Content.SubWorlds;

/// <summary>一个部件能供养的动物。地貌面积、食性与个体大小统一折算为食物份额。</summary>
internal static class Habitat
{
    internal static float Capacity(RegionLayout plan, int i)
    {
        var climate = new WonderEnvironment(plan.Composition, i);
        float radius = plan.Parts[i].Radius * (plan.Size / 2 - 4);
        return radius * radius / 18f * (.45f + climate.Growth + .35f * climate.Water);
    }

    /// <summary>同一物种在初始投放、日常取食与繁衍时用同一价格。大型猎食者保留更大的领地。</summary>
    internal static int Cost(ActorAsset asset)
    {
        if (asset == null) return 1;
        int size = Math.Max(0, (int)asset.actor_size - (int)ActorSize.S11_Sheep);
        return 1 + size * size / 6 + (Wildlife.Hunts(asset, null) ? 1 : 0) +
               (asset.special ? 2 : 0) + (int)Math.Min(8, Math.Max(0, asset.base_stats[S.damage]) / 30);
    }

    /// <summary>按本地生物群落选择，丰饶地区另有少量跨生境来客。启灵资格只用于启灵。</summary>
    internal static string Choose(IReadOnlyList<string> native, int capacity, System.Random random)
    {
        string choice = null;
        double weight = 0;
        void Offer(ActorAsset a, double affinity)
        {
            if (a == null || a.civ || !a.has_sprite_renderer || a.force_ocean_creature || a.is_boat) return;
            int cost = Cost(a);
            if (cost > capacity) return;
            double chance = affinity / cost;
            weight += chance;
            if (random.NextDouble() * weight < chance) choice = a.id;
        }
        foreach (string key in native) Offer(AssetManager.actor_library.get(key), 1);
        if (choice == null || random.Next(8) == 0)
            foreach (var a in AssetManager.actor_library.list)
                if (a.default_animal || a.special && a.actor_size >= ActorSize.S15_Bear &&
                    a.resources_given?.Exists(x => x.id == "meat") == true)
                    Offer(a, .03);
        return choice;
    }
}
