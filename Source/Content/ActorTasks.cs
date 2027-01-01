using ai.behaviours;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Behaviours.Apprentices;
using Cultiway.Content.Behaviours.Masters;
using Cultiway.Content.Const;
using Cultiway.Core.CollectiveProjects;

namespace Cultiway.Content;

public partial class ActorTasks : ExtendLibrary<BehaviourTaskActor, ActorTasks>
{
    /// <summary>寻访本城可见的药材与遗物。</summary>
    public static BehaviourTaskActor PotionSearch { get; private set; }
    /// <summary>偷盗者短途潜入敌村，得手后返回。</summary>
    public static BehaviourTaskActor PotionHeist { get; private set; }
    /// <summary>追踪同途径序列一，到达后重查敌意。</summary>
    public static BehaviourTaskActor PotionRivalry { get; private set; }
    /// <summary>成神仪式中的追猎，与原件争夺共用到场复核。</summary>
    public static BehaviourTaskActor PotionRitualHunt { get; private set; }
    /// <summary>先走到城仓，再攻击和取回所缺原件。</summary>
    public static BehaviourTaskActor PotionRaid { get; private set; }
    /// <summary>换工时就近完成本阶扮演。</summary>
    public static BehaviourTaskActor PotionActing { get; private set; }
    /// <summary>主动服药、运功和处置余药。</summary>
    public static BehaviourTaskActor Medicine { get; private set; }
    public static BehaviourTaskActor DailyXianCultivate        { get; private set; }
    public static BehaviourTaskActor DailyPlantXianCultivate   { get; private set; }
    /// <summary>按主修手法自娱，不占行功时段。</summary>
    /// <summary>疏花留实</summary>
    public static BehaviourTaskActor ThinFlowers { get; private set; }
    /// <summary>撤旗救阵</summary>
    public static BehaviourTaskActor RetireFlag { get; private set; }
    /// <summary>异业问道</summary>
    public static BehaviourTaskActor VisitWay { get; private set; }
    /// <summary>落笔成真。</summary>
    public static BehaviourTaskActor Inscribe { get; private set; }
    /// <summary>让印或收回。</summary>
    public static BehaviourTaskActor GrantWork { get; private set; }
    /// <summary>接印续作。</summary>
    public static BehaviourTaskActor TakeWork { get; private set; }
    /// <summary>将实种交给内境。</summary>
    public static BehaviourTaskActor SowWork { get; private set; }
    /// <summary>入画。</summary>
    public static BehaviourTaskActor EnterWork { get; private set; }
    /// <summary>与人论道。</summary>
    public static BehaviourTaskActor Debate { get; private set; }
    /// <summary>增订旧诀。</summary>
    public static BehaviourTaskActor Amend { get; private set; }
    /// <summary>另投一脉。</summary>
    public static BehaviourTaskActor Turn { get; private set; }
    /// <summary>行艺，按本人所学执行下一步。</summary>
    public static BehaviourTaskActor PractiseArt { get; private set; }
    public static BehaviourTaskActor Taste { get; private set; }
    public static BehaviourTaskActor DefyFate { get; private set; }
    public static BehaviourTaskActor Bequeath { get; private set; }
    public static BehaviourTaskActor Rehearse { get; private set; }
    /// <summary>主动接受合练。</summary>
    public static BehaviourTaskActor Ensemble { get; private set; }
    /// <summary>停止合练。</summary>
    public static BehaviourTaskActor Solo { get; private set; }
    public static BehaviourTaskActor DailyEnvironmentalCultivate { get; private set; }
    public static BehaviourTaskActor DailyMagicMeditate        { get; private set; }
    /// <summary>城市训练假人任务；练习已学战技，骑士也在这里积累斗气。</summary>
    public static BehaviourTaskActor DailyKnightTrain          { get; private set; }

    /// <summary>元婴离体后持续寻主、接近并结算一次夺舍。</summary>
    public static BehaviourTaskActor YuanyingPossession { get; private set; }
    /// <summary>调用通用进阶服务执行当前体系候选过渡的行为任务。</summary>
    public static BehaviourTaskActor CultivationProgression    { get; private set; }
    /// <summary>执行自然工作选择器已经认领的常规集体工程。</summary>
    public static BehaviourTaskActor ExecuteCollectiveProject  { get; private set; }
    /// <summary>认领并执行能够抢占普通工作的应急集体工程。</summary>
    public static BehaviourTaskActor ExecuteEmergencyCollectiveProject { get; private set; }
    /// <summary>从探索前沿选择未查明的方向。</summary>
    public static BehaviourTaskActor Survey { get; private set; }
    /// <summary>家庭按实际路线迁往新驻地。</summary>
    public static BehaviourTaskActor SettleDistrict { get; private set; }
    /// <summary>多人协作任务。</summary>
    public static BehaviourTaskActor CoordinatedActivity { get; private set; }
    public static BehaviourTaskActor StudyMagicWeb             { get; private set; }
    public static BehaviourTaskActor StudyMagicScroll          { get; private set; }
    public static BehaviourTaskActor ImproveMagicSpell         { get; private set; }
    /// <summary>接续从街区交来的短差，完成后再回到住宅。</summary>
    public static BehaviourTaskActor ResidentErrand { get; private set; }
    /// <summary>运送或领取一批实际材料。</summary>
    public static BehaviourTaskActor DeliverMaterials { get; private set; }
    public static BehaviourTaskActor LookForHerbs { get; private set; }
    public static BehaviourTaskActor CraftElixir  { get; private set; }
    public static BehaviourTaskActor FindNewElixir { get; private set; }
    public static BehaviourTaskActor CraftTalisman { get; private set; }
    public static BehaviourTaskActor CraftMagicScroll { get; private set; }
    public static BehaviourTaskActor CraftArtifact { get; private set; }
    public static BehaviourTaskActor CreateCultibook { get; private set; }
    public static BehaviourTaskActor ImproveCultibook { get; private set; }
    /// <summary>玩家结束附体后前往指定世界地块的专用任务。</summary>
    public static BehaviourTaskActor ControlledMoveToTile { get; private set; }
    public static BehaviourTaskActor BuildSect { get; private set; }
    public static BehaviourTaskActor Investigate { get; private set; }
    public static BehaviourTaskActor WriteBook { get; private set; }
    public static BehaviourTaskActor CallSourceSpawner { get; private set; }
    public static BehaviourTaskActor CoordinateSkavenPack { get; private set; }
    public static BehaviourTaskActor CoordinateChaosWarband { get; private set; }
    public static BehaviourTaskActor SwitchCultibook { get; private set; }
    public static BehaviourTaskActor TravelToCity { get; private set; }
    public static BehaviourTaskActor FindSectJob { get; private set; }
    public static BehaviourTaskActor EvaluateSectPersonnel { get; private set; }
    public static BehaviourTaskActor RecruitSectMember { get; private set; }
    public static BehaviourTaskActor StudySectScripture { get; private set; }
    public static BehaviourTaskActor DoSectChore { get; private set; }
    public static BehaviourTaskActor TryBuildSectBuilding { get; private set; }
    public static BehaviourTaskActor BuildSectBuilding { get; private set; }
    public static BehaviourTaskActor OrganizeSectScripture { get; private set; }
    public static BehaviourTaskActor LectureSectCultibook { get; private set; }
    public static BehaviourTaskActor ContributeSectTreasure { get; private set; }
    public static BehaviourTaskActor ClaimSectTreasure { get; private set; }
    
    // 师徒系统任务
    public static BehaviourTaskActor RecruitApprentice { get; private set; }
    public static BehaviourTaskActor TeachApprentice { get; private set; }
    public static BehaviourTaskActor SeekMaster { get; private set; }
    public static BehaviourTaskActor FollowMaster { get; private set; }

    [GetOnly("random_move")] public static BehaviourTaskActor RandomMove { get; private set; }

    [GetOnly("end_job")] public static BehaviourTaskActor EndJob { get; private set; }
    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        InitYaoTasks();
        var repair = AssetManager.tasks_actor.get("repair_equipment");
        var spellRepair = new BehRepairByConstruction();
        repair.addBeh(spellRepair);
        repair.list.RemoveAt(repair.list.Count - 1);
        repair.list.Insert(0, spellRepair);

        InitVillageOccupationTasks();
        InitFamilyFarmTasks();
        YuanyingPossession.addBeh(new BehYuanyingPossession());
        YuanyingPossession.setIcon("cultiway/icons/achievements/nascent_soul_formed");

        ControlledMoveToTile.addBeh(new BehGoToTileTarget());
        ControlledMoveToTile.setIcon("ui/icons/iconArrowDestination");

        PotionSearch.addBeh(new ExternalPotions.PotionSearch.Visit(false));
        PotionSearch.addBeh(new BehGoToTileTarget());
        PotionSearch.addBeh(new ExternalPotions.PotionSearch.Visit(true));
        PotionSearch.addBeh(new BehGoToTileTarget());
        PotionSearch.addBeh(new ExternalPotions.PotionSearch.Deliver());
        PotionSearch.setIcon("cultiway/icons/artifact_atoms/crystal");
        PotionHeist.addBeh(new ExternalPotions.PotionHeist.Step(false));
        PotionHeist.addBeh(new BehGoToTileTarget());
        PotionHeist.addBeh(new ExternalPotions.PotionHeist.Step(true));
        PotionHeist.addBeh(new BehGoToTileTarget());
        PotionHeist.setIcon("cultiway/icons/skills/haste_blessing");
        foreach (var pursuit in new[] { PotionRivalry, PotionRitualHunt })
        {
            pursuit.addBeh(new ExternalPotions.PotionRivalry.Step(false));
            pursuit.addBeh(new BehGoToTileTarget());
            pursuit.addBeh(new ExternalPotions.PotionRivalry.Step(true));
            pursuit.setIcon("cultiway/icons/artifact_atoms/crystal");
        }
        PotionRaid.addBeh(new ExternalPotions.PotionRaid.Step(false));
        PotionRaid.addBeh(new BehGoToTileTarget());
        PotionRaid.addBeh(new ExternalPotions.PotionRaid.Step(true));
        PotionRaid.setIcon("cultiway/icons/artifact_atoms/crystal");
        PotionActing.addBeh(new ExternalPotions.PotionActing.Step(false));
        PotionActing.addBeh(new BehGoToTileTarget());
        PotionActing.addBeh(new BehRandomWait(.5f, 1.2f, true));
        PotionActing.addBeh(new ExternalPotions.PotionActing.Step(true));
        PotionActing.setIcon("cultiway/icons/iconElixirCauldron");

        Medicine.addBeh(new Crafting.UseMedicine());
        Medicine.setIcon("cultiway/icons/iconElixirCauldron");
        DailyXianCultivate.addBeh(new Autonomy.OptionalPreparation(new Behaviours.Conditions.CondCanSwitchCultibook(), new BehSwitchCultibook()));
        DailyXianCultivate.addBeh(new BehFindMeditationSite());
        DailyXianCultivate.addBeh(new BehMeditationShelter(true));
        DailyXianCultivate.addBeh(new BehXianCultivate());
        DailyXianCultivate.addBeh(new BehMeditationShelter(false));
        DailyXianCultivate.setIcon("cultiway/icons/iconCultivation");

        DailyMagicMeditate.addBeh(new BehMagicMeditate());
        DailyMagicMeditate.setIcon("cultiway/icons/iconMagic");

        DailyKnightTrain.addBeh(new BehFindKnightTrainingDummy());
        DailyKnightTrain.addBeh(new BehGetTargetBuildingMainTile());
        DailyKnightTrain.addBeh(new BehGoToTileTarget());
        DailyKnightTrain.addBeh(new BehLookAtBuildingTarget());
        DailyKnightTrain.addBeh(new Autonomy.CalendarExercise(AngleAnimationTarget.Building, TimeScales.DaysPerMonth));
        DailyKnightTrain.addBeh(new BehPracticeConstruction());
        DailyKnightTrain.addBeh(new BehKnightTrain());
        DailyKnightTrain.setIcon("cultiway/icons/iconCultivation");

        CultivationProgression.addBeh(new BehCultivationProgression());
        CultivationProgression.setIcon("cultiway/icons/iconCultivation");

        ExecuteCollectiveProject.addBeh(new BehPrepareCollectiveProject(false));
        ExecuteCollectiveProject.addBeh(new BehGoToTileTarget());
        ExecuteCollectiveProject.addBeh(new BehExecuteCollectiveProject());
        ExecuteCollectiveProject.addBeh(new BehEndJob());
        ExecuteCollectiveProject.setIcon("ui/Icons/iconShowTasks");

        ExecuteEmergencyCollectiveProject.addBeh(new BehPrepareCollectiveProject(true));
        ExecuteEmergencyCollectiveProject.addBeh(new BehGoToTileTarget());
        ExecuteEmergencyCollectiveProject.addBeh(new BehExecuteCollectiveProject());
        ExecuteEmergencyCollectiveProject.addBeh(new BehEndJob());
        ExecuteEmergencyCollectiveProject.setIcon("ui/Icons/iconWarning");

        Survey.addBeh(new Exploration.BehSurvey());
        Survey.addBeh(new BehEndJob());
        Survey.setIcon("ui/Icons/iconShowTasks");
        SettleDistrict.addBeh(new Administration.BehSettleDistrict());
        SettleDistrict.addBeh(new BehEndJob());
        SettleDistrict.setIcon("ui/Icons/iconShowTasks");
        CoordinatedActivity.addBeh(new BehCoordinatedActivity());
        CoordinatedActivity.addBeh(new BehEndJob());
        CoordinatedActivity.setIcon("ui/Icons/iconShowTasks");

        StudyMagicWeb.addBeh(new BehStudyMagicWeb());
        StudyMagicWeb.setIcon("cultiway/icons/iconMagic");

        StudyMagicScroll.force_hand_tool = "book";
        StudyMagicScroll.cancellable_by_reproduction = true;
        StudyMagicScroll.cancellable_by_socialize = true;
        StudyMagicScroll.addBeh(new BehStudyMagicScroll());
        StudyMagicScroll.setIcon("cultiway/icons/iconCraftMagicScroll");

        ImproveMagicSpell.force_hand_tool = "book";
        ImproveMagicSpell.cancellable_by_reproduction = true;
        ImproveMagicSpell.cancellable_by_socialize = true;
        ImproveMagicSpell.addBeh(new Autonomy.CalendarWait(
            MagicSetting.MagicSpellImprovementStudyMinMonths * TimeScales.DaysPerMonth,
            MagicSetting.MagicSpellImprovementStudyMaxMonths * TimeScales.DaysPerMonth));
        ImproveMagicSpell.addBeh(new BehImproveMagicSpell());
        ImproveMagicSpell.setIcon("cultiway/icons/iconMagic");

        DailyPlantXianCultivate.addBeh(new BehOutdoorCultivationWait(TimeScales.SecPerYear, TimeScales.SecPerYear * 5));
        DailyPlantXianCultivate.addBeh(new BehPlantXianCultivate());
        DailyPlantXianCultivate.setIcon("cultiway/icons/iconCultivation");

        Ensemble.addBeh(new BehSetResponse(true));
        Solo.addBeh(new BehSetResponse(false));
        Ensemble.setIcon("cultiway/icons/iconCultivation");
        Solo.setIcon("cultiway/icons/iconCultivation");
        ThinFlowers.addBeh(BehInquiry.Orchard);
        ThinFlowers.setIcon("cultiway/icons/iconCultivation");
        RetireFlag.addBeh(BehInquiry.Flag);
        RetireFlag.setIcon("cultiway/icons/iconCultivation");
        VisitWay.addBeh(BehInquiry.Visit);
        VisitWay.setIcon("cultiway/icons/iconCultivation");
        Inscribe.addBeh(BehInquiry.Inscribe);
        Inscribe.setIcon("cultiway/icons/iconCultivation");
        GrantWork.addBeh(BehInquiry.GrantWork);
        GrantWork.setIcon("cultiway/icons/iconCultivation");
        TakeWork.addBeh(BehInquiry.TakeWork);
        TakeWork.setIcon("cultiway/icons/iconCultivation");
        SowWork.addBeh(BehInquiry.SowWork);
        SowWork.setIcon("cultiway/icons/iconCultivation");
        EnterWork.addBeh(BehInquiry.EnterWork);
        EnterWork.setIcon("cultiway/icons/iconCultivation");
        Debate.addBeh(BehInquiry.Debate);
        Debate.setIcon("cultiway/icons/iconCultivation");
        Amend.addBeh(BehInquiry.Amend);
        Amend.setIcon("cultiway/icons/iconCultivation");
        Turn.addBeh(BehInquiry.Turn);
        Turn.setIcon("cultiway/icons/iconCultivation");
        PractiseArt.addBeh(BehInquiry.PractiseArt);
        Taste.addBeh(BehInquiry.Taste);
        DefyFate.addBeh(BehInquiry.DefyFate);
        Bequeath.addBeh(BehInquiry.Bequeath);
        PractiseArt.setIcon("cultiway/icons/iconElixirCauldron");
        Taste.setIcon("cultiway/icons/iconElixirCauldron");
        DefyFate.setIcon("cultiway/icons/iconElixirCauldron");
        Bequeath.setIcon("cultiway/icons/iconElixirCauldron");
        Rehearse.addBeh(new BehRehearse());
        Rehearse.setIcon("cultiway/icons/iconCultivation");
        DailyEnvironmentalCultivate.addBeh(new Autonomy.OptionalPreparation(new Behaviours.Conditions.CondCanSwitchCultibook(), new BehSwitchCultibook()));
        DailyEnvironmentalCultivate.addBeh(new BehFindEnvironmentalCultivationSite());
        DailyEnvironmentalCultivate.addBeh(new BehEnvironmentalCultivate());
        DailyEnvironmentalCultivate.setIcon("cultiway/icons/iconCultivation");

        ResidentErrand.addBeh(new Autonomy.ResidentErrand());
        DeliverMaterials.addBeh(new Autonomy.DeliverMaterials());
        LookForHerbs.addBeh(new BehFindTargetForCollector());
        LookForHerbs.addBeh(new BehGoToActorTarget());
        LookForHerbs.addBeh(new BehHarvestHerb());

        // TODO: 设置图标
        CraftElixir.addBeh(new Autonomy.Workshop());
        CraftElixir.addBeh(new BehGoToTileTarget());
        CraftElixir.addBeh(new Autonomy.WorkshopArrival());
        CraftElixir.addBeh(new BehFindElixirToCraft());
        CraftElixir.addBeh(new BehCraftElixir());
        CraftElixir.addBeh(new BehExitBuilding());
        CraftElixir.setIcon("cultiway/icons/iconElixirCauldron");
        
        FindNewElixir.addBeh(new Autonomy.Workshop());
        FindNewElixir.addBeh(new BehGoToTileTarget());
        FindNewElixir.addBeh(new Autonomy.WorkshopArrival());
        FindNewElixir.addBeh(new Autonomy.WorkshopTime("research", 6, Core.Visuals.ActorActions.ActorActionId.Study));
        FindNewElixir.addBeh(new BehFindNewElixir());
        FindNewElixir.addBeh(new BehExitBuilding());
        FindNewElixir.setIcon("cultiway/icons/iconElixirCauldron");
        
        CreateCultibook.addBeh(new Autonomy.Workshop());
        CreateCultibook.addBeh(new BehGoToTileTarget());
        CreateCultibook.addBeh(new Autonomy.WorkshopArrival());
        CreateCultibook.addBeh(new BehPrepareCreateCultibook());
        CreateCultibook.addBeh(new BehCreateCultibook());
        CreateCultibook.addBeh(new BehExitBuilding());
        
        BuildSect.addBeh(new BehBuildSect());
        
        CraftTalisman.addBeh(new Autonomy.WorkshopTime("seal", 1));
        CraftTalisman.addBeh(new BehCraftTalisman());

        CraftMagicScroll.addBeh(new Autonomy.WorkshopTime("scroll", 2));
        CraftMagicScroll.addBeh(new BehCraftMagicScroll());
        CraftMagicScroll.setIcon("cultiway/icons/iconCraftMagicScroll");

        CraftArtifact.addBeh(new Autonomy.Workshop());
        CraftArtifact.addBeh(new BehGoToTileTarget());
        CraftArtifact.addBeh(new Autonomy.WorkshopArrival());
        CraftArtifact.addBeh(new BehFindArtifactToCraft());
        CraftArtifact.addBeh(new BehCraftArtifact());
        CraftArtifact.addBeh(new BehExitBuilding());
        CraftArtifact.setIcon("cultiway/icons/iconElixirCauldron");
        
        Investigate.addBeh(new Knowledge.Investigation(false));
        Investigate.addBeh(new Autonomy.Workshop());
        Investigate.addBeh(new BehGoToTileTarget());
        Investigate.addBeh(new Autonomy.WorkshopArrival());
        Investigate.addBeh(new Autonomy.WorkshopTime("inquiry", 8, Core.Visuals.ActorActions.ActorActionId.Study));
        Investigate.addBeh(new Knowledge.Investigation(true));
        Investigate.addBeh(new BehExitBuilding());
        Investigate.addBeh(new BehEndJob());
        Investigate.setIcon("cultiway/icons/iconWriting");

        WriteBook.addBeh(new BehBuildingTargetHome());
        WriteBook.addBeh(new BehGetTargetBuildingMainTile());
        WriteBook.addBeh(new BehGoToTileTarget());
        WriteBook.addBeh(new BehStayInBuildingTarget());
        WriteBook.addBeh(new Autonomy.WorkshopTime("book", 12, Core.Visuals.ActorActions.ActorActionId.Study));
        WriteBook.addBeh(new BehWriteBook());
        WriteBook.addBeh(new BehExitBuilding());
        WriteBook.addBeh(new BehEndJob());
        WriteBook.setIcon("cultiway/icons/iconWriting");
        
        CallSourceSpawner.addBeh(new BehHoldSimpleCeremony());
        CallSourceSpawner.addBeh(new BehCallSourceSpawner());
        CallSourceSpawner.addBeh(new BehEndJob());

        CoordinateSkavenPack.addBeh(new BehCoordinateSkavenPack());
        CoordinateChaosWarband.addBeh(new BehCoordinateChaosWarband());

        SwitchCultibook.addBeh(new BehSwitchCultibook());
        SwitchCultibook.addBeh(new BehEndJob());
        SwitchCultibook.setIcon("cultiway/icons/iconCultivation");

        TravelToCity.addBeh(new BehTravelToCity());
        TravelToCity.addBeh(new BehTravelByConstruction());
        TravelToCity.addBeh(new BehGoToTileTarget());
        TravelToCity.addBeh(new BehRandomWait(5f, 15f));
        TravelToCity.addBeh(new BehEndJob());
        TravelToCity.setIcon("cultiway/icons/plots/iconTrainNet");

        FindSectJob.addBeh(new BehFindSectJob());
        FindSectJob.setIcon("ui/Icons/iconShowTasks");

        EvaluateSectPersonnel.addBeh(new BehEvaluateSectPersonnel());
        EvaluateSectPersonnel.addBeh(new BehEndJob());
        EvaluateSectPersonnel.setIcon("ui/icons/iconInterestingPeople");

        RecruitSectMember.addBeh(new BehRecruitSectMember());
        RecruitSectMember.addBeh(new BehEndJob());
        RecruitSectMember.setIcon("cultiway/icons/iconMasterApprentice");

        StudySectScripture.force_hand_tool = "book";
        StudySectScripture.cancellable_by_reproduction = true;
        StudySectScripture.cancellable_by_socialize = true;
        StudySectScripture.addBeh(new BehFindSectResidenceTile("StudyScriptureTarget"));
        StudySectScripture.addBeh(new BehGoToTileTarget());
        StudySectScripture.addBeh(new BehTryReadSectScripture());
        StudySectScripture.addBeh(new BehFinishReading());
        StudySectScripture.addBeh(new BehEndJob());
        StudySectScripture.setIcon("ui/icons/iconBooks");

        DoSectChore.force_hand_tool = "hammer";
        DoSectChore.cancellable_by_reproduction = true;
        DoSectChore.cancellable_by_socialize = true;
        DoSectChore.addBeh(new BehFindSectChoreTile());
        DoSectChore.addBeh(new BehGoToTileTarget());
        DoSectChore.addBeh(new BehRandomWait(0.5f, 1.2f, true));
        DoSectChore.addBeh(new BehAngleAnimation(AngleAnimationTarget.Tile, "event:/SFX/CIVILIZATIONS/BuildRoad", 0.8f, 40f, true, true));
        DoSectChore.addBeh(new BehAngleAnimation(AngleAnimationTarget.Tile, "event:/SFX/CIVILIZATIONS/BuildRoad", 0.8f, 40f, true, true));
        DoSectChore.addBeh(new BehAngleAnimation(AngleAnimationTarget.Tile, "event:/SFX/CIVILIZATIONS/BuildRoad", 0f, 40f, true, true));
        DoSectChore.addBeh(new BehDoSectChore());
        DoSectChore.addBeh(new BehEndJob());
        DoSectChore.setIcon("ui/icons/iconBuildings");

        TryBuildSectBuilding.force_hand_tool = "hammer";
        TryBuildSectBuilding.cancellable_by_reproduction = true;
        TryBuildSectBuilding.cancellable_by_socialize = true;
        TryBuildSectBuilding.addBeh(new BehFindSectConstructionBuilding());
        TryBuildSectBuilding.addBeh(new BehSetNextTask(BuildSectBuilding.id, false, true));
        TryBuildSectBuilding.setIcon("ui/Icons/citizen_jobs/iconCitizenJobBuilder");

        BuildSectBuilding.force_hand_tool = "hammer";
        BuildSectBuilding.cancellable_by_reproduction = true;
        BuildSectBuilding.cancellable_by_socialize = true;
        BuildSectBuilding.addBeh(new BehCheckSectBuildingUnderConstruction());
        BuildSectBuilding.addBeh(new BehFindConstructionTile());
        BuildSectBuilding.addBeh(new BehGoToTileTarget());
        for (int i = 0; i < 5; i++)
        {
            BuildSectBuilding.addBeh(new BehCheckSectBuildingUnderConstruction());
            BuildSectBuilding.addBeh(new BehLookAtBuildingTarget());
            BuildSectBuilding.addBeh(new BehAngleAnimation(AngleAnimationTarget.Building, "event:/SFX/CIVILIZATIONS/BuildRoad", 0f, 40f, true, true));
            BuildSectBuilding.addBeh(new BehBuildSectTarget());
        }
        BuildSectBuilding.addBeh(new BehRestartTask());
        BuildSectBuilding.setIcon("ui/Icons/citizen_jobs/iconCitizenJobBuilder");

        OrganizeSectScripture.force_hand_tool = "book";
        OrganizeSectScripture.cancellable_by_reproduction = true;
        OrganizeSectScripture.cancellable_by_socialize = true;
        OrganizeSectScripture.addBeh(new BehFindSectResidenceTile("OrganizeScriptureTarget"));
        OrganizeSectScripture.addBeh(new BehGoToTileTarget());
        OrganizeSectScripture.addBeh(new Autonomy.CalendarWait(TimeScales.DaysPerMonth, TimeScales.DaysPerMonth * 2));
        OrganizeSectScripture.addBeh(new BehAngleAnimation(AngleAnimationTarget.Tile, null, 0.8f, 25f, true, true));
        OrganizeSectScripture.addBeh(new BehOrganizeSectScripture());
        OrganizeSectScripture.addBeh(new BehEndJob());
        OrganizeSectScripture.setIcon("ui/icons/iconBooks");

        LectureSectCultibook.force_hand_tool = "book";
        LectureSectCultibook.cancellable_by_reproduction = true;
        LectureSectCultibook.cancellable_by_socialize = true;
        LectureSectCultibook.addBeh(new BehFindSectResidenceTile("SectLectureTarget"));
        LectureSectCultibook.addBeh(new BehLectureSectCultibook());
        LectureSectCultibook.addBeh(new BehCoordinatedActivity());
        LectureSectCultibook.addBeh(new BehEndJob());
        LectureSectCultibook.setIcon("cultiway/icons/iconCultivation");

        ContributeSectTreasure.cancellable_by_reproduction = true;
        ContributeSectTreasure.cancellable_by_socialize = true;
        ContributeSectTreasure.addBeh(new BehFindSectTreasureBuilding(false));
        ContributeSectTreasure.addBeh(new BehGetTargetBuildingMainTile());
        ContributeSectTreasure.addBeh(new BehGoToTileTarget());
        ContributeSectTreasure.addBeh(new BehStayInBuildingTarget(1f, 3f));
        ContributeSectTreasure.addBeh(new BehContributeSectTreasure());
        ContributeSectTreasure.addBeh(new BehExitBuilding());
        ContributeSectTreasure.addBeh(new BehEndJob());
        ContributeSectTreasure.setIcon("cultiway/icons/item_shapes/artifact_shapes/sword/青锋剑");

        ClaimSectTreasure.cancellable_by_reproduction = true;
        ClaimSectTreasure.cancellable_by_socialize = true;
        ClaimSectTreasure.addBeh(new BehFindSectTreasureBuilding(true));
        ClaimSectTreasure.addBeh(new BehGetTargetBuildingMainTile());
        ClaimSectTreasure.addBeh(new BehGoToTileTarget());
        ClaimSectTreasure.addBeh(new BehStayInBuildingTarget(1f, 3f));
        ClaimSectTreasure.addBeh(new BehClaimSectTreasure());
        ClaimSectTreasure.addBeh(new BehExitBuilding());
        ClaimSectTreasure.addBeh(new BehEndJob());
        ClaimSectTreasure.setIcon("cultiway/icons/item_shapes/artifact_shapes/sword/青锋剑");
        
        ImproveCultibook.addBeh(new BehBuildingTargetHome());
        ImproveCultibook.addBeh(new BehGetTargetBuildingMainTile());
        ImproveCultibook.addBeh(new BehGoToTileTarget());
        ImproveCultibook.addBeh(new BehStayInBuildingTarget());
        ImproveCultibook.addBeh(new BehPrepareImproveCultibook());
        ImproveCultibook.addBeh(new BehImproveCultibook());
        ImproveCultibook.addBeh(new BehExitBuilding());
        ImproveCultibook.addBeh(new BehEndJob());
        ImproveCultibook.setIcon("cultiway/icons/iconCultivation");
        
        // 师徒系统任务
        RecruitApprentice.addBeh(new BehRecruitApprentice());
        RecruitApprentice.addBeh(new BehEndJob());
        RecruitApprentice.setIcon("cultiway/icons/iconMasterApprentice");
        
        TeachApprentice.addBeh(new BehTeachApprentice());
        TeachApprentice.addBeh(new BehCoordinatedActivity());
        TeachApprentice.addBeh(new BehEndJob());
        TeachApprentice.setIcon("cultiway/icons/iconMasterApprentice");
        
        SeekMaster.addBeh(new BehSeekMaster());
        SeekMaster.addBeh(new BehEndJob());
        SeekMaster.setIcon("cultiway/icons/iconMasterApprentice");
        
        FollowMaster.addBeh(new BehFollowMaster());
        FollowMaster.addBeh(new BehEndJob());
        FollowMaster.setIcon("cultiway/icons/iconMasterApprentice");
    }
    protected override void PostInit(BehaviourTaskActor asset)
    {
        base.PostInit(asset);
        if (!string.IsNullOrEmpty(asset.force_hand_tool))
        {
            asset.cached_hand_tool_asset = AssetManager.unit_hand_tools.get(asset.force_hand_tool);
        }
    }
}
