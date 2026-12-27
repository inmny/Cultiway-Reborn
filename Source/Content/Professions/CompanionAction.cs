using System;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>骑手提供本次敌意，座下伙伴从自己的武器和所学选招。两者各自支付和记功。</summary>
internal static class CompanionAction
{
    private static readonly ActiveAbilityCombatActionProvider abilities = new();

    /// <summary>两界都从本场已有的可用招式中选进攻和控制。承重期间不抢夺脚点和身体动作。</summary>
    internal static bool Allows(CombatActionCandidate option, float distance)
    {
        var profile = option.Profile;
        return option.IsReady && option.IsTechnique && !option.ContactTechnique &&
            profile.TargetMode is ActiveAbilityTargetMode.Object or ActiveAbilityTargetMode.Point or
                ActiveAbilityTargetMode.ObjectOrPoint &&
            distance >= profile.MinRange && distance <= profile.MaxRange &&
            option.Payload is ActiveAbilityHandle handle &&
            SpellV4Catalog.RecipeFor(handle.EntryId)?.Shape is not ICombatTravel;
    }

    /// <summary>复用战斗中已有的收招、目标选择、支付和冷却校验。</summary>
    private static bool Cast(Actor beast, Actor enemy, float distance)
    {
        if (CombatControl.BlocksCast(beast) || !beast.TryGetExtend(out var owner)) return false;
        using ListPool<CombatActionCandidate> choices = new();
        abilities.Collect(new CombatActionCollectionContext(owner, enemy, null, 0, Array.Empty<Actor>()), choices);
        var context = new CombatActionExecutionContext(owner, enemy, enemy, CombatActionUse.Offense, enemy.GetSimPos());
        foreach (var choice in choices)
            if (Allows(choice, distance) && abilities.TryExecute(choice, context) == CombatExecutionStatus.Started) return true;
        return false;
    }

    /// <summary>不在遍历实体的过程中施法。只有同界且双方仍能交战才会实际发起攻击。</summary>
    internal static void Assist(Actor keeper, Actor beast, double now)
    {
        if (keeper?.data == null || beast?.data == null || !keeper.isAlive() || !beast.isAlive() ||
            ModClass.I.SubWorldManager.IsAway(keeper) || ModClass.I.SubWorldManager.IsAway(beast) ||
            !keeper.TryGetExtend(out var driver) || !driver.TryGetComponent(out Riding ride) ||
            ride.Companion != beast.id || ride.Unsteady || CombatControl.Incapacitated(beast)) return;
        var enemy = keeper.attack_target as Actor ?? CombatWorldService.Opportunity(keeper);
        if (enemy?.data == null || enemy == keeper || enemy == beast || !enemy.isAlive() ||
            ModClass.I.SubWorldManager.IsAway(enemy) || !SpiritBond.Defend(keeper, beast, enemy)) return;
        var offset = enemy.current_position - beast.current_position;
        float distance = offset.magnitude;
        if (distance > 18 || !KnightCombat.KnightTechniqueRuntimeService.IsStraightPathClear(
                beast.current_position, enemy.current_position) && ride.Motion.Altitude < .25f) return;
        bool magic = Cast(beast, enemy, distance);
        if (!magic && (beast.attack_timer > 0 || !beast.isInAttackRange(enemy) ||
            !beast.GetExtend().TryToAttack(enemy))) return;
        if (!driver.TryGetComponent(out Riding current) || current.Companion != beast.id) return;
        ref var seat = ref driver.GetComponent<Riding>();
        seat.Aided(now, magic);
    }
}
