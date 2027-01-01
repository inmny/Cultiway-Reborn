using System;
using System.Linq;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core;
using Cultiway.Content.Visuals.PixelFx;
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

    /// <summary>同一份落区供瞄准、战术选招、伤害和地面反馈读取。上限含首目标。</summary>
    internal record struct Area(string Effect, string Status = null, float Radius = 3,
        float Push = 0, int Limit = 6, float Cone = -1, int Scale = 1, bool Burst = false);

    /// <summary>无范围作用的单体能力不产生额外落区。</summary>
    internal static Area Pattern(string key) => key switch
    {
        "Life2" => new("fx_spawn", "slowness", 4, 3),
        "Beast2" => new("fx_boulder_impact", "stunned", 3, 7),
        "Beast1" => new("fx_fireball_explosion", "burning", 4),
        "Beast0" => new("fx_spawn", "stunned", 5, 5),
        "Calamity6" => new("fx_lightning_big", "stunned", 2, Scale: 2),
        "Calamity5" => new("fx_fire_smoke", "poisoned", 4),
        "Calamity4" => new("fx_boulder_impact", "stunned", 4, 6),
        "Calamity3" => new("fx_explosion_meteorite", null, 4, 4, Scale: 2),
        "Calamity2" => new("fx_firebomb_explosion", "burning", 5, 4),
        "Calamity1" => new("fx_fire_smoke", "poisoned", 4),
        "Calamity0" => new("fx_lightning_big", "burning", 6, 8, 14, Scale: 3),
        "Demon4" => new("fx_fire_smoke", "poisoned"),
        "Demon2" => new("fx_boulder_impact_water", "frozen", 4),
        "Demon1" => new("fx_fireball_explosion", "burning", 5),
        "Chaos2" => new("fx_teleport_singularity", "spell_silence"),
        "Chaos1" => new("fx_fire_smoke", "slowness", 5),
        "Chaos0" => new("fx_teleport_singularity", "spell_silence", 6, 4, 14, Scale: 2),
        "Miracle1" => new("fx_teleport_singularity", "slowness", 5),
        "Life0" or "Life1" or "Life3" => new("fx_hearts", Radius: 5, Limit: 10),
        "Chaos9" => new("fx_explosion_small", Radius: 2.5f, Limit: 3, Burst: true),
        "Chaos8" => new(null, Radius: 2.5f, Push: 4, Limit: 5, Cone: .8f, Burst: true),
        "Calamity8" => new(null, "slowness", 2.5f, 4, 3, Burst: true),
        _ => default
    };

    /// <summary>两个战场使用同样的投影和开角。只有当前战场提供的脚点可以参与。</summary>
    private static bool Covers(Area area, Vector2 source, Vector2 center, Vector2 point)
    {
        var volume = new SpellVolume(center, new Vector3(area.Radius, area.Radius, .1f), Vector2.right, true);
        return GroundCoverageV4.Contains(volume, point, 0) &&
            (area.Cone < 0 || Vector2.Dot((center - source).normalized, (point - source).normalized) >= area.Cone);
    }

    /// <summary>只开放能够用战场身体完整结算的攻击，世界采集与人口操作仍要求实际到场。</summary>
    internal static bool Spatial(string key) => key is "Calamity9" or "Calamity7" or "Demon7" or "Beast8" ||
        Pattern(key).Radius > 0 && !PotionAbilities.Friendly(key) && key is not ("Beast0" or "Calamity1");

    /// <summary>洞天以所属场地和本地身份提交伤害、状态与推力，不取主地图入口坐标。</summary>
    internal static bool ApplyLocal(BattleOrder order, string key, int power)
    {
        var scene = order.Scene;
        var source = order.Source;
        var target = order.Target;
        var area = Pattern(key);
        var point = target.Foot;
        double now = scene.Time;
        if (key is "Demon7" or "Beast8")
        {
            string control = key == "Demon7" ? "stunned" : "poisoned";
            if (target.Has(control, now)) return false;
            target.Apply(control, now, key == "Demon7" ? 3 : 6);
            return true;
        }

        bool burst = area.Burst;
        string status = key == "Calamity9" ? "burning" : key == "Calamity7" ? "frozen" : area.Status;
        bool spread = burst && status == "slowness" && target.Has("burning", now);
        var victims = area.Radius <= 0 ? new[] { target } : scene.Fighters
            .Where(f => f != target && f.Alive && !source.Allied(f) && Covers(area, source.Foot, point, f.Foot))
            .OrderBy(f => (f.Foot - point).sqrMagnitude).ThenBy(f => f.Id)
            .Take(area.Limit - 1).Prepend(target).ToArray();
        bool changed = false;
        int amount = area.Radius > 0 ? power * area.Scale : power;
        if (key == "Chaos9") amount += 5;
        var element = status switch
        {
            "burning" => ElementComposition.Static.Fire,
            "frozen" => ElementComposition.Static.Ice,
            "poisoned" => ElementComposition.Static.Poison,
            "slowness" => ElementComposition.Static.Wind,
            _ => ElementComposition.Static.Earth
        };
        foreach (var victim in victims)
        {
            if (!source.Alive || !scene.Owns(source)) break;
            if (!scene.Owns(victim) || !victim.Alive || source.Allied(victim)) continue;
            int damage = victim == target ? amount : burst ? amount / 2 : amount * 2 / 3;
            var impact = WorldSpellCast.ResolveLocal(scene, victim, damage, element, source.Power, victim.Foot, source);
            changed |= impact.HealthLost > 0 || impact.ShieldAbsorbed > 0;
            if (!victim.Alive) continue;
            string mark = !burst || victim == target ? status : spread ? "burning" : null;
            if (mark != null && !victim.Has(mark, now))
            {
                victim.Apply(mark, now, burst ? 3 : area.Radius > 0 ? 5 : 4);
                changed = true;
            }
            if (area.Push <= 0 || burst && (victim != target || !changed)) continue;
            victim.Push(now, ((Vector2)(victim.Foot - source.Foot)).normalized * area.Push, .6f, .35f);
            changed = true;
        }
        if (changed && key == "Chaos1") PotionWorld.Get(source.Person).HiddenUntil = now + 6;
        if (changed && key == "Miracle1") source.Apply("caffeinated", now, 8);
        if (changed && key == "Beast1") source.Push(now, Vector2.zero, 1.8f, .35f);
        return changed;
    }

    /// <summary>先按真实半径、夹角和阵营取候选，再按距离与编号打破平局。</summary>
    internal static Actor[] Contacts(Actor actor, Actor other, string key)
    {
        var area = Pattern(key);
        var center = other.current_position;
        bool allies = PotionAbilities.Friendly(key);
        return CombatTargeting.CandidateChunks(center, area.Radius)
            .Where(t => t != other && PotionWorld.Present(t) &&
                Covers(area, actor.current_position, center, t.current_position) &&
                (allies ? SkillTargetRelationResolver.IsFriendly(actor, t) : SkillTargetRelationResolver.IsHostile(actor, t)))
            .OrderBy(t => (t.current_position - center).sqrMagnitude).ThenBy(t => t.id)
            .Take(area.Limit - 1).Prepend(other).ToArray();
    }

    /// <summary>接触后仅在发生作用的地点绘制地表反应。</summary>
    private static bool Wave(Actor actor, Actor other, int power, string key)
    {
        var area = Pattern(key);
        power *= area.Scale;
        var tile = other.current_tile;
        var point = other.current_position;
        var source = actor.current_position;
        bool done = false;
        foreach (var t in Contacts(actor, other, key))
        {
            if (!PotionWorld.Present(actor)) break;
            if (!PotionWorld.Present(t) || !SkillTargetRelationResolver.IsHostile(actor, t)) continue;
            done |= Hit(actor, t, t == other ? power : power * 2 / 3) > 0;
            if (!PotionWorld.Present(t)) continue;
            if (area.Status != null && !t.hasStatus(area.Status)) done |= t.addStatusEffect(area.Status, 5f);
            if (area.Push <= 0) continue;
            var dir = (t.current_position - source).normalized;
            t.addForce(dir.x * area.Push, dir.y * area.Push, .6f);
            done = true;
        }
        if (!done) return false;
        PlayAreaEffect(area.Effect, tile, area.Radius);
        if (area.Push > 0)
        {
            var contact = new SpellEvent(SpellEventKind.Ground, point, direction: (point - source).normalized);
            var marks = GroundImpactMarks.Wave | (area.Push >= 6
                ? GroundImpactMarks.Fractures | GroundImpactMarks.Debris : GroundImpactMarks.Dust);
            GroundImpactDrawing.Play(contact, Vector2.one * area.Radius, marks, unchecked((int)actor.id));
        }
        return true;
    }

    /// <summary>吸取只按实际受伤量计算。</summary>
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
            foreach (var friend in Contacts(a, t, key))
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
            case "Life2": return Wave(a, t, power, key);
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
            case "Beast2": return Wave(a, t, power, key);
            case "Beast1":
                a.addForce(0, 0, 1.8f);
                return Wave(a, t, power, key);
            // 蟹斯拉专用的登场动画会锁住玩家操作，兽王召唤使用普通动画。
            case "Beast0": return Guard(a, t, "bear") | Wave(a, t, power, key);
            case "Calamity6": return Wave(a, t, power, key);
            case "Calamity5": return Wave(a, t, power, key);
            case "Calamity4": return Wave(a, t, power, key);
            case "Calamity3": return Wave(a, t, power, key);
            case "Calamity2": return Wave(a, t, power, key);
            case "Calamity1":
                bool disease = !t.hasTrait("plague") && t.addTrait("plague");
                return Wave(a, t, power, key) || disease;
            case "Calamity0": return Wave(a, t, power, key);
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
            case "Demon4": return Wave(a, t, power, key);
            case "Demon3":
                bool shield = t.hasStatus("shield");
                if (shield) t.finishStatusEffect("shield");
                return Hit(a, t, power) > 0 || shield;
            case "Demon2": return Wave(a, t, power, key);
            case "Demon1": return Wave(a, t, power, key);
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
            case "Chaos2": return Wave(a, t, power, key);
            case "Chaos1":
                if (!Wave(a, t, power, key)) return false;
                p.HiddenUntil = now + 6;
                return true;
            case "Chaos0": return Wave(a, t, power, key);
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
                if (!Wave(a, t, power, key)) return false;
                a.addStatusEffect("caffeinated", 8);
                return true;
            default: return false;
        }
    }
}
