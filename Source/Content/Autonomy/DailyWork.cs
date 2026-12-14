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

/// <summary>只在人物自然换工时仲裁。移动、付费、合作与产出继续由实际工作负责。</summary>
internal static partial class DailyWork
{
    /// <summary>先挡住直接控制和已在执行的旅程，再处理承诺和可自由选择的活动。</summary>
    internal static void Select(Actor actor, ref string job)
    {
        if (actor?.data == null || !actor.isAlive() || !actor.isSapient() ||
            ControllableUnit.isControllingUnit(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
            MainWorldActorTasks.Instance.Owns(actor) || ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out _, out _) == true) return;
        var session = Testing.SimulationLab.Active?.Session;
        session?.Record("ai.request", actor.id);
        if (actor.city == null || actor.isProfession(UnitProfession.Warrior) &&
            (actor.city.hasAttackZoneOrder() || actor.city.isInDanger()))
        {
            Core.Coordination.CoordinatedActivityService.TryContinueAssignedJob(actor, ref job);
            return;
        }
        if (ActorJobSelectionRegistry.TrySelect(actor, ref job))
        {
            session?.Record("ai.assigned." + job, actor.id);
            return;
        }
        if (actor.isBaby() || actor.isStarving() || actor.has_attack_target && actor.isEnemyTargetAlive()) return;
        if (SupplyOrders.Destination(actor) != null)
        {
            job = ActorJobs.DeliverMaterials.id;
            session?.Record("job." + job, actor.id);
            return;
        }
        var owner = actor.GetExtend();
        bool cultivator = owner.TryGetComponent(out Xian xian);
        bool magic = owner.HasCultisys<Magic>();
        bool knight = owner.HasCultisys<Knight>() || Skills.ConstructedAbilityService.HasPracticeConstruction(owner);
        bool personal = cultivator || magic || knight;
        var detail = LabourGroup.Detail(actor, personal);
        if (!personal)
        {
            if (detail == DecisionDetail.Group) session?.Add("ai.group");
            ActorJobSelectionRegistry.TryAcceptOffer(actor, new WorkChoice(actor.id, 0), ref job);
            return;
        }
        if (detail == DecisionDetail.Scheduled && PersonalPlans.Main.Deferred(actor))
        {
            session?.Add("ai.deferred");
            ActorJobSelectionRegistry.TryAcceptOffer(actor, new WorkChoice(actor.id, 0), ref job);
            return;
        }
        var plan = PersonalPlans.Main.Get(owner);
        if (detail == DecisionDetail.Scheduled)
            plan.Reconsider = Core.Performance.SimulationTime.DiagnosticTime + 5 + actor.id % 7;
        int turn = ++plan.Turn;
        var choice = new WorkChoice(actor.id, turn, plan.RecentJob, plan.Repeats * 5);
        bool reserved = turn % 5 is 0 or 2;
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
        string practice = null;
        bool research = false;
        if (!reserved && choice.Tier == WorkTier.Routine)
        {
            float chance = actor.hasTrait(ActorTraits.Cultivator.id) ? .8f : .2f;
            if (cultivator) chance = Math.Min(1, chance * Testing.SimulationLab.Rate("opportunity", actor));
            bool train = Randy.randomChance(chance);
            var growth = new WorkChoice(actor.id, turn, plan.RecentJob, plan.Repeats * 5);
            if (knight && new CondHasKnightTrainingDummy().check(actor)) growth.Offer(ActorJobs.KnightCultivator.id, 51);
            if (magic)
            {
                growth.Offer(ActorJobs.MagicCultivator.id, 51);
                MagicWork(owner, ref choice);
            }
            if (cultivator)
            {
                var method = owner.GetMainCultibook()?.GetCultivateMethod() ?? CultivateMethods.Standard;
                if (xian.wakan < actor.stats[BaseStatses.MaxWakan.id] - .1f && (method.CanCultivate?.Invoke(owner) ?? true))
                    growth.Offer(method.GetBehaviourJobId?.Invoke(owner), plan.Priorities.Train);
                Cultivation(owner, xian, plan, ref choice, out research);
            }
            practice = growth.Selected;
            if (train || plan.PracticeWait >= 2)
                choice.Offer(practice, (train ? 62 : 45) + 6 * plan.PracticeWait,
                    plan.PracticeWait >= 4 ? WorkTier.Goal : WorkTier.Routine);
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
            plan.FinishRound(actor, null, practice, research);
            session?.Record("ai.native", actor.id);
            return;
        }
        plan.FinishRound(actor, choice.Selected, practice, research);
        plan.Repeats = plan.RecentJob == choice.Selected ? Math.Min(4, plan.Repeats + 1) : 0;
        plan.RecentJob = choice.Selected;
        job = choice.Selected;
        session?.Record("job." + job, actor.id);
        session?.Add("ai.candidates", choice.Count);
        if (session?.Focus == actor.id) session.Record("ai.score." + choice.Tier, actor.id, amount: choice.Score);
    }

    /// <summary>魔网学习和卷轴共用实际研究与封存资格。</summary>
    private static void MagicWork(ActorExtend owner, ref WorkChoice choice)
    {
        if (MagicScrollStudyService.ShouldStudy(owner)) choice.Offer(ActorJobs.MagicScrollStudent.id, 48);
        if (MagicWebStudyPlanner.ShouldStudy(owner)) choice.Offer(ActorJobs.MagicWebResearcher.id, 48);
        if (MagicSpellProgressionService.ShouldImprove(owner)) choice.Offer(ActorJobs.MagicSpellResearcher.id, 47);
        if (BehCraftMagicScroll.CanCraft(owner)) choice.Offer(ActorJobs.MagicScrollCrafter.id, 32);
    }

    /// <summary>选择能做的前置步骤。传承受阻时继续其他活动，等人物关系、地点或功法改变。</summary>
    private static void Cultivation(ActorExtend owner, Xian xian, PersonalPlan plan, ref WorkChoice choice, out bool research)
    {
        var actor = owner.Base;
        bool senior = xian.CurrLevel >= XianLevels.Yuanying;
        bool home = actor.hasHouse();
        if (GeneralSettings.EnableAMSystems)
        {
            if (senior && (owner.CanRecruit() || new CondApprenticeNeedTeaching().check(actor)))
                choice.Offer(ActorJobs.MasterDuty.id, plan.Founding == FoundingStep.Recruit ? 58 : 42);
            if (new CondNeedMaster().check(actor) || new CondMasterCultivating().check(actor))
                choice.Offer(ActorJobs.ApprenticeDuty.id, 37);
        }
        if (senior && GeneralSettings.EnableCultibookSystems && (home || !owner.HasCultibook() && Workshop.Site(actor, out _) != null) &&
            (!owner.HasCultibook() || new CondCanImproveCultibook().check(actor)))
            choice.Offer(ActorJobs.CultibookResearcher.id, plan.Founding == FoundingStep.Study ? 57 : 42);
        if (home && (owner.HasCultibook() || new CondHasSkill().check(actor) || owner.HasMaster<Libraries.ElixirAsset>()))
            choice.Offer(ActorJobs.BookWriter.id, actor.hasTrait(ActorTraits.OpenSource) ? 46 : 28);
        if (GeneralSettings.EnableTalismanSystems && owner.HasComponent<XianBase>() &&
            new CondHasEnoughWakan().check(actor) && BehCraftTalisman.CanCraft(owner))
            choice.Offer(ActorJobs.TalismanCrafter.id, 31);
        Production(owner, xian.CurrLevel, plan, ref choice, out research);
        var sect = owner.sect;
        if (sect == null) return;
        if (GeneralSettings.EnableCultibookSystems)
        {
            if (SectPersonnelEvaluator.CanManageSectPersonnel(actor)) choice.Offer(ActorJobs.SectDuty.id, 43);
            if (Randy.randomChance(SectTraitRules.GetSectStudyJobChance(sect)) && SectScriptureStudyPlanner.CanPlan(actor))
                choice.Offer(ActorJobs.SectStudy.id, 52);
            if (Randy.randomChance(SectTraitRules.GetSectAffairJobChance(sect)) && SectAffairExecutionPolicy.CanExecuteAny(actor))
                choice.Offer(ActorJobs.SectAffair.id, plan.Priorities.Service + 4);
        }
        if (Randy.randomChance(SectConst.SectTreasureJobChance) && SectTreasurePlanner.CanPlanAny(actor))
            choice.Offer(ActorJobs.SectTreasure.id, 51);
    }
}
