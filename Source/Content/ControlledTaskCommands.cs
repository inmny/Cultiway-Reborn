using System;
using ai.behaviours;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.AIGC;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Progression;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>只把资格查询和副作用边界明确的角色任务注册为玩家命令资产。</summary>
[Dependency(typeof(ActorTasks), typeof(ActorJobs), typeof(CultivateMethods), typeof(SectAffairs))]
public sealed class ControlledTaskCommands : ExtendLibrary<ControlledTaskCommandAsset, ControlledTaskCommands>
{
    /// <summary>直接选择一颗实物或一份余药。</summary>
    public static ControlledTaskCommandAsset Medicine { get; private set; }
    public static ControlledTaskCommandAsset MoveToTile { get; private set; }
    public static ControlledTaskCommandAsset XianCultivate { get; private set; }
    public static ControlledTaskCommandAsset PlantCultivate { get; private set; }
    /// <summary>与主修同一套身法，闲演不取灵。</summary>
    /// <summary>疏花留实</summary>
    public static ControlledTaskCommandAsset ThinFlowers { get; private set; }
    /// <summary>撤旗救阵</summary>
    public static ControlledTaskCommandAsset RetireFlag { get; private set; }
    /// <summary>异业问道</summary>
    public static ControlledTaskCommandAsset VisitWay { get; private set; }
    /// <summary>落笔成真。</summary>
    public static ControlledTaskCommandAsset Inscribe { get; private set; }
    /// <summary>让印或收回。</summary>
    public static ControlledTaskCommandAsset GrantWork { get; private set; }
    /// <summary>接印续作。</summary>
    public static ControlledTaskCommandAsset TakeWork { get; private set; }
    /// <summary>将实种交给内境。</summary>
    public static ControlledTaskCommandAsset SowWork { get; private set; }
    /// <summary>入画。</summary>
    public static ControlledTaskCommandAsset EnterWork { get; private set; }
    /// <summary>与人论道。</summary>
    public static ControlledTaskCommandAsset Debate { get; private set; }
    /// <summary>增订旧诀。</summary>
    public static ControlledTaskCommandAsset Amend { get; private set; }
    /// <summary>另投一脉。</summary>
    public static ControlledTaskCommandAsset Turn { get; private set; }
    /// <summary>行艺，按本人所学执行下一步。</summary>
    public static ControlledTaskCommandAsset PractiseArt { get; private set; }
    public static ControlledTaskCommandAsset Taste { get; private set; }
    public static ControlledTaskCommandAsset DefyFate { get; private set; }
    public static ControlledTaskCommandAsset Bequeath { get; private set; }
    public static ControlledTaskCommandAsset Rehearse { get; private set; }
    /// <summary>主动接受合练。</summary>
    public static ControlledTaskCommandAsset Ensemble { get; private set; }
    /// <summary>停止合练。</summary>
    public static ControlledTaskCommandAsset Solo { get; private set; }
    public static ControlledTaskCommandAsset EnvironmentalCultivate { get; private set; }
    public static ControlledTaskCommandAsset MagicMeditate { get; private set; }
    public static ControlledTaskCommandAsset KnightTrain { get; private set; }
    public static ControlledTaskCommandAsset CultivationProgression { get; private set; }
    public static ControlledTaskCommandAsset StudyMagicWeb { get; private set; }
    public static ControlledTaskCommandAsset StudyMagicScroll { get; private set; }
    public static ControlledTaskCommandAsset ImproveMagicSpell { get; private set; }
    public static ControlledTaskCommandAsset CreateCultibook { get; private set; }
    public static ControlledTaskCommandAsset ImproveCultibook { get; private set; }
    public static ControlledTaskCommandAsset FindNewElixir { get; private set; }
    public static ControlledTaskCommandAsset CraftMagicScroll { get; private set; }
    public static ControlledTaskCommandAsset CraftElixir { get; private set; }
    public static ControlledTaskCommandAsset CraftArtifact { get; private set; }
    public static ControlledTaskCommandAsset CraftTalisman { get; private set; }
    public static ControlledTaskCommandAsset WriteBook { get; private set; }
    public static ControlledTaskCommandAsset FoundSect { get; private set; }
    public static ControlledTaskCommandAsset StudySectScripture { get; private set; }
    public static ControlledTaskCommandAsset DoSectChore { get; private set; }
    public static ControlledTaskCommandAsset OrganizeSectScripture { get; private set; }

    private static readonly CultibookControlledTaskConfigurator CultibookCreator =
        new(CultibookRequestKind.Create);
    private static readonly CultibookControlledTaskConfigurator CultibookImprover =
        new(CultibookRequestKind.Improve);
    private static readonly ElixirDiscoveryCommandConfigurator ElixirDiscoverer = new();
    private static readonly ElixirCraftCommandConfigurator ElixirCrafter = new();
    private static readonly ArtifactCraftCommandConfigurator ArtifactCrafter = new();
    private static readonly ScriptureCommandConfigurator Writer = new();

    protected override bool AutoRegisterAssets() => true;
    protected override string Prefix() => "Cultiway.ControlledTaskCommand";

    protected override void OnInit()
    {
        Set(MoveToTile, ActorTasks.ControlledMoveToTile,
            "ui/icons/iconArrowDestination", ControlledTaskCategory.Movement, 0,
            ControlledTaskTargetMode.WorldTile, EvaluateMovement, ValidateMovementTarget,
            (actor, tile) => actor.beh_tile_target = tile);
        Set(CultivationProgression, ActorTasks.CultivationProgression,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 0,
            evaluate: EvaluateCultivationProgression,
            requiresConfirmation: true);
        var medicine = new MedicineOrders();
        Set(Medicine, ActorTasks.Medicine, "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Cultivation, 5,
            evaluate: actor => AvailableWhen(actor, medicine.GetOptions(actor, MedicineOrders.Key, ControlledTaskInvocation.Empty).Count > 0,
                MedicineOrders.Missing), requiresConfirmation: true, configurator: medicine);
        Set(XianCultivate, ActorTasks.DailyXianCultivate,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 10,
            evaluate: actor => EvaluateXianCultivation(actor, ActorJobs.XianCultivator.id));
        Set(PlantCultivate, ActorTasks.DailyPlantXianCultivate,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 20,
            evaluate: actor => EvaluateXianCultivation(actor, ActorJobs.PlantXianCultivator.id));
        Set(Ensemble, ActorTasks.Ensemble,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 27,
            evaluate: actor => AvailableWhen(actor, BehSetResponse.CanChoose(actor, true), "Cultiway.ControlledTask.Reason.NoResponse"),
            requiresConfirmation: true);
        Set(Solo, ActorTasks.Solo,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 28,
            evaluate: actor => AvailableWhen(actor, BehSetResponse.CanChoose(actor, false), "Cultiway.ControlledTask.Reason.NoResponse"));
        Set(ThinFlowers, ActorTasks.ThinFlowers, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 23,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Orchard.Can(actor), "Cultiway.ControlledTask.Command.ThinFlowers.Description"),
            requiresConfirmation: true);
        Set(RetireFlag, ActorTasks.RetireFlag, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 24,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Flag.Can(actor), "Cultiway.ControlledTask.Command.RetireFlag.Description"),
            requiresConfirmation: true);
        Set(VisitWay, ActorTasks.VisitWay, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 25,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Visit.Can(actor), "Cultiway.ControlledTask.Command.VisitWay.Description"),
            requiresConfirmation: false);
        Set(Inscribe, ActorTasks.Inscribe, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 60,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Inscribe.Can(actor), "Cultiway.ControlledTask.Command.Inscribe.Description"),
            requiresConfirmation: true);
        Set(GrantWork, ActorTasks.GrantWork, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 61,
            evaluate: actor => AvailableWhen(actor, BehInquiry.GrantWork.Can(actor), "Cultiway.ControlledTask.Command.GrantWork.Description"),
            requiresConfirmation: true);
        Set(TakeWork, ActorTasks.TakeWork, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 62,
            evaluate: actor => AvailableWhen(actor, BehInquiry.TakeWork.Can(actor), "Cultiway.ControlledTask.Command.TakeWork.Description"),
            requiresConfirmation: true);
        Set(SowWork, ActorTasks.SowWork, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 64,
            evaluate: actor => AvailableWhen(actor, BehInquiry.SowWork.Can(actor), "Cultiway.ControlledTask.Command.SowWork.Description"),
            requiresConfirmation: true);
        Set(EnterWork, ActorTasks.EnterWork, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 63,
            evaluate: actor => AvailableWhen(actor, BehInquiry.EnterWork.Can(actor), "Cultiway.ControlledTask.Command.EnterWork.Description"),
            requiresConfirmation: true);
        Set(Debate, ActorTasks.Debate, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 65,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Debate.Can(actor), "Cultiway.ControlledTask.Command.Debate.Description"),
            requiresConfirmation: true);
        Set(Amend, ActorTasks.Amend, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 66,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Amend.Can(actor), "Cultiway.ControlledTask.Command.Amend.Description"),
            requiresConfirmation: true);
        Set(Turn, ActorTasks.Turn, "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 67,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Turn.Can(actor), "Cultiway.ControlledTask.Command.Turn.Description"),
            requiresConfirmation: true);
        Set(PractiseArt, ActorTasks.PractiseArt, "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Cultivation, 68,
            evaluate: actor => AvailableWhen(actor, BehInquiry.PractiseArt.Can(actor), "Cultiway.ControlledTask.Command.PractiseArt.Description"),
            requiresConfirmation: true);
        Set(Taste, ActorTasks.Taste, "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Cultivation, 70,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Taste.Can(actor), "Cultiway.ControlledTask.Command.Taste.Description"),
            requiresConfirmation: true);
        Set(DefyFate, ActorTasks.DefyFate, "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Cultivation, 71,
            evaluate: actor => AvailableWhen(actor, BehInquiry.DefyFate.Can(actor), "Cultiway.ControlledTask.Command.DefyFate.Description"),
            requiresConfirmation: true);
        Set(Bequeath, ActorTasks.Bequeath, "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Cultivation, 69,
            evaluate: actor => AvailableWhen(actor, BehInquiry.Bequeath.Can(actor), "Cultiway.ControlledTask.Command.Bequeath.Description"),
            requiresConfirmation: true);
        Set(Rehearse, ActorTasks.Rehearse,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 29,
            evaluate: actor => AvailableWhen(actor, BehRehearse.CanPlay(actor), "Cultiway.ControlledTask.Reason.NoRhythm"));
        Set(EnvironmentalCultivate, ActorTasks.DailyEnvironmentalCultivate,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 30,
            evaluate: EvaluateEnvironmentalCultivation);
        Set(MagicMeditate, ActorTasks.DailyMagicMeditate,
            "cultiway/icons/iconMagic", ControlledTaskCategory.Cultivation, 40,
            evaluate: EvaluateMagicMeditation);
        Set(KnightTrain, ActorTasks.DailyKnightTrain,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Cultivation, 50,
            evaluate: EvaluateKnightTraining);
        Set(StudyMagicWeb, ActorTasks.StudyMagicWeb,
            "cultiway/icons/iconMagic", ControlledTaskCategory.Research, 10,
            evaluate: EvaluateMagicWebStudy,
            requiresConfirmation: true);
        Set(StudyMagicScroll, ActorTasks.StudyMagicScroll,
            "cultiway/icons/iconCraftMagicScroll", ControlledTaskCategory.Research, 20,
            evaluate: EvaluateMagicScrollStudy,
            requiresConfirmation: true);
        Set(ImproveMagicSpell, ActorTasks.ImproveMagicSpell,
            "cultiway/icons/iconMagic", ControlledTaskCategory.Research, 30,
            evaluate: EvaluateMagicSpellImprovement,
            requiresConfirmation: true);
        Set(CreateCultibook, ActorTasks.CreateCultibook,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Research, 40,
            evaluate: CultibookRequestService.EvaluateCreate,
            requiresConfirmation: true,
            configurator: CultibookCreator);
        Set(ImproveCultibook, ActorTasks.ImproveCultibook,
            "cultiway/icons/iconCultivation", ControlledTaskCategory.Research, 50,
            evaluate: CultibookRequestService.EvaluateImprove,
            requiresConfirmation: true,
            configurator: CultibookImprover);
        Set(FindNewElixir, ActorTasks.FindNewElixir,
            "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Research, 60,
            evaluate: EvaluateElixirDiscovery,
            requiresConfirmation: true,
            configurator: ElixirDiscoverer);
        Set(CraftMagicScroll, ActorTasks.CraftMagicScroll,
            "cultiway/icons/iconCraftMagicScroll", ControlledTaskCategory.Crafting, 0,
            evaluate: actor => AvailableWhen(actor, BehCraftMagicScroll.CanCraft(actor?.GetExtend()),
                "Cultiway.ControlledTask.Reason.CannotCraftMagicScroll"),
            requiresConfirmation: true);
        Set(CraftElixir, ActorTasks.CraftElixir,
            "cultiway/icons/iconElixirCauldron", ControlledTaskCategory.Crafting, 10,
            evaluate: EvaluateElixirCrafting,
            requiresConfirmation: true,
            configurator: ElixirCrafter);
        Set(CraftArtifact, ActorTasks.CraftArtifact,
            "ui/icons/iconArtifact", ControlledTaskCategory.Crafting, 20,
            evaluate: EvaluateArtifactCrafting,
            requiresConfirmation: true,
            configurator: ArtifactCrafter);
        Set(CraftTalisman, ActorTasks.CraftTalisman,
            "ui/icons/iconArtifact", ControlledTaskCategory.Crafting, 30,
            evaluate: EvaluateTalismanCrafting,
            requiresConfirmation: true);
        Set(WriteBook, ActorTasks.WriteBook,
            "cultiway/icons/iconWriting", ControlledTaskCategory.Crafting, 40,
            evaluate: actor => EvaluateConfigurator(actor, Writer, "Cultiway.Book.NoSource"),
            requiresConfirmation: true, configurator: Writer);
        Set(FoundSect, ActorTasks.BuildSect,
            "ui/icons/iconKingdom", ControlledTaskCategory.Sect, 0,
            evaluate: actor => AvailableWhen(actor, SectRules.CanFoundSect(actor),
                "Cultiway.ControlledTask.Reason.CannotFoundSect"),
            requiresConfirmation: true);
        Set(StudySectScripture, ActorTasks.StudySectScripture,
            "ui/icons/iconBooks", ControlledTaskCategory.Research, 0,
            evaluate: actor => AvailableWhen(actor, StudySelection.Available(actor),
                "Cultiway.ControlledTask.Reason.CannotStudySectScripture"),
            requiresConfirmation: true, configurator: new StudySelection());
        Set(DoSectChore, ActorTasks.DoSectChore,
            "ui/icons/iconBuildings", ControlledTaskCategory.Affairs, 0,
            evaluate: actor => AvailableWhen(actor,
                SectAffairExecutionPolicy.CanExecute(actor, SectAffairs.Chore),
                "Cultiway.ControlledTask.Reason.CannotDoSectChore"));
        Set(OrganizeSectScripture, ActorTasks.OrganizeSectScripture,
            "ui/icons/iconBooks", ControlledTaskCategory.Affairs, 10,
            evaluate: actor => AvailableWhen(actor,
                SectAffairExecutionPolicy.CanExecute(actor, SectAffairs.OrganizeScripture),
                "Cultiway.ControlledTask.Reason.CannotOrganizeSectScripture"));

        ControlledTaskOrderService.Initialize();
    }

    private static void Set(ControlledTaskCommandAsset asset, BehaviourTaskActor task,
        string iconPath, ControlledTaskCategory category, int order,
        ControlledTaskTargetMode targetMode = ControlledTaskTargetMode.None,
        Func<Actor, ControlledTaskAvailability> evaluate = null,
        Func<Actor, WorldTile, ControlledTaskAvailability> validateTarget = null,
        Action<Actor, WorldTile> applyTarget = null,
        bool requiresConfirmation = false,
        IControlledTaskCommandConfigurator configurator = null)
    {
        string localeSuffix = asset.id.Substring(asset.id.LastIndexOf('.') + 1);
        asset.Task = task;
        asset.NameLocaleKey = $"Cultiway.ControlledTask.Command.{localeSuffix}.Name";
        asset.DescriptionLocaleKey = $"Cultiway.ControlledTask.Command.{localeSuffix}.Description";
        asset.IconPath = iconPath;
        asset.Category = category;
        asset.Order = order;
        asset.TargetMode = targetMode;
        asset.EvaluateActor = evaluate;
        asset.ValidateWorldTile = validateTarget;
        asset.ApplyWorldTileContext = applyTarget;
        asset.Configurator = configurator;
        asset.RequiresConfirmation = requiresConfirmation;
    }

    private static ControlledTaskAvailability EvaluateMovement(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        return actor.current_tile == null
            ? ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.ActorCannotMove")
            : ControlledTaskAvailability.Available;
    }

    private static ControlledTaskAvailability ValidateMovementTarget(Actor actor, WorldTile tile)
    {
        ControlledTaskAvailability common = EvaluateMovement(actor);
        if (!common.Enabled) return common;
        if (tile?.Type == null || tile.world_edge)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.TargetMissing");
        if (tile.Type.block && !actor.asset.ignore_blocks)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.TargetBlocked");
        if (tile.Type.lava && actor.asset.die_in_lava && !actor.isImmuneToFire())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.TargetDangerous");
        if (tile.isOnFire() && !actor.isImmuneToFire())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.TargetDangerous");
        if (tile.Type.damage_units)
        {
            var request = PathRequest.CreateMainWorld(actor, tile, false, false, false, 0);
            if (!PortalAwarePathGenerator.CanEnterTarget(request, PathTileSnapshot.Capture(tile)))
                return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.TargetDangerous");
        }
        return ControlledTaskAvailability.Available;
    }

    private static ControlledTaskAvailability EvaluateXianCultivation(Actor actor, string expectedJobId)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        ActorExtend actorExtend = actor.GetExtend();
        if (!actorExtend.HasCultisys<Xian>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresXian");
        if (ProgressionService.CanScheduleAny(actorExtend))
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.ProgressionReady");

        ref Xian xian = ref actorExtend.GetCultisys<Xian>();
        float maximum = actor.stats[BaseStatses.MaxWakan.id];
        if (maximum <= 0f || xian.wakan >= maximum - 0.1f)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CultivationResourceFull");

        CultivateMethodAsset method = CultivateMethods.Active(actorExtend);
        if (method == null || method.Execute == null || !method.Handles(CultivationTriggerKind.ActiveTick) ||
            method.CanCultivate?.Invoke(actorExtend) == false)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CultivationMethodUnavailable");
        if (method.GetBehaviourJobId?.Invoke(actorExtend) != expectedJobId)
            return expectedJobId == ActorJobs.XianCultivator.id && !actor.hasHouse()
                ? ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresHome")
                : ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CultivationMethodMismatch");
        return ControlledTaskAvailability.Available;
    }

    private static ControlledTaskAvailability EvaluateEnvironmentalCultivation(Actor actor)
    {
        ControlledTaskAvailability availability = EvaluateXianCultivation(actor, ActorJobs.EnvironmentalCultivator.id);
        if (!availability.Enabled) return availability;
        ActorExtend actorExtend = actor.GetExtend();
        CultivateMethodAsset method = CultivateMethods.Active(actorExtend);
        if (method?.EnvironmentRule == null ||
            CultivationEnvironmentService.ResolveBestNearbyQuality(actorExtend, method.EnvironmentRule) <= 0f)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.NoCultivationSite");
        return ControlledTaskAvailability.Available;
    }

    private static ControlledTaskAvailability EvaluateMagicMeditation(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        ActorExtend actorExtend = actor.GetExtend();
        if (!actorExtend.HasCultisys<Magic>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresMagic");
        if (ProgressionService.CanScheduleAny(actorExtend))
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.ProgressionReady");
        float maximum = actor.stats[BaseStatses.MaxSpirit.id];
        return maximum <= 0f || actorExtend.GetCultisys<Magic>().spirit >= maximum - 0.1f
            ? ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CultivationResourceFull")
            : ControlledTaskAvailability.Available;
    }

    private static ControlledTaskAvailability EvaluateKnightTraining(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        ActorExtend actorExtend = actor.GetExtend();
        if (Skills.ActionSimulation.HasPracticeConstruction(actorExtend))
            return KnightTrainingDummyService.TryFind(actor, out _)
                ? ControlledTaskAvailability.Available
                : ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresTrainingDummy");
        if (!actorExtend.HasCultisys<Knight>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresKnight");
        if (ProgressionService.CanScheduleAny(actorExtend))
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.ProgressionReady");
        float maximum = actor.stats[BaseStatses.MaxVigor.id];
        if (maximum <= 0f || actorExtend.GetCultisys<Knight>().vigor >= maximum - 0.1f)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CultivationResourceFull");
        return KnightTrainingDummyService.TryFind(actor, out _)
            ? ControlledTaskAvailability.Available
            : ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresTrainingDummy");
    }

    private static ControlledTaskAvailability EvaluateCultivationProgression(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        return ProgressionService.CanScheduleAny(actor.GetExtend())
            ? ControlledTaskAvailability.Available
            : ControlledTaskAvailability.Unavailable(
                "Cultiway.ControlledTask.Reason.CannotCultivationProgression");
    }

    private static ControlledTaskAvailability EvaluateMagicWebStudy(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.GetExtend().HasCultisys<Magic>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresMagic");
        if (actor.city == null || actor.city.isRekt())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresCity");
        return AvailableWhen(actor, MagicWebStudyPlanner.CanStudyNow(actor.GetExtend()),
            "Cultiway.ControlledTask.Reason.CannotStudyMagicWeb");
    }

    private static ControlledTaskAvailability EvaluateMagicScrollStudy(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.GetExtend().HasCultisys<Magic>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresMagic");
        return AvailableWhen(actor, MagicScrollStudyService.CanStudyNow(actor.GetExtend()),
            "Cultiway.ControlledTask.Reason.CannotStudyMagicScroll");
    }

    private static ControlledTaskAvailability EvaluateMagicSpellImprovement(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.GetExtend().HasCultisys<Magic>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresMagic");
        return AvailableWhen(actor, MagicSpellProgressionService.CanImproveNow(actor.GetExtend()),
            "Cultiway.ControlledTask.Reason.CannotImproveMagicSpell");
    }

    private static ControlledTaskAvailability EvaluateElixirDiscovery(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.hasHouse() || !actor.hasCity())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresHome");
        if (!actor.GetExtend().TryGetComponent(out Xian xian) || xian.CurrLevel < 2)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresJindan");
        if (CraftSessionService.HasActiveCraft(actor))
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CraftingAlreadyActive");
        return ElixirDiscoverer.GetOptions(actor, ElixirDiscoveryCommandConfigurator.MaterialsParameter,
                   ControlledTaskInvocation.Empty).Count > 0
            ? ControlledTaskAvailability.Available
            : ControlledTaskAvailability.Unavailable(
                "Cultiway.ControlledTask.Reason.CannotDiscoverElixir");
    }

    private static ControlledTaskAvailability EvaluateElixirCrafting(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.hasHouse() || !actor.hasCity())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresHome");
        if (!actor.GetExtend().TryGetComponent(out Xian xian) || xian.CurrLevel < 2)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresJindan");
        if (CraftSessionService.HasActiveCraft(actor))
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CraftingAlreadyActive");
        return ElixirCrafter.GetOptions(actor, ElixirCraftCommandConfigurator.RecipeParameter,
                   ControlledTaskInvocation.Empty).Count > 0
            ? ControlledTaskAvailability.Available
            : ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CannotCraftElixir");
    }

    private static ControlledTaskAvailability EvaluateArtifactCrafting(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.hasHouse() || !actor.hasCity())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresHome");
        if (!actor.GetExtend().TryGetComponent(out Xian xian) || xian.CurrLevel < XianLevels.Yuanying)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresYuanying");
        if (CraftSessionService.HasActiveCraft(actor))
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CraftingAlreadyActive");
        return ArtifactCrafter.GetOptions(actor, ArtifactCraftCommandConfigurator.MaterialsParameter,
                   ControlledTaskInvocation.Empty).Count > 0
            ? ControlledTaskAvailability.Available
            : ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.CannotCraftArtifact");
    }

    private static ControlledTaskAvailability EvaluateTalismanCrafting(Actor actor)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.GetExtend().HasCultisys<Xian>())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresXian");
        return AvailableWhen(actor, BehCraftTalisman.CanCraft(actor.GetExtend()),
            "Cultiway.ControlledTask.Reason.CannotCraftTalisman");
    }

    private static ControlledTaskAvailability EvaluateConfigurator(
        Actor actor,
        IControlledTaskCommandConfigurator configurator,
        string reasonLocaleKey)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        if (!actor.hasHouse() || !actor.hasCity() || !actor.hasLanguage())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.RequiresHome");
        ControlledTaskParameterDefinition source = configurator.Parameters[0];
        return configurator.GetOptions(actor, source.Key, ControlledTaskInvocation.Empty).Count > 0
            ? ControlledTaskAvailability.Available
            : ControlledTaskAvailability.Unavailable(reasonLocaleKey);
    }

    private static ControlledTaskAvailability AvailableWhen(Actor actor, bool condition, string reasonLocaleKey)
    {
        ControlledTaskAvailability common = EvaluateCommon(actor);
        if (!common.Enabled) return common;
        return condition ? ControlledTaskAvailability.Available : ControlledTaskAvailability.Unavailable(reasonLocaleKey);
    }

    private static ControlledTaskAvailability EvaluateCommon(Actor actor)
    {
        if (actor == null || actor.isRekt())
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.ActorLost");
        if (actor.is_unconscious || actor.asset == null || actor.asset.skip_fight_logic)
            return ControlledTaskAvailability.Unavailable("Cultiway.ControlledTask.Reason.ActorUnavailable");
        return ControlledTaskAvailability.Available;
    }
}
