using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

/// <summary>附身魔药的目标与反馈。自动工作仍使用原来的单个目标。</summary>
internal sealed partial class PotionAbilities
{
    /// <inheritdoc/>
    public ActiveAbilityTarget Aim(ActorExtend caster, ActiveAbilityHandle handle, Vector2 cursor, out string failure)
    {
        var actor = caster.Base;
        string key = handle.EntryId;
        float range = ResolveRange(caster, handle, null);
        failure = null;
        if (Rank(caster, handle, out _) < 0 || !PotionWorld.Present(actor)) return default;
        if (key == "Life9") return AimCrops(actor, range, out failure);
        string blocked = key switch
        {
            "Chaos5" or "Chaos4" when PotionWorld.Book.Guards.ContainsKey(actor.id) => "HasGuard",
            "Demon6" when actor.getHealth() >= actor.getMaxHealth() => "FullHealth",
            "Chaos6" when actor.hasStatus("invincible") => "Invincible",
            "Miracle6" when PotionWorld.Get(actor).HiddenUntil > PotionWorld.Now => "Hidden",
            _ => null
        };
        if (blocked != null)
        {
            failure = PotionNames.Text(actor, "Aim." + blocked);
            return default;
        }

        // 先按实际射程、阵营和技能条件过滤，再按指向与伤势选择。编号用于稳定同分目标。
        Actor best = null;
        (int, float, long) score = default;
        foreach (var other in CombatTargeting.CandidateChunks(actor.current_position, range))
        {
            if (other == null || other.isRekt() ||
                (other.current_position - actor.current_position).sqrMagnitude > range * range ||
                !PotionEffects.Valid(actor, key, new ActiveAbilityTarget(other, other.current_position))) continue;
            var value = Priority(key, other, cursor);
            if (best != null && value.CompareTo(score) >= 0) continue;
            score = value;
            best = other;
        }
        if (best != null) return new ActiveAbilityTarget(best, best.current_position);

        string reason = key switch
        {
            "Life6" when PotionWorld.Book.Guards.ContainsKey(actor.id) => "GuardBusy",
            "Life6" => "NoBeast",
            "Miracle9" => "NoHostileBeast",
            "Life7" => "NoEmergency",
            "Miracle7" => "NoRescue",
            "Beast8" => "NoPoisonTarget",
            "Demon7" => "NoStunTarget",
            "Miracle8" => "NoAgeTarget",
            _ => Friendly(key) ? "NoPatient" : "NoEnemy"
        };
        failure = string.Format(PotionNames.Text(actor, "Aim." + reason), range);
        return default;
    }

    /// <summary>抚兽先找野兽。治疗可直接指定伤员，否则先救治生命比例最低者。</summary>
    /// <param name="key">当前魔药技能。</param>
    /// <param name="other">已经通过条件检查的人物。</param>
    /// <param name="cursor">鼠标位置。</param>
    private static (int Group, float Score, long Id) Priority(string key, Actor other, Vector2 cursor)
    {
        float distance = (other.current_position - cursor).sqrMagnitude;
        if (key == "Life6") return (other.isAnimal() ? 0 : 1, distance, other.id);
        if (!Friendly(key) || key == "Miracle7" || distance <= 1f) return (0, distance, other.id);
        return (1, (float)other.getHealth() / Mathf.Max(1, other.getMaxHealth()), other.id);
    }

    /// <summary>只查人物射程内的作物。用第一株作为施法落点，另外携带整批目标。</summary>
    /// <param name="actor">当前附身者。</param>
    /// <param name="range">催生半径。</param>
    /// <param name="failure">空放时的原因。</param>
    private static ActiveAbilityTarget AimCrops(Actor actor, float range, out string failure)
    {
        failure = null;
        bool wild = PotionWorld.Get(actor)?.Wild == true;
        if (!wild && actor.city == null)
        {
            failure = PotionNames.Text(actor, "Aim.NoCity");
            return default;
        }
        var origin = actor.current_tile;
        int radius = Mathf.CeilToInt(range);
        List<BaseSimObject> crops = null;
        bool planted = false, local = false;
        for (int x = origin.x - radius; x <= origin.x + radius; x++)
        for (int y = origin.y - radius; y <= origin.y + radius; y++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile?.building?.asset.wheat != true || !PotionEffects.WithinReach(actor, tile, range)) continue;
            planted = true;
            if (!wild && tile.zone?.city != actor.city) continue;
            local = true;
            if (!PotionEffects.CanGrow(actor, tile)) continue;
            (crops ??= new List<BaseSimObject>()).Add(tile.building);
        }
        if (crops == null)
        {
            string reason = !planted ? "NoCrop" : !local ? "OtherCity" : "NoSeedling";
            failure = string.Format(PotionNames.Text(actor, "Aim." + reason), range);
            return default;
        }
        var first = crops[0].current_tile;
        return new ActiveAbilityTarget(null, new Vector2(first.x + .5f, first.y + .5f), explicitTargets: crops);
    }

    /// <inheritdoc/>
    public void Preview(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target, AbilityAimPreview result)
    {
        result.ExactArea = true;
        if (target.ExplicitTargets != null)
        {
            foreach (var item in target.ExplicitTargets)
                result.Cells.Add(new Vector2Int(item.current_tile.x, item.current_tile.y));
        }
        else if (target.Object != null)
        {
            result.Segments.Add((caster.Base.current_position, target.Object.current_position, false));
            if (target.Object.a is { } primary && PotionEffects.Pattern(handle.EntryId).Radius > 0)
            {
                foreach (var person in PotionEffects.Contacts(caster.Base, primary, handle.EntryId))
                    result.Mark(person.current_position, false);
            }
            else result.Mark(target.Object.current_position, false);
        }
        else result.Mark(caster.Base.current_position, true);
    }

    /// <summary>实际结算后才显示成功。落点取施放前的位置，避免目标死亡后访问已回收人物。</summary>
    /// <param name="actor">附身者。</param>
    /// <param name="key">技能名称键。</param>
    /// <param name="tile">单位所在格。</param>
    /// <param name="grown">本次成功催生的株数。</param>
    private static void ShowCast(Actor actor, string key, WorldTile tile, int grown)
    {
        if (tile != null && key is not ("Life3" or "Life1" or "Life0" or "Miracle0"))
            EffectsLibrary.spawnAtTile(Friendly(key) || key == "Life6" ? "fx_hearts" : "fx_hit", tile, .25f);
        string text = grown > 0
            ? string.Format(PotionNames.Text(actor, "Aim.Grown"), grown)
            : string.Format(PotionNames.Text(actor, "Aim.Cast"), PotionNames.Text(actor, key));
        WorldTip.showNow(text, false, "top", 1.5f);
    }
}
