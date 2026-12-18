using System.Collections.Generic;
using System.Reflection.Emit;
using ai;
using Cultiway.Content.Exploration;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>普通宣战和结盟须先发现对方，游戏内反击、援军和叛乱仍由原版结算。</summary>
internal static class PatchWarMap
{
    /// <summary>写入已有的国家存档，不保存瞬时军情。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Kingdom), nameof(Kingdom.save))]
    private static void Save(Kingdom __instance) => SightSystem.Save(__instance);

    /// <summary>原版回收国家对象前解绑探索数据。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(KingdomManager), nameof(KingdomManager.removeObject))]
    private static void Forget(Kingdom pKingdom) => SightSystem.Remove(pKingdom.id);

    /// <summary>在原版逐个选港时跳过未知国家，保留同一水域和桥下相通水域的其他候选港。</summary>
    /// <param name="instructions">原版商船筛选港口的指令。</param>
    [HarmonyTranspiler, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.getDockTradeTarget), typeof(ListPool<Docks>), typeof(Actor))]
    private static IEnumerable<CodeInstruction> FilterTradePorts(IEnumerable<CodeInstruction> instructions)
    {
        var enemy = AccessTools.Method(typeof(Kingdom), nameof(Kingdom.isEnemy), new[] { typeof(Kingdom) });
        var blocked = AccessTools.Method(typeof(PatchWarMap), nameof(BlockTradePort));
        foreach (var code in instructions)
        {
            if (code.Calls(enemy))
            {
                code.opcode = OpCodes.Call;
                code.operand = blocked;
            }
            yield return code;
        }
    }

    /// <summary>沿用原版目标港对船只的敌对判断，再检查出航国是否发现过港口所属国。</summary>
    /// <param name="port">港口所属国。</param>
    /// <param name="ship">商船所属国。</param>
    private static bool BlockTradePort(Kingdom port, Kingdom ship) =>
        port.isEnemy(ship) || !SightSystem.CanStartTrade(ship, port);

    /// <summary>在原版筛选距离与兵力之前移除未知对象，避免未知近邻挡住其他已知目标。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(WarManager), nameof(WarManager.getNeutralKingdoms))]
    private static void Candidates(Kingdom pKingdom, ListPool<Kingdom> __result)
    {
        if (pKingdom?.isCiv() != true || !Config.game_loaded) return;
        for (int i = __result.Count - 1; i >= 0; i--)
            if (!SightSystem.Known(pKingdom, __result[i])) __result.RemoveAt(i);
    }

    /// <summary>包括读档前已在酝酿的普通宣战，不阻止玩家神力或盟国应战。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(DiplomacyManager), nameof(DiplomacyManager.startWar))]
    private static bool Declare(Kingdom pAttacker, Kingdom pDefender, WarTypeAsset pAsset) =>
        pAsset != WarTypeLibrary.normal || pDefender == null || SightSystem.Known(pAttacker, pDefender);

    /// <summary>加入既有联盟前也要先认识成员，不能通过第三国绕过探索。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Alliance), nameof(Alliance.canJoin))]
    private static void Join(Alliance __instance, Kingdom pKingdom, ref bool __result)
    {
        if (!__result || !Config.game_loaded || SmoothLoader.isLoading()) return;
        foreach (var member in __instance.kingdoms_hashset)
            if (!SightSystem.Known(pKingdom, member)) { __result = false; return; }
    }
}
