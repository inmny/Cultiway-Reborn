using System;
using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

internal static partial class PotionEffects
{
    /// <summary>按命中直径缩放范围动画，保留落雷等竖向特效的原始比例。</summary>
    /// <param name="effect">原版特效名称。</param>
    /// <param name="tile">技能落点。</param>
    /// <param name="radius">查找敌人时使用的半径。</param>
    private static void PlayAreaEffect(string effect, WorldTile tile, float radius)
    {
        var visual = EffectsLibrary.spawnAtTile(effect, tile, .2f);
        if (visual == null || visual.sprite_animation?.frames is not { Length: > 0 } frames || frames[0] == null) return;
        float width = frames[0].bounds.size.x;
        if (width > 0) visual.setScale(2f * radius / width);
    }

    /// <summary>先固定本轮目标，命中数不增加扮演次数。</summary>
    private static bool Wave(Actor actor, Actor other, int power, string effect, string status = null,
        float radius = 3, float push = 0, int limit = 6)
    {
        var center = other.current_position;
        var victims = CombatTargeting.EnemiesAround(center, radius, new CombatTargeting.CastEnemies(actor.id, actor.kingdom))
            .Where(t => t != other && PotionWorld.Present(t)).Take(limit - 1).Prepend(other).ToArray();
        PlayAreaEffect(effect, other.current_tile, radius);
        bool done = false;
        foreach (var t in victims)
        {
            if (!PotionWorld.Present(actor)) break;
            if (!PotionWorld.Present(t) || !SkillTargetRelationResolver.IsHostile(actor, t)) continue;
            done |= Hit(actor, t, t == other ? power : power * 2 / 3) > 0;
            if (!PotionWorld.Present(t)) continue;
            if (status != null && !t.hasStatus(status)) done |= t.addStatusEffect(status, 5f);
            if (push == 0) continue;
            var dir = (t.current_position - actor.current_position).normalized;
            t.addForce(dir.x * push, dir.y * push, .6f);
        }
        return done;
    }

    /// <summary>汲取的生命不能超过对手真实失血量。</summary>
    private static bool Drain(Actor a, Actor t, int damage, int divisor = 2)
    {
        int lost = Hit(a, t, damage);
        if (lost > 0 && PotionWorld.Present(a)) SpellOperations.Heal(a, Math.Max(1, lost / divisor));
        return lost > 0;
    }

    /// <summary>在当前战场调动守卫，召唤物不进入特性分配和血脉统计。</summary>
    internal static bool Summoning { get; private set; }

    /// <summary>每人限一名临时随从，到期离场。</summary>
    private static bool Guard(Actor a, Actor t, string species)
    {
        if (a.kingdom == null || !PotionWorld.Present(a) || PotionWorld.Book.Guards.ContainsKey(a.id)) return false;
        Actor guard;
        Summoning = true;
        try { guard = World.world.units.createNewUnit(species, a.current_tile, pSpawnWithItems: false, pAdultAge: true); }
        finally { Summoning = false; }
        if (guard == null) return false;
        guard.setKingdom(a.kingdom);
        PotionWorld.Book.Guards[a.id] = new PotionGuard { Unit = guard.id, Until = PotionWorld.Now + 15 };
        if (species == "wolf") PotionRivalry.Assist(a, guard, t);
        else guard.setAttackTarget(t);
        return true;
    }

    /// <summary>高阶救助只对受伤友军有效，额外保护不能反复刷消化。</summary>
    private static bool Sanctuary(Actor a, Actor t, string key, int power)
    {
        if (SpellOperations.Heal(t, power * (key == "Life3" ? 1 : 4)) <= 0) return false;
        EffectsLibrary.spawnAtTile("fx_hearts", t.current_tile, .75f);
        if (key == "Miracle0") t.addStatusEffect("invincible", 8);
        else
        {
            if (key == "Life3") a.addStatusEffect("slowness", 4);
            foreach (var friend in CombatTargeting.CandidateChunks(t.current_position, 5)
                         .Where(f => PotionWorld.Present(f) && (f.current_position - t.current_position).sqrMagnitude <= 25 &&
                             SkillTargetRelationResolver.IsFriendly(a, f)).Take(10).ToArray())
            {
                if (friend != t) SpellOperations.Heal(friend, power);
                if (key != "Life3") friend.addStatusEffect("shield", key == "Life0" ? 12 : 5);
                if (key == "Life0") friend.finishStatusEffect("poisoned");
            }
        }
        return true;
    }

    /// <summary>直接施放暂时的能力，临时形态不改写身份和外交关系。</summary>
    private static bool Advanced(Actor a, Actor t, string key, int power)
    {
        var p = PotionWorld.Get(a);
        if (p == null) return false;
        double now = PotionWorld.Now;
        switch (key)
        {
            case "Life6":
                if (t.isAnimal()) return t.addStatusEffect("stunned", 6);
                return Guard(a, t, "wolf");
            case "Life5":
                bool animal = t.isAnimal();
                if (Hit(a, t, t.getHealth() * 2L < t.getMaxHealth() ? power * 2 : power) <= 0) return false;
                if (animal && (!t.isAlive() || t.getHealth() <= 0) && PotionWorld.Present(a)) a.addToInventory("meat", 1);
                return true;
            case "Life4": return Drain(a, t, power, 1);
            case "Life3":
            case "Life1":
            case "Life0":
            case "Miracle0": return Sanctuary(a, t, key, power);
            case "Life2": return Wave(a, t, power, "fx_spawn", "slowness", 4, 3);
            case "Beast6":
                if (t.attack_target == a && t.hasStatus("angry")) return false;
                t.setAttackTarget(a);
                t.addStatusEffect("angry", 4);
                a.addStatusEffect("dodge", 3);
                return true;
            case "Beast5":
                int allies = CombatTargeting.CandidateChunks(a.current_position, 4).Count(u => u != a &&
                    PotionWorld.Present(u) && u.kingdom == a.kingdom && (u.current_position - a.current_position).sqrMagnitude < 16);
                return Hit(a, t, power + Math.Min(4, allies) * 10) > 0;
            case "Beast4":
                bool wet = a.current_tile.IsOceanAround();
                if (Hit(a, t, wet ? power * 2 : power) == 0) return false;
                p.HiddenUntil = now + (wet ? 5 : 2);
                return true;
            case "Beast3": return Hit(a, t, power + Math.Min(power, a.getMaxHealth() - a.getHealth())) > 0;
            case "Beast2": return Wave(a, t, power, "fx_boulder_impact", "stunned", 3, 7);
            case "Beast1":
                a.addForce(0, 0, 1.8f);
                return Wave(a, t, power, "fx_fireball_explosion", "burning", 4);
            // 蟹斯拉专用的登场动画会锁住玩家操作，兽王召唤使用普通动画。
            case "Beast0": return Guard(a, t, "bear") | Wave(a, t, power, "fx_spawn", "stunned", 5, 5);
            case "Calamity6": return Wave(a, t, power * 2, "fx_lightning_big", "stunned", 2);
            case "Calamity5": return Wave(a, t, power, "fx_fire_smoke", "poisoned", 4);
            case "Calamity4": return Wave(a, t, power, "fx_boulder_impact", "stunned", 4, 6);
            case "Calamity3": return Wave(a, t, power * 2, "fx_explosion_meteorite", null, 4, 4);
            case "Calamity2": return Wave(a, t, power, "fx_firebomb_explosion", "burning", 5, 4);
            case "Calamity1":
                bool disease = !t.hasTrait("plague") && t.addTrait("plague");
                return Wave(a, t, power, "fx_fire_smoke", "poisoned", 4) || disease;
            case "Calamity0": return Wave(a, t, power * 3, "fx_lightning_big", "burning", 6, 8, 14);
            case "Demon6":
                if (a.getHealth() >= a.getMaxHealth()) return false;
                foreach (string food in new[] { "meat", "wheat", "berries" })
                {
                    if (a.inventory.getResource(food) < 1) continue;
                    a.takeFromInventory(food, 1);
                    return SpellOperations.Heal(a, power * 2) > 0;
                }
                return Drain(a, t, power);
            case "Demon5":
                if (!Drain(a, t, power + (a.hasStatus("rage") ? power : 0), 1)) return false;
                if (PotionWorld.Present(a)) a.addStatusEffect("rage", 15);
                return true;
            case "Demon4": return Wave(a, t, power, "fx_fire_smoke", "poisoned");
            case "Demon3":
                bool shield = t.hasStatus("shield");
                if (shield) t.finishStatusEffect("shield");
                return Hit(a, t, power) > 0 || shield;
            case "Demon2": return Wave(a, t, power, "fx_boulder_impact_water", "frozen", 4);
            case "Demon1": return Wave(a, t, power, "fx_fireball_explosion", "burning", 5);
            case "Demon0": return Guard(a, t, "demon") | Drain(a, t, power * 2, 1);
            case "Chaos6":
                if (a.hasStatus("invincible")) return false;
                return a.addStatusEffect("invincible", 3);
            case "Chaos5": return Guard(a, t, "lil_pumpkin");
            case "Chaos4": return Guard(a, t, "assimilator");
            case "Chaos3":
                if (Hit(a, t, power) <= 0) return false;
                if (PotionWorld.Present(a)) a.addStatusEffect("shield", 6);
                return true;
            case "Chaos2": return Wave(a, t, power, "fx_teleport_singularity", "spell_silence");
            case "Chaos1":
                p.HiddenUntil = now + 6;
                return Wave(a, t, power, "fx_fire_smoke", "slowness", 5);
            case "Chaos0": return Wave(a, t, power * 2, "fx_teleport_singularity", "spell_silence", 6, 4, 14);
            case "Miracle6":
                if (p.HiddenUntil > now) return false;
                if (t.attack_target == a) t.clearAttackTarget();
                p.HiddenUntil = now + 6;
                PotionForms.Wear(p, "ghost", 6);
                return true;
            case "Miracle5":
                if (p.Mask == t.id && p.FormUntil > now) return false;
                PotionForms.Wear(p, t.asset.id, 10, t.id);
                p.HiddenUntil = now + 3;
                return true;
            case "Miracle4":
                var prey = PotionWorld.Get(t);
                bool monster = prey != null && (prey.HasKey((int)Pathway.Beast * 10 + 5) ||
                    prey.HasKey((int)Pathway.Life * 10 + 4)) ||
                    t.asset == Actors.Bloodsucker || t.asset == Actors.Bloodthirsty;
                return Hit(a, t, monster ? power * 3 : power) > 0;
            case "Miracle3": return Hit(a, t, PotionWorld.Has(t) || Cultisyses.HasAnyCultisys(t.GetExtend()) ? power * 3 : power) > 0;
            case "Miracle2":
                var foe = CombatTargeting.EnemiesAround(t.current_position, 4, new CombatTargeting.CastEnemies(a.id, a.kingdom))
                    .FirstOrDefault(u => u != t && PotionWorld.Present(u));
                if (foe == null) return t.addStatusEffect("stunned", 4);
                bool changed = t.attack_target != foe;
                t.setAttackTarget(foe);
                return t.addStatusEffect("angry", 5) || changed && t.attack_target == foe;
            case "Miracle1":
                a.addStatusEffect("caffeinated", 8);
                return Wave(a, t, power, "fx_teleport_singularity", "slowness", 5);
            default: return false;
        }
    }
}
