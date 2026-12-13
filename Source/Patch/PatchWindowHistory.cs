using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Cultiway.Core;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using HarmonyLib;

namespace Cultiway.Patch;

internal static class PatchWindowHistory
{
    [HarmonyPostfix, HarmonyPatch(typeof(WindowHistory), nameof(WindowHistory.clear))]
    private static void clear_postfix()
    {
        _list.Clear();
        returning = null;
    }
    [HarmonyTranspiler, HarmonyPatch(typeof(WindowHistory), nameof(WindowHistory.addIntoHistory))]
    private static IEnumerable<CodeInstruction> addIntoHistory_transpiler(IEnumerable<CodeInstruction> codes, ILGenerator il)
    {
        var list = codes.ToList();
        var extend_history = il.DeclareLocal(typeof(WindowHistoryExtend));
        list.InsertRange(0, [
            new (OpCodes.Newobj, typeof(WindowHistoryExtend).GetConstructor(new Type[0])),
            new (OpCodes.Stloc, extend_history.LocalIndex)
        ]);
        
        var insert_idx = list.FindIndex(x => x.opcode == OpCodes.Call && (x.operand as MethodInfo)?.Name == "get_Current") + 1;
        list.InsertRange(insert_idx, [
            new (OpCodes.Dup),
            new(OpCodes.Ldloc, extend_history.LocalIndex),
            new(OpCodes.Call, AccessTools.Method(typeof(PatchWindowHistory), nameof(ActionInAdding)))
        ]);

        insert_idx = list.FindIndex(x => x.opcode == OpCodes.Ret);
        list.InsertRange(insert_idx, [
            new(OpCodes.Ldloc, extend_history.LocalIndex),
            new(OpCodes.Call, AccessTools.Method(typeof(PatchWindowHistory), nameof(AddHistoryExtend)))
        ]);
        return list;
    }

    private static void ActionInAdding(MetaTypeAsset asset, WindowHistoryExtend extend_history)
    {
        asset.GetExtend<MetaTypeAssetExtend>().ExtendWindowHistoryActionUpdate?.Invoke(extend_history);
    }

    private static void ActionInReturn(MetaTypeAsset asset, WindowHistoryExtend extend_history)
    {
        returning = extend_history;
        if (asset == null) return;
        asset.GetExtend<MetaTypeAssetExtend>().ExtendWindowHistoryActionRestore?.Invoke(extend_history);
    }

    /// <summary>只在向前打开新窗口时记录。原版返回会跳过失效目标，以实际弹出的最后一项为准。</summary>
    private static WindowHistoryExtend returning;

    [HarmonyPrefix, HarmonyPatch(typeof(ScrollWindow), nameof(ScrollWindow.clickShow))]
    private static void SaveReading()
    {
        ScrollWindow window = ScrollWindow.getCurrentWindow();
        if (!window || ScrollWindow.isAnimationActive() || _list.Count == 0 ||
            _list.Count != WindowHistory.list.Count || WindowHistory.list.Last().window != window) return;
        var point = UiReadingPoint.Capture(window);
        if (point != null) _list.Last().RestoreReading = point.ReturnTo;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WindowHistory), nameof(WindowHistory.returnWindowBack))]
    private static void RestoreReading(bool __result)
    {
        var point = returning;
        returning = null;
        if (__result) point?.RestoreReading?.Invoke(ScrollWindow.getCurrentWindow());
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WindowHistory), nameof(WindowHistory.popHistory))]
    private static void PopRefresh()
    {
        if (_list.Count > WindowHistory.list.Count) _list.RemoveAt(_list.Count - 1);
    }

    private static readonly List<WindowHistoryExtend> _list = new();
    private static void AddHistoryExtend(WindowHistoryExtend extend_history)
    {
        _list.Add(extend_history);
    }
    private static WindowHistoryExtend PopHistoryExtend()
    {
        return _list.Pop();
    }
    [HarmonyTranspiler, HarmonyPatch(typeof(WindowHistory), nameof(WindowHistory.returnWindowBack))]
    private static IEnumerable<CodeInstruction> returnWindowBack_transpiler(IEnumerable<CodeInstruction> codes, ILGenerator il)
    {
        var list = codes.ToList();
        var extend_history = il.DeclareLocal(typeof(WindowHistoryExtend));
        var current_idx = 0;
        while (current_idx < list.Count)
        {
            var store_history_idx = list.FindIndex(current_idx, x => x.opcode == OpCodes.Stloc_0);
            if (store_history_idx != -1)
            {
                list.InsertRange(store_history_idx + 1, [
                    new(OpCodes.Call, AccessTools.Method(typeof(PatchWindowHistory), nameof(PopHistoryExtend))),
                    new(OpCodes.Stloc, extend_history.LocalIndex)
                ]);
            }
            else
            {
                break;
            }

            current_idx = store_history_idx + 1;
        }

        var insert_idx = list.FindIndex(x => x.opcode == OpCodes.Ldfld && (x.operand as FieldInfo)?.Name == nameof(WindowAsset.meta_type_asset))+1;
        list.InsertRange(insert_idx, [
            new (OpCodes.Dup),
            new (OpCodes.Ldloc, extend_history.LocalIndex),
            new (OpCodes.Call, AccessTools.Method(typeof(PatchWindowHistory), nameof(ActionInReturn)))
        ]);

        return list;
    }
}