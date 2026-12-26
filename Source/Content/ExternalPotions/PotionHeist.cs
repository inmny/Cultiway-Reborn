using System;
using System.Collections.Generic;
using ai.behaviours;
using Cultiway.Content.Combat;
using Cultiway.Content.Exploration;
using Cultiway.Core;

namespace Cultiway.Content.ExternalPotions;

/// <summary>偷盗者在可见敌村侦察，只从在场目标取得现有财物，随后撤回原处。</summary>
internal static class PotionHeist
{
    /// <summary>不把在途指令写入存档，过期、读档、死亡都不能凭空收取财物。</summary>
    internal static readonly Dictionary<long, (long target, int origin, double until)> Plans = new();

    /// <summary>仅在未完成扮演、身边安全、城镇无警报时派遣。</summary>
    internal static bool Select(Actor actor)
    {
        var p = PotionWorld.Get(actor);
        if (p == null || p.Path != Pathway.Beast || p.Rank != 9 || p.Digestion == 100 ||
            p.Day == (int)WorldCalendar.Today && p.Actions >= 3 || actor.isWarrior() ||
            actor.city?.isAlive() != true || actor.kingdom == null || actor.city.isInDanger() ||
            actor.isBaby() || !PotionWorld.Present(actor) || !PotionWorld.AvailableForWork(actor) ||
            actor.current_tile.zone.city != actor.city || !Randy.randomChance(.25f) ||
            !Cultiway.Const.GeneralSettings.EnableSkillSystems) return false;
        var sight = SightSystem.For(actor.kingdom);
        int budget = 96;
        foreach (var other in CombatTargeting.CandidateChunks(actor.current_position, 18))
        {
            if (--budget < 0) break;
            if (!Eligible(actor, other) || !sight.Visible.Contains(other.current_tile.zone.id) ||
                actor.current_tile.distanceTo(other.current_tile) > 18 ||
                !actor.current_tile.isSameIsland(other.current_tile)) continue;
            Plans[actor.id] = (other.id, actor.current_tile.tile_id, PotionWorld.Now + 35);
            return true;
        }
        return false;
    }

    /// <summary>中立和友军、儿童与无财物者不参与。</summary>
    private static bool Eligible(Actor a, Actor other) => PotionWorld.Present(other) && other.asset.civ &&
        !other.isBaby() && other.kingdom != null && a.kingdom?.isEnemy(other.kingdom) == true &&
        other.current_tile.zone?.city?.kingdom == other.kingdom && PotionSearch.Safe(other.current_tile) &&
        (other.money > 0 || other.inventory.getResource("berries") > 0 ||
            other.inventory.getResource("wheat") > 0 || other.inventory.getResource("meat") > 0);

    /// <summary>先去敌村，到达后再次核实距离，偷取成功才增加消化。目标走远也会撤回。</summary>
    internal sealed class Step(bool arrived) : BehaviourActionActor
    {
        /// <inheritdoc/>
        public override BehResult execute(Actor a)
        {
            if (!Plans.TryGetValue(a.id, out var order)) return BehResult.Stop;
            if (arrived) Plans.Remove(a.id);
            var p = PotionWorld.Get(a);
            if (p == null || p.Rank != 9 || p.Path != Pathway.Beast || p.Digestion >= 100 ||
                !PotionWorld.Present(a) || !PotionWorld.AvailableForWork(a) || a.isStarving() ||
                a.city == null || a.city.isInDanger() || PotionWorld.Now > order.until ||
                !Cultiway.Const.GeneralSettings.EnableSkillSystems) return BehResult.Stop;
            var t = World.world.units.get(order.target);
            if (!arrived)
            {
                if (!Eligible(a, t) || !SightSystem.For(a.kingdom).Visible.Contains(t.current_tile.zone.id)) return BehResult.Stop;
                a.beh_tile_target = t.current_tile;
                PotionForms.Wear(p, "rat", 8);
                p.HiddenUntil = PotionWorld.Now + 4;
                return BehResult.Continue;
            }
            if (Eligible(a, t) && a.current_tile.distanceTo(t.current_tile) <= 1.5f && PotionForms.Steal(a, t))
            {
                p.Performed(9, (int)WorldCalendar.Today);
                PotionForms.Wear(p, "rat", 6);
                p.HiddenUntil = PotionWorld.Now + 3;
                a.addStatusEffect("caffeinated", 4);
            }
            a.beh_tile_target = World.world.tiles_list[order.origin];
            return BehResult.Continue;
        }
    }
}
