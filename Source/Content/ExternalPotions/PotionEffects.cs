using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Combat;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.FamilyFarming;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

/// <summary>首批魔药使用现有作物、状态和伤害规则，以实际变化作为消化依据。</summary>
internal static partial class PotionEffects
{
    private const string GrowthMark = "cw.potion.grown";

    /// <summary>每株只接受一次催生，不替换作物，也不改收获时令。</summary>
    internal static bool CanGrow(Actor actor, WorldTile tile)
    {
        var crop = tile?.building;
        if (crop?.asset.wheat != true || PotionWorld.Get(actor)?.Wild != true &&
            (actor.city == null || tile.zone?.city != actor.city) ||
            !crop.isUsable() || crop.component_wheat == null || crop.component_wheat.isMaxLevel()) return false;
        crop.data.get(GrowthMark, out bool used, false);
        return !used;
    }

    private static WorldTile Tile(Vector3 pos) => World.world.GetTile(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));

    /// <summary>疫医优先处理异常状态，也能给重伤者急救。</summary>
    internal static bool NeedsCare(Actor other, int rank) => other.isAlive() && other.getHealth() > 0 &&
        (rank == 8 ? other.getHealth() < other.getMaxHealth() :
        other.hasStatus("poisoned") || other.hasStatus("burning") || other.getHealth() * 2L < other.getMaxHealth());

    /// <summary>玩家和自动行动共同检查实际对象、阵营和可用条件。</summary>
    internal static bool Valid(Actor actor, string key, in ActiveAbilityTarget target)
    {
        if (key == "Life9") return CanGrow(actor, Tile(target.Position));
        if (target.Object == null || target.Object.isRekt() || !target.Object.isActor()) return false;
        var other = target.Object.a;
        if (!PotionWorld.Present(other)) return false;
        if (key == "Miracle7")
            return other != actor && other.asset.civ && other.isFighting() && !actor.isFighting() &&
                !ControllableUnit.isControllingUnit(other) && other.asset.can_be_moved_by_powers &&
                other.getHealth() > 0 && other.getHealth() * 2L < other.getMaxHealth() &&
                (actor.current_position - other.current_position).sqrMagnitude >= 9 &&
                SkillTargetRelationResolver.IsFriendly(actor, other);
        if (key is "Life3" or "Life1" or "Life0" or "Miracle0")
            return SkillTargetRelationResolver.IsFriendly(actor, other) && other.getHealth() < other.getMaxHealth();
        if (key is "Life8" or "Life7")
            return SkillTargetRelationResolver.IsFriendly(actor, other) && NeedsCare(other, key == "Life8" ? 8 : 7);
        // 附身抚兽也能安抚中立野兽，不伤及同伴，不改变自动战斗的选敌规则。
        if (key == "Life6" && ControllableUnit.isControllingUnit(actor))
        {
            if (other.isAnimal())
                return other != actor && !other.hasStatus("stunned") && other.asset.can_be_killed_by_stuff &&
                       other.ai.action?.special_prevent_can_be_attacked != true &&
                       !SkillTargetRelationResolver.IsFriendly(actor, other);
            if (actor.kingdom == null || PotionWorld.Book.Guards.ContainsKey(actor.id)) return false;
        }
        if (!SkillTargetRelationResolver.IsHostile(actor, other)) return false;
        return key switch
        {
            "Miracle9" => other.isAnimal() && !other.hasStatus("stunned"),
            "Miracle8" => actor.getAge() > Math.Max(18, actor.subspecies?.age_adult ?? 0) &&
                other.getAge() < int.MaxValue && other.data.age_overgrowth < int.MaxValue && !other.isBaby(),
            "Beast8" => !other.hasStatus("poisoned"),
            "Demon7" => !other.hasStatus("stunned"),
            _ => true
        };
    }

    /// <summary>松手时逐株复核，只有确实生长的作物才计数。整批共用一次施法。</summary>
    /// <param name="actor">施法者。</param>
    /// <param name="crops">本次选中的作物。</param>
    /// <param name="range">人物到作物的最大距离。</param>
    internal static int GrowBatch(Actor actor, IReadOnlyList<BaseSimObject> crops, float range)
    {
        int count = 0;
        foreach (var item in crops)
        {
            if (item is not Building crop || crop.isRekt()) continue;
            var tile = crop.current_tile;
            if (tile?.building != crop || !WithinReach(actor, tile, range) || !CanGrow(actor, tile) || !Grow(crop)) continue;
            count++;
            EffectsLibrary.spawnAtTile("fx_building_sparkle", tile, .15f);
        }
        return count;
    }

    /// <summary>按作物所在格的中心计算距离。</summary>
    internal static bool WithinReach(Actor actor, WorldTile tile, float range) =>
        (new Vector2(tile.x + .5f, tile.y + .5f) - actor.current_position).sqrMagnitude <= range * range;

    /// <summary>普通作物生长一级，季节作物增加一个月龄。</summary>
    private static bool Grow(Building crop)
    {
        var wheat = crop.component_wheat;
        if (FamilyCropCalendar.Season(crop) != 0 && !FamilyCropCalendar.Update(crop))
        {
            if (wheat.isMaxLevel()) return false;
            crop.data.get("cw.farm.age", out int age, 0);
            crop.data.set("cw.farm.age", age + 1);
            FamilyCropCalendar.Update(crop);
        }
        else
        {
            wheat._current_level++;
            wheat.checkSprite();
        }
        crop.data.set(GrowthMark, true);
        return true;
    }

    /// <summary>读取本击实际伤害，吸取和击中追加效果均以此为限。</summary>
    private static int Hit(Actor actor, Actor other, int power)
    {
        int before = other.getHealth();
        // 只同步本次命中的目标，伤害仍经过护盾、闪避、减伤和免疫。
        using (DamageResolutionContext.Enter(DamageOrigin.Primary, immediateTarget: other.id))
            other.getHit(power, true, AttackType.Other, actor, false);
        return other.isRekt() ? before : Math.Max(0, before - Math.Max(0, other.getHealth()));
    }

    /// <summary>先取得范围内有限个敌人，再处理伤害，避免遍历中修改目标集合。</summary>
    private static bool Burst(Actor actor, Actor other, int power, string key)
    {
        const float radius = 2.5f;
        Vector2 direction = (other.current_position - actor.current_position).normalized;
        bool shotgun = key == "Chaos8";
        var targets = CombatTargeting.EnemiesAround(other.current_position, radius,
            new CombatTargeting.CastEnemies(actor.id, actor.kingdom)).Where(t => t != other && PotionWorld.Present(t))
            .Where(t => !shotgun || Vector2.Dot(direction, (t.current_position - actor.current_position).normalized) >= 0.8f)
            .Take(shotgun ? 4 : 2).ToArray();
        bool wind = key == "Calamity8", spread = wind && other.hasStatus("burning");
        if (key == "Chaos9") PlayAreaEffect("fx_explosion_small", other.current_tile, radius);
        bool changed = Hit(actor, other, power) > 0;
        if (wind && PotionWorld.Present(other)) changed |= other.addStatusEffect("slowness", 3f);
        if ((wind || shotgun) && changed && PotionWorld.Present(other))
            other.addForce(direction.x * 4, direction.y * 4, wind ? 2f : 1f);
        foreach (var extra in targets)
        {
            if (!PotionWorld.Present(actor)) break;
            if (!PotionWorld.Present(extra) || !SkillTargetRelationResolver.IsHostile(actor, extra)) continue;
            changed |= Hit(actor, extra, power / 2) > 0;
            if (spread && PotionWorld.Present(extra)) changed |= extra.addStatusEffect("burning", 3f);
        }
        return changed;
    }

    /// <summary>窃取一年实际年龄，不修改出生时间，也不能把使用者变回幼年。</summary>
    private static bool StealYear(Actor actor, Actor other)
    {
        actor.data.age_overgrowth--;
        other.data.age_overgrowth++;
        actor.setStatsDirty();
        other.setStatsDirty();
        return true;
    }

    /// <summary>只对已通过本次释放检查的目标执行一次。</summary>
    internal static bool Apply(Actor actor, string key, in ActiveAbilityTarget target, int power)
    {
        if (key == "Life9") return Grow(Tile(target.Position).building);
        var other = target.Object.a;
        switch (key)
        {
            case "Life8": return SpellOperations.Heal(other, power * 2) > 0;
            case "Life7":
                if (other.hasStatus("poisoned")) { other.finishStatusEffect("poisoned"); return true; }
                if (other.hasStatus("burning")) { other.finishStatusEffect("burning"); return true; }
                return SpellOperations.Heal(other, power * 3) > 0;
            case "Beast9":
                bool stolen = PotionForms.Steal(actor, other);
                if (Hit(actor, other, power) == 0 && !stolen) return false;
                if (stolen && PotionWorld.Get(actor) is { } thief) thief.HiddenUntil = PotionWorld.Now + 2;
                if (PotionWorld.Present(actor)) actor.addStatusEffect("caffeinated", 4f);
                return true;
            case "Beast8": return other.addStatusEffect("poisoned", 6f);
            case "Beast7":
                if (Hit(actor, other, other.hasStatus("poisoned") ? power * 2 : power) == 0) return false;
                if (PotionWorld.Present(actor)) actor.addStatusEffect("dodge", 2f);
                return true;
            case "Calamity9":
            case "Calamity7":
                bool hit = Hit(actor, other, power) > 0;
                if (PotionWorld.Present(other)) hit |= other.addStatusEffect(key == "Calamity9" ? "burning" : "frozen", 4f);
                return hit;
            case "Calamity8":
            case "Chaos9":
            case "Chaos8": return Burst(actor, other, key == "Chaos9" ? power + 5 : power, key);
            case "Demon9":
                if (Hit(actor, other, power) == 0) return false;
                if (PotionWorld.Present(other)) other.addStatusEffect("cursed", 5f);
                return true;
            case "Demon8":
                actor.addForce(0, 0, 1f);
                return Hit(actor, other, other.hasStatus("cursed") ? power * 2 : power + 5) > 0;
            case "Demon7": return other.addStatusEffect("stunned", 3f);
            case "Chaos7":
                int damage = Hit(actor, other, power + 8);
                if (damage > 0 && PotionWorld.Present(actor) && PotionWorld.Present(other)) Guard(actor, other, "zombie");
                if (damage > 1 && PotionWorld.Present(actor)) SpellOperations.Heal(actor, damage / 2);
                return damage > 0;
            case "Miracle9":
                if (other.attack_target == actor) other.clearAttackTarget();
                return other.addStatusEffect("stunned", 5f);
            case "Miracle8": return StealYear(actor, other);
            case "Miracle7": return Skills.ActionSimulation.RescueAlly(actor, other);
            default: return Advanced(actor, other, key, power);
        }
    }
}
