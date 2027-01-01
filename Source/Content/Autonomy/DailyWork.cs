using System.Linq;
using System;
using Cultiway.Const;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Behaviours.Conditions;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>到期和自然换工共用岗位选择。移动、付费、合作与产出继续由实际工作负责。</summary>
internal static partial class DailyWork
{
    /// <summary>日历调度器在人物空闲或上项工作结束时交接。已在进行的行为、移动与承诺不可抢占。</summary>
    internal static bool TryAppointment(Actor actor)
    {
        if (actor?.data == null || !actor.isAlive() || !actor.isSapient() || !WorkClock.Finished(actor) ||
            actor.ai == null || !actor.asset.has_ai_system || actor.is_unconscious || actor._has_status_possessed ||
            !PersonalPlans.Main.Waiting(actor, out var plan) || plan.AssignedUntil > WorldCalendar.Today) return false;
        var session = Testing.SimulationLab.Active?.Session;
        session?.Add("activity.window");
        if (actor.ai.task != null) session?.Add("activity.tail");
        if (PopulationRegister.OnErrand(actor) || Core.ActorAI.AerialActors.Owns(actor) ||
            Core.Combat.Tactical.CombatWorldService.IsEngaged(actor) || !VillageDuties.VillageDutyService.CanChangeAssignment(actor) ||
            actor.city == null || actor.city.isInDanger() || SettlementWatch.Read(actor.city).Mobilize || actor.isHungry() || actor.isBaby() ||
            actor.isWarrior() || actor.isCarryingResources() || actor.isInsideSomething() || actor.is_moving ||
            actor.isUsingPath() || actor.isInAir() || actor.isFighting() || actor.under_forces ||
            actor.has_attack_target || actor.isStatsDirty() || actor.timer_action > 0 ||
            actor.getHealth() < actor.getMaxHealth() * .5f || ControllableUnit.isControllingUnit(actor) ||
            Core.Visuals.ActorActions.ActorActionControl.IsBusy(actor.id) ||
            MainWorldActorTasks.Instance.Owns(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
            Core.Coordination.CoordinatedActivityService.Main.Occupied(actor.id) || SupplyOrders.Assigned(actor.id) ||
            ModClass.I.SubWorldManager?.IsAway(actor) == true)
        {
            session?.Add("activity.protected");
            return false;
        }
        // 到期只取得一次提名机会。原有选择器仍检查紧急任务、研习、生产及城务。
        plan.Retry = WorldCalendar.Today + WorldCalendar.ShiftDays;
        if (plan.RoutineDay <= WorldCalendar.Today)
            plan.RoutineDay = PersonalPlans.NextRound(actor.id, WorldCalendar.Today);
        plan.Reconsider = 0;
        string selected = null;
        session?.Add("activity.review");
        Select(actor, ref selected);
        if (selected == null || AssetManager.job_actor.get(selected) == null)
        {
            session?.Add("activity.deferred");
            return false;
        }
        // 末项已提交的工序在这里走原版收尾，避免白等一拍。未成功受理时保留原任务。
        if (actor.ai.task != null)
        {
            if (!WorkClock.Finished(actor)) return false;
            actor.ai.setTaskBehFinished();
            session?.Add("activity.handoff");
        }
        PersonalPlans.Main.Accepted(actor, plan);
        actor.ai.setJob(selected);
        Testing.SimulationLab.Active?.Booking(actor, selected);
        session?.Add("activity.accept");
        session?.Add("activity.job." + selected);
        return true;
    }


    /// <summary>先挡住直接控制和已在执行的旅程，再处理承诺和可自由选择的活动。</summary>
    internal static void Select(Actor actor, ref string job)
    {
        if (actor?.data == null || !actor.isAlive() || !actor.isSapient() ||
            ControllableUnit.isControllingUnit(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
            MainWorldActorTasks.Instance.Owns(actor) || ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) == true) return;
        if (actor.TryReadExtend(out var retiring) && actor.isAdult())
        {
            OpportunityWorld.Current.Deposit(retiring, true);
            if (retiring.TryGetComponent(out ActorCultibookState state) && state.Notes?.Current is { Evidence: not null } study)
                OpportunityWorld.Current.Report(retiring, study);
            if (retiring.TryGetComponent(out PracticeReserve balance) && balance.Lot.Count > 0)
                PracticeShares.CompleteLot(retiring);
        }
        var session = Testing.SimulationLab.Active?.Session;
        Testing.SimulationLab.Active?.Booking(actor, null);
        session?.Record("ai.request", actor.id);
        if (actor.TryGetExtend(out var user) && !actor.isBaby() &&
            (actor.getHealth() < actor.getMaxHealth() || actor.has_attack_target)) Medicine.TryUse(user);
        // 独行功课不要求城务身份。仍须安全、清醒且没有在途委托。
        if (actor.city == null && actor.isAdult() && actor.TryReadExtend(out var pilgrim) &&
            pilgrim.HasCultisys<Xian>() && CultivateMethods.Active(pilgrim)?.Course?.Independent == true &&
            !actor.isHungry() && !actor.isFighting() && !TrainingPlan.Unsafe(actor) &&
            !Core.Coordination.CoordinatedActivityService.Main.Occupied(actor.id))
        {
            if (Core.Progression.ProgressionService.CanScheduleAny(pilgrim)) job = ActorJobs.CultivationProgression.id;
            else if (TrainingPlan.Ready(actor) && pilgrim.GetCultisys<Xian>().wakan < actor.stats[BaseStatses.MaxWakan.id] - .1f)
                job = ActorJobs.EnvironmentalCultivator.id;
            return;
        }
        if (actor.city == null || actor.isProfession(UnitProfession.Warrior) &&
            (actor.city.hasAttackZoneOrder() || actor.city.isInDanger()))
        {
            Core.Coordination.CoordinatedActivityService.TryContinueAssignedJob(actor, ref job);
            return;
        }
        if (ActorJobSelectionRegistry.TrySelect(actor, ref job))
        {
            if (job == ActorJobs.CultivationProgression.id) Medicine.TryUse(actor.GetExtend(), job);
            session?.Record("ai.assigned." + job, actor.id);
            return;
        }
        if (actor.isStarving() || actor.has_attack_target && actor.isEnemyTargetAlive()) return;
        if (actor.isBaby())
        {
            // 启蒙不承担成人的生产与运送。其余时间保留原版童年活动。
            if (actor.TryGetExtend(out var child) && child.TryGetComponent(out Magic beginner) &&
                beginner.CurrLevel == 0 && beginner.spirit < actor.stats[BaseStatses.MaxSpirit.id] * .8f &&
                Randy.randomChance(.06f))
            {
                job = ActorJobs.MagicCultivator.id;
                session?.Record("job." + job, actor.id);
                session?.Add("growth.child.lesson");
            }
            return;
        }
        if (SupplyOrders.Destination(actor) != null)
        {
            job = ActorJobs.DeliverMaterials.id;
            session?.Record("job." + job, actor.id);
            return;
        }
        if (ExternalPotions.PotionHeist.Select(actor))
        {
            job = ActorJobs.PotionHeist.id;
            session?.Record("job." + job, actor.id);
            return;
        }
        if (ExternalPotions.PotionActing.Select(actor))
        {
            job = ActorJobs.PotionActing.id;
            session?.Record("job." + job, actor.id);
            return;
        }
        if (ExternalPotions.PotionSearch.Select(actor))
        {
            job = ActorJobs.PotionSearch.id;
            return;
        }
        var owner = actor.GetExtend();
        // 只有愿意取舍的人在换工时查看近处，危急救阵优先，问道不打断已有差事。
        if (actor.hasTrait(ActorTraits.Deliberate.id) && !TrainingPlan.Unsafe(actor))
        {
            if (BehInquiry.Flag.Can(actor)) { job = ActorJobs.RetireFlag.id; return; }
            if (BehInquiry.Orchard.Can(actor)) { job = ActorJobs.ThinFlowers.id; return; }
            if (BehInquiry.Visit.Can(actor)) { job = ActorJobs.VisitWay.id; return; }
        }
        Ways.Visit(owner);
        bool cultivator = owner.TryGetComponent(out Xian xian);
        bool magic = owner.HasCultisys<Magic>();
        bool knight = owner.HasCultisys<Knight>() || Skills.ActionSimulation.HasPracticeConstruction(owner);
        bool personal = cultivator || magic || knight;
        var detail = LabourGroup.Detail(actor, personal);
        var goal = cultivator ? GrowthPreparation.Read(owner, xian) : default;
        bool deferred = personal && !goal.Priority && detail == DecisionDetail.Scheduled && PersonalPlans.Main.Deferred(actor)
            && !PersonalPlans.Main.Waiting(actor, out _);
        if ((!personal || deferred) &&
            Interaction.Meetings.Choose(Core.Coordination.CoordinatedActivityService.Main, actor, new WorkChoice(actor.id, 0)))
        {
            job = ActorJobs.CoordinatedActivity.id;
            return;
        }
        if (!personal)
        {
            Medicine.TryUse(owner);
            if (detail == DecisionDetail.Group) session?.Add("ai.group");
            ActorJobSelectionRegistry.TryAcceptOffer(actor, new WorkChoice(actor.id, 0), ref job);
            return;
        }
        if (deferred)
        {
            session?.Add("ai.deferred");
            ActorJobSelectionRegistry.TryAcceptOffer(actor, new WorkChoice(actor.id, 0), ref job);
            return;
        }
        var plan = PersonalPlans.Main.Get(owner);
        if (detail == DecisionDetail.Scheduled)
            plan.Reconsider = Core.WorldCalendar.Today + 5 + actor.id % 7;
        var period = Period(actor);
        int turn = period.Slot;
        plan.Period = period;
        if (magic) Society.Academy.Visit(owner);
        if (knight) Society.Order.Visit(owner);
        var choice = new WorkChoice(actor.id, turn, plan.RecentJob, plan.Repeats * 5);
        var outlook = cultivator ? GrowthOutlook.Read(owner) : default;
        var training = cultivator ? new TrainingPlan(actor, xian.CurrLevel, outlook) : default;
        bool canTrain = cultivator && TrainingPlan.Ready(actor);
        // 普通工作按日历轮值。同一天反复请求岗位不会多掷一次机会。
        bool nearby = canTrain && CultivationField.Nearby(actor.current_tile,
            owner.GetMainCultibook()?.GetCultivateMethod()?.EnvironmentRule?.Resource);
        if (nearby) session?.Add("ecology.nearby");
        if (canTrain && plan.Waiting(WorldCalendar.Today)) session?.Add("activity.eligible");
        // 紧急抢收仍需真实工位与收获目标。没有可做的事就不空留岗位。
        bool relief = !goal.Preparing && period.NeedsRelief(actor.id) &&
            VillageDuties.VillageDutyService.CanTakeCivilianJob(actor) &&
            VillageDuties.VillageOccupationService.CanTakeJob(actor, CitizenJobLibrary.farmer) &&
            FamilyFarming.FamilyFarmService.HasHarvest(actor);
        if (relief) session?.Add("activity.relief");
        bool reserved = relief || !nearby && !(canTrain && training.Behind) && !goal.Preparing &&
            !plan.TrainingDue && plan.StudyWait < 4 && TrainingPlan.Routine(actor.id, WorldCalendar.Today);
        if (cultivator)
        {
            session?.Record("choice.opportunity", actor.id);
            if (plan.Founding == FoundingStep.Found)
            {
                session?.Record("ai.founding.viable", actor.id);
                choice.Offer(ActorJobs.SectBuilder.id, plan.Priorities.Succession,
                    plan.Passed >= 2 ? WorkTier.Goal : WorkTier.Routine);
            }
            if (owner.HasItem<CraftingElixir>()) choice.Offer(ActorJobs.ElixirCrafter.id, 100, WorkTier.Commitment);
            if (owner.HasItem<CraftingArtifact>()) choice.Offer(ActorJobs.ArtifactCrafter.id, 100, WorkTier.Commitment);
        }
        if (cultivator && GeneralSettings.EnableCultibookSystems) Knowledge.Inquiry.Continue(owner, ref choice);
        bool research = false;
        if (!reserved && choice.Tier == WorkTier.Routine)
        {
            float chance = actor.hasTrait(ActorTraits.Cultivator.id) ? .8f : .2f;
            if (cultivator) chance = Math.Min(1, chance * Testing.SimulationLab.Rate("opportunity", actor));
            bool train = period.Wants(World.world.map_stats.life_dna, actor.id, chance);
            if (knight && new CondHasKnightTrainingDummy().check(actor))
            {
                float vigor = owner.TryGetComponent(out Knight fighter)
                    ? fighter.vigor / Math.Max(1, actor.stats[BaseStatses.MaxVigor.id]) : 0;
                if (fighter.level < Cultisyses.Knight.MaxUnlockedLevel || vigor < .999f)
                    plan.OfferTraining(ref choice, GrowthPath.Knight, ActorJobs.KnightCultivator.id, vigor,
                        51 + Ways.Preference(owner, Cultisyses.Knight), train, overdue: Ways.Waiting(owner, Cultisyses.Knight));
            }
            if (magic)
            {
                ref var mage = ref owner.GetCultisys<Magic>();
                float maximum = actor.stats[BaseStatses.MaxSpirit.id];
                if (maximum > 0 && (mage.spirit < maximum - .1f || !mage.practice.Ready(mage.level)) &&
                    mage.CurrLevel < Cultisyses.Magic.MaxUnlockedLevel)
                    plan.OfferTraining(ref choice, GrowthPath.Magic, ActorJobs.MagicCultivator.id,
                        mage.spirit / maximum, 51 + Ways.Preference(owner, Cultisyses.Magic), train,
                        overdue: Ways.Waiting(owner, Cultisyses.Magic));
                research = MagicWork(owner, plan, ref choice);
            }
            if (!cultivator && personal && GeneralSettings.EnableCultibookSystems && actor.hasCity() &&
                actor.city.hasBookSlots() && (actor.hasTrait(ActorTraits.OpenSource) || turn % 7 == 0))
                choice.Offer(ActorJobs.BookWriter.id, 38);
            if (cultivator)
            {
                var method = CultivateMethods.Active(owner);
                float maximum = actor.stats[BaseStatses.MaxWakan.id];
                if (canTrain && maximum > 0 && (xian.wakan < maximum - .1f || ManualTraining.CanStudy(owner)))
                {
                    var jobId = method.GetBehaviourJobId?.Invoke(owner) ?? CultivateMethods.Standard.GetBehaviourJobId(owner);
                    plan.OfferTraining(ref choice, GrowthPath.Xian, jobId, xian.wakan / maximum,
                        plan.Priorities.Train + Ways.Preference(owner, Cultisyses.Xian) + (nearby ? 12 : 0) + (outlook.Urgent ? 16 : training.Behind ? 12 : outlook.Stalled ? 8 : 0),
                        nearby || training.Wants || outlook.Urgent || outlook.ShortOfTime || outlook.Stalled, goal, training.Behind || nearby || Ways.Waiting(owner, Cultisyses.Xian));
                }
                Cultivation(owner, xian, plan, outlook, ref choice, out bool inquiry);
                research |= inquiry;
            }
        }
        plan.FinishRound(actor, research);
        if (relief && choice.Tier == WorkTier.Routine)
        {
            // 实体仍由原版职业系统分派，已经认领的工作不走这条路。
            session?.Record("ai.native", actor.id);
            return;
        }
        if ((!reserved || Core.Coordination.CoordinatedActivityService.Main.Invited(actor.id) || Interaction.Contact.Read(actor).Partner != 0) &&
            Interaction.Meetings.Choose(Core.Coordination.CoordinatedActivityService.Main, actor, choice))
        {
            job = ActorJobs.CoordinatedActivity.id;
            return;
        }
        if (ActorJobSelectionRegistry.TryAcceptOffer(actor, choice, ref job))
        {
            if (plan.Founding == FoundingStep.Found) plan.SetPassed(actor, Math.Min(3, plan.Passed + 1));
            session?.Record("ai.assigned." + job, actor.id);
            return;
        }
        if (plan.Founding == FoundingStep.Found && choice.Tier != WorkTier.Commitment &&
            (choice.Selected != ActorJobs.SectBuilder.id || reserved && choice.Tier == WorkTier.Routine))
            plan.SetPassed(actor, Math.Min(3, plan.Passed + 1));
        if (reserved && choice.Tier == WorkTier.Routine || choice.Selected == null)
        {
            Medicine.TryUse(owner);
            session?.Record("ai.native", actor.id);
            return;
        }
        if (plan.Turn != turn)
        {
            plan.Repeats = plan.RecentJob == choice.Selected ? Math.Min(4, plan.Repeats + 1) : 0;
            plan.Turn = turn;
        }
        plan.RecentJob = choice.Selected;
        job = choice.Selected;
        Medicine.TryUse(owner, job);
        session?.Record("job." + job, actor.id);
        session?.Add("ai.candidates", choice.Count);
        if (session?.Focus == actor.id) session.Record("ai.score." + choice.Tier, actor.id, amount: choice.Score);
    }

    /// <summary>只有本城实际能上工的劳动者承担离岗成本，访客和战士不占生产名额。</summary>
    internal static WorkPeriod Period(Actor actor)
    {
        var today = WorldCalendar.Today;
        if (actor.city == null || actor.isWarrior() || !actor.canWork() ||
            actor.current_tile?.zone?.city != actor.city)
            return new WorkPeriod(today, 0, 0, 0, false);
        var supply = FamilyFarming.FamilyFarmService.Reserve(actor.city);
        return new WorkPeriod(today, supply.Days, supply.Hands, supply.Essential, supply.Urgent);
    }

    /// <summary>魔网学习和卷轴共用实际研究与封存资格。</summary>
    private static bool MagicWork(ActorExtend owner, PersonalPlan plan, ref WorkChoice choice)
    {
        bool scroll = MagicScrollStudyService.ShouldStudy(owner);
        bool web = MagicWebStudyPlanner.ShouldStudy(owner);
        var tier = plan.StudyWait >= 4 ? WorkTier.Goal : WorkTier.Routine;
        if (scroll) choice.Offer(ActorJobs.MagicScrollStudent.id, 48 + 4 * plan.StudyWait - plan.Period.Cost(30), tier);
        if (web) choice.Offer(ActorJobs.MagicWebResearcher.id, 48 + 4 * plan.StudyWait - plan.Period.Cost(30), tier);
        if (MagicSpellProgressionService.ShouldImprove(owner)) choice.Offer(ActorJobs.MagicSpellResearcher.id, 47);
        if (FinishedGoods.In(owner.Base.city).Shortage(Goods.Scroll) > 0 && BehCraftMagicScroll.CanCraft(owner)) choice.Offer(ActorJobs.MagicScrollCrafter.id, 32);
        return web || scroll;
    }

    /// <summary>选择能做的前置步骤。传承受阻时继续其他活动，等人物关系、地点或功法改变。</summary>
    private static void Cultivation(ActorExtend owner, Xian xian, PersonalPlan plan, GrowthOutlook outlook, ref WorkChoice choice, out bool research)
    {
        var actor = owner.Base;
        bool senior = xian.CurrLevel >= XianLevels.Yuanying;
        var goal = owner.TryGetComponent(out ActorCultibookState study) ? new PracticeGoal(study) : default;
        bool seeking = owner.HasCultibook() && (goal.Missing || outlook.Reconsider ||
            new PathSupport(owner).Missing > 0 && goal.Value == 0);
        bool teaching = goal.Threshold > 0 && goal.Source == PracticeEvent.Teach && !goal.Missing;
        bool home = actor.hasHouse();
        if (GeneralSettings.EnableAMSystems)
        {
            if (senior && (owner.CanRecruit() || new CondApprenticeNeedTeaching().check(actor)))
                choice.Offer(ActorJobs.MasterDuty.id, (plan.Founding == FoundingStep.Recruit ? 58 : teaching ? 51 : 42) + (int)(18 * (OpportunityWorld.Current.PracticeSupport(owner)?.Affinity(owner, FortuneUse.Study) ?? 0)));
            if (new CondNeedMaster().check(actor) || new CondMasterCultivating().check(actor))
                choice.Offer(ActorJobs.ApprenticeDuty.id, seeking ? 55 : 37);
        }
        if ((senior || owner.HasCultibook() && PathSupport.CanRevise(owner)) && GeneralSettings.EnableCultibookSystems && (home || !owner.HasCultibook() && Workshop.Site(actor, out _) != null) &&
            (!owner.HasCultibook() || new CondCanImproveCultibook().check(actor)))
            choice.Offer(ActorJobs.CultibookResearcher.id, plan.Founding == FoundingStep.Study || seeking ? 57 : 42);
        if (home && (owner.HasCultibook() || new CondHasSkill().check(actor) || owner.HasMaster<Libraries.ElixirAsset>() ||
            owner.HasComponent<Core.Knowledge.StudyNotes>() || owner.GetItems().Any(Knowledge.Scholarship.CanRecord)))
            choice.Offer(ActorJobs.BookWriter.id, actor.hasTrait(ActorTraits.OpenSource) ? 46 : 28);
        if (GeneralSettings.EnableTalismanSystems && FinishedGoods.In(actor.city).Shortage(Goods.Seal) > 0 && owner.HasComponent<XianBase>() &&
            new CondHasEnoughWakan().check(actor) && BehCraftTalisman.CanCraft(owner))
            choice.Offer(ActorJobs.TalismanCrafter.id, 31);
        Production(owner, xian.CurrLevel, plan, ref choice, out research);
        if (GeneralSettings.EnableCultibookSystems && Knowledge.Inquiry.Offer(owner, ref choice)) research = true;
        var sect = owner.sect;
        if (sect == null) return;
        if (GeneralSettings.EnableCultibookSystems)
        {
            if (SectPersonnelEvaluator.CanManageSectPersonnel(actor)) choice.Offer(ActorJobs.SectDuty.id, 43);
            if ((seeking || Randy.randomChance(SectTraitRules.GetSectStudyJobChance(sect))) && SectScriptureStudyPlanner.CanPlan(actor))
                choice.Offer(ActorJobs.SectStudy.id, goal.Missing ? 70 : seeking ? 66 : 52);
            if (Randy.randomChance(SectTraitRules.GetSectAffairJobChance(sect)) && SectAffairExecutionPolicy.CanExecuteAny(actor))
                choice.Offer(ActorJobs.SectAffair.id, plan.Priorities.Service + 4);
        }
        if (Randy.randomChance(SectConst.SectTreasureJobChance) && SectTreasurePlanner.CanPlanAny(actor))
            choice.Offer(ActorJobs.SectTreasure.id, 51);
    }
}
