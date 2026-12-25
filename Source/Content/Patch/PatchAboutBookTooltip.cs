using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Threading.Tasks;
using HarmonyLib;
using strings;

namespace Cultiway.Content.Patch
{
    internal static class PatchAboutBookTooltip
    {
        /// <summary>原版文化和城市书架复用同一颗按钮，原版书保留原封皮与图纹。</summary>
        [HarmonyPostfix, HarmonyPatch(typeof(CultureBookButton), nameof(CultureBookButton.load), typeof(Book))]
        private static void BindVolume(CultureBookButton __instance, Book pBook)
            => Visuals.BookArt.Bind(pBook, __instance.cover, __instance.icon, originalLoaded: true);

        /// <summary>城市和宗门书架共用原版提示。只对有知识目录的书补充提要。</summary>
        [HarmonyPostfix, HarmonyPatch(typeof(TooltipLibrary), "showBook")]
        private static void AddReading(Tooltip pTooltip, TooltipData pData)
        {
            if (Knowledge.BookIntroduction.For(pData.book) is { } text)
                pTooltip.addDescription("\n" + text.Brief);
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(CultureBookButton), nameof(CultureBookButton.showTooltip))]
        private static IEnumerable<CodeInstruction> showTooltip_transpiler(IEnumerable<CodeInstruction> codes)
        {
            var list = codes.ToList();
            var index = list.FindIndex(x => x.opcode == OpCodes.Ldstr);
            list[index] = new (OpCodes.Ldarg_0);
            list.Insert(index+1, new (OpCodes.Call, AccessTools.Method(typeof(PatchAboutBookTooltip), nameof(GetTooltipID))));
            return list;
        } 
        private static string GetTooltipID(CultureBookButton button) 
        {
            if (button._book.getAsset() == BookTypes.Cultibook)
            {
                return Tooltips.Cultibook.id;
            }
            else
            {
                return S_Tooltip.book;
            }
        }
    }
}