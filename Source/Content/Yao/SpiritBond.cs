using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.YaoBeasts;

/// <summary>一兽一主，双方各保存对方的原版身份。只有同处主世界才可以供养、同行或护主。</summary>
internal static class SpiritBond
{
    private const string Fostered = "Cultiway.Bond.Fostered";
    private const string Partner = "Cultiway.Bond.Partner";
    private const string Keeper = "Cultiway.Bond.Keeper";
    private const string Month = "Cultiway.Bond.Month";
    private const string Missed = "Cultiway.Bond.Missed";
    private const string Candidate = "Cultiway.Bond.Candidate";
    private const string Encounter = "Cultiway.Bond.Encounter";

    private static long Id(Actor actor)
    {
        actor.data.get(Partner, out long id, 0);
        return id;
    }

    /// <summary>双方记录必须互指，避免单侧残留被误认成新契约。</summary>
    internal static Actor Other(Actor actor)
    {
        if (actor?.data == null) return null;
        long id = Id(actor);
        var other = id > 0 ? World.world.units.get(id) : null;
        return other?.data != null && other.isAlive() && Id(other) == actor.id ? other : null;
    }

    internal static bool Bound(Actor actor) => Other(actor) != null || Autonomy.PopulationRegister.Contract(Id(actor)) == actor.id;

    internal static bool IsKeeper(Actor actor)
    {
        actor.data.get(Keeper, out bool keeper, false);
        return keeper;
    }

    /// <summary>处于渡劫、涅槃或被玩家操纵期间暂停自动行为。</summary>
    private static bool Present(Actor actor) => actor?.data != null && actor.isAlive() && actor.current_tile != null &&
        !actor.isInMagnet() && !actor.isInsideSomething() && !actor.is_unconscious && !actor.isBaby() &&
        !ControllableUnit.isControllingUnit(actor) && !ModClass.I.SubWorldManager.IsAway(actor);

    /// <summary>首次供养支付成功后建立双向关系。保留妖兽种族和原有形体。</summary>
    internal static bool TryBind(Actor keeper, Actor beast)
    {
        if (!Present(keeper) || !Present(beast)) return false;
        return BindNearby(keeper, beast, (keeper.current_position - beast.current_position).sqrMagnitude);
    }

    /// <summary>具备持续供养能力的人可以尝试结契。</summary>
    private static bool Eligible(ActorExtend owner) => owner.HasCultisys<Xian>() ||
        owner.TryGetComponent(out Knight knight) && knight.level >= 2;

    private static bool Feed(ActorExtend owner, float amount)
    {
        if (owner.HasCultisys<Xian>()) return WakanResourceService.TrySpend(owner, amount);
        if (!Eligible(owner)) return false;
        ref var knight = ref owner.GetCultisys<Knight>();
        if (knight.vigor < amount) return false;
        knight.vigor -= amount;
        return true;
    }

    /// <summary>未启灵的成年走兽可以借鞍具同行。不会为此添加妖修体系，也不开放借兽施法。</summary>
    private static bool PackAnimal(Actor beast) => !beast.isSapient() && !beast.isBaby() &&
        !beast.asset.is_humanoid && !beast.asset.is_boat && !beast.asset.flying && !beast.hasWeapon() &&
        !beast.isWaterCreature() && (beast.asset.default_animal || beast.asset.source_meat ||
            beast.isHerbivore() || !string.IsNullOrEmpty(beast.asset.kingdom_id_wild) &&
            AssetManager.kingdoms.get(beast.asset.kingdom_id_wild)?.list_tags.Contains(nameof(KingdomAssets.Herbivore)) == true);

    /// <summary>沿用城市原有的单人轮转。只给带鞍且尚无伙伴的人找近邻，同一只兽须再次相遇。</summary>
    internal static void VisitKeeper(Actor keeper)
    {
        if (keeper?.data == null) return;
        if (Other(keeper) is { } animal)
        {
            if (IsKeeper(keeper)) Visit(animal);
            return;
        }
        if (!Present(keeper) || keeper.has_attack_target || !keeper.isSapient() ||
            !keeper.TryGetExtend(out var owner) || RidingSystem.Fit(owner) <= 0 || Bound(keeper)) return;
        double now = World.world.getCurWorldTime();
        keeper.data.get(Encounter, out float time, -1f);
        if (time >= 0 && WorldCalendar.MonthsSince(time) < 1d / 30) return;
        Actor nearest = null;
        float best = 36.01f;
        CombatTargeting.ForEachActor(keeper, keeper.current_position, 6, CombatTargeting.TargetDisposition.Any, candidate =>
        {
            if (!Present(candidate) || candidate.has_attack_target || candidate.city != null || !PackAnimal(candidate) ||
                Pasture.HomeOf(candidate) > 0 || Bound(candidate) || candidate.TryGetExtend(out var pet) && pet.HasCultisys<Yao>() ||
                SkillTargetRelationResolver.HasHostileRelation(keeper, candidate) ||
                SkillTargetRelationResolver.HasHostileRelation(candidate, keeper)) return;
            float square = (candidate.current_position - keeper.current_position).sqrMagnitude;
            if (square >= best || !BackSupport.Fit(keeper, candidate, out _)) return;
            best = square;
            nearest = candidate;
        });
        keeper.data.get(Candidate, out long last, 0);
        keeper.data.set(Encounter, (float)now);
        keeper.data.set(Candidate, nearest?.id ?? 0L);
        if (nearest != null && nearest.id == last && WorldCalendar.MonthsSince(time) <= 1) TryBind(keeper, nearest);
    }

    internal static bool BindNearby(Actor keeper, Actor beast, float distanceSquared)
        => Sign(keeper, beast, distanceSquared, null, true);

    /// <summary>换契与结契共用敌意、境界、首餐和身份复核。旧契只在新主付清后才解除。</summary>
    internal static bool Succeed(Actor former, Actor keeper, Actor beast, bool commit) =>
        Other(former) == beast && IsKeeper(former) && !PracticeShares.Raised(beast) &&
        FormationSpace.Together(keeper, beast, out var room, out var a, out var b) && room?.Clock.IsPaused != true &&
        beast.GetExtend().HasCultisys<Yao>() && Sign(keeper, beast, (a - b).sqrMagnitude, former, commit);

    private static bool Sign(Actor keeper, Actor beast, float distanceSquared, Actor former, bool commit)
    {
        if (Pasture.Reserved(beast) is > 0 and var buyer && buyer != keeper.id) return false;
        if (keeper == beast || !keeper.isAlive() || !beast.isAlive() || keeper.isBaby() || beast.isBaby() || beast.isSapient() || beast.city != null ||
            !keeper.isSapient() || keeper.has_attack_target || beast.has_attack_target || Bound(keeper) ||
            (former == null ? Bound(beast) : Other(beast) != former) || distanceSquared > 36 ||
            SkillTargetRelationResolver.HasHostileRelation(keeper, beast) ||
            SkillTargetRelationResolver.HasHostileRelation(beast, keeper)) return false;
        var source = keeper.GetExtend();
        var pet = beast.GetExtend();
        if (pet.HasCultisys<Yao>())
        {
            if (!Eligible(source) || !pet.HasComponent<YaoBody>() || pet.HasComponent<YaoTribulation>() ||
                YaoNirvanaService.CapturePhase(pet).HasValue || source.GetPowerLevel() < pet.GetPowerLevel() ||
                source.HasCultisys<Xian>() && source.GetCultisys<Xian>().wakan < 3) return false;
            if (!commit) return true;
            if (!Feed(source, 3f)) return false;
            if (former != null) Release(former);
            YaoResourceService.Gain(pet, ref pet.GetCultisys<Yao>(), 3f);
        }
        else if (!PackAnimal(beast) || RidingSystem.Fit(source) <= 0 || !BackSupport.Fit(keeper, beast, out _))
            return false;
        Connect(keeper, beast);
        return true;
    }

    /// <summary>护养刚出巢的幼兽。仍需有供养资格、支付首餐，不能抢夺已签约或正在交战的兽。</summary>
    internal static bool Foster(Actor keeper, Actor young)
    {
        if (!Present(keeper) || !keeper.isSapient() || young.isSapient() || !young.isAlive() || young.city != null ||
            young.isInsideSomething() || keeper.has_attack_target || young.has_attack_target || Bound(keeper) ||
            Bound(young) || SkillTargetRelationResolver.HasHostileRelation(keeper, young) ||
            SkillTargetRelationResolver.HasHostileRelation(young, keeper) ||
            (keeper.current_position - young.current_position).sqrMagnitude > 6.25f) return false;
        var owner = keeper.GetExtend();
        if (!Eligible(owner) || !Feed(owner, 3f)) return false;
        young.data.set(Fostered, true);
        Connect(keeper, young);
        return true;
    }

    /// <summary>双方已经确认资格与费用，沿用同一份永久编号与城册移交。</summary>
    internal static void Connect(Actor keeper, Actor beast)
    {
        keeper.data.set(Partner, beast.id);
        keeper.data.set(Keeper, true);
        beast.data.set(Partner, keeper.id);
        beast.data.set(Keeper, false);
        beast.data.set("cw.bond.trust", 0);
        beast.data.set(Month, WorldCalendar.MonthIndex(World.world.getCurWorldTime()));
        beast.data.set(Missed, 0);
        beast.data.set(Candidate, 0L);
        Autonomy.People.Relationship(keeper, beast.id, "SpiritCompanion", false);
        Testing.SimulationLab.Active?.Session.Add("bond.signed");
    }

    /// <summary>关系解除只移除这对身份，双方保留财物和已学能力。</summary>
    internal static void Release(Actor actor)
    {
        if (actor?.data == null || Id(actor) == 0) return;
        RidingSystem.StepDown(actor);
        RidingSystem.Depart(actor);
        Autonomy.People.Relationship(actor, Id(actor), IsKeeper(actor) ? "SpiritCompanion" : "SpiritKeeper", true);
        var other = World.world.units.get(Id(actor));
        PracticeShares.Unbind(IsKeeper(actor) ? other : actor);
        if (other?.data != null && Id(other) == actor.id) other.data.set(Partner, 0L);
        if (other == null) Autonomy.PopulationRegister.ReleaseContract(Id(actor), actor.id);
        actor.data.set(Partner, 0L);
    }

    internal static void OnDeath(ActorExtend owner)
    {
        if (owner.Base?.data != null && !YaoNirvanaService.CapturePhase(owner).HasValue) Release(owner.Base);
    }

    /// <summary>主人进入交战后，已结契的灵兽沿用原有同行与护主判定。</summary>
    internal static void Rally(Actor keeper)
    {
        if (IsKeeper(keeper) && Other(keeper) is { } companion && !companion.has_attack_target)
            Visit(companion);
    }

    /// <summary>在妖兽日常选择和城镇轮转时处理。相隔一日再次相遇才可结契。</summary>
    internal static void Visit(Actor beast)
    {
        if (!Present(beast) || !beast.TryGetExtend(out var pet) ||
            pet.HasComponent<YaoTribulation>() || YaoNirvanaService.CapturePhase(pet).HasValue) return;
        beast.data.get(Fostered, out bool fostered, false);
        bool raised = fostered || PracticeShares.Raised(beast);
        bool spirit = pet.HasCultisys<Yao>();
        Actor keeper = Other(beast);
        if (keeper == null)
        {
            if (Bound(beast) || beast.has_attack_target || beast.isSapient() || beast.city != null) return;
            if (spirit) Seek(beast);
            return;
        }
        if (IsKeeper(beast) || !Present(keeper)) return;
        if (SkillTargetRelationResolver.HasHostileRelation(keeper, beast) ||
            SkillTargetRelationResolver.HasHostileRelation(beast, keeper) ||
            (spirit || raised ? !Eligible(keeper.GetExtend()) : RidingSystem.Fit(keeper.GetExtend()) <= 0))
        {
            Release(beast);
            return;
        }
        float gap = (keeper.current_position - beast.current_position).sqrMagnitude;
        if (gap > 36)
        {
            if (!beast.is_moving && !beast.has_attack_target && beast.current_tile.isSameIsland(keeper.current_tile))
                beast.goTo(keeper.current_tile);
            return;
        }
        long month = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        beast.data.get(Month, out long last, month);
        if (last < month)
        {
            beast.data.set(Month, month);
            beast.data.get(Missed, out int missed, 0);
            if (!spirit && !raised || Feed(keeper.GetExtend(), 2f))
            {
                if (spirit)
                {
                    YaoResourceService.Gain(pet, ref pet.GetCultisys<Yao>(), 2f);
                    Ways.Exchange(keeper.GetExtend(),pet);
                }
                missed = 0;
                RidingSystem.Fed(keeper, beast);
            }
            else missed++;
            beast.data.set(Missed, missed);
            if (missed >= 2) { Release(beast); return; }
        }
        RidingSystem.TryMount(keeper, beast);
        if (!spirit && !raised || keeper.GetExtend().HasComponent<Riding>()) return;
        Actor enemy = Core.Combat.Tactical.CombatWorldService.Opportunity(keeper) ?? keeper.attack_target as Actor;
        if (beast.has_attack_target || enemy == null || ModClass.I.SubWorldManager.IsAway(enemy) ||
            !SkillTargetRelationResolver.IsHostile(keeper, enemy) || !Defend(keeper, beast, enemy)) return;
        beast.setAttackTarget(enemy);
    }

    /// <summary>由所在空间确认距离与敌意。灵兽只加入真实交战，禁止伤害同伴。</summary>
    internal static bool Defend(Actor keeper, Actor beast, Actor enemy)
    {
        if (enemy == beast || enemy == keeper || !enemy.isAlive() || !beast.isAlive() ||
            Other(beast) != keeper || !IsKeeper(keeper) || SkillTargetRelationResolver.IsFriendly(beast, enemy)) return false;
        if (beast.isInAggroList(enemy)) return true;
        beast.addAggro(enemy);
        Testing.SimulationLab.Active?.Session.Add("bond.defend");
        return true;
    }

    /// <summary>借兽施法从已结契的实体取吻端或躯干表面。宿主受控、解约或涅槃都会终止候发。</summary>
    internal static bool TryOutlet(Actor keeper, Actor beast, out UnityEngine.Vector3 position, bool coLocated = false)
    {
        position = default;
        if (!IsKeeper(keeper) || Other(keeper) != beast || !coLocated && (!Present(keeper) || !Present(beast)) ||
            SkillTargetRelationResolver.HasHostileRelation(keeper, beast) || SkillTargetRelationResolver.HasHostileRelation(beast, keeper)) return false;
        var pet = beast.GetExtend();
        if (!pet.HasCultisys<Yao>() || !pet.HasComponent<YaoBody>() || pet.HasComponent<YaoTribulation>() ||
            YaoNirvanaService.CapturePhase(pet).HasValue) return false;
        if (Skills.BodyCastOutlets.TryGet(beast, CreatureCompositions.Libraries.CreatureOrganBodyOutlet.Mouth, out position, out _) ||
            Skills.BodyCastOutlets.TryGet(beast, CreatureCompositions.Libraries.CreatureOrganBodyOutlet.Torso, out position, out _)) return true;
        position = SpatialActorPose.Foot(beast) + UnityEngine.Vector3.forward * (SpatialActorPose.Height(beast) * .66f);
        return true;
    }

    private static void Seek(Actor beast)
    {
        double now = World.world.getCurWorldTime();
        beast.data.get(Encounter, out float time, -1f);
        if (time >= 0 && WorldCalendar.MonthsSince(time) < 1d / 30) return;
        beast.data.get(Candidate, out long last, 0);
        beast.data.set(Encounter, (float)now);
        Actor nearest = null;
        float best = 36.01f;
        CombatTargeting.ForEachActor(beast, beast.current_position, 6, CombatTargeting.TargetDisposition.Any, actor =>
        {
            if (actor == beast || !Present(actor) || !actor.isSapient() || actor.has_attack_target || Other(actor) != null ||
                !actor.TryGetExtend(out var owner) || !Eligible(owner) ||
                SkillTargetRelationResolver.HasHostileRelation(actor, beast)) return;
            float distance = (actor.current_position - beast.current_position).sqrMagnitude;
            if (distance >= best) return;
            best = distance;
            nearest = actor;
        });
        beast.data.set(Candidate, nearest?.id ?? 0L);
        if (nearest != null && nearest.id == last && WorldCalendar.MonthsSince(time) <= 1) TryBind(nearest, beast);
    }
}
