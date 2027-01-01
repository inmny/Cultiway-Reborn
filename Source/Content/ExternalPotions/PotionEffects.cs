using Cultiway.Content.FamilyFarming;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

/// <summary>实际到场及可操作条件。催生只改当前作物的进度。</summary>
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

    internal static WorldTile Tile(Vector3 pos) => World.world.GetTile(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));

    /// <summary>疫医优先处理异常状态，也能给重伤者急救。</summary>
    internal static bool NeedsCare(Actor other, int rank) => other.isAlive() && other.getHealth() > 0 &&
        (rank == 8 ? other.getHealth() < other.getMaxHealth() :
        other.hasStatus("poisoned") || other.hasStatus("burning") || other.getHealth() * 2L < other.getMaxHealth());

    /// <summary>玩家和自动行动共同检查实际对象、阵营和可用条件。</summary>
    internal static bool Valid(Actor actor, string key, in ActiveAbilityTarget target)
    {
        var art = PotionArts.Find(key);
        if (art == null || art.Blocked(actor) != null) return false;
        if (art.Aim == PotionAim.Crop) return CanGrow(actor, Tile(target.Position));
        if (target.Object == null || target.Object.isRekt() || !target.Object.isActor()) return false;
        var other = target.Object.a;
        if (!PotionWorld.Present(other)) return false;
        if (art.Aim == PotionAim.Rescue)
            return other != actor && other.asset.civ && other.isFighting() && !actor.isFighting() &&
                !ControllableUnit.isControllingUnit(other) && other.asset.can_be_moved_by_powers &&
                other.getHealth() > 0 && other.getHealth() * 2L < other.getMaxHealth() &&
                (actor.current_position - other.current_position).sqrMagnitude >= 9 &&
                SkillTargetRelationResolver.IsFriendly(actor, other);
        if (art.Aim == PotionAim.Patient)
            return SkillTargetRelationResolver.IsFriendly(actor, other) && other.getHealth() < other.getMaxHealth();
        if (art.Aim == PotionAim.Urgent)
            return SkillTargetRelationResolver.IsFriendly(actor, other) && NeedsCare(other, 7);
        // 附身抚兽也能安抚中立野兽，不伤及同伴，不改变自动战斗的选敌规则。
        if (art.Aim == PotionAim.Tame && ControllableUnit.isControllingUnit(actor))
        {
            if (other.isAnimal())
                return other != actor && !other.hasStatus("stunned") && other.asset.can_be_killed_by_stuff &&
                       other.ai.action?.special_prevent_can_be_attacked != true &&
                       !SkillTargetRelationResolver.IsFriendly(actor, other);
            if (actor.kingdom == null || PotionWorld.Book.Guards.ContainsKey(actor.id)) return false;
        }
        if (!SkillTargetRelationResolver.IsHostile(actor, other)) return false;
        return (art.Aim != PotionAim.Animal || other.isAnimal()) &&
            (art.Requires == null || art.Requires(actor, other)) &&
            (art.Absent == null || !other.hasStatus(art.Absent));
    }

    /// <summary>按作物所在格的中心计算距离。</summary>
    internal static bool WithinReach(Actor actor, WorldTile tile, float range) =>
        (new Vector2(tile.x + .5f, tile.y + .5f) - actor.current_position).sqrMagnitude <= range * range;

    /// <summary>普通作物生长一级，季节作物增加一个月龄。</summary>
    internal static bool Grow(Building crop)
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
}
