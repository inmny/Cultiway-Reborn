using Cultiway.Abstract;
using strings;

namespace Cultiway.Content;

public partial class Buildings
{
    [CloneSource("$building$")] public static BuildingAsset CloudSpring { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset RootSanctum { get; private set; }
    [CloneSource("$building$")] public static BuildingAsset EmberVent { get; private set; }
    [CloneSource("tree_green_1")] public static BuildingAsset SacredBough { get; private set; }

    /// <summary>三种入口共用门基。南侧留给访客落脚，旁边的树丛与晶石只参与外观。</summary>
    private static void SetupNaturalGates()
    {
        foreach (var gate in new[] { CloudSpring, RootSanctum, EmberVent })
        {
            SetFootprint(gate, 3, 3);
            gate.main_path = "buildings/";
            gate.building_type = BuildingType.Building_Nature;
            gate.kingdom = SK.nature;
            gate.type = "type_cultiway_natural_gate";
            gate.group = "nature";
            gate.ignored_by_cities = true;
            gate.build_road_to = false;
            gate.check_for_close_building = false;
            gate.has_sprites_main = true;
            gate.burnable = false;
            gate.setShadow(.64f, .21f, .26f);
        }
        SacredBough.main_path = "buildings/";
        SacredBough.has_sprites_ruin = false;
        SacredBough.spread_chance = 0;
        SacredBough.spread_ids = new[] { SacredBough.id };
    }
}
