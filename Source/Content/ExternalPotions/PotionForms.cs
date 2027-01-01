using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

/// <summary>形态只更换地图外形，持续时间结束便沿用本人的服饰、职业及动画。</summary>
internal static class PotionForms
{
    /// <summary>使用游戏已加载的动物行走帧。</summary>
    private static readonly string[] Beasts = { "dragon", "dragon", "rhino", "bear", "crocodile", "wolf", "monkey", "cat", "snake", "rat" };
    /// <summary>按物种共享行走帧。</summary>
    private static readonly Dictionary<string, Sprite[]> Frames = new();

    /// <summary>同一时刻只有一个外形，不写回原版物种。</summary>
    internal static void Wear(Drinker p, string species, double seconds, long mask = 0, double? now = null)
    {
        p.Mask = mask;
        p.Form = species;
        p.FormUntil = (now ?? PotionWorld.Now) + seconds;
    }

    /// <summary>仅有效施法触发变形。</summary>
    internal static void Cast(Drinker p, Pathway path, int rank, double now)
    {
        if (path == Pathway.Beast) Wear(p, Beasts[rank], 6, now: now);
        if (path == Pathway.Demon) Wear(p, "demon", 5, now: now);
        if (path == Pathway.Chaos && rank is 7 or 6 or 5 or 4 or 3 or 2)
            Wear(p, rank switch { 7 => "zombie", 6 => "skeleton", 5 => "lil_pumpkin", 4 => "assimilator",
                3 => "tumor_monster_unit", _ => "bioblob" }, 6, now: now);
        if (path == Pathway.Life && rank <= 3) Wear(p, "druid", 8, now: now);
        if (path == Pathway.Calamity && rank == 7) Wear(p, "cold_one", 5, now: now);
    }

    /// <summary>人物变装取目标原始帧，不递归进入外观合成。</summary>
    internal static Sprite Render(Actor owner)
    {
        var p = PotionWorld.Get(owner);
        if (p?.Form == null || p.FormUntil <= PotionWorld.TimeOf(owner)) return null;
        if (p.Mask > 0)
        {
            var model = World.world.units.get(p.Mask);
            return model != null && model != owner && model.isAlive() &&
                FormationSpace.Together(owner, model, out _, out _, out _) ? model.calculateMainSprite() : null;
        }
        if (!Frames.TryGetValue(p.Form, out var sprites))
        {
            var asset = AssetManager.actor_library.get(p.Form);
            string path = asset?.texture_asset?.texture_path_main;
            if (string.IsNullOrEmpty(path)) return null;
            var all = SpriteTextureLoader.getSpriteList(path, true);
            if (all == null || all.Length == 0) return null;
            var walks = Array.FindAll(all, sprite => sprite != null && sprite.name.StartsWith("walk_", StringComparison.Ordinal));
            sprites = Frames[p.Form] = walks.Length > 0 ? walks : new[] { all[0] };
        }
        return sprites[(int)(PotionWorld.TimeOf(owner) * 5 % sprites.Length)];
    }

    /// <summary>先转移确实存在的一枚钱币或食物，空手目标不凭空生成战利品。</summary>
    internal static bool Steal(Actor actor, Actor other)
    {
        if (other.money > 0 && actor.money < 99999)
        {
            other.spendMoney(1);
            actor.addMoney(1);
            return true;
        }
        foreach (string food in new[] { "berries", "wheat", "meat" })
        {
            if (other.inventory.getResource(food) < 1) continue;
            other.takeFromInventory(food, 1);
            actor.addToInventory(food, 1);
            return true;
        }
        return false;
    }
}
