using System;
using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Systems.Logic;
using Cultiway.Core;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using strings;

namespace Cultiway.Content;

[Dependency(typeof(PlotCategories))]
public class Plots : ExtendLibrary<PlotAsset, Plots>
{
    /// <summary>可以自主发起的模组谋划在原版抽选中的权重倍数。</summary>
    private const int AutonomousPlotWeightMultiplier = 3;

    [CloneSource(S_Plot.new_book)]
    public static PlotAsset NewCultibook { get; private set; }

    [CloneSource(S_Plot.new_language)]
    public static PlotAsset NewSect { get; private set; }

    [CloneSource(S_Plot.alliance_create)]
    public static PlotAsset BuildTrainStation { get; private set; }

    [CloneSource(S_Plot.alliance_create)]
    public static PlotAsset BuildTrainTrack { get; private set; }

    // 城市领袖/国王自主谋划：围绕城市修筑一圈城墙（方形/圆形，预留出口）
    [CloneSource(S_Plot.new_book)]
    public static PlotAsset BuildCityWall { get; private set; }

    // 召唤恶魔谋划：依据发起者特质，有几率召唤对应的混沌魔塔
    [CloneSource(S_Plot.new_language)]
    public static PlotAsset SummonKhorne { get; private set; }
    [CloneSource(S_Plot.new_language)]
    public static PlotAsset SummonSlaanesh { get; private set; }
    [CloneSource(S_Plot.new_language)]
    public static PlotAsset SummonTzeentch { get; private set; }
    [CloneSource(S_Plot.new_language)]
    public static PlotAsset SummonNurgle { get; private set; }

    /// <summary>升魔仪式要求发起人所在城市至少达到这个人口。</summary>
    private const int DemonRitualMinimumPopulation = 300;
    /// <summary>召唤恐虐需要的个人击杀数。</summary>
    private const int DemonKillsThreshold = 200;
    /// <summary>召唤色孽需要的个人外交值。</summary>
    private const int DemonDiplomacyThreshold = 50;
    /// <summary>召唤奸奇需要的个人智力值。</summary>
    private const int DemonIntelligenceThreshold = 50;
    /// <summary>召唤纳垢需要发起人染疫，并达到这个全城染疫人数。</summary>
    private const int DemonPlagueThreshold = 30;
    /// <summary>满足资格的升魔仪式进入自主谋划候选的概率。</summary>
    internal const float AutonomousDemonRitualChance = 0.01f;
    /// <summary>仪式完成后在城内生成魔塔的概率。</summary>
    private const float DemonTowerChance = 0.01f;

    protected override bool AutoRegisterAssets() => true;

    protected override void OnInit()
    {
        NewCultibook.path_icon = "books/custom_book_covers/cultibook/31";
        NewCultibook.check_is_possible = (Actor actor) =>
            actor.hasCity()
            && actor.hasCulture()
            && actor.hasLanguage()
            && actor.city.hasBookSlots()
            && actor.GetExtend().HasCultisys<Xian>();
        NewCultibook.check_should_continue = (Actor actor) =>
            actor.hasCity()
            && actor.hasCulture()
            && actor.hasLanguage()
            && actor.city.hasBookSlots()
            && actor.GetExtend().HasCultisys<Xian>();
        NewCultibook.action = (Actor actor) =>
        {
            if (!actor.hasCity())
            {
                return false;
            }

            if (!actor.city.hasBookSlots())
            {
                return false;
            }

            var book = World.world.books.CreateNewCultibook(actor);
            if (book == null || !World.world.books.TryStoreBookInCity(actor, book))
            {
                return false;
            }

            var cultibook = book.GetExtend().GetComponent<Cultibook>().Asset;
            var actorExtend = actor.GetExtend();
            actorExtend.SetMainCultibook(cultibook);
            actorExtend.AddMainCultibookMastery(100);
            return true;
        };

        NewSect.path_icon = "books/custom_book_covers/cultibook/31";
        NewSect.group_id = PlotCategories.Sect.id;
        NewSect.check_is_possible = SectRules.CanFoundSect;
        NewSect.check_should_continue = SectRules.CanFoundSect;
        NewSect.action = a =>
        {
            return WorldboxGame.I.Sects.BuildSect(a) != null;
        };

        BuildTrainStation.path_icon = "cultiway/icons/plots/iconTrainStation";
        BuildTrainStation.group_id = PlotCategories.Others.id;
        BuildTrainStation.can_be_done_by_king = false;
        BuildTrainStation.can_be_done_by_leader = true;
        BuildTrainStation.requires_diplomacy = false;
        BuildTrainStation.check_is_possible = a => Railways.RailwayStationService.GetBuildBlockReason(a) == null;
        BuildTrainStation.check_can_be_forced = BuildTrainStation.check_is_possible;
        BuildTrainStation.try_to_start_advanced = (a, asset, force) =>
        {
            var partner = Railways.RailwayStationService.FindPartner(a.city);
            if (partner == null) return false;
            var plot = World.world.plots.newPlot(a, asset, force);
            if (plot == null || !plot.checkInitiatorAndTargets()) return false;
            if (!Railways.RailwayStationService.HasStation(partner) && !partner.leader.isRekt())
                partner.leader.setPlot(plot);
            return true;
        };
        BuildTrainStation.check_should_continue = a => a.hasCity() &&
            Railways.RailwayStationService.CanAffordStation(a.city) &&
            Railways.RailwayStationService.FindPartner(a.city) != null;
        BuildTrainStation.action = a =>
        {
            var participants = a.plot.units.ToArray();
            var cities = participants.Where(p => p.hasCity() && p == p.city.leader &&
                    Railways.RailTrackRoutePlanner.HasPermission(a.kingdom, p.kingdom))
                .Select(p => p.city).Distinct().ToArray();
            foreach (var participant in participants) participant.leavePlot();
            bool built = false;
            foreach (var city in cities) built |= Railways.RailwayStationService.TryBuild(city);
            return built;
        };

        BuildTrainTrack.path_icon = "cultiway/icons/plots/iconTrainNet";
        BuildTrainTrack.group_id = PlotCategories.Others.id;
        BuildTrainTrack.can_be_done_by_king = false;
        BuildTrainTrack.can_be_done_by_leader = true;
        BuildTrainTrack.requires_diplomacy = false;
        BuildTrainTrack.check_is_possible = a => a.hasCity() &&
            !World.world.plots.isPlotTypeAlreadyRunning(a, BuildTrainTrack) && GetTrainTrackTargets(a.city).Count > 0;
        BuildTrainTrack.check_can_be_forced = BuildTrainTrack.check_is_possible;
        BuildTrainTrack.try_to_start_advanced = (a, asset, force) =>
        {
            var target = GetTrainTrackTargets(a.city).FirstOrDefault();
            if (target == null || target.leader.isRekt()) return false;
            var plot = World.world.plots.newPlot(a, asset, force);
            if (plot == null || !plot.checkInitiatorAndTargets()) return false;
            target.leader.setPlot(plot);
            return true;
        };
        BuildTrainTrack.check_should_continue = a => a.hasCity() &&
            a.plot.units.All(p => p.hasCity() && p == p.city.leader &&
                p.city.hasBuildingType(Buildings.TrainStation.type) &&
                Railways.RailTrackRoutePlanner.HasPermission(a.kingdom, p.kingdom));
        BuildTrainTrack.action = a =>
        {
            var participants = a.plot.units.ToArray();
            var target = participants.FirstOrDefault(p => p != a)?.city;
            var source = a.city;
            foreach (var participant in participants) participant.leavePlot();
            return target != null && TrainTrackRepairSystem.StartConstruction(
                source.getBuildingOfType(Buildings.TrainStation.type),
                target.getBuildingOfType(Buildings.TrainStation.type), source);
        };

        // 召唤恶魔：单位依据自身特质，有几率召唤对应的混沌魔塔、扭转纪元，化身为对应大魔，并把同村凡人(无灵根)化为该系列随机恶魔
        SetupDemonSummonPlot(SummonKhorne,   "cultiway/icons/Khorne",
            a => a.data.kills >= DemonKillsThreshold, Buildings.KhorneTower,   Actors.Bloodthirster,
            new[] { Actors.BloodletterKhorne, Actors.FleshHoundKhorne, Actors.BloodcrusherKhorne, Actors.MinotaurKhorne, Actors.SkullCannonKhorne },
            "age_chaos");
        SetupDemonSummonPlot(SummonSlaanesh, "cultiway/icons/Slaanesh",
            a => a.diplomacy >= DemonDiplomacyThreshold,  Buildings.SlaaneshTower, Actors.KeeperSecrets,
            new[] { Actors.Daemonette, Actors.Hellflayer, Actors.SlaaneshSeeker, Actors.SlaaneshMistress, Actors.SlaaneshFiend },
            "age_moon");
        SetupDemonSummonPlot(SummonTzeentch, "cultiway/icons/Tzeentch",
            a => a.intelligence >= DemonIntelligenceThreshold, Buildings.TzeentchTower, Actors.LordChange,
            new[] { Actors.PinkHorrorTzeentch, Actors.BlueHorrorTzeentch, Actors.IridescentHorrorTzeentch, Actors.FlamerTzeentch, Actors.ScreamersTzeentch },
            "age_wonders");
        SetupDemonSummonPlot(SummonNurgle,   "cultiway/icons/Nurgle",
            MeetsNurglePlagueThreshold, Buildings.NurgleTower,   Actors.GreatUncleanOneButcher,
            new[] { Actors.UncleanCreature, Actors.NurgleSpirit, Actors.NurgleDiseaseCarrier, Actors.PlagueBringer, Actors.PlagueToad },
            "age_ash");

        // 修建城墙：城市领袖/国王在城市达到一定规模后自主谋划，围绕城市筑一圈城墙
        SetupBuildCityWallPlot(BuildCityWall, "cultiway/icons/Tower");
    }

    /// <summary>在原版完成名单初始化后，补入可自主发起的模组谋划并提高抽选权重。</summary>
    /// <param name="plot">已经配置好条件的本模组谋划。</param>
    protected override void PostInit(PlotAsset plot)
    {
        if (!plot.is_basic_plot) return;

        if (!IsDemonRitual(plot)) plot.pot_rate *= AutonomousPlotWeightMultiplier;
        var candidates = AssetManager.plots_library.basic_plots;
        if (!candidates.Contains(plot)) candidates.Add(plot);
    }

    /// <summary>仅选择尚无工程或运营通路的最近许可邻站。</summary>
    /// <param name="city">提出铺轨的城市。</param>
    private static List<City> GetTrainTrackTargets(City city)
    {
        var source = city.getBuildingOfType(Buildings.TrainStation.type);
        if (source == null || !source.isNormal()) return new List<City>();
        var interrupted = new HashSet<long>(TrainTrackRepairSystem.InterruptedNeighbours(source.id));
        return city.neighbours_cities.Concat(interrupted.Select(id => World.world.buildings.get(id)?.city)
                .Where(c => c != null)).Distinct().Where(c =>
                Railways.RailTrackRoutePlanner.HasPermission(city.kingdom, c.kingdom) &&
                c.getBuildingOfType(Buildings.TrainStation.type) is { } station && station.isNormal() &&
                !TrainTrackRepairSystem.HasProjectOrConnection(source.id, station.id))
            .OrderBy(c => !interrupted.Contains(c.getBuildingOfType(Buildings.TrainStation.type).id))
            .ThenBy(c => Toolbox.SquaredDistTile(source.current_tile,
                c.getBuildingOfType(Buildings.TrainStation.type).current_tile))
            .ThenBy(c => c.id).Take(1).ToList();
    }

    /// <summary>判断谋划是否为四种升魔仪式之一。</summary>
    /// <param name="plot">等待抽选的谋划。</param>
    internal static bool IsDemonRitual(PlotAsset plot) =>
        plot == SummonKhorne || plot == SummonSlaanesh || plot == SummonTzeentch || plot == SummonNurgle;

    /// <summary>检查发起人的在任身份和所在城市的人口门槛。</summary>
    /// <param name="actor">发起仪式的人物。</param>
    private static bool MeetsDemonRitualRequirements(Actor actor) =>
        actor?.data != null && actor.isAlive() && actor.city is { } city && city.isAlive() &&
        (city.leader == actor || actor.kingdom?.king == actor) &&
        city.getPopulationPeople() >= DemonRitualMinimumPopulation && !actor.isAlreadyTransformed();

    /// <summary>纳垢仪式要求发起人染疫，且所在城市有足够多仍活着的染疫者。</summary>
    /// <param name="actor">通过共同资格检查的发起人。</param>
    private static bool MeetsNurglePlagueThreshold(Actor actor)
    {
        if (!actor.hasTrait(S_Trait.plague)) return false;

        int infected = 0;
        foreach (var citizen in actor.city.units)
        {
            if (citizen?.isAlive() == true && citizen.hasTrait(S_Trait.plague) && ++infected >= DemonPlagueThreshold)
                return true;
        }
        return false;
    }

    /// <summary>
    /// 配置一个召唤恶魔的谋划：满足 <paramref name="condition"/> 的城市领袖/国王发起后，
    /// 强制把当前纪元转变为 <paramref name="eraId"/>，
    /// 把凡人(无灵根)随机转化为 <paramref name="daemonSeries"/> 中的恶魔
    /// (领主限所属城市，国王及整个国家)，
    /// 发起人自身保留原有身份和全部数据，原地转变为对应的大魔 <paramref name="transformInto"/>，
    /// 并有极低概率(邪神恩赐 <see cref="DemonTowerChance"/>)在城内生成 <paramref name="tower"/>。
    /// </summary>
    private static void SetupDemonSummonPlot(
        PlotAsset plot, string icon, Func<Actor, bool> condition,
        BuildingAsset tower, ActorAsset transformInto, ActorAsset[] daemonSeries,
        string eraId)
    {
        plot.path_icon = icon;
        plot.group_id = PlotCategories.Others.id;
        plot.is_basic_plot = true;          // 允许 AI 单位自主发动
        plot.can_be_done_by_king = true;
        plot.can_be_done_by_leader = true;
        plot.requires_diplomacy = false;
        plot.pot_rate = 1;
        bool CanPerform(Actor actor) => MeetsDemonRitualRequirements(actor) && condition(actor);
        bool CanStart(Actor actor) => CanPerform(actor) && !World.world.plots.isPlotTypeAlreadyRunning(actor, plot);
        plot.check_is_possible = CanStart;
        plot.check_can_be_forced = CanStart;
        plot.check_should_continue = CanPerform;
        plot.try_to_start_advanced = (actor, asset, force) =>
            CanStart(actor) && World.world.plots.newPlot(actor, asset, force) != null;
        plot.action = a =>
        {
            if (!CanPerform(a)) return false;
            // 读取发起人已有的境界，供化魔者降一阶使用。无修炼时视作零。
            var extend = a.GetExtend();
            int initiatorLevel = extend?.HasCultisys<Xian>() == true ? extend.GetCultisys<Xian>().CurrLevel : 0;
            // 谋划成功：强制把当前纪元转变为对应纪元
            var age = AssetManager.era_library.get(eraId);
            if (age != null)
            {
                World.world.era_manager.setCurrentAge(age);
            }
            // 凡人化魔：领主 -> 所属城市；国王 -> 整个国家；化魔者境界比发起人低一阶
            TransformMortals(a, daemonSeries, initiatorLevel);
            // 邪神恩赐：极低概率在城内生成对应魔塔
            if (!a.city.hasBuildingType(tower.type) && Randy.randomChance(DemonTowerChance))
            {
                var tile = FindTileForTower(a.city, tower);
                if (tile != null)
                {
                    World.world.buildings.addBuilding(tower.id, tile);
                }
            }
            // 保留同一个角色实体原地化身，身份、关系、物品和全部模组扩展数据自然保留
            var daemon = ActorTransformationService.TransformInPlace(a, transformInto);
            if (daemon == null) return false;
            if (a.city != null)
            {
                foreach (var building in a.city.buildings)
                {
                    if (building.asset != tower) continue;
                    ChaosWarbandService.RegisterAscendedLeader(daemon, building);
                    break;
                }
            }
            // 升魔者抛弃凡俗身份，脱离原国家并归属到对应恶魔阵营
            AscendToDemonCamp(daemon, transformInto);
            // 界面提示：发起人化魔
            WorldLogUtils.LogDemonAscension(daemon, daemon);
            return true;
        };
    }

    /// <summary>
    /// 升魔者抛弃凡俗身份：卸任国王与城市领主，脱离原国家与城市，归属到大魔对应的恶魔阵营。
    /// 恶魔阵营取自 <paramref name="daemonAsset"/> 的 kingdom_id_wild（由 SetCamp 绑定），
    /// 因此四个召唤恶魔谋划各自会归属到对应的混沌神阵营。
    /// </summary>
    private static void AscendToDemonCamp(Actor initiator, ActorAsset daemonAsset)
    {
        if (initiator == null || daemonAsset == null) return;

        var demon_kingdom = World.world.kingdoms_wild.get(daemonAsset.kingdom_id_wild);
        if (demon_kingdom == null) return;

        // 卸任城市领主，避免出现"恶魔阵营的大魔仍担任凡人城市领袖"的不一致
        if (initiator.city != null && initiator.city.leader == initiator)
        {
            initiator.city.removeLeader();
        }
        // 卸任国王，让原国家进入新王选举流程
        if (initiator.isKing() && initiator.kingdom != null)
        {
            initiator.kingdom.kingLeftEvent();
        }
        // 先脱离凡人城市（setCity(null) 不改动 kingdom），再归属到恶魔阵营
        initiator.setCity(null);
        initiator.setKingdom(demon_kingdom);
    }

    /// <summary>
    /// 把凡人(无灵根、未化形)随机转变为对应系列中的一种恶魔。
    /// 发起人为领主时转化其所属城市，为国王时转化整个国家；有灵根的修士不会被转化；
    /// 发起人自身另行化身为大魔，故在此排除。
    /// 化魔后的恶魔境界为发起人境界低一阶(发起人有修炼时才授予)。
    /// </summary>
    private static void TransformMortals(Actor initiator, ActorAsset[] daemonSeries, int initiatorLevel)
    {
        if (daemonSeries == null || daemonSeries.Length == 0) return;

        // 先收集要转化的凡人，避免在迭代中修改 city.units
        var mortals = new List<Actor>();
        if (initiator.isKing() && initiator.kingdom != null)
        {
            // 国王：整个国家所有城市的凡人
            foreach (var city in initiator.kingdom.cities)
            {
                CollectMortals(city, initiator, mortals);
            }
        }
        else if (initiator.city != null)
        {
            // 领主：所属城市的凡人
            CollectMortals(initiator.city, initiator, mortals);
        }

        // 发起人有修炼时，化魔者境界比其低一阶；否则不授修炼
        int daemonLevel = initiatorLevel > 0 ? Math.Max(0, initiatorLevel - 1) : -1;
        foreach (var mortal in mortals)
        {
            var daemonAsset = daemonSeries.GetRandom();
            if (daemonAsset == null) continue;
            var daemon = World.world.units.spawnNewUnit(daemonAsset.id, mortal.current_tile, false, pSpawnHeight: 0);
            if (daemonLevel >= 0) GrantXianLevel(daemon, daemonLevel);
            mortal.removeByMetamorphosis();
        }
    }

    private static void CollectMortals(City city, Actor initiator, List<Actor> result)
    {
        if (city == null) return;
        foreach (var unit in city.units)
        {
            if (unit == null || unit == initiator || !unit.isAlive()) continue;
            if (unit.isAlreadyTransformed()) continue;
            var ae = unit.GetExtend();
            if (ae == null || ae.HasElementRoot()) continue;   // 有灵根(修士)不转化
            result.Add(unit);
        }
    }

    /// <summary>
    /// 为生成角色补齐仙道体系，并通过正常授予流程逐级提升到当前进阶图可达的目标境界。
    /// </summary>
    private static void GrantXianLevel(Actor actor, int level)
    {
        var ae = actor.GetExtend();
        if (ae == null) return;

        var defaultXian = Cultisyses.Xian.DefaultComponent;
        var startLevel = ae.HasCultisys<Xian>() ? ae.GetCultisys<Xian>().CurrLevel : defaultXian.CurrLevel;
        if (level < startLevel) return;

        var highestGrantableLevel = Cultisyses.Xian.GetHighestGrantableRealm(startLevel);
        if (highestGrantableLevel < startLevel) return;
        Cultisyses.Xian.GrantToRealm(ae, Math.Min(level, highestGrantableLevel));
    }

    // ========== 修建城墙谋划（矩形包围盒，内墙 → 外墙 → 要塞 三阶段渐进） ==========
    private const int   WALL_MIN_ZONES      = 6;    // 城市至少 6 个 zone 才考虑修墙
    private const int   WALL_MARGIN         = 3;    // 内墙在所有建筑之外的余量
    private const int   WALL_SPACING        = 6;    // 外墙比内墙每边大多少
    private const float WALL_REBUILD_RATIO  = 0.3f; // 现存城墙低于完整圈的 30% 视为"被摧毁"，允许重修
    private const int   WALL_TOWER_INTERVAL = 10;   // 大于 0 时在双层石墙生成箭塔

    /// <summary>当前地图各城市记录的墙线，供修路时按格查询。</summary>
    private static readonly Dictionary<long, HashSet<int>> wallFootprints = new();
    /// <summary>已读墙线所属的地图。</summary>
    private static MapStats wallFootprintMap;
    /// <summary>各城下次核对旧墙是否仍挡着陆路的实际游戏时刻。</summary>
    private static readonly Dictionary<long, float> nextWallReview = new();
    /// <summary>旧墙检查间隔，单位为现实秒。</summary>
    private const float WallReviewInterval = 60f;

    /// <summary>城墙外侧与护城河之间保留的地块宽度。</summary>
    private const int MOAT_DISTANCE = 2;

    /// <summary>护城河的地块宽度。</summary>
    private const int MOAT_WIDTH = 3;

    /// <summary>城门道路的地块宽度。</summary>
    private const int GATE_ROAD_WIDTH = 2;

    /// <summary>城门道路向城内外寻找原有道路的最大距离。</summary>
    private const int GATE_ROAD_CONNECTION_DISTANCE = 12;

    private const int WALL_STAGE_NONE     = 0; // 无墙
    private const int WALL_STAGE_INNER    = 1; // 仅内墙（木墙，宽1）
    private const int WALL_STAGE_BOTH     = 2; // 内墙（石墙，宽2）；首都另有外墙（木墙，宽1）
    private const int WALL_STAGE_FORTRESS = 3; // 内墙（石墙，宽2）+ 外墙（石墙，宽2）

    private const int    WALL_SCHEDULE_INTERVAL_YEARS = 25;                   // 人类城墙调度间隔（世界年）
    private const string HUMAN_ID                      = "human";                   // 原版人类种族 id
    private const string EASTERN_HUMAN_ID              = "Cultiway.EasternHuman"; // 东方人族种族 id

    /// <summary>
    /// 配置"修筑城墙"谋划：城市领袖/国王在城市达到一定规模后自主发起，分三阶段修筑。
    /// 城墙为<b>矩形</b>，以城市非港口建筑的包围盒为中心、各边外扩 <see cref="WALL_MARGIN"/>；
    /// 4 条边中点附近各留一个出入口通道（无箭塔）。木墙阶段（初次）记录 bounds，此后<b>固定不随城市扩张变化</b>。
    /// 1) 初次：内墙 = 木墙（宽1，无箭塔）。
    /// 2) 二次：内墙升级为石墙（宽2，内侧间隔箭塔）；首都额外修建木质外墙，非首都不修外墙。
    /// 3) 三次：内墙石墙（宽2）+ 外墙升级为石墙（宽2，内侧间隔箭塔）。
    /// 最终阶段任一城墙被摧毁大半后可重新谋划重建。
    /// </summary>
    private static void SetupBuildCityWallPlot(PlotAsset plot, string icon)
    {
        plot.path_icon             = icon;
        plot.group_id              = PlotCategories.Others.id;
        plot.is_basic_plot         = true;   // 加入 AI 自主发动候选池（PlotsLibrary.basic_plots）
        plot.can_be_done_by_king   = true;
        plot.can_be_done_by_leader = true;
        plot.requires_diplomacy    = false;
        plot.money_cost            = 40;

        plot.check_can_be_forced = a => a.hasCity()
                                        && HasCityWalls(a.city)
                                        && a.city.zones.Count >= WALL_MIN_ZONES
                                        && HasRequiredHallLevel(a.city)
                                        && CanInitiateWallUpgrade(a.city)
                                        && CanAdvanceWallStage(a.city)
                                        && !World.world.plots.isPlotTypeAlreadyRunning(a, plot);
        // 城市定时发起和人物自行发起都检查同一个年份。
        plot.check_is_possible = a => a.hasCity()
                                     && (!UsesTimedWallSchedule(a.city) || Date.getCurrentYear() - 1 >= GetScheduleYear(a.city))
                                     && plot.check_can_be_forced(a);
        plot.try_to_start_advanced = StartCityWallPlot;
        plot.check_should_continue = a => a.hasCity()
                                          && HasCityWalls(a.city)
                                          && a.city.zones.Count >= WALL_MIN_ZONES
                                          && HasRequiredHallLevel(a.city)
                                          && CanInitiateWallUpgrade(a.city)
                                          && CanAdvanceWallStage(a.city);

        plot.action = a =>
        {
            if (!a.hasCity() || !HasCityWalls(a.city)) return false;
            var city  = a.city;
            if (IsMoatActive(city)) FillDestroyedCityMoats(city);
            var wallContext = WallShapeHelper.CreateContext(city);
            int stage = GetWallStage(city);
            // 篝火已重建但不在内墙范围内（城市核心迁到新区域）→ 重置城墙，在新篝火区域重新生成木墙内墙
            var stored = GetInnerBounds(city);
            if (stage > WALL_STAGE_NONE && stored != null
                && city.hasBuildingType("type_bonfire")
                && !BonfireInBounds(city, stored.Value))
            {
                RemoveWallRing(stored.Value, city, wallContext); // 拆除旧内墙
                stage = WALL_STAGE_NONE;
                SetWallStage(city, WALL_STAGE_NONE);
                SetInnerBounds(city, default);
            }
            // 木墙阶段（初次）记录内墙 bounds，此后固定不随城市扩张变化
            var inner = EnsureInnerBounds(city, wallContext);
            var outer = OuterBounds(city);
            if (inner == null || outer == null) return false;
            if (stage == WALL_STAGE_NONE)
            {
                // 初次：内墙 = 木墙（宽1，无箭塔）
                var walls = PlaceWallRing(a, inner.Value, 1, TopTileLibrary.wall_wild, 0, wallContext);
                var gates = EnsureWallCoreReachable(city, wallContext, inner.Value, 1, inner.Value, 1);
                RecordWallFootprint(city, walls, gates);
                SetWallStage(city, WALL_STAGE_INNER);
                return true;
            }

            // 城墙工程先拆要重修的旧墙，再为同批的新墙和护城河预留通道。
            bool fortress = stage >= WALL_STAGE_BOTH;
            bool buildOuter = fortress || city.isCapitalCity();
            int outerWidth = fortress ? 2 : 1;
            RemoveRecordedWalls(city);
            RecordWallFootprint(city, Array.Empty<WorldTile>(), Array.Empty<WorldTile>());
            RemoveWallRing(inner.Value, city, wallContext);
            RemoveWallTypeInBounds(inner.Value, TopTileLibrary.wall_wild);
            if (buildOuter && GetOuterBounds(city) is { } oldOuter)
            {
                RemoveWallRing(oldOuter, city, wallContext);
                if (fortress) RemoveWallTypeInBounds(oldOuter, TopTileLibrary.wall_wild);
            }
            var moatPlan = HasMoat(city)
                ? PlanStoneWallMoat(city, wallContext, inner.Value, 2, buildOuter ? outer : null, outerWidth, fortress)
                : default;
            var rebuiltWalls = PlaceWallRing(a, inner.Value, 2, TopTileLibrary.wall_order, WALL_TOWER_INTERVAL,
                wallContext, moatPlan);
            if (buildOuter)
            {
                rebuiltWalls.AddRange(PlaceWallRing(a, outer.Value, outerWidth,
                    fortress ? TopTileLibrary.wall_order : TopTileLibrary.wall_wild,
                    fortress ? WALL_TOWER_INTERVAL : 0, wallContext, moatPlan));
                SetOuterBounds(city, outer.Value);
            }
            var openedGates = EnsureWallCoreReachable(city, wallContext, inner.Value, 2, buildOuter ? outer.Value : inner.Value,
                buildOuter ? outerWidth : 2);
            RecordWallFootprint(city, rebuiltWalls, openedGates);
            SetWallStage(city, fortress ? WALL_STAGE_FORTRESS : WALL_STAGE_BOTH);
            if (moatPlan.water != null) BuildStoneWallMoat(city, moatPlan);
            return true;
        };
    }

    /// <summary>
    /// 以同一批内门为起点，为两道墙及护城河预留贯通的道路。
    /// </summary>
    /// <param name="city">城墙所属城市。</param>
    /// <param name="context">本次修墙使用的地形计算上下文。</param>
    /// <param name="bounds">当前石质城墙范围。</param>
    /// <param name="wallWidth">当前石质城墙宽度。</param>
    /// <param name="roadTargetBounds">道路必须抵达并穿过的外墙范围；没有外墙时留空。</param>
    /// <param name="roadTargetWidth">目标外墙宽度。</param>
    /// <param name="hasOuterMoat">外墙是否已经达到需要挖河的阶段。</param>
    private static (HashSet<WorldTile> water, HashSet<WorldTile> roads) PlanStoneWallMoat(
        City city, WallShapeHelper.WallComputationContext context, WallShapeHelper.Bounds bounds, int wallWidth,
        WallShapeHelper.Bounds? roadTargetBounds = null, int roadTargetWidth = 0, bool hasOuterMoat = false)
    {
        var gateTiles = new HashSet<WorldTile>(WallShapeHelper.ComputeWallRing(bounds, wallWidth, context, false,
            omitWaterfront: true));
        gateTiles.ExceptWith(WallShapeHelper.ComputeWallRing(bounds, wallWidth, context, omitWaterfront: true));
        var moatTiles = CollectMoatTiles(bounds, wallWidth, context);
        if (hasOuterMoat && roadTargetBounds is { } outer)
            moatTiles.UnionWith(CollectMoatTiles(outer, roadTargetWidth, context));
        var crossings = new HashSet<WorldTile>(moatTiles);
        if (roadTargetBounds is { } target)
            crossings.UnionWith(WallShapeHelper.ComputeWallRing(target, roadTargetWidth, context, false,
                omitWaterfront: true));
        var roads = BuildGateRoads(city, gateTiles, bounds, wallWidth, crossings, moatTiles);
        moatTiles.ExceptWith(roads);
        return (moatTiles, roads);
    }

    /// <summary>先铺通预留的陆路，再挖两道护城河。</summary>
    /// <param name="city">护城河所属城市。</param>
    /// <param name="plan">共同规划的水面和道路。</param>
    private static void BuildStoneWallMoat(City city, (HashSet<WorldTile> water, HashSet<WorldTile> roads) plan)
    {
        foreach (var tile in plan.roads)
        {
            if (tile.IsWater())
                MapAction.terraformMain(tile, TileLibrary.soil_low, TerraformLibrary.water_fill);
            if (!RoadConstruction.IsRoad(tile)) MapAction.createRoadTile(tile);
            if (RoadConstruction.HasRoadBed(tile)) CityStreetSystem.KeepGateRoad(tile);
        }
        foreach (var tile in plan.water)
        {
            if (tile.Type != TileLibrary.shallow_waters && !RoadConstruction.IsRoad(tile))
                MapAction.terraformMain(tile, TileLibrary.shallow_waters, TerraformLibrary.water_fill);
        }
        SetMoatActive(city, true);
    }

    /// <summary>收集城墙外空两格后、宽三格的护城河地块。</summary>
    private static HashSet<WorldTile> CollectMoatTiles(WallShapeHelper.Bounds bounds, int wallWidth,
                                                       WallShapeHelper.WallComputationContext context)
    {
        int moatStart = MOAT_DISTANCE + 1;
        int moatEnd = MOAT_DISTANCE + MOAT_WIDTH;
        var moatTiles = new HashSet<WorldTile>();
        var distances = new Dictionary<WorldTile, int>();
        var queue = new Queue<WorldTile>();
        var outerEdge = WallShapeHelper.ComputeWallRing(bounds, 1, context, false);
        foreach (var wallTile in outerEdge)
        {
            if (wallTile == null || distances.ContainsKey(wallTile)) continue;
            distances[wallTile] = 0;
            queue.Enqueue(wallTile);
        }

        // 从整条墙线同时向外扩散，得到每个地块到墙线的最短距离。
        while (queue.Count > 0)
        {
            var tile = queue.Dequeue();
            int distance = distances[tile];
            if (distance >= moatEnd) continue;
            foreach (var neighbour in tile.neighboursAll)
            {
                if (neighbour == null || distances.ContainsKey(neighbour)) continue;
                distances[neighbour] = distance + 1;
                queue.Enqueue(neighbour);
            }
        }

        foreach (var pair in distances)
        {
            var tile = pair.Key;
            int distance = pair.Value;
            if (distance < moatStart || distance > moatEnd) continue;
            if (IsMountainTerrain(tile)) continue;
            if (!WallShapeHelper.IsInsideWall(bounds, wallWidth, context, tile.x, tile.y))
                moatTiles.Add(tile);
        }
        return moatTiles;
    }

    /// <summary>把各处门洞分组，并从门洞向外生成两格宽的道路地块。</summary>
    /// <param name="city">施工城市。</param>
    /// <param name="gateTiles">完整墙线中被门洞裁掉的地块。</param>
    /// <param name="bounds">外墙范围，用于判断道路向外延伸的方向。</param>
    /// <param name="wallWidth">起点处墙体宽度。</param>
    /// <param name="crossings">道路需要穿过的外墙和水面。</param>
    /// <param name="moat">允许抬高为陆路的护城河位置。</param>
    /// <returns>需要铺成道路的地块。</returns>
    private static HashSet<WorldTile> BuildGateRoads(City city, HashSet<WorldTile> gateTiles,
        WallShapeHelper.Bounds bounds, int wallWidth, HashSet<WorldTile> crossings, HashSet<WorldTile> moat)
    {
        var roads = new HashSet<WorldTile>();
        var remaining = new HashSet<WorldTile>(gateTiles);
        while (remaining.Count > 0)
        {
            WorldTile first = remaining.First();
            var component = new List<WorldTile>();
            var queue = new Queue<WorldTile>();
            remaining.Remove(first);
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                var tile = queue.Dequeue();
                component.Add(tile);
                foreach (var neighbour in tile.neighboursAll)
                {
                    if (neighbour != null && remaining.Remove(neighbour)) queue.Enqueue(neighbour);
                }
            }
            AddGateRoad(city, component, bounds, wallWidth, crossings, moat, roads);
        }
        return roads;
    }

    /// <summary>沿门洞两侧一起向外越过最后一道障碍，再向内接回城区。</summary>
    /// <param name="city">施工城市。</param>
    /// <param name="gate">同一处门洞包含的墙线地块。</param>
    /// <param name="bounds">起点所在城墙范围。</param>
    /// <param name="wallWidth">起点处墙体宽度。</param>
    /// <param name="crossings">本次需要连续穿过的墙线和河面。</param>
    /// <param name="moat">允许抬高为陆路的护城河位置。</param>
    /// <param name="roads">接收道路地块的集合。</param>
    private static void AddGateRoad(City city, List<WorldTile> gate, WallShapeHelper.Bounds bounds,
        int wallWidth, HashSet<WorldTile> crossings, HashSet<WorldTile> moat, HashSet<WorldTile> roads)
    {
        int averageX = (int)Math.Round(gate.Average(tile => tile.x));
        int averageY = (int)Math.Round(gate.Average(tile => tile.y));
        int offsetX = averageX - bounds.cx;
        int offsetY = averageY - bounds.cy;
        int directionX = Math.Abs(offsetX) >= Math.Abs(offsetY) ? Math.Sign(offsetX) : 0;
        int directionY = directionX == 0 ? Math.Sign(offsetY) : 0;
        if (directionX == 0 && directionY == 0) return;

        int Along(WorldTile tile) => tile.x * directionX + tile.y * directionY;
        int Across(WorldTile tile) => tile.x * directionY - tile.y * directionX;
        int outerProjection = gate.Max(Along);
        var edge = gate.Where(tile => Along(tile) == outerProjection).OrderBy(Across).ToList();

        int start = Math.Max(0, (edge.Count - GATE_ROAD_WIDTH) / 2);
        var lanes = edge.Skip(start).Take(GATE_ROAD_WIDTH).ToArray();
        if (lanes.Length > 1 && Across(lanes[1]) != Across(lanes[0]) + 1)
            lanes = new[] { lanes[0] };
        int firstLane = Across(lanes[0]);
        int lastLane = Across(lanes[lanes.Length - 1]);
        int required = MOAT_DISTANCE + MOAT_WIDTH + 1;
        foreach (var tile in crossings)
        {
            int lane = Across(tile);
            if (lane >= firstLane && lane <= lastLane)
                required = Math.Max(required, Along(tile) - outerProjection + 1);
        }

        // 先规划必经路段。遇到无法施工的位置时不铺一条只通到河中间的路。
        var route = new List<WorldTile>();
        var row = new WorldTile[lanes.Length];
        for (int step = 0; step <= Math.Max(required, GATE_ROAD_CONNECTION_DISTANCE); step++)
        {
            if (!AddRoadRow(step, out bool joinsRoad))
            {
                if (step <= required) return;
                break;
            }
            if (step >= required && joinsRoad) break;
        }

        for (int step = 1; step <= GATE_ROAD_CONNECTION_DISTANCE; step++)
        {
            if (!AddRoadRow(-step, out bool joinsRoad))
            {
                if (step <= wallWidth) return;
                break;
            }
            if (step >= wallWidth && joinsRoad) break;
        }
        roads.UnionWith(route);

        bool AddRoadRow(int step, out bool joinsRoad)
        {
            joinsRoad = false;
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                var origin = lanes[lane];
                var tile = World.world.GetTile(origin.x + directionX * step, origin.y + directionY * step);
                if (tile == null || tile.zone?.city is { } owner && owner != city ||
                    !RoadConstruction.CanLay(tile) && !(moat.Contains(tile) && tile.IsWater() && !tile.isTemporaryFrozen()))
                    return false;
                row[lane] = tile;
                joinsRoad |= RoadConstruction.HasRoadBed(tile);
            }
            route.AddRange(row);
            return true;
        }
    }

    /// <summary>检查原始地形，避免道路等表层遮住山体标记后仍把山挖平。</summary>
    /// <param name="tile">待检查的地块。</param>
    /// <returns>高山或山峰返回真。</returns>
    private static bool IsMountainTerrain(WorldTile tile)
    {
        return tile.main_type.mountains || tile.main_type.summit;
    }

    /// <summary>该 tile 是否为本城市领土内的可通行陆地。城墙与箭塔都只在此范围内生成。</summary>
    private static bool InTerritory(WorldTile tile, City city)
    {
        return tile?.zone?.city == city && WallShapeHelper.IsPassableLand(tile);
    }

    /// <summary>
    /// 沿城市领土的陆地边缘放置城墙，直接拆除压在墙线上的建筑。
    /// 两格宽石墙阶段在轮廓附近另选箭塔位置，沿岸和孤岛也可以设塔。
    /// </summary>
    private static List<WorldTile> PlaceWallRing(Actor actor, WallShapeHelper.Bounds b, int width, TopTileType wall,
                                      int towerInterval, WallShapeHelper.WallComputationContext context = null,
                                      (HashSet<WorldTile> water, HashSet<WorldTile> roads) moatPlan = default)
    {
        var city = actor.city;
        context ??= WallShapeHelper.CreateContext(city);
        var ring = WallShapeHelper.ComputeWallRingForConstruction(b, width, context, moatPlan.roads);
        ring.RemoveAll(tile => !InTerritory(tile, city) || RoadConstruction.IsRoad(tile));
        foreach (var tile in ring)
        {
            tile.building?.startDestroyBuilding();
            if (tile.top_type != wall) tile.setTopTileType(wall);
        }

        // 从可铺墙的完整轮廓找出城门，再从包含岸边和孤岛的轮廓独立选塔。
        if (towerInterval > 0 && width >= 2 && wall == TopTileLibrary.wall_order)
        {
            var passages = new HashSet<WorldTile>(WallShapeHelper.ComputeWallRing(b, width, context, false,
                omitWaterfront: true));
            passages.ExceptWith(ring);
            if (moatPlan.roads != null) passages.UnionWith(moatPlan.roads);

            var tower = AssetManager.buildings.get(GetWatchTowerId(city));
            var towerSites = WallShapeHelper.ComputeWallRing(b, width, context, false, includeDetachedLand: true);
            towerSites.RemoveAll(tile => !FitsWallTower(tile, city, tower, passages, moatPlan.water));
            PlaceWallTowers(city, b, towerSites, passages, tower);
        }
        return ring;
    }

    /// <summary>补开通道，移除通道上的墙塔，并返回腾出的地块。</summary>
    /// <param name="city">城墙所属村庄。</param>
    /// <param name="context">修墙时的地图形状。</param>
    /// <param name="inner">内墙范围。</param>
    /// <param name="innerWidth">内墙厚度。</param>
    /// <param name="outer">外墙范围。</param>
    /// <param name="outerWidth">外墙厚度。</param>
    private static List<WorldTile> EnsureWallCoreReachable(City city, WallShapeHelper.WallComputationContext context,
                                                WallShapeHelper.Bounds inner, int innerWidth,
                                                WallShapeHelper.Bounds outer, int outerWidth)
    {
        var cleared = WallShapeHelper.EnsureCoreReachable(context, inner, innerWidth, outer, outerWidth);
        var towers = new HashSet<Building>();
        foreach (var tile in cleared)
        {
            var tower = tile?.building;
            if (tower?.city == city && tower.asset?.type == "type_watch_tower" && !tower.isOnRemove())
                towers.Add(tower);
        }
        foreach (var tower in towers) tower.startRemove();
        return cleared;
    }

    /// <summary>换地图时重新读取墙线，避免其他地图的格号影响当前城门。</summary>
    private static void BindWallFootprints()
    {
        var map = World.world.map_stats;
        if (wallFootprintMap == map) return;
        wallFootprintMap = map;
        wallFootprints.Clear();
        nextWallReview.Clear();
    }

    /// <summary>保留本次应有墙体的位置，正常城门与补开的门洞都可继续修路。</summary>
    /// <param name="city">刚建墙或撤除墙线的村庄。</param>
    /// <param name="walls">这次施工放下的墙格。</param>
    /// <param name="gates">为保证进出另外打开的门洞。</param>
    private static void RecordWallFootprint(City city, IEnumerable<WorldTile> walls, IEnumerable<WorldTile> gates)
    {
        BindWallFootprints();
        var ids = new HashSet<int>(walls.Select(tile => tile.tile_id));
        ids.ExceptWith(gates.Select(tile => tile.tile_id));
        SaveWallFootprint(city, ids);
        nextWallReview[city.id] = UnityEngine.Time.realtimeSinceStartup + WallReviewInterval;
    }

    /// <summary>把应当保留的墙线同步到寻路占地记录和村庄存档。</summary>
    /// <param name="city">墙体所属村庄。</param>
    /// <param name="ids">仍应保留的墙格编号。</param>
    private static void SaveWallFootprint(City city, HashSet<int> ids)
    {
        wallFootprints[city.id] = ids;
        if (ids.Count == 0) city.data.removeString(ContentCityDataKeys.CityWallFootprint_string);
        else city.data.set(ContentCityDataKeys.CityWallFootprint_string, string.Join(",", ids));
    }

    /// <summary>判断地格原本是否预留给城墙。缺口修复时仍按原定城门通行。</summary>
    /// <param name="tile">道路准备经过的格子。</param>
    internal static bool IsReservedWallTile(WorldTile tile)
    {
        var city = tile.zone?.city;
        return city?.data != null && GetWallFootprint(city).Contains(tile.tile_id);
    }

    /// <summary>读取这座城市上一次施工记录的墙格。</summary>
    /// <param name="city">墙体所属的城市。</param>
    private static HashSet<int> GetWallFootprint(City city)
    {
        BindWallFootprints();
        if (!wallFootprints.TryGetValue(city.id, out var ids))
        {
            ids = new HashSet<int>();
            city.data.get(ContentCityDataKeys.CityWallFootprint_string, out string saved, null);
            if (!string.IsNullOrEmpty(saved))
                foreach (string entry in saved.Split(','))
                    if (int.TryParse(entry, out int id)) ids.Add(id);
            wallFootprints.Add(city.id, ids);
        }
        return ids;
    }

    /// <summary>重建时按施工记录拆除旧墙，地形变化后留下的孤岛残墙也会被清理。</summary>
    /// <param name="city">重建城墙的城市。</param>
    private static void RemoveRecordedWalls(City city)
    {
        var tiles = World.world.tiles_list;
        foreach (int id in GetWallFootprint(city))
        {
            if ((uint)id >= (uint)tiles.Length) continue;
            var tile = tiles[id];
            if (tile?.zone?.city == city && tile.top_type?.wall == true) tile.setTopTileType(null);
        }
    }

    /// <summary>低频清理失去陆路作用的残墙，释放已经作废的墙线占地。</summary>
    /// <param name="city">需要检查墙线的村庄。</param>
    /// <param name="stage">已建成的城墙阶段。</param>
    private static void ReviewOldWalls(City city, int stage)
    {
        // 有护城河的城墙按开挖前的地形修筑，在下次城墙工程清除护城河后再重算。
        if (IsMoatActive(city)) return;
        var recorded = GetWallFootprint(city);
        if (recorded.Count == 0) return;

        float now = UnityEngine.Time.realtimeSinceStartup;
        if (nextWallReview.TryGetValue(city.id, out float next) && now < next) return;
        nextWallReview[city.id] = now + WallReviewInterval;
        if (GetInnerBounds(city) is not { } inner) return;

        var context = WallShapeHelper.CreateContext(city);
        var outline = new HashSet<int>();
        var supported = new HashSet<int>();
        AddSupportedWallTiles(inner, stage >= WALL_STAGE_BOTH ? 2 : 1);
        if (stage >= WALL_STAGE_BOTH && GetOuterBounds(city) is { } outer)
            AddSupportedWallTiles(outer, stage >= WALL_STAGE_FORTRESS ? 2 : 1);

        var tiles = World.world.tiles_list;
        var obsolete = recorded.Where(IsObsolete).ToArray();
        if (obsolete.Length == 0) return;
        recorded.ExceptWith(obsolete);
        SaveWallFootprint(city, recorded);
        foreach (int id in obsolete)
        {
            if ((uint)id >= (uint)tiles.Length) continue;
            var tile = tiles[id];
            if (tile?.zone?.city == city && tile.top_type?.wall == true) tile.setTopTileType(null);
        }

        void AddSupportedWallTiles(WallShapeHelper.Bounds bounds, int width)
        {
            foreach (var tile in WallShapeHelper.ComputeWallRing(bounds, width, context, false))
                outline.Add(tile.tile_id);
            foreach (var tile in WallShapeHelper.ComputeWallRing(bounds, width, context, false, omitWaterfront: true))
                supported.Add(tile.tile_id);
        }

        bool IsObsolete(int id)
        {
            if (supported.Contains(id)) return false;
            if ((uint)id >= (uint)tiles.Length) return true;
            var tile = tiles[id];
            if (tile?.zone?.city != city || tile.top_type?.wall != true) return true;

            // 领地扩张后，原来连续的陆地城墙仍可保留。当前岸线、断开的陆地和贴着屏障的残墙才需要清理。
            return outline.Contains(id) || !context.CoreLand.Contains((long)tile.y * MapBox.width + tile.x) ||
                   tile.neighbours.Any(neighbour => !WallShapeHelper.IsPassableLand(neighbour));
        }
    }

    /// <summary>按四角、城门附近、普通区块的顺序选址建塔。</summary>
    /// <param name="city">建塔的城市。</param>
    /// <param name="b">决定四角和区块选址顺序的城墙范围。</param>
    /// <param name="ring">箭塔占地合适的候选地块。</param>
    /// <param name="passages">需要留空的城门和通道。</param>
    /// <param name="tower">本城种族对应的箭塔。</param>
    private static void PlaceWallTowers(City city, WallShapeHelper.Bounds b, List<WorldTile> ring,
                                        HashSet<WorldTile> passages, BuildingAsset tower)
    {
        var selected = new HashSet<WorldTile>();
        PlaceCornerTower(ring, tower, b.cx - b.hx, b.cy - b.hy, -1, -1, selected);
        PlaceCornerTower(ring, tower, b.cx - b.hx, b.cy + b.hy, -1, 1, selected);
        PlaceCornerTower(ring, tower, b.cx + b.hx, b.cy + b.hy, 1, 1, selected);
        PlaceCornerTower(ring, tower, b.cx + b.hx, b.cy - b.hy, 1, -1, selected);

        var occupiedZones = new HashSet<TileZone>();
        foreach (var tile in selected)
        {
            if (tile.zone != null) occupiedZones.Add(tile.zone);
        }
        foreach (var building in city.buildings)
        {
            if (building?.asset?.type == "type_watch_tower" && building.current_tile?.zone != null)
                occupiedZones.Add(building.current_tile.zone);
        }

        var passageCandidates = new Dictionary<TileZone, WorldTile>();
        foreach (var tile in ring)
        {
            var zone = tile?.zone;
            if (tile.building != null || selected.Contains(tile) || occupiedZones.Contains(zone)) continue;
            int distance = DistanceToPassage(tile, passages);
            if (distance > 2) continue;
            if (!passageCandidates.TryGetValue(zone, out var current)
                || distance < DistanceToPassage(current, passages))
                passageCandidates[zone] = tile;
        }
        foreach (var pair in passageCandidates)
        {
            PlaceTower(pair.Value, tower);
            occupiedZones.Add(pair.Key);
        }

        var zoneCandidates = new Dictionary<TileZone, WorldTile>();
        foreach (var tile in ring)
        {
            var zone = tile?.zone;
            if (tile.building != null || selected.Contains(tile) || occupiedZones.Contains(zone)) continue;
            if (!zoneCandidates.TryGetValue(zone, out var current)
                || SquaredDistance(tile, zone.centerTile) < SquaredDistance(current, zone.centerTile))
                zoneCandidates[zone] = tile;
        }
        var ordinaryCandidates = new List<WorldTile>(zoneCandidates.Values);
        ordinaryCandidates.Sort((first, second) =>
            Math.Atan2(first.y - b.cy, first.x - b.cx).CompareTo(Math.Atan2(second.y - b.cy, second.x - b.cx)));
        for (int i = 0; i < ordinaryCandidates.Count; i += 2) PlaceTower(ordinaryCandidates[i], tower);
    }

    private static void PlaceCornerTower(List<WorldTile> ring, BuildingAsset tower,
                                         int targetX, int targetY, int directionX, int directionY,
                                         HashSet<WorldTile> selected)
    {
        WorldTile best = null;
        int bestDistance = int.MaxValue;
        foreach (var tile in ring)
        {
            if (selected.Contains(tile) || (tile.building != null && tile.building.asset?.type != "type_watch_tower")) continue;
            if ((tile.x - targetX) * directionX > 0 || (tile.y - targetY) * directionY > 0) continue;
            int distance = SquaredDistance(tile, targetX, targetY);
            if (distance >= bestDistance) continue;
            best = tile;
            bestDistance = distance;
        }
        if (best == null) return;
        selected.Add(best);
        if (best.building == null) PlaceTower(best, tower);
    }

    /// <summary>箭塔落脚处需要是本城陆地，塔基可以贴岸，并避开道路和城门。</summary>
    /// <param name="anchor">箭塔的中心格。</param>
    /// <param name="city">箭塔所属的城市。</param>
    /// <param name="tower">要建造的塔型。</param>
    /// <param name="passages">需要留空的城门和通道。</param>
    /// <param name="moatWater">同批施工中将被挖成护城河的地块。</param>
    private static bool FitsWallTower(WorldTile anchor, City city, BuildingAsset tower, HashSet<WorldTile> passages,
        HashSet<WorldTile> moatWater)
    {
        if (!InTerritory(anchor, city)) return false;
        var footprint = tower.fundament;
        for (int y = anchor.y - footprint.bottom; y <= anchor.y + footprint.top; y++)
        for (int x = anchor.x - footprint.left; x <= anchor.x + footprint.right; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null || RoadConstruction.IsRoad(tile) || passages.Contains(tile) ||
                moatWater?.Contains(tile) == true) return false;
        }
        return true;
    }

    private static int DistanceToPassage(WorldTile tile, HashSet<WorldTile> passages)
    {
        for (int distance = 0; distance <= 2; distance++)
        {
            for (int y = tile.y - distance; y <= tile.y + distance; y++)
            {
                for (int x = tile.x - distance; x <= tile.x + distance; x++)
                {
                    if (Math.Max(Math.Abs(x - tile.x), Math.Abs(y - tile.y)) != distance) continue;
                    if (x < 0 || y < 0 || x >= MapBox.width || y >= MapBox.height) continue;
                    if (passages.Contains(World.world.GetTileSimple(x, y))) return distance;
                }
            }
        }
        return int.MaxValue;
    }

    private static int SquaredDistance(WorldTile first, WorldTile second)
    {
        return second == null ? int.MaxValue : SquaredDistance(first, second.x, second.y);
    }

    private static int SquaredDistance(WorldTile tile, int x, int y)
    {
        int dx = tile.x - x;
        int dy = tile.y - y;
        return dx * dx + dy * dy;
    }

    private static void PlaceTower(WorldTile tile, BuildingAsset asset)
    {
        if (!CityBuildingSpacing.Fits(tile, asset, wallTower: true)) return;
        var tower = World.world.buildings.addBuilding(asset, tile);
        if (tower != null)
            ModClass.LogInfo($"Place tower(id: {tower.data.id}), its kingdom: null?{tower.kingdom==null}, id?{tower.kingdom?.id}, asset:{tower.kingdom?.asset.id}");
    }

    /// <summary>按城市种族选取箭塔 id（watch_tower_human/orc/elf/dwarf），无对应样式则回退人类。</summary>
    private static string GetWatchTowerId(City city)
    {
        const string fallback = "watch_tower_human";
        string race = city?.data?.original_actor_asset;
        if (string.IsNullOrEmpty(race)) return fallback;
        string id = "watch_tower_" + race;
        return AssetManager.buildings.get(id) != null ? id : fallback;
    }

    /// <summary>是否可以推进城墙阶段：未到 FORTRESS 总可推进；到 FORTRESS 后只有墙被毁才允许重建。</summary>
    private static bool CanAdvanceWallStage(City city)
    {
        if (city == null) return false;
        int stage = GetWallStage(city);
        if (stage < WALL_STAGE_FORTRESS) return true;
        return !WallsIntact(city); // 已建成要塞：任一城墙被摧毁大半即可重建
    }

    /// <summary>首次和第二次升级允许所有城市发动；第三次升级及最终重建仅允许首都发动。</summary>
    /// <param name="city">准备升级城墙的城市。</param>
    /// <returns>当前城市身份允许发动时返回 true。</returns>
    private static bool CanInitiateWallUpgrade(City city)
    {
        return city != null && (GetWallStage(city) <= WALL_STAGE_INNER || city.isCapitalCity());
    }

    /// <summary>判断城市是否采用厅火之邑布局。</summary>
    /// <param name="city">准备选址的城市。</param>
    internal static bool HasHallHearth(City city)
    {
        return city != null && city.hasCulture() && city.culture.hasTrait(CultureTraits.HallHearthId);
    }

    /// <summary>判断城市文化是否允许新建和升级城墙，不影响已经建成的墙体。</summary>
    /// <param name="city">需要检查的城市。</param>
    /// <returns>选择了城墙结构时返回真。</returns>
    private static bool HasCityWalls(City city)
    {
        return city != null && city.hasCulture() && city.culture.hasTrait(CultureTraits.CityWallsId);
    }

    /// <summary>判断城市文化是否选择了护城河结构。</summary>
    /// <param name="city">需要检查的城市。</param>
    /// <returns>选择了护城河时返回真。</returns>
    private static bool HasMoat(City city)
    {
        return city != null && city.hasCulture() && city.culture.hasTrait(CultureTraits.MoatId);
    }

    /// <summary>按当前城墙阶段返回本次发起所需的大厅等级。</summary>
    private static bool HasRequiredHallLevel(City city)
    {
        if (city == null) return false;
        Building hall = city.getBuildingOfType("type_hall");
        if (hall?.asset == null) return false;
        int requiredLevel = GetWallStage(city) switch
        {
            WALL_STAGE_NONE => 0,
            WALL_STAGE_INNER => 1,
            WALL_STAGE_BOTH => 2,
            WALL_STAGE_FORTRESS => 2,
            _ => int.MaxValue
        };
        return hall.asset.upgrade_level >= requiredLevel;
    }

    /// <summary>同一轮选址共用实际城墙范围，无内墙时由调用方按村庄中心排序。</summary>
    /// <param name="city">正在选址的村庄。</param>
    internal static WallPlacement GetWallPlacement(City city)
    {
        var inner = GetInnerBounds(city);
        if (!inner.HasValue) return null;
        int stage = GetWallStage(city);
        return new WallPlacement(inner.Value, GetOuterBounds(city), stage >= WALL_STAGE_BOTH ? 2 : 1,
            stage >= WALL_STAGE_FORTRESS ? 2 : 1, WallShapeHelper.CreateContext(city));
    }

    /// <summary>为一轮建筑选址保留内外两道城墙及其计算结果。</summary>
    /// <param name="inner">内城墙范围。</param>
    /// <param name="outer">外城墙范围。</param>
    /// <param name="innerWidth">内城墙宽度。</param>
    /// <param name="outerWidth">外城墙宽度。</param>
    /// <param name="context">计算实际墙线时共用的村庄地形。</param>
    internal sealed class WallPlacement(WallShapeHelper.Bounds inner, WallShapeHelper.Bounds? outer,
        int innerWidth, int outerWidth, WallShapeHelper.WallComputationContext context)
    {
        /// <summary>用整块地基分辨内城、外城和墙外，分别返回 0、1、2。</summary>
        /// <param name="anchor">候选建筑的中心格。</param>
        /// <param name="footprint">候选房型的实际地基。</param>
        internal int Area(WorldTile anchor, BuildingFundament footprint)
        {
            int left = anchor.x - footprint.left, right = anchor.x + footprint.right;
            int bottom = anchor.y - footprint.bottom, top = anchor.y + footprint.top;
            if (Fits(inner, innerWidth)) return 0;
            return outer is { } outside && Fits(outside, outerWidth) ? 1 : 2;

            bool Fits(WallShapeHelper.Bounds bounds, int width)
            {
                if (left < bounds.cx - bounds.hx || right > bounds.cx + bounds.hx ||
                    bottom < bounds.cy - bounds.hy || top > bounds.cy + bounds.hy) return false;
                for (int y = bottom; y <= top; y++)
                for (int x = left; x <= right; x++)
                    if (!WallShapeHelper.IsInsideWall(bounds, width, context, x, y)) return false;
                return true;
            }
        }
    }

    /// <summary>先判断建筑是否需要按城墙内外选址，避免为不受限制的建筑扫描全城地形。</summary>
    /// <param name="city">准备建造的城市。</param>
    /// <param name="asset">准备建造的建筑。</param>
    /// <returns>需要优先填充城墙内部时返回真。</returns>
    internal static bool UsesHallHearthPlacement(City city, BuildingAsset asset)
    {
        return HasHallHearth(city) && asset != null && !asset.docks
               && asset.type != "type_mine" && asset.type != "type_barracks"
               && (!asset.needs_farms_ground || asset.type == "type_windmill" &&
                   KingdomPolicies.KingdomPolicyService.Has(city, KingdomPolicies.KingdomPolicyCard.PrivateFarms)) && asset.type != "type_crops"
               && GetInnerBounds(city) != null;
    }

    /// <summary>内墙与外墙是否都基本完好（现存比例均 ≥ 阈值）。用记录的（固定）bounds 检测——
    /// 即城墙实际所在的位置(内墙=GetInnerBounds，外墙=GetOuterBounds)。
    /// 注意不能用动态的 OuterBounds()：城市会持续扩张，动态 bounds 会越来越大、
    /// 偏离城墙实际位置，导致误判城墙"已被摧毁"而无限重建。</summary>
    private static bool WallsIntact(City city)
    {
        if (city == null) return false;
        var inner = GetInnerBounds(city);
        var outer = GetOuterBounds(city);
        if (inner == null || outer == null) return false;
        var context = WallShapeHelper.CreateContext(city);
        float innerRatio = WallShapeHelper.ExistingWallRatio(inner.Value, 2, context);
        float outerRatio = WallShapeHelper.ExistingWallRatio(outer.Value, 2, context);
        return innerRatio >= WALL_REBUILD_RATIO && outerRatio >= WALL_REBUILD_RATIO;
    }

    private static int GetWallStage(City city)
    {
        if (city?.data == null) return WALL_STAGE_NONE;
        city.data.get(ContentCityDataKeys.CityWallStage_int, out int stage, WALL_STAGE_NONE);
        return stage;
    }

    private static void SetWallStage(City city, int stage)
    {
        if (city?.data == null) return;
        city.data.set(ContentCityDataKeys.CityWallStage_int, stage);
    }

    /// <summary>人类城墙调度的「下次可发起年份」(世界年)，默认 0=立即可发起。</summary>
    private static int GetScheduleYear(City city)
    {
        if (city?.data == null) return 0;
        city.data.get(ContentCityDataKeys.CityWallScheduleYear_int, out int year, 0);
        return year;
    }

    private static void SetScheduleYear(City city, int year)
    {
        if (city?.data == null) return;
        city.data.set(ContentCityDataKeys.CityWallScheduleYear_int, year);
    }

    /// <summary>判断本村是否采用人类与东方人族的城墙调度间隔。</summary>
    /// <param name="city">所属村庄。</param>
    private static bool UsesTimedWallSchedule(City city) =>
        city.data.original_actor_asset is HUMAN_ID or EASTERN_HUMAN_ID;

    /// <summary>发起城墙谋划，并在成功用掉本轮发起机会后记录下次年份。</summary>
    /// <param name="initiator">发起城墙谋划的人物。</param>
    /// <param name="asset">城墙谋划定义。</param>
    /// <param name="forced">原版发起入口是否免除个人谋划花费。</param>
    private static bool StartCityWallPlot(Actor initiator, PlotAsset asset, bool forced)
    {
        var plot = World.world.plots.newPlot(initiator, asset, forced);
        if (plot == null || !plot.checkInitiatorAndTargets()) return false;

        var city = initiator.city;
        // 玩家提前指定谋划时，沿用原来排定的自动发起年份。
        if (UsesTimedWallSchedule(city))
        {
            int year = Date.getCurrentYear() - 1;
            if (year >= GetScheduleYear(city)) SetScheduleYear(city, year + WALL_SCHEDULE_INTERVAL_YEARS);
        }
        return true;
    }

    /// <summary>
    /// 人类与东方人族城墙修筑调度。大厅 0、1、2 级分别允许第一、二、三次修筑，
    /// 且两次修筑至少间隔 <see cref="WALL_SCHEDULE_INTERVAL_YEARS"/> 年。
    /// 非首都可进行只升级内墙的第二次修筑；第三次修筑及最终重建仅首都发起。
    /// 发起失败时，下次城市更新继续尝试。
    /// </summary>
    public static void TryScheduleHumanWall(City city)
    {
        if (city?.data == null) return;
        TryUpdateCityMoat(city);
        int stage = GetWallStage(city);
        if (stage > WALL_STAGE_NONE) ReviewOldWalls(city, stage);
        if (!UsesTimedWallSchedule(city) || stage >= WALL_STAGE_FORTRESS) return;

        Actor initiator = city.leader;
        if (initiator == null || initiator.isRekt() || !BuildCityWall.check_is_possible(initiator)) return;
        World.world.plots.tryStartPlot(initiator, BuildCityWall);
    }

    /// <summary>
    /// 按文化选项维护护城河。先处理取消与城墙配套，再按已完工的大厅等级更新独立护城河。
    /// </summary>
    /// <param name="city">需要更新的城市。</param>
    internal static void TryUpdateCityMoat(City city)
    {
        if (!HasMoat(city))
        {
            if (IsMoatActive(city)) FillDestroyedCityMoats(city);
            return;
        }

        var standalone = GetStandaloneMoatBounds(city);
        if (HasCityWalls(city))
        {
            // 同时选择时先清除独立护城河，无墙和木墙阶段都等待石墙建成。
            if (standalone != null) FillDestroyedCityMoats(city);
            int stage = GetWallStage(city);
            var inner = GetInnerBounds(city);
            if (stage < WALL_STAGE_BOTH || inner == null || IsMoatActive(city)) return;

            var context = WallShapeHelper.CreateContext(city);
            var outer = GetOuterBounds(city);
            var plan = PlanStoneWallMoat(city, context, inner.Value, 2, outer,
                stage >= WALL_STAGE_FORTRESS ? 2 : 1, stage >= WALL_STAGE_FORTRESS);
            BuildStoneWallMoat(city, plan);
            return;
        }

        // 原版只返回施工已完成且可用的大厅，升级开工时提前切换的等级不算完成。
        var hall = city.getBuildingOfType("type_hall");
        if (hall == null) return;
        int level = hall.asset.upgrade_level;
        city.data.get(ContentCityDataKeys.CityMoatHallLevel_int, out int previousLevel, -1);
        if (IsMoatActive(city) && standalone != null && level <= previousLevel)
        {
            // 大厅被毁后低级重建只更新起点，下一次真正升级仍然能够触发。
            if (level < previousLevel) city.data.set(ContentCityDataKeys.CityMoatHallLevel_int, level);
            return;
        }

        var buildings = WallShapeHelper.GetMajorBuildingsBounds(city);
        if (buildings == null) return;
        var desired = new WallShapeHelper.Bounds
        {
            cx = buildings.Value.cx,
            cy = buildings.Value.cy,
            hx = buildings.Value.hx + WALL_MARGIN,
            hy = buildings.Value.hy + WALL_MARGIN
        };
        if (IsMoatActive(city)) FillDestroyedCityMoats(city);
        var moatContext = WallShapeHelper.CreateContext(city);
        BuildStoneWallMoat(city, PlanStoneWallMoat(city, moatContext, desired, 1));
        SetStandaloneMoatBounds(city, desired);
        city.data.set(ContentCityDataKeys.CityMoatHallLevel_int, level);
    }

    /// <summary>
    /// 清除城市的全部城墙：拆除内/外墙墙体 tile，清空所有城墙记录（内/外墙 bounds + stage）。
    /// 用于篝火（城市核心）被摧毁时立即重置城墙系统，不等下次谋划。
    /// </summary>
    public static void ClearCityWalls(City city)
    {
        if (city?.data == null) return;
        FillDestroyedCityMoats(city);
        RemoveRecordedWalls(city);
        var context = WallShapeHelper.CreateContext(city);
        var inner = GetInnerBounds(city);
        if (inner != null) RemoveWallRing(inner.Value, city, context);
        var outer = GetOuterBounds(city);
        if (outer != null) RemoveWallRing(outer.Value, city, context);
        RecordWallFootprint(city, Array.Empty<WorldTile>(), Array.Empty<WorldTile>());
        SetInnerBounds(city, default);
        SetOuterBounds(city, default);
        SetWallStage(city, WALL_STAGE_NONE);
    }

    /// <summary>城市毁灭前，将石质内外墙生成的护城河浅海地块自动填回低地。</summary>
    public static void FillDestroyedCityMoats(City city)
    {
        if (city?.data == null) return;
        int stage = GetWallStage(city);

        var context = WallShapeHelper.CreateContext(city);
        var moatTiles = new HashSet<WorldTile>();
        var inner = GetInnerBounds(city);
        if (stage >= WALL_STAGE_BOTH && inner != null)
            moatTiles.UnionWith(CollectMoatTiles(inner.Value, 2, context));
        if (stage >= WALL_STAGE_FORTRESS)
        {
            var outer = GetOuterBounds(city);
            if (outer != null) moatTiles.UnionWith(CollectMoatTiles(outer.Value, 2, context));
        }
        var standalone = GetStandaloneMoatBounds(city);
        if (standalone != null) moatTiles.UnionWith(CollectMoatTiles(standalone.Value, 1, context));

        foreach (var tile in moatTiles)
        {
            if (tile?.main_type == TileLibrary.shallow_waters)
                MapAction.terraformMain(tile, TileLibrary.soil_low, TerraformLibrary.draw);
        }
        SetStandaloneMoatBounds(city, default);
        SetMoatActive(city, false);
        city.data.removeInt(ContentCityDataKeys.CityMoatHallLevel_int);
    }

    /// <summary>读取城市是否有本模组生成的护城河。</summary>
    /// <param name="city">需要读取的城市。</param>
    /// <returns>存在护城河时返回真。</returns>
    private static bool IsMoatActive(City city)
    {
        if (city?.data == null) return false;
        city.data.get(ContentCityDataKeys.CityMoatActive_int, out int active, 0);
        return active != 0;
    }

    /// <summary>记录城市是否有本模组生成的护城河。</summary>
    /// <param name="city">需要记录的城市。</param>
    /// <param name="active">是否存在护城河。</param>
    private static void SetMoatActive(City city, bool active)
    {
        city?.data?.set(ContentCityDataKeys.CityMoatActive_int, active ? 1 : 0);
    }

    /// <summary>读取围绕主要建筑生成的独立护城河范围。</summary>
    /// <param name="city">需要读取的城市。</param>
    /// <returns>已记录的范围；没有记录时返回空。</returns>
    private static WallShapeHelper.Bounds? GetStandaloneMoatBounds(City city)
    {
        if (city?.data == null) return null;
        city.data.get(ContentCityDataKeys.CityMoatHX_int, out int hx, 0);
        city.data.get(ContentCityDataKeys.CityMoatHY_int, out int hy, 0);
        if (hx <= 0 || hy <= 0) return null;
        city.data.get(ContentCityDataKeys.CityMoatCX_int, out int cx, 0);
        city.data.get(ContentCityDataKeys.CityMoatCY_int, out int cy, 0);
        return new WallShapeHelper.Bounds { cx = cx, cy = cy, hx = hx, hy = hy };
    }

    /// <summary>记录围绕主要建筑生成的独立护城河范围。</summary>
    /// <param name="city">需要记录的城市。</param>
    /// <param name="bounds">护城河范围；默认值表示清空。</param>
    private static void SetStandaloneMoatBounds(City city, WallShapeHelper.Bounds bounds)
    {
        if (city?.data == null) return;
        city.data.set(ContentCityDataKeys.CityMoatCX_int, bounds.cx);
        city.data.set(ContentCityDataKeys.CityMoatCY_int, bounds.cy);
        city.data.set(ContentCityDataKeys.CityMoatHX_int, bounds.hx);
        city.data.set(ContentCityDataKeys.CityMoatHY_int, bounds.hy);
    }

    /// <summary>取得记录的内墙 bounds（固定，木墙阶段建墙时记录）；无记录返回 null。</summary>
    internal static WallShapeHelper.Bounds? GetInnerBounds(City city)
    {
        if (city?.data == null) return null;
        city.data.get(ContentCityDataKeys.CityWallInnerHX_int, out int hx, 0);
        city.data.get(ContentCityDataKeys.CityWallInnerHY_int, out int hy, 0);
        if (hx <= 0 || hy <= 0) return null;
        city.data.get(ContentCityDataKeys.CityWallInnerCX_int, out int cx, 0);
        city.data.get(ContentCityDataKeys.CityWallInnerCY_int, out int cy, 0);
        return new WallShapeHelper.Bounds { cx = cx, cy = cy, hx = hx, hy = hy };
    }

    /// <summary>记录内墙 bounds 到 city.data。</summary>
    private static void SetInnerBounds(City city, WallShapeHelper.Bounds b)
    {
        if (city?.data == null) return;
        city.data.set(ContentCityDataKeys.CityWallInnerCX_int, b.cx);
        city.data.set(ContentCityDataKeys.CityWallInnerCY_int, b.cy);
        city.data.set(ContentCityDataKeys.CityWallInnerHX_int, b.hx);
        city.data.set(ContentCityDataKeys.CityWallInnerHY_int, b.hy);
        FamilyFarming.FamilyFarmService.InvalidateLand(city);
    }

    /// <summary>
    /// 确保内墙 bounds 已记录：已记录则返回；否则按当前建筑包围盒 + MARGIN 计算并记录。
    /// <b>篝火（城市核心）被摧毁时取消固定，清除记录以便重新按当前建筑选定范围。</b>
    /// </summary>
    private static WallShapeHelper.Bounds? EnsureInnerBounds(City city,
                                                              WallShapeHelper.WallComputationContext context = null)
    {
        // 篝火被摧毁 → 拆除旧内墙墙体、取消固定，重新选定范围
        if (city != null && !city.hasBuildingType("type_bonfire"))
        {
            var old = GetInnerBounds(city);
            if (old != null) RemoveWallRing(old.Value, city, context); // 自动清除旧内墙墙体
            SetInnerBounds(city, default);
        }
        var stored = GetInnerBounds(city);
        if (stored != null) return stored;
        var bb = WallShapeHelper.GetBuildingsBounds(city, true);
        if (bb == null) return null;
        var inner = new WallShapeHelper.Bounds
        {
            cx = bb.Value.cx, cy = bb.Value.cy,
            hx = bb.Value.hx + WALL_MARGIN, hy = bb.Value.hy + WALL_MARGIN
        };
        SetInnerBounds(city, inner);
        return inner;
    }

    /// <summary>篝火（城市核心）是否在内墙 bounds 矩形内。用于检测"篝火迁到新区域"以触发城墙重置。</summary>
    private static bool BonfireInBounds(City city, WallShapeHelper.Bounds b)
    {
        var bonfire = city?.getBuildingOfType("type_bonfire");
        if (bonfire?.current_tile == null) return false;
        var t = bonfire.current_tile;
        return System.Math.Abs(t.x - b.cx) <= b.hx && System.Math.Abs(t.y - b.cy) <= b.hy;
    }

    /// <summary>外墙 bounds：按<b>当前建筑包围盒</b>动态计算（各边外扩 MARGIN+SPACING），与内墙中心可不同。</summary>
    private static WallShapeHelper.Bounds? OuterBounds(City city)
    {
        var bb = WallShapeHelper.GetBuildingsBounds(city);
        if (bb == null) return null;
        return new WallShapeHelper.Bounds
        {
            cx = bb.Value.cx, cy = bb.Value.cy,
            hx = bb.Value.hx + WALL_MARGIN + WALL_SPACING, hy = bb.Value.hy + WALL_MARGIN + WALL_SPACING
        };
    }

    /// <summary>清理记录范围内指定类型的旧墙。用于轮廓随领土变化后无法按当前边界重算出的残墙。</summary>
    private static void RemoveWallTypeInBounds(WallShapeHelper.Bounds b, TopTileType wall)
    {
        int minX = Math.Max(0, b.cx - b.hx);
        int maxX = Math.Min(MapBox.width - 1, b.cx + b.hx);
        int minY = Math.Max(0, b.cy - b.hy);
        int maxY = Math.Min(MapBox.height - 1, b.cy + b.hy);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                var tile = World.world.GetTileSimple(x, y);
                if (tile?.top_type == wall) tile.setTopTileType(null);
            }
        }
    }

    /// <summary>清除给定 bounds 上的城墙及墙线箭塔，不拆除其他建筑、不改变地形。</summary>
    private static void RemoveWallRing(WallShapeHelper.Bounds b, City city,
                                       WallShapeHelper.WallComputationContext context = null)
    {
        context ??= WallShapeHelper.CreateContext(city);
        var currentRing = WallShapeHelper.ComputeWallRing(b, 2, context, false, includeDetachedLand: true);
        var legacyRing = WallShapeHelper.ComputeWallRing(b, 2);
        var towers = new HashSet<Building>();
        CollectWallTowers(currentRing, city, towers);
        CollectWallTowers(legacyRing, city, towers);
        foreach (var tower in towers) tower.startRemove();

        // 不裁剪门洞，确保升级后新增的道路/港口通道不会被旧墙堵住。
        foreach (var tile in currentRing)
        {
            if (tile != null && tile.top_type != null && tile.top_type.wall)
                tile.setTopTileType(null);
        }
        // 兼容清理旧版矩形算法留下的墙体。
        foreach (var tile in legacyRing)
        {
            if (tile != null && tile.top_type != null && tile.top_type.wall)
                tile.setTopTileType(null);
        }
    }

    private static void CollectWallTowers(List<WorldTile> ring, City city, HashSet<Building> towers)
    {
        foreach (var tile in ring)
        {
            var building = tile?.building;
            if (building?.city == city && building.asset?.type == "type_watch_tower" && !building.isOnRemove())
                towers.Add(building);
        }
    }

    /// <summary>取得记录的外墙 bounds；无记录返回 null。</summary>
    private static WallShapeHelper.Bounds? GetOuterBounds(City city)
    {
        if (city?.data == null) return null;
        city.data.get(ContentCityDataKeys.CityWallOuterHX_int, out int hx, 0);
        city.data.get(ContentCityDataKeys.CityWallOuterHY_int, out int hy, 0);
        if (hx <= 0 || hy <= 0) return null;
        city.data.get(ContentCityDataKeys.CityWallOuterCX_int, out int cx, 0);
        city.data.get(ContentCityDataKeys.CityWallOuterCY_int, out int cy, 0);
        return new WallShapeHelper.Bounds { cx = cx, cy = cy, hx = hx, hy = hy };
    }

    /// <summary>记录外墙 bounds 到 city.data。</summary>
    private static void SetOuterBounds(City city, WallShapeHelper.Bounds b)
    {
        if (city?.data == null) return;
        city.data.set(ContentCityDataKeys.CityWallOuterCX_int, b.cx);
        city.data.set(ContentCityDataKeys.CityWallOuterCY_int, b.cy);
        city.data.set(ContentCityDataKeys.CityWallOuterHX_int, b.hx);
        city.data.set(ContentCityDataKeys.CityWallOuterHY_int, b.hy);
    }

    private static WorldTile FindTileForTower(City city, BuildingAsset asset)
    {
        var zones = new List<TileZone>();
        CityBehBuild.fillPossibleZones(asset, city, zones);
        if (zones.Count == 0)
            return null;
        return CityBehBuild.tryToBuildInZones(zones, asset, city, false);
    }

}
