using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Cultiway.Content.MapModeVisuals;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>只在原版绘图时过滤单位，不改人员归属、行动、战斗或寻路。</summary>
internal static class PatchWarFogUnits
{
    /// <summary>近景人物、头像、武器和影子沿用原版可见性判断。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(BatchActors), nameof(BatchActors.updateVisibility))]
    private static IEnumerable<CodeInstruction> FilterSprites(IEnumerable<CodeInstruction> instructions)
    {
        var inside = AccessTools.Method(typeof(Actor), nameof(Actor.isInsideSomething));
        var hidden = AccessTools.Method(typeof(PatchWarFogUnits), nameof(SkipSprite));
        foreach (var code in instructions)
        {
            if (code.Calls(inside))
            {
                code.opcode = OpCodes.Call;
                code.operand = hidden;
            }
            yield return code;
        }
    }

    private static bool SkipSprite(Actor actor) => actor.isInsideSomething() || WarFogRenderer.Hidden(actor);

    /// <summary>原版远景绕过人物列表，直接把单位画成地块色点。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(UnitLayer), nameof(UnitLayer.UpdateDirty))]
    private static IEnumerable<CodeInstruction> FilterDots(IEnumerable<CodeInstruction> instructions)
    {
        var inside = AccessTools.Field(typeof(Actor), nameof(Actor.is_inside_building));
        var hidden = AccessTools.Method(typeof(PatchWarFogUnits), nameof(SkipDot));
        foreach (var code in instructions)
        {
            if (code.LoadsField(inside))
            {
                code.opcode = OpCodes.Call;
                code.operand = hidden;
            }
            yield return code;
        }
    }

    private static bool SkipDot(Actor actor) => actor.is_inside_building || WarFogRenderer.Hidden(actor);

    /// <summary>收藏星标有独立列表，原版允许在缩远后继续显示。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.fillVisibleObjects))]
    private static void FilterFavorites(ActorManager __instance)
    {
        var favorites = __instance.visible_units_with_favorite;
        int shown = 0;
        for (int i = 0; i < favorites.count; i++)
        {
            var actor = favorites.array[i];
            if (!WarFogRenderer.Hidden(actor)) favorites.array[shown++] = actor;
        }
        favorites.count = shown;
    }

    /// <summary>拒绝在不可见的战团头顶绘制进攻方向。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(QuantumSpriteLibrary), nameof(QuantumSpriteLibrary.drawArrowsArmyAttackTargets))]
    private static IEnumerable<CodeInstruction> FilterArrows(IEnumerable<CodeInstruction> instructions)
    {
        var hasCaptain = AccessTools.Method(typeof(Army), nameof(Army.hasCaptain));
        var visible = AccessTools.Method(typeof(PatchWarFogUnits), nameof(ShowCaptain));
        foreach (var code in instructions)
        {
            if (code.Calls(hasCaptain))
            {
                code.opcode = OpCodes.Call;
                code.operand = visible;
            }
            yield return code;
        }
    }

    private static bool ShowCaptain(Army army) => army.hasCaptain() && !WarFogRenderer.Hidden(army.getCaptain());

    /// <summary>隐藏视野外的战斗图标。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BattleContainer), nameof(BattleContainer.isRendered))]
    private static void FilterBattle(BattleContainer __instance, ref bool __result)
    {
        if (__result) __result = WarFogRenderer.CanSee(__instance.tile);
    }
}

/// <summary>这些原版标记直接看镜头范围，统一补上国家视野判断。</summary>
[HarmonyPatch]
internal static class PatchWarFogMarkers
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Targets()
    {
        var library = typeof(QuantumSpriteLibrary);
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawKings));
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawLeaders));
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawArmies));
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawBoatIcons),
            new[] { typeof(QuantumSpriteAsset), typeof(string) });
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawFavoriteItemsMap));
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawFamilySpeciesIcons));
        yield return AccessTools.Method(library, nameof(QuantumSpriteLibrary.drawPlotIcon));
    }

    /// <summary>把标记绘制里的“单位所在区域在镜头内”替换为同时检查视野的判断。</summary>
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> FilterMarkers(IEnumerable<CodeInstruction> instructions)
    {
        var zone = AccessTools.PropertyGetter(typeof(BaseSimObject), nameof(BaseSimObject.current_zone));
        var visible = AccessTools.Field(typeof(TileZone), nameof(TileZone.visible));
        var show = AccessTools.Method(typeof(PatchWarFogMarkers), nameof(ShowMarker));
        var codes = new List<CodeInstruction>(instructions);
        for (int i = 0; i + 1 < codes.Count; i++)
        {
            if (!codes[i].Calls(zone) || !codes[i + 1].LoadsField(visible)) continue;
            codes[i].opcode = OpCodes.Call;
            codes[i].operand = show;
            codes[i + 1].opcode = OpCodes.Nop;
            codes[i + 1].operand = null;
        }
        return codes;
    }

    private static bool ShowMarker(Actor actor) => actor.current_zone.visible && !WarFogRenderer.Hidden(actor);
}
