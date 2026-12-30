using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>先让野兽熟悉气息，数次喂养助它启灵。结契、断供、随行、护主仍由灵兽契约处理。</summary>
internal sealed class CompanionPractice : LivingArt
{
    /// <summary>只认本人照看过且仍互指的妖兽，普通鞍骑不在此处换契。</summary>
    protected override Actor Charge(ActorExtend owner, Husbandry book) =>
        SpiritBond.IsKeeper(owner.Base) && SpiritBond.Other(owner.Base) is { } beast && book.Root == beast.id ? beast : null;

    /// <summary>新主付首餐，接过真兽和已经练会的本事，不继承旧主的行功记录。</summary>
    protected override bool Move(ActorExtend owner, ActorExtend pupil, Actor beast, Husbandry before, Husbandry after, bool commit)
    {
        if (!SpiritBond.Succeed(owner.Base, pupil.Base, beast, commit)) return false;
        if (commit)
        {
            before.Root = 0;
            after.Root = beast.id;
            after.Young = before.Young;
            after.Mate = before.Mate;
            before.Young = before.Mate = 0;
        }
        return true;
    }

    /// <summary>不从牧场、他人契约、劫中和其他修炼体系夺兽。</summary>
    private static bool Wild(Actor actor, Actor beast)
    {
        if (!Close(actor, beast, 6) || actor == beast || beast.isBaby() || beast.isSapient() || beast.city != null ||
            ControllableUnit.isControllingUnit(beast) || beast.has_attack_target || beast.isFighting() || beast.asset == Actors.Plant || Pasture.HomeOf(beast) > 0 ||
            Pasture.Reserved(beast) > 0 || SwarmPractice.Keeper(beast) > 0 || SpiritBond.Bound(beast) ||
            SkillTargetRelationResolver.HasHostileRelation(actor, beast) ||
            SkillTargetRelationResolver.HasHostileRelation(beast, actor)) return false;
        if (!beast.TryGetExtend(out var pet)) return YaoAwakeningService.HasAffinity(beast);
        return pet.HasCultisys<Yao>() ? Healthy(pet) : (pet.HasComponent<YaoAwakeningPotential>() || YaoAwakeningService.HasAffinity(beast)) &&
            !pet.HasCultisys<Xian>() && !pet.HasCultisys<Knight>() && !pet.HasCultisys<Magic>();
    }

    /// <summary>妖躯必须完整在场。</summary>
    private static bool Healthy(ActorExtend pet) => pet.HasComponent<YaoBody>() &&
        !pet.HasComponent<YaoTribulation>() && !YaoNirvanaService.CapturePhase(pet).HasValue;

    /// <summary>先选最近者，同距按原版编号。在洞天由当地相遇系统结契。</summary>
    private static Actor Seek(Actor actor)
    {
        Actor best = null;
        float nearest = 37;
        int left = 40;
        foreach (var beast in Finder.getUnitsFromChunk(actor.current_tile, 1, 7))
        {
            if (left-- == 0) break;
            if (!Wild(actor, beast)) continue;
            var distance = (actor.current_position - beast.current_position).sqrMagnitude;
            if (distance < nearest || distance == nearest && beast.id < best.id) { best = beast; nearest = distance; }
        }
        return best;
    }

    /// <summary>投喂要见到同一只，失散时不把此前的投入记给下一只。</summary>
    private static bool Approach(ActorExtend owner, ArtStudy page, int rank, bool commit)
    {
        var actor = owner.Base;
        if (SpiritBond.Bound(actor) || ModClass.I.SubWorldManager.IsAway(actor)) return false;
        if (page.Target == 0)
        {
            var candidate = Seek(actor);
            if (candidate == null) return false;
            if (!commit) return true;
            page.Begun++;
            page.Target = candidate.id;
            page.Subject = candidate.getName();
            page.Due = page.Days + 2;
            ResultArt.Show(PracticeArt.Answer, actor, candidate);
            return true;
        }
        var beast = World.world.units.get(page.Target);
        if (!Wild(actor, beast))
        {
            if (commit) { page.Clear(); page.Missed++; }
            return false;
        }
        if (owner.GetCultisys<Xian>().wakan < 3) return false;
        if (!commit && !beast.TryGetExtend(out _)) return true;
        var pet = beast.GetExtend();
        if (pet.HasCultisys<Yao>())
        {
            if (owner.GetPowerLevel() < pet.GetPowerLevel())
            {
                if (commit && page.Days - page.Due >= 30) { page.Clear(); page.Missed++; }
                return false;
            }
            if (!commit) return true;
            if (!SpiritBond.BindNearby(actor, beast, (actor.current_position - beast.current_position).sqrMagnitude)) return false;
            page.Paid += 3;
            RecordBond(owner, page, beast);
            return true;
        }
        if (!commit) return true;
        if (!WakanResourceService.TrySpend(owner, 3)) return false;
        float amount = 2 + Potency(Lessons(beast), rank);
        pet.GetOrAddComponent<YaoAwakeningPotential>().TotalScore += amount;
        bool awakened = YaoAwakeningService.TryAwaken(pet);
        Received(owner, page, beast, amount, 3, awakened ? PracticeArt.Awaken : PracticeArt.Answer);
        if (awakened) ActorChronicle.Add(actor, "OpenMind", beast.getName());
        // 已经闻过气息的兽会循食靠近。保留本身寻路和攻击、择主判定。
        if (beast.current_tile.isSameIsland(actor.current_tile) && (actor.current_position - beast.current_position).sqrMagnitude > 4)
            beast.goTo(actor.current_tile);
        return true;
    }

    /// <summary>自然相遇缔结的也按同一关系入册，未再次扣首餐。</summary>
    private static void RecordBond(ActorExtend owner, ArtStudy page, Actor beast)
    {
        page.Clear();
        (page.Care ??= new()).Root = beast.id;
        page.Completed++;
        page.Subject = beast.getName();
        ActorChronicle.Add(owner.Base, "TrainCompanion", page.Subject);
        ResultArt.Show(PracticeArt.Answer, owner.Base, beast);
    }

    /// <summary>重伤先互救，平日合息修习。御兽者出真气，已熟悉主人的兽也能反过来以妖力疗伤。</summary>
    internal bool Work(ActorExtend owner, ArtStudy page, int rank, bool commit)
    {
        var actor = owner.Base;
        var beast = SpiritBond.Other(actor);
        if (beast == null)
        {
            if (commit && page.Care?.Root > 0 && !SpiritBond.Bound(actor)) { page.Care.Root = 0; page.Missed++; }
            return Approach(owner, page, rank, commit);
        }
        if (!SpiritBond.IsKeeper(actor) || !Close(actor, beast, 6) ||
            !beast.TryGetExtend(out var pet) || !pet.HasCultisys<Yao>() || !Healthy(pet)) return false;
        if (page.Care?.Root != beast.id)
        {
            if (commit) RecordBond(owner, page, beast);
            return true;
        }
        int visits = Lessons(beast);
        int force = Potency(visits, rank);
        bool injured = beast.getHealth() < beast.getMaxHealth();
        bool rescue = !injured && visits >= 3 && actor.getHealth() < actor.getMaxHealth();
        if (rescue || injured)
        {
            if (rescue ? pet.GetCultisys<Yao>().yao_power < 3 : owner.GetCultisys<Xian>().wakan < 3) return false;
            if (!commit) return true;
            var patient = rescue ? actor : beast;
            float healed = SpellOperations.Heal(patient, force * 4);
            if (healed <= 0) return false;
            if (rescue) YaoResourceService.Spend(pet, ref pet.GetCultisys<Yao>(), 3);
            else WakanResourceService.Spend(owner, ref owner.GetCultisys<Xian>(), 3);
            page.Care.Rescued++;
            page.Effective++;
            Received(owner, page, beast, healed, rescue ? 0 : 3, PracticeArt.Shelter);
            return true;
        }
        if (visits >= 3 && rank >= 2 && Farmstead.Pair(owner,page,beast,commit)) return true;
        ref var yao = ref pet.GetCultisys<Yao>();
        if (owner.GetCultisys<Xian>().wakan < 3 || visits >= 12 &&
            yao.yao_power >= YaoResourceService.ResolveMaximum(pet) && yao.BodyStability >= Const.YaoSetting.MaximumBodyStability) return false;
        if (!commit) return true;
        using var fee = WakanResourceService.BeginAbility(owner, 3);
        if (fee == null) return false;
        float gain = YaoResourceService.Gain(pet, ref yao, force + 1);
        float stability = Math.Min(force, Math.Max(0, Const.YaoSetting.MaximumBodyStability - yao.BodyStability));
        if (gain + stability <= 0 && visits >= 12) return false;
        yao.BodyStability += stability;
        fee.Commit();
        Received(owner, page, beast, gain + stability, 3, PracticeArt.Answer);
        Ways.Exchange(owner,pet);
        return true;
    }

    /// <summary>未结契显示当前相遇，结契后显示原兽自己的妖力与照料经历。</summary>
    internal override string Describe(ActorExtend owner, string key)
    {
        var page = ArtCourse.Read(owner, key);
        var pet = SpiritBond.Other(owner.Base);
        if (pet == null || !pet.GetExtend().HasCultisys<Yao>())
            return page?.Target > 0 ? string.Format("Cultiway.Grove.Meet".Localize(), page.Subject) : "Cultiway.Grove.Wild".Localize();
        var yao = pet.GetExtend().GetCultisys<Yao>();
        return string.Format("Cultiway.Grove.Pet".Localize(), pet.getName(), Lessons(pet), yao.yao_power, yao.BodyStability, page?.Care?.Given ?? 0, page?.Care?.Accepted ?? 0) +
            (page?.Care?.Young > 0 ? " · 留幼" + page.Care.Broods + "次" : "");
    }
}
