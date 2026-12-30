using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Attributes;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core.Libraries;
using NeoModLoader.General.Game.extensions;
using strings;
using UnityEngine;

namespace Cultiway.Content;
[Dependency(typeof(Actors), typeof(KingdomAssets), typeof(WorldboxGame.BaseStats))]
public partial class Buildings : ExtendLibrary<BuildingAsset, Buildings>
{
    class CommonBuildingSetupAttribute : Attribute
    {
    }
    [CloneSource(BuildingLibrary.TEMPLATE_CITY_COLORED_BUILDING)]
    public static BuildingAsset TrainStation { get; private set; }
    /// <summary>城郊牧场，共用原版王国染色与建筑生命周期。</summary>
    [CloneSource(BuildingLibrary.TEMPLATE_CITY_COLORED_BUILDING)]
    public static BuildingAsset Pasture { get; private set; }
    /// <summary>城市的供能与加工基座。</summary>
    [CloneSource(BuildingLibrary.TEMPLATE_CITY_COLORED_BUILDING)]
    public static BuildingAsset Conduit { get; private set; }
    /// <summary>可供任意组织建立驻地的议事、教学与集结场所。</summary>
    [CloneSource(BuildingLibrary.TEMPLATE_CITY_COLORED_BUILDING)]
    public static BuildingAsset Lodge { get; private set; }
    /// <summary>流动空间对接地面的交通口。</summary>
    [CloneSource(BuildingLibrary.TEMPLATE_CITY_COLORED_BUILDING)]
    public static BuildingAsset Berth { get; private set; }
    [SetupButton, CloneSource("monolith")]
    public static BuildingAsset TeleportArray { get; private set; }

    /// <summary>群系专属树 → 其所属群系 id。PatchBiomeTree 据此把跨群系的树摧毁。</summary>
    public static readonly Dictionary<string, string> BiomeTreeHome = new();

    // ---- Biome-dedicated trees. Cloned from tree_green_1; SetupTree repoints main_path
    // to buildings/<id> so NML loads GameResources/buildings/<Biome>_tree (main_/ruin_/mini_),
    // and self-propagates instead of spreading vanilla tree_green_1.
    [CloneSource("tree_green_1"), AssetId("Bamboo_tree")]     public static BuildingAsset BambooTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Candle_tree")]     public static BuildingAsset CandleTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Cemetery_tree")]   public static BuildingAsset CemeteryTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Coral_tree")]      public static BuildingAsset CoralTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Dark_tree")]       public static BuildingAsset DarkTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Fern_tree")]       public static BuildingAsset FernTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("FleshBlood_tree")] public static BuildingAsset FleshBloodTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Knowledge_tree")]  public static BuildingAsset KnowledgeTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Oak_tree")]        public static BuildingAsset OakTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Rice_tree")]       public static BuildingAsset RiceTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Titans_tree")]     public static BuildingAsset TitansTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Nurgle_tree")]     public static BuildingAsset NurgleTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Khorne_tree")]     public static BuildingAsset KhorneTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Tzeentch_tree")]   public static BuildingAsset TzeentchTree { get; private set; }
    [CloneSource("tree_green_1"), AssetId("Slaanesh_tree")]   public static BuildingAsset SlaaneshTree { get; private set; }

    // ---- Biome-dedicated small flora (花草). Cloned from $flora_small$; SetupPlant repoints
    // main_path to buildings/<id> so NML loads GameResources/buildings/<Biome> (main_/mini_).
    // $flora_small$ has has_ruin_state=false and no biome_tags_growth, matching the sprite sets.
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Bamboo")]     public static BuildingAsset BambooPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Candle")]     public static BuildingAsset CandlePlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Cemetery")]   public static BuildingAsset CemeteryPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Coral")]      public static BuildingAsset CoralPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Dark")]       public static BuildingAsset DarkPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Fern")]       public static BuildingAsset FernPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("FleshBlood")] public static BuildingAsset FleshBloodPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Knowledge")]  public static BuildingAsset KnowledgePlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Oak")]        public static BuildingAsset OakPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Rice")]       public static BuildingAsset RicePlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Titans")]     public static BuildingAsset TitansPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Nurgle")]     public static BuildingAsset NurglePlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Khorne")]     public static BuildingAsset KhornePlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Tzeentch")]   public static BuildingAsset TzeentchPlant { get; private set; }
    [CloneSource(BuildingLibrary.TEMPLATE_FLORA_SMALL), AssetId("Slaanesh")]   public static BuildingAsset SlaaneshPlant { get; private set; }

    [CloneSource(SB.hall_human_0)]
    public static BuildingAsset SectHall { get; private set; }
    [CloneSource(SB.library_human)]
    public static BuildingAsset SectScripturePavilion { get; private set; }
    [CloneSource(SB.library_human)]
    public static BuildingAsset SectTreasurePavilion { get; private set; }
    /// <summary>百炼工坊与百草丹坊复用宗门建筑的地基、建造和废墟。</summary>
    [CloneSource(SB.library_human)]
    public static BuildingAsset SectLianqi { get; private set; }
    [CloneSource(SB.library_human)]
    public static BuildingAsset SectLiandan { get; private set; }
    protected override bool AutoRegisterAssets() => true;
    protected override void OnInit()
    {
        SetupFantasyBuildings();
        SetupEasternHumanBuildings();
        SetupGuiBuildings();
        //SetupMingRaceBuildings();
        SetupBiomeTrees();
        SetupBiomePlants();
        SetupTrainStation();
        SetFootprint(Conduit, 8, 4);
        SetFootprint(Berth, 4, 2);
        SetFootprint(Lodge, 10, 5);
        foreach (var site in new[] { Conduit, Berth, Lodge })
        {
            site.group = site.id;
            site.has_sprite_construction = site.build_place_batch = site.can_be_living_house = false;
        }
        SetFootprint(Pasture,10,5);
        Pasture.has_sprite_construction = false;
        Pasture.build_place_batch = false;
        Pasture.group = "cw.pasture";
        Pasture.can_be_living_house = false;
        Visuals.BuildingGround.Register(Pasture, "cultiway/buildings/pasture/ground");
        SetupTeleportArray();
        SetupNaturalGates();
        SetupSectBuildings();
    }

    private static void SetupBiomeTrees()
    {
        // 默认摇动；以下群系的树不摇动：血肉/墓园/巨灵/烛火/珊瑚/知识
        SetupTree(BambooTree, "biome_bamboo");
        SetupTree(CandleTree, "biome_candle", wobble: false);
        CandleTree.draw_light_area = true;
        CandleTree.draw_light_size = 0.3f;
        CandleTree.draw_light_area_offset_y = 5f;
        SetupTree(CemeteryTree, "biome_cemetery", wobble: false);
        SetupTree(CoralTree, "biome_coral", wobble: false);
        SetupTree(DarkTree, "biome_dark");
        SetupTree(FernTree, "biome_fern");
        SetupTree(FleshBloodTree, "biome_fleshblood", wobble: false);
        SetupTree(KnowledgeTree, "biome_knowledge", wobble: false);
        SetupTree(OakTree, "biome_oak");
        SetupTree(RiceTree, "biome_rice");
        SetupTree(TitansTree, "biome_titans", wobble: false);
        SetupTree(NurgleTree, "biome_nurgle", wobble: false);
        SetupTree(KhorneTree, "biome_khorne", wobble: false);
        SetupTree(TzeentchTree, "biome_tzeentch", wobble: false);
        SetupTree(SlaaneshTree, "biome_slaanesh", wobble: false);

        // 部分树木的资源产出。pNewList:true 替换继承自 tree_green_1 的默认产出。
        CemeteryTree.addResource("stone", 1, pNewList: true);
        CemeteryTree.addResource("wood", 1);

        FleshBloodTree.addResource("meat", 2, pNewList: true);
        FleshBloodTree.addResource("worms", 1);
        FleshBloodTree.addResource("bones", 1);
        FleshBloodTree.addResource("leather", 1); // 皮

        TitansTree.addResource("bones", 1, pNewList: true);
        TitansTree.addResource("common_metals", 1); // 矿石

        CoralTree.addResource("sushi", 1, pNewList: true); // 鱼（无 fish 资源，用 sushi）

        RiceTree.addResource("wheat", 1, pNewList: true);
    }

    private static void SetupTree(BuildingAsset tree, string biome_id, bool wobble = true)
    {
        // tree_green_1 uses main_path "buildings/trees/"; repoint to "buildings/" so sprites
        // resolve from GameResources/buildings/<id>/ where the per-biome art lives.
        tree.main_path = "buildings/";
        // Cloned spread_ids still point at vanilla tree_green_1; make the tree self-propagate.
        tree.spread_ids = new[] { tree.id };
        // 锁定在本群系：禁止自繁殖扩散。植被只由群系 grow_vegetation_auto 在本群系地块上生成
        //（tryGrowVegetationRandom 走 tile 自己的 biome 池），不会蔓延到相邻群系。
        tree.spread_chance = 0f;
        // 记录所属群系，供 PatchBiomeTree 把落到其他群系上的本树摧毁。
        BiomeTreeHome[tree.id] = biome_id;
        // 摇晃来自 material：tree_green_1 的 "tree" 是 wobbly material（随风摇）。不摇动的树改用
        // 静态 "building"（= BuildingRendererSettings.cur_default_material），渲染本身不受影响。
        if (!wobble)
        {
            tree.material = BuildingRendererSettings.material_building;
        }
    }

    private static void SetupBiomePlants()
    {
        SetupPlant(BambooPlant);
        SetupPlant(CandlePlant);
        CandlePlant.draw_light_area = true;
        CandlePlant.draw_light_size = 0.3f;
        CandlePlant.draw_light_area_offset_y = 0.4f;
        SetupPlant(CemeteryPlant);
        SetupPlant(CoralPlant);
        SetupPlant(DarkPlant);
        SetupPlant(FernPlant);
        SetupPlant(FleshBloodPlant);
        SetupPlant(KnowledgePlant);
        SetupPlant(OakPlant);
        SetupPlant(RicePlant);
        SetupPlant(TitansPlant);
        SetupPlant(NurglePlant);
        SetupPlant(KhornePlant);
        SetupPlant(TzeentchPlant);
        SetupPlant(SlaaneshPlant);
    }

    private static void SetupPlant(BuildingAsset plant)
    {
        // $flora_small$ uses main_path "buildings/vegetation/"; repoint to "buildings/" so sprites
        // resolve from GameResources/buildings/<id>/ where the per-biome art lives.
        plant.main_path = "buildings/";
        // Concrete vanilla plants set spread_ids to themselves; the template leaves it null.
        plant.spread_ids = new[] { plant.id };
        // 锁定在本群系：禁止自繁殖扩散（同 SetupTree，只由群系 grow 在本地块生成）。
        plant.spread_chance = 0f;
    }

    protected override void ActionAfterCreation(PropertyInfo prop, BuildingAsset asset)
    {
        if (prop.GetCustomAttribute<CommonBuildingSetupAttribute>() != null)
        {
        }
    }

    protected override void PostInit(BuildingAsset asset)
    {
        base.PostInit(asset);
        asset.atlas_asset = AssetManager.dynamic_sprites_library.get(asset.atlas_id);
        
        if (asset.step_action != null)
        {
            asset.has_step_action = true;
        }
        asset.has_biome_tags = asset.biome_tags_growth is { Count: > 0 };
        asset.has_biome_tags_spread = asset.biome_tags_spread is { Count: > 0 };
    }
    private void SetupTrainStation()
    {
        SetFootprint(TrainStation, 10, 5);
        TrainStation.has_sprite_construction = false;
        TrainStation.build_place_batch = false;
        TrainStation.priority = 100;
        TrainStation.group = "train_station";
        TrainStation.cost = Railways.RailwayStationService.StationCost;
        TrainStation.can_be_living_house = false;
    }

    private void SetupTeleportArray()
    {
        TeleportArray.sprite_path = "buildings/Cultiway.TeleportArray";
        SetFootprint(TeleportArray, 11, 11);
        TeleportArray.has_sprite_construction = false;
        TeleportArray.city_building = false;
        TeleportArray.can_be_abandoned = false;
        TeleportArray.ignored_by_cities = true;
        TeleportArray.build_place_batch = false;
        TeleportArray.build_place_center = true;
        TeleportArray.build_place_single = true;
        TeleportArray.check_for_close_building = false;
        TeleportArray.ignore_buildings = true;
        TeleportArray.ignore_same_building_id = true;
        TeleportArray.can_be_upgraded = false;
        TeleportArray.can_be_demolished = true;
        TeleportArray.can_be_living_house = false;
        TeleportArray.can_be_living_plant = false;
        TeleportArray.burnable = false;
        TeleportArray.affected_by_lava = false;
        TeleportArray.affected_by_acid = false;
        TeleportArray.damaged_by_rain = false;
        TeleportArray.can_be_damaged_by_tornado = false;
        TeleportArray.kingdom = SK.nature;
        TeleportArray.civ_kingdom = string.Empty;
        TeleportArray.group = "cultiway_debug";
        TeleportArray.type = "type_cultiway_teleport_array";
        TeleportArray.priority = 10;
        TeleportArray.base_stats["health"] = 50000f;
    }

    private void SetupSectBuildings()
    {
        foreach (var (asset, type) in new[] { (SectLianqi, SectConst.Foundry), (SectLiandan, SectConst.Still) })
        {
            SetupSectBuildingBase(asset, type);
            SetFootprint(asset, 9, 5);
            asset.priority = 85;
            asset.cost = new ConstructionCost(4, 12, 3, 40);
            asset.base_stats["health"] = 380f;
        }
        SetupSectBuildingBase(SectHall, SectConst.BuildingTypeHall);
        SetFootprint(SectHall, 15, 7);
        SectHall.priority = 110;
        SectHall.cost = new ConstructionCost(10, 5, 0, 30);
        SectHall.base_stats["health"] = 300f;
        SectHall.base_stats[WorldboxGame.BaseStats.TreasureCapacity.id] = SectConst.TreasureHallCapacity;

        SetupSectBuildingBase(SectScripturePavilion, SectConst.BuildingTypeScripturePavilion);
        SetFootprint(SectScripturePavilion, 8, 5);
        SectScripturePavilion.priority = 90;
        SectScripturePavilion.cost = new ConstructionCost(0, 12, 2, 50);
        SectScripturePavilion.base_stats["health"] = 350f;

        SetupSectBuildingBase(SectTreasurePavilion, SectConst.BuildingTypeTreasurePavilion);
        SetFootprint(SectTreasurePavilion, 11, 6);
        SectTreasurePavilion.priority = 80;
        SectTreasurePavilion.cost = new ConstructionCost(4, 16, 4, 70);
        SectTreasurePavilion.base_stats["health"] = 450f;
        SectTreasurePavilion.base_stats[WorldboxGame.BaseStats.TreasureCapacity.id] = SectConst.TreasurePavilionCapacity;
    }

    private static void SetupSectBuildingBase(BuildingAsset asset, string type)
    {
        asset.AsSectBuilding(type);
        asset.main_path = "buildings/sects/";
        asset.kingdom = KingdomAssets.SectBuildings.id;
        asset.civ_kingdom = string.Empty;
        asset.storage = false;
        asset.storage_only_food = false;
        asset.book_slots = 0;
        asset.can_units_live_here = false;
        asset.housing_slots = 0;
        asset.housing_happiness = 0;
        asset.max_houses = 0;
        asset.loot_generation = 0;
        asset.produce_biome_food = false;
        asset.can_be_upgraded = false;
        asset.upgrade_to = string.Empty;
        asset.upgraded_from = string.Empty;
        asset.upgrade_level = 0;
        asset.ignore_other_buildings_for_upgrade = false;
        asset.can_be_living_house = false;
        asset.can_be_living_plant = false;
    }

    private static void SetFootprint(BuildingAsset asset, int width, int height)
    {
        int left = width / 2;
        asset.fundament = new BuildingFundament(left, width - left - 1, height - 1, 0);
    }

    private static void SetupCivilBuildingFootprint(BuildingAsset asset, string sourceId, bool gui)
    {
        (int width, int height) = (sourceId, gui) switch
        {
            (SB.watch_tower_human, false) => (3, 2),
            (SB.fishing_docks_human, false) => (5, 5),
            (SB.docks_human, false) => (5, 5),
            (SB.barracks_human, false) => (9, 11),
            (SB.temple_human, false) => (5, 5),
            (SB.library_human, false) => (5, 4),
            (SB.market_human, false) => (7, 5),
            (SB.windmill_human_0, false) => (4, 4),
            (SB.windmill_human_1, false) => (4, 4),
            (SB.tent_human, false) => (3, 3),
            (SB.house_human_0, false) => (4, 3),
            (SB.house_human_1, false) => (5, 3),
            (SB.house_human_2, false) => (5, 3),
            (SB.house_human_3, false) => (6, 3),
            (SB.house_human_4, false) => (7, 3),
            (SB.house_human_5, false) => (7, 4),
            (SB.hall_human_0, false) => (7, 5),
            (SB.hall_human_1, false) => (12, 13),
            (SB.hall_human_2, false) => (10, 10),
            (SB.watch_tower_human, true) => (4, 2),
            (SB.fishing_docks_human, true) => (5, 5),
            (SB.docks_human, true) => (5, 5),
            (SB.barracks_human, true) => (10, 6),
            (SB.temple_human, true) => (6, 5),
            (SB.windmill_human_0, true) => (11, 4),
            (SB.windmill_human_1, true) => (11, 4),
            (SB.tent_human, true) => (3, 3),
            (SB.house_human_0, true) => (4, 3),
            (SB.house_human_1, true) => (5, 3),
            (SB.house_human_2, true) => (6, 3),
            (SB.house_human_3, true) => (7, 4),
            (SB.house_human_4, true) => (9, 4),
            (SB.house_human_5, true) => (10, 5),
            (SB.hall_human_0, true) => (8, 5),
            (SB.hall_human_1, true) => (8, 5),
            (SB.hall_human_2, true) => (8, 5),
            _ => throw new ArgumentOutOfRangeException(nameof(sourceId), sourceId, null)
        };
        SetFootprint(asset, width, height);
    }

    private void SetupEasternHumanBuildings()
    {
        void CloneHuman(string building_id)
        {   
            var asset = Clone(building_id.Replace(SA.human, Actors.EasternHuman.id), building_id);
            SetupCivilBuildingFootprint(asset, building_id, gui: false);
            asset.main_path = $"buildings/civ_main/{Actors.EasternHuman.id}/";
            asset.group = Actors.EasternHuman.id;
            asset.kingdom = KingdomAssets.NoMadsEasternHuman.id;
            asset.civ_kingdom = KingdomAssets.EasternHuman.id;
            asset.upgrade_to = asset.upgrade_to.Replace(SA.human, Actors.EasternHuman.id);
            asset.upgraded_from = asset.upgraded_from.Replace(SA.human, Actors.EasternHuman.id);
            if (asset.docks)
            {
                PortalLibrary.Dock.Buildings.Add(asset);
            }
        }

        void CloneList(params string[] building_ids)
        {
            foreach (var building_id in building_ids)
                CloneHuman(building_id);
        }
        CloneList(
            SB.watch_tower_human, SB.fishing_docks_human, SB.docks_human, SB.barracks_human, SB.temple_human, 
            SB.library_human, SB.market_human,
            SB.windmill_human_0, SB.windmill_human_1, 
            SB.tent_human, SB.house_human_0, SB.house_human_1, SB.house_human_2, SB.house_human_3, SB.house_human_4, SB.house_human_5, 
            SB.hall_human_0, SB.hall_human_1, SB.hall_human_2
        );

        AssetManager.buildings.get($"library_{Actors.EasternHuman.id}").sprite_path =
            $"buildings/civ_main/{Actors.EasternHuman.id}/library_Cultiway.EasternHuman";
        AssetManager.buildings.get($"market_{Actors.EasternHuman.id}").sprite_path =
            $"buildings/civ_main/{Actors.EasternHuman.id}/market_Cultiway.EasternHuman";

        string house5Id = $"house_{Actors.EasternHuman.id}_5";
        string house6Id = $"house_{Actors.EasternHuman.id}_6";
        string house7Id = $"house_{Actors.EasternHuman.id}_7";
        string hall2Id = $"hall_{Actors.EasternHuman.id}_2";
        string hall3Id = $"hall_{Actors.EasternHuman.id}_3";
        BuildingAsset house5 = AssetManager.buildings.get(house5Id);
        BuildingAsset house6 = Clone(house6Id, house5Id);
        BuildingAsset house7 = Clone(house7Id, house6Id);
        BuildingAsset hall2 = AssetManager.buildings.get(hall2Id);
        BuildingAsset hall3 = Clone(hall3Id, hall2Id);

        house5.can_be_upgraded = true;
        house5.upgrade_to = house6Id;

        house6.main_path = $"buildings/civ_main/{Actors.EasternHuman.id}/";
        house6.upgrade_level = 6;
        house6.upgraded_from = house5Id;
        house6.upgrade_to = house7Id;
        house6.can_be_upgraded = true;
        house6.cost = new ConstructionCost(0, 25, 3, 15);
        house6.setHousingSlots(50);
        house6.loot_generation = 7;
        house6.housing_happiness = 12;
        house6.base_stats["health"] = 450f;

        house7.main_path = $"buildings/civ_main/{Actors.EasternHuman.id}/";
        house7.upgrade_level = 7;
        house7.upgraded_from = house6Id;
        house7.upgrade_to = string.Empty;
        house7.can_be_upgraded = false;
        house7.has_sprite_construction = true;
        house7.cost = new ConstructionCost(0, 30, 4, 20);
        house7.setHousingSlots(1500);
        house7.loot_generation = 8;
        house7.housing_happiness = 13;
        house7.base_stats["health"] = 500f;

        hall2.can_be_upgraded = true;
        hall2.upgrade_to = hall3Id;

        hall3.main_path = $"buildings/civ_main/{Actors.EasternHuman.id}/";
        SetFootprint(hall3, 10, 6);
        hall3.upgrade_level = 3;
        hall3.upgraded_from = hall2Id;
        hall3.upgrade_to = string.Empty;
        hall3.can_be_upgraded = false;
        hall3.cost = new ConstructionCost(0, 20, 2, 200);
        hall3.setHousingSlots(500);
        hall3.loot_generation = 15;
        hall3.housing_happiness = 25;
        hall3.base_stats["health"] = 800f;
/*
        AssetManager.buildings.get($"tent_{Races.Ming.id}").fundament = new BuildingFundament(1,        1, 1,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_0").fundament = new BuildingFundament(3,     3, 4,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_1").fundament = new BuildingFundament(3,     3, 4,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_2").fundament = new BuildingFundament(3,     3, 4,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_3").fundament = new BuildingFundament(4,     4, 6,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_4").fundament = new BuildingFundament(5,     5, 9,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_5").fundament = new BuildingFundament(5,     5, 9,  0);
        AssetManager.buildings.get($"hall_{Races.Ming.id}_0").fundament = new BuildingFundament(4,      4, 7,  0);
        AssetManager.buildings.get($"hall_{Races.Ming.id}_1").fundament = new BuildingFundament(5,      5, 9,  0);
        AssetManager.buildings.get($"hall_{Races.Ming.id}_2").fundament = new BuildingFundament(8,      8, 14, 0);
        AssetManager.buildings.get($"temple_{Races.Ming.id}").fundament = new BuildingFundament(3,      3, 5,  0);
        AssetManager.buildings.get($"barracks_{Races.Ming.id}").fundament = new BuildingFundament(3,    3, 7,  0);
        AssetManager.buildings.get($"windmill_{Races.Ming.id}_0").fundament = new BuildingFundament(2,  1, 2,  0);
        AssetManager.buildings.get($"windmill_{Races.Ming.id}_1").fundament = new BuildingFundament(2,  2, 2,  0);
        AssetManager.buildings.get($"watch_tower_{Races.Ming.id}").fundament = new BuildingFundament(2, 2, 3,  0);
        */

        // 文化皮肤 → 建筑风格：渲染取帧时按所属文化当前皮肤返回风格变体贴图（缺图回落通用贴图），
        // 变体贴图位于 GameResources/cultiway/building_skins/<风格>/<建筑id>/，见 EasternHumanBuildingSkinSprites。
        foreach (BuildingAsset building_asset in AssetManager.buildings.list)
        {
            if (building_asset.main_path == $"buildings/civ_main/{Actors.EasternHuman.id}/")
            {
                building_asset.get_override_sprites_main = EasternHumanBuildingSkinSprites.OverrideMain;
            }
        }
    }

    private void SetupGuiBuildings()
    {
        void CloneHuman(string building_id)
        {
            var asset = Clone(building_id.Replace(SA.human, Actors.Gui.id), building_id);
            SetupCivilBuildingFootprint(asset, building_id, gui: true);
            asset.main_path = $"buildings/civ_main/{Actors.Gui.id}/";
            asset.group = Actors.Gui.id;
            asset.kingdom = KingdomAssets.NoMadsGui.id;
            asset.civ_kingdom = KingdomAssets.Gui.id;
            asset.upgrade_to = asset.upgrade_to.Replace(SA.human, Actors.Gui.id);
            asset.upgraded_from = asset.upgraded_from.Replace(SA.human, Actors.Gui.id);
            if (asset.docks)
            {
                PortalLibrary.Dock.Buildings.Add(asset);
            }
        }

        void CloneList(params string[] building_ids)
        {
            foreach (var building_id in building_ids)
                CloneHuman(building_id);
        }
        CloneList(
            SB.watch_tower_human, SB.fishing_docks_human, SB.docks_human, SB.barracks_human, SB.temple_human,
            SB.windmill_human_0, SB.windmill_human_1,
            SB.tent_human, SB.house_human_0, SB.house_human_1, SB.house_human_2, SB.house_human_3, SB.house_human_4, SB.house_human_5,
            SB.hall_human_0, SB.hall_human_1, SB.hall_human_2
        );
    }
/*
    private void SetupMingRaceBuildings()
    {
        Clone($"bonfire_{Actors.Ming.id}", SB.bonfire);
        t.main_path = "buildings/civ_main/ming";
        t.group = Actors.Ming.id;
        t.civ_kingdom = KingdomAssets.Ming.id;

        
        void CloneHuman(string building_id)
        {
            var asset = Clone(building_id.Replace(SA.human, Actors.Ming.id), building_id);
            asset.main_path = "buildings/civ_main/ming";
            asset.group = Actors.Ming.id;
            asset.civ_kingdom = KingdomAssets.Ming.id;
            asset.upgrade_to = asset.upgrade_to.Replace(SA.human, Actors.Ming.id);
            asset.upgraded_from = asset.upgraded_from.Replace(SA.human, Actors.Ming.id);
        }

        void CloneList(params string[] building_ids)
        {
            foreach (var building_id in building_ids)
                CloneHuman(building_id);
        }
        CloneList(
            SB.watch_tower_human, SB.fishing_docks_human, SB.docks_human, SB.barracks_human, SB.temple_human, 
            SB.windmill_human_0, SB.windmill_human_1, 
            SB.tent_human, SB.house_human_0, SB.house_human_1, SB.house_human_2, SB.house_human_3, SB.house_human_4, SB.house_human_5, 
            SB.hall_human_0, SB.hall_human_1, SB.hall_human_2
        );
/*
        AssetManager.buildings.get($"tent_{Races.Ming.id}").fundament = new BuildingFundament(1,        1, 1,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_0").fundament = new BuildingFundament(3,     3, 4,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_1").fundament = new BuildingFundament(3,     3, 4,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_2").fundament = new BuildingFundament(3,     3, 4,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_3").fundament = new BuildingFundament(4,     4, 6,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_4").fundament = new BuildingFundament(5,     5, 9,  0);
        AssetManager.buildings.get($"house_{Races.Ming.id}_5").fundament = new BuildingFundament(5,     5, 9,  0);
        AssetManager.buildings.get($"hall_{Races.Ming.id}_0").fundament = new BuildingFundament(4,      4, 7,  0);
        AssetManager.buildings.get($"hall_{Races.Ming.id}_1").fundament = new BuildingFundament(5,      5, 9,  0);
        AssetManager.buildings.get($"hall_{Races.Ming.id}_2").fundament = new BuildingFundament(8,      8, 14, 0);
        AssetManager.buildings.get($"temple_{Races.Ming.id}").fundament = new BuildingFundament(3,      3, 5,  0);
        AssetManager.buildings.get($"barracks_{Races.Ming.id}").fundament = new BuildingFundament(3,    3, 7,  0);
        AssetManager.buildings.get($"windmill_{Races.Ming.id}_0").fundament = new BuildingFundament(2,  1, 2,  0);
        AssetManager.buildings.get($"windmill_{Races.Ming.id}_1").fundament = new BuildingFundament(2,  2, 2,  0);
        AssetManager.buildings.get($"watch_tower_{Races.Ming.id}").fundament = new BuildingFundament(2, 2, 3,  0);
    }*/
}
