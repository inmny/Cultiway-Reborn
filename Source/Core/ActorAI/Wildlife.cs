using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat;
using Cultiway.Content;
using Cultiway.Utils.Extension;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Core.ActorAI;

/// <summary>仅对具备陆生觅食与双亲繁育条件的在场动物接管日常活动。战斗继续交给战术服务。</summary>
internal static class Wildlife
{
    /// <summary>活动个体按需保留观察资料。对象池重用后按原身份作废。</summary>
    private sealed class Life
    {
        internal long Identity;
        internal double Next;
        internal double RestUntil;
        internal readonly CreatureMemory Memory = new();
        internal int ForageDirection;
    }

    private static ConditionalWeakTable<Actor, Life> lives = new();
    internal static void Clear() => lives = new();

    /// <summary>天然猎手从实际亚种或尚未显化时的物种资料取得食性。</summary>
    internal static bool Hunts(ActorAsset asset, Actor actor) => actor?.hasSubspecies() == true
        ? actor.isCarnivore() : asset.default_subspecies_traits?.Contains("diet_carnivore") == true ||
                                asset.kingdom_id_wild == KingdomAssets.Carnivorous?.id;

    internal static bool Owns(Actor actor) => actor?.asset?.default_animal == true && actor.data != null &&
        !actor.asset.special && !actor.asset.flying && !actor.asset.force_ocean_creature && actor.isAnimal() &&
        actor.hasSubspecies() && actor.subspecies.hasTraitReproductionSexual() &&
        (actor.isCarnivore() || actor.isHerbivore()) && !actor.hasCity() && !actor.isEgg();

    /// <summary>只有确认击杀的猎手取食，不能靠重复接触或无伤挡实获得食物。</summary>
    internal static void FeedAfterKill(ActorExtend owner, Actor victim, Kingdom kingdom)
    {
        var actor = owner.Base;
        if (!Owns(actor) || !actor.isAlive() || !actor.isCarnivore() || victim?.asset?.source_meat != true ||
            victim.hasHealth() || YaoNirvanaService.CapturePhase(victim.GetExtend()).HasValue) return;
        actor.addNutritionFromEating(Math.Max(1, actor.getMaxNutrition() / 2), pSetJustAte: true);
        actor.countConsumed();
    }

    /// <summary>既有批次提供唤醒机会。同一时间只发一次动作，已有派工、战斗和玩家控制优先。</summary>
    internal static void Decide(Actor actor)
    {
        if (!SimulationTime.IsBound || actor.is_unconscious || actor._has_status_possessed || !actor.isAlive() || actor._update_done || actor.isInsideSomething() ||
            actor.current_tile == null || actor.isInMagnet() || ControllableUnit.isControllingUnit(actor) ||
            CombatControl.BlocksMovement(actor) || MainWorldActorTasks.Instance.Owns(actor) ||
            CombatWorldService.IsEngaged(actor) || actor.has_attack_target || actor.is_moving || actor.isUsingPath()) return;
        double now = SimulationTime.Now;
        var life = lives.GetOrCreateValue(actor);
        if (life.Identity != actor.id)
        {
            lives.Remove(actor);
            life = lives.GetOrCreateValue(actor);
            life.Identity = actor.id;
        }
        if (life.Next > now) return;
        life.Next = now + .6 + (actor.id % 13) * .025;
        if (SpiritBond.Other(actor) is { } keeper && !SpiritBond.IsKeeper(actor))
        {
            if (!keeper.isInsideSomething() && (keeper.current_position - actor.current_position).sqrMagnitude > 9)
                actor.goTo(keeper.current_tile);
            return;
        }
        if (actor.isHungry() && actor.isHerbivore() && Forage(actor, life)) return;
        if (HungryHunter(actor) && Hunt(actor)) return;
        if (actor.canBreed() && Breed(actor)) return;
        var memory = life.Memory;
        if (life.RestUntil > now) return;
        memory.Turn++;
        memory.Intent = new CreatureNeeds(actor.id, memory.Turn, CreatureAbility.Rest, actor.getHealthRatio(),
            memory.Turn % 5 == 0 ? 1.2f : 0, null, actor.current_tile.Type.ground, false, false).Choose();
        if (memory.Intent == CreatureIntent.Rest)
        {
            life.RestUntil = now + 2.5;
            return;
        }
        var point = Wander(actor.id, memory.Turn, actor.current_position);
        var tile = World.world.GetTile((int)point.x, (int)point.y);
        if (tile?.Type.ground == true && !tile.Type.block && !tile.isOnFire() && tile.isSameIsland(actor.current_tile))
            actor.goTo(tile);
    }

    /// <summary>两界同样按身份和行动轮次分散探索方向，能否抵达由当地通行判断。</summary>
    internal static Vector2 Wander(long identity, int turn, Vector2 origin)
    {
        float angle = (float)((identity % 97 + turn) * 2.39996);
        return origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 4;
    }

    /// <summary>在同一空间感知到食物后才尝试追猎。受契约约束的动物优先跟随主人。</summary>
    internal static bool HungryHunter(Actor actor) => Owns(actor) && actor.isAdult() && actor.isCarnivore() &&
        actor.getNutritionRatio() < .75f && !SpiritBond.Bound(actor) && !WorldLawLibrary.world_law_peaceful_monsters.isEnabled();

    internal static bool Edible(Actor hunter, Actor other) => other != hunter && other.asset != hunter.asset &&
        other.isAnimal() && other.asset.source_meat && !other.isCarnivore() && other.isAlive() && other.hasHealth() &&
        !SpiritBond.Bound(other);

    internal static bool PackMate(Actor hunter, Actor ally) => ally != hunter && ally.subspecies == hunter.subspecies &&
        ally.kingdom == hunter.kingdom && Owns(ally) && ally.isAdult() && !SpiritBond.Bound(ally);

    internal static void Pursue(Actor hunter, Actor prey)
    {
        if (!hunter.isInAggroList(prey)) hunter.addAggro(prey);
        hunter._timeout_targets = 0;
    }

    /// <summary>交给附近同类同一个实际猎物，各自仍须重新判断可达性和命中。</summary>
    private static bool Hunt(Actor actor)
    {
        Actor prey = null;
        float best = float.PositiveInfinity;
        CombatTargeting.ForEachActor(actor, actor.current_position, 12, CombatTargeting.TargetDisposition.Any, other =>
        {
            if (!Edible(actor, other) || other.isInsideSomething() || !other.isOnSameIsland(actor)) return;
            float distance = (other.current_position - actor.current_position).sqrMagnitude;
            if (distance >= best) return;
            best = distance;
            prey = other;
        });
        if (prey == null) return false;
        Pursue(actor, prey);
        CombatTargeting.ForEachActor(actor, actor.current_position, 6, CombatTargeting.TargetDisposition.Any, ally =>
        {
            if (!ally.has_attack_target && PackMate(actor, ally)) Pursue(ally, prey);
        });
        return true;
    }

    /// <summary>只吃实际存在并能提供营养的野生植被。每次只找一个方向上的小片地面。</summary>
    private static bool Forage(Actor actor, Life life)
    {
        int direction = ++life.ForageDirection & 3;
        var foot = actor.current_tile;
        for (int distance = 0; distance <= 6; distance++)
        for (int side = -distance; side <= distance; side++)
        {
            int ahead = (direction & 2) == 0 ? distance : -distance;
            var tile = World.world.GetTile(foot.x + ((direction & 1) == 0 ? ahead : side),
                foot.y + ((direction & 1) == 0 ? side : ahead));
            if (tile?.building is not { } plant || !plant.isUsable() || plant.asset.type != "type_vegetation" ||
                plant.asset.nutrition_restore <= 0 || !tile.isSameIsland(foot)) continue;
            if (distance > 1) return actor.goTo(tile) == ai.ExecuteEvent.True;
            int food = plant.asset.nutrition_restore;
            plant.startDestroyBuilding();
            actor.addNutritionFromEating(food, pSetJustAte: true);
            actor.countConsumed();
            actor.punchTargetAnimation(tile.posV3, false);
            return true;
        }
        return false;
    }

    /// <summary>服从原有生育资格和种群上限。只在亲代相遇后交给原有出生与遗传逻辑。</summary>
    private static bool Breed(Actor actor)
    {
        if (!actor.isSexFemale() || !BabyHelper.canMakeBabies(actor) || BabyHelper.isMetaLimitsReached(actor)) return false;
        var mate = actor.lover;
        if (mate == null)
        {
            foreach (var nearby in Finder.getUnitsFromChunk(actor.current_tile, 1, 6))
            {
                if (nearby == actor || nearby.subspecies != actor.subspecies || !nearby.isSexMale() ||
                    !nearby.canBreed() || !actor.canFallInLoveWith(nearby) || nearby.isInsideSomething()) continue;
                mate = nearby;
                break;
            }
        }
        if (mate == null || !mate.isAlive() || mate.isInsideSomething() || !mate.canBreed() || !BabyHelper.canMakeBabies(mate) ||
            !actor.isOnSameIsland(mate)) return false;
        if ((actor.current_position - mate.current_position).sqrMagnitude > 2.25f)
            return actor.goTo(mate.current_tile) == ai.ExecuteEvent.True;
        if (!actor.hasLover()) actor.becomeLoversWith(mate);
        if (actor.family == null || actor.family != mate.family) World.world.families.newFamily(actor, actor.current_tile, mate);
        actor.addAfterglowStatus();
        mate.addAfterglowStatus();
        if (actor.subspecies.getReproductionStrategy() == ReproductiveStrategy.Pregnancy)
        {
            BabyHelper.babyMakingStart(actor);
            actor.addStatusEffect("pregnant", actor.getMaturationTimeSeconds());
        }
        else BabyMaker.makeBabiesViaSexual(actor, actor, mate);
        actor.subspecies.counterReproduction();
        return true;
    }
}
