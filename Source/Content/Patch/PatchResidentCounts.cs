using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Cultiway.Content.Autonomy;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>仅替换原版展示和排名用的人数读取，保留实体遍历、抽选和职业查询。</summary>
internal static class PatchResidentCounts
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Counts()
    {
        foreach (string kind in new[] { "City", "Kingdom", "Alliance", "Culture", "Language", "Religion", "Subspecies", "Clan", "Family" })
        {
            if (kind != "Clan") yield return AccessTools.Method(typeof(NameplateText), "showText" + kind);
            yield return AccessTools.Method(typeof(StatsWindow), "showStatsMeta" + kind);
            yield return AccessTools.Method(typeof(StatsMetaRowsContainer), "showStatsMeta" + kind);
        }
        yield return AccessTools.Method(typeof(NameplateText), "showTextClanFluid");
        yield return AccessTools.Method(typeof(NameplateText), "showTextClanCity");
        yield return AccessTools.Method(typeof(NameplateLibrary), "sortByMembers");
        yield return AccessTools.Method(typeof(SelectedCity), "showStatsGeneral");
        foreach (var type in new[] { typeof(CityListElement), typeof(KingdomListElement), typeof(AllianceListElement),
            typeof(CultureListElement), typeof(SubspeciesListElement), typeof(ClanListElement), typeof(FamilyListElement),
            typeof(ReligionListElement), typeof(LanguageListElement) }) yield return AccessTools.Method(type, "show");
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(TooltipLibrary)))
            if (method.Name is "showKingdom" or "showAlliance" or "showClan" or "showFamily" or "showSubspecies" or
                "showReligion" or "showLanguage" or "showCulture" || method.Name == "showCity" && method.GetParameters()[0].ParameterType == typeof(string))
                yield return method;
        yield return AccessTools.Method(typeof(StatisticsLibrary), "getDominatingMetaRow");
        yield return AccessTools.Method(typeof(StatisticsLibrary), "getDominatingMetaId", new[] { typeof(MetaTypeAsset) });
        yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(CityStatsElement), "showContent"));
        yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(KingdomStatsElement), "showContent"));
    }

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Display(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var count = AccessTools.Method(typeof(PopulationRegister), nameof(PopulationRegister.DisplayedCount));
        var length = AccessTools.PropertyGetter(typeof(List<Actor>), "Count");
        for (int i = 0; i < code.Count; i++)
        {
            var instruction = code[i];
            if (instruction.operand is not MethodInfo method || method.IsStatic ||
                !typeof(IMetaObject).IsAssignableFrom(method.DeclaringType)) continue;
            if (method.Name == "get_units" && i + 1 < code.Count && code[i + 1].Calls(length))
            {
                code[i + 1].opcode = OpCodes.Nop;
                code[i + 1].operand = null;
            }
            else if (method.Name is not ("getPopulationPeople" or "countUnits" or "countPopulation")) continue;
            instruction.opcode = OpCodes.Call;
            instruction.operand = count;
        }
        return code;
    }
}
