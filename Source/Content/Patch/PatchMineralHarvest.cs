using Cultiway.Content.Crafting;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>跟随原版矿体创建与采收。重复清理、建筑销毁和未完成的任务均不发物品。</summary>
internal static class PatchMineralHarvest
{
    [HarmonyPostfix, HarmonyPatch(typeof(Building), "setBuilding")]
    private static void Formed(Building __instance) => MineralDeposits.FormDeposit(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.extractResources))]
    private static void Before(Building __instance, out (WorldTile Tile, NaturalForm Form) __state) =>
        __state = MineralDeposits.CanMine(__instance) ? (__instance.current_tile, MineralDeposits.Read(__instance)) : default;

    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.extractResources))]
    private static void After(Building __instance, Actor pBy, (WorldTile Tile, NaturalForm Form) __state)
    {
        if (__state.Tile == null || !__instance.isOnRemove()) return;
        __instance.data.get("cultiway.meteor", out bool meteor, false);
        MineralDeposits.Extract(pBy, __state.Tile, __instance.id, meteor, __state.Form);
    }

    /// <summary>原版完成并行准备后才在主线程取像素图。保持地块、占地和阴影沿用原矿体。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BuildingManager), "precalculateRenderDataNormal")]
    private static void Visible(BuildingManager __instance)
    {
        var visible = __instance.getVisibleBuildings();
        int count = __instance.countVisibleBuildings();
        var data = __instance.render_data;
        for (int i = 0; i < count; i++)
        {
            var rock = visible[i];
            if (rock.asset.type == "type_cultiway_natural_gate" && !rock.isOnRemove())
            {
                var gate = WorldboxGame.I?.SpiritVeins?.Wonders.GateSprite(rock, data.main_sprites[i]);
                if (gate != null) data.main_sprites[i] = data.colored_sprites[i] = gate;
                continue;
            }
            if (rock.asset.building_type != BuildingType.Building_Mineral || rock.isOnRemove()) continue;
            var form = MineralDeposits.Read(rock);
            if (!form.Valid) continue;
            rock.data.get("cultiway.meteor", out bool meteor, false);
            if (!meteor && !MineralDeposits.Available(rock.current_tile)) continue;
            var sprite = Visuals.Nature.NaturalPictures.Deposit(form, data.main_sprites[i]);
            if (sprite == null) continue;
            data.main_sprites[i] = sprite;
            data.colored_sprites[i] = sprite;
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Meteorite), "addRandomMineral")]
    private static void Remember(WorldTile pTile, out Building __state) => __state = pTile?.building;

    [HarmonyPostfix, HarmonyPatch(typeof(Meteorite), "addRandomMineral")]
    private static void Mark(WorldTile pTile, Building __state)
    {
        if (pTile?.building != null && pTile.building != __state && pTile.building.asset.building_type == BuildingType.Building_Mineral)
        {
            var form = MineralDeposits.Read(pTile.building);
            var metal = NaturalForm.Create(true, form.Body, form.Crown, form.Blade, 2, 1, form.Pose);
            pTile.building.data.set(NaturalForm.Key, metal.Evolve(3).Code);
            pTile.building.data.set("cultiway.meteor", true);
        }
    }
}
