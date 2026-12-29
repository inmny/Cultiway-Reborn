using Cultiway.Abstract;
using strings;

namespace Cultiway.Content;

public partial class Buildings
{
    /// <summary>招魂长幡。</summary>
    [CloneSource("$building$")] public static BuildingAsset SoulMast { get; private set; }
    /// <summary>引路灯。</summary>
    [CloneSource("$building$")] public static BuildingAsset WayLight { get; private set; }
    /// <summary>封骨地穴。</summary>
    [CloneSource("$building$")] public static BuildingAsset Crypt { get; private set; }
    /// <summary>镇骨符。</summary>
    [CloneSource("$building$")] public static BuildingAsset BoneSeal { get; private set; }
    /// <summary>万蛊巢。</summary>
    [CloneSource("$building$")] public static BuildingAsset BroodHive { get; private set; }
    /// <summary>噬心茧。</summary>
    [CloneSource("$building$")] public static BuildingAsset SilkPod { get; private set; }
    /// <summary>残兵冢。</summary>
    [CloneSource("$building$")] public static BuildingAsset ArmsBarrow { get; private set; }
    /// <summary>无相镜台。</summary>
    [CloneSource("$building$")] public static BuildingAsset MirrorHall { get; private set; }
    /// <summary>照心壁。</summary>
    [CloneSource("$building$")] public static BuildingAsset MirrorPane { get; private set; }
    /// <summary>吞灵穴。</summary>
    [CloneSource("$building$")] public static BuildingAsset VoidWell { get; private set; }
    /// <summary>饮灵齿。</summary>
    [CloneSource("$building$")] public static BuildingAsset Siphon { get; private set; }
    /// <summary>移星盘。</summary>
    [CloneSource("$building$")] public static BuildingAsset StarAxis { get; private set; }
    /// <summary>定星钉。</summary>
    [CloneSource("$building$")] public static BuildingAsset StarNail { get; private set; }
    /// <summary>地上可打断的法身支点。</summary>
    [CloneSource("$building$")] public static BuildingAsset PalmSeal { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset BrowSeal { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset SkyStele { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset OreTooth { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset SkyPylon { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset WarStandard { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset ShieldWall { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset SpiritDen { get; private set; }
    /// <summary>临水扎根的异象支座，沿用自然建筑的受击与拆除。</summary>
    [CloneSource("$building$")] public static BuildingAsset SpiritBloom { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset LotusAltar { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset CloudSpring { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset RootSanctum { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset EmberVent { get; private set; }
    [CloneSource("tree_green_1")] public static BuildingAsset SacredBough { get; private set; }

    /// <summary>三种入口共用门基。南侧留给访客落脚，旁边的树丛与晶石只参与外观。</summary>
    private static void SetupNaturalGates()
    {
        var supports = new[] { PalmSeal, BrowSeal, SkyStele, OreTooth, SkyPylon, WarStandard, ShieldWall, SpiritDen,
            SoulMast, WayLight, Crypt, BoneSeal, BroodHive, SilkPod, ArmsBarrow,
            MirrorHall, MirrorPane, VoidWell, Siphon, StarAxis, StarNail };
        foreach (var gate in System.Linq.Enumerable.Concat(supports,
                     new[] { CloudSpring, RootSanctum, EmberVent, LotusAltar, SpiritBloom }))
        {
            SetFootprint(gate, 3, 3);
            gate.main_path = "buildings/";
            gate.building_type = BuildingType.Building_Nature;
            gate.kingdom = SK.nature;
            gate.type = "type_cultiway_natural_gate";
            gate.group = "nature";
            // 城市选址必须避开仍在使用的门基，主动破坏和世界事件走正常拆除。
            gate.ignored_by_cities = false;
            gate.build_road_to = false;
            gate.check_for_close_building = false;
            gate.has_sprites_main = true;
            gate.burnable = false;
            // 这组门只有完好帧。原版在移除前还会绘制一次建筑。
            gate.has_ruin_state = gate.has_ruins_graphics = false;
            gate.setShadow(.64f, .21f, .26f);
        }
        foreach (var support in supports)
        {
            SetFootprint(support, 1, 1);
            support.type = "type_cultiway_support";
            support.base_stats[S.health] = 60;
            support.scale_base *= .63f;
            support.setShadow(.27f, .12f, .04f);
        }
        // 读档时盾墙已带有阻行地表，原版会重新核对建筑能否站在这种格子上。
        MirrorPane.can_be_placed_on_blocks = ShieldWall.can_be_placed_on_blocks = true;
        ShieldWall.scale_base *= .76f;
        SetFootprint(SpiritBloom, 1, 1);
        SpiritBloom.scale_base *= .69f;
        SpiritBloom.type = "type_cultiway_flower";
        SpiritBloom.setShadow(.21f, .09f, .06f);
        LotusAltar.base_stats["health"] = 60;
        SetFootprint(LotusAltar, 1, 1);
        LotusAltar.type = "type_cultiway_support";
        LotusAltar.setShadow(.34f, .14f, .12f);
        SacredBough.main_path = "buildings/";
        SacredBough.has_sprites_ruin = false;
        SacredBough.spread_chance = 0;
        SacredBough.spread_ids = new[] { SacredBough.id };
    }
}
