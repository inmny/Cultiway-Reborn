using Cultiway.Abstract;
using strings;

namespace Cultiway.Content;

public partial class Buildings
{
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
        foreach (var gate in new[] { CloudSpring, RootSanctum, EmberVent, LotusAltar, SpiritBloom })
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
