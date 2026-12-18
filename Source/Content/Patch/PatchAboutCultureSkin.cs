using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using HarmonyLib;

namespace Cultiway.Content.Patch
{
    internal static class PatchAboutCultureSkin
    {
        [HarmonyTranspiler, HarmonyPatch(typeof(ActorTextureSubAsset), nameof(ActorTextureSubAsset.getUnitTexturePath))]
        private static IEnumerable<CodeInstruction> getUnitTexturePath_transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            
            // 应用文化皮肤到战士
            var start_idx = list.FindIndex(x=>x.opcode == OpCodes.Ldfld && (x.operand as FieldInfo)?.Name == nameof(ActorTextureSubAsset.texture_path_warrior));

            var idx = list.FindIndex(start_idx, x => x.opcode == OpCodes.Callvirt && (x.operand as MethodInfo)?.Name == "get_" + nameof(Subspecies.has_mutation_reskin));
            list[idx-1].opcode = OpCodes.Ldarg_1;
            list.InsertRange(idx, [
                new (OpCodes.Ldloc_3),
                new (OpCodes.Call, AccessTools.Method(typeof(PatchAboutCultureSkin), nameof(tryLoadCultureWarriorSkin))),
                new (OpCodes.Stloc_3),
                new (OpCodes.Ldloc_0)
            ]);


            // 应用皮肤系列到国王（包括文化衣着）
            idx = list.FindIndex(x => x.opcode == OpCodes.Ldfld && (x.operand as FieldInfo)?.Name == nameof(ActorTextureSubAsset.texture_path_king));
            list.InsertRange(idx + 1, [
                new (OpCodes.Ldarg_0),
                new (OpCodes.Ldarg_1),
                new (OpCodes.Call, AccessTools.Method(typeof(PatchAboutCultureSkin), nameof(getTexturePath_king))),
            ]);


            // 应用皮肤系列到领袖（包括文化衣着）
            idx = list.FindIndex(x => x.opcode == OpCodes.Ldfld && (x.operand as FieldInfo)?.Name == nameof(ActorTextureSubAsset.texture_path_leader));
            list.InsertRange(idx + 1, [
                new (OpCodes.Ldarg_0),
                new (OpCodes.Ldarg_1),
                new (OpCodes.Call, AccessTools.Method(typeof(PatchAboutCultureSkin), nameof(getTexturePath_leader))),
            ]);
            
            return list;
        }
        private static string getTexturePath_king(string defaultPath, ActorTextureSubAsset __instance, Actor pActor)
        {
            var king_skins = pActor.asset.GetExtend<ActorAssetExtend>().skin_king;
            if (king_skins == null) return defaultPath;
            var skinID = GetCultureSkinID(pActor);
            if (skinID == -1)
            {
                if (pActor.hasSubspecies())
                {
                    skinID = pActor.subspecies.data.skin_id;
                }
                else
                {
                    return defaultPath;
                }
            }
            return __instance.texture_path_base + king_skins[skinID % king_skins.Length];
        }
        private static string getTexturePath_leader(string defaultPath, ActorTextureSubAsset __instance, Actor pActor)
        {
            var leader_skins = pActor.asset.GetExtend<ActorAssetExtend>().skin_leader;
            if (leader_skins == null) return defaultPath;
            var skinID = GetCultureSkinID(pActor);
            if (skinID == -1)
            {
                if (pActor.hasSubspecies())
                {
                    skinID = pActor.subspecies.data.skin_id;
                }
                else
                {
                    return defaultPath;
                }
            }
            return __instance.texture_path_base + leader_skins[skinID % leader_skins.Length];
        }
        private static string tryLoadCultureWarriorSkin(Actor pActor, string defaultSkin)
        {
            var skinID = GetCultureSkinID(pActor);
            if (skinID == -1) return defaultSkin;
            
            return pActor.asset.skin_warrior[skinID % pActor.asset.skin_warrior.Length];
        }
        /// <summary>街坊平民的衣料在地图与人物肖像上取同一块原版色板。军服、王服仍按所属国家着色。</summary>
        private static ColorAsset ResidentDye(Actor actor, ColorAsset original)
        {
            if (actor?.data == null) return original;
            actor.data.get(Autonomy.PopulationRegister.DyeKey, out string dye);
            if (string.IsNullOrEmpty(dye) || actor.isWarrior() || actor.isKing()) return original;
            return ColorAsset.getExistingColorAsset(dye) ?? original;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(DynamicSpriteCreator), nameof(DynamicSpriteCreator.getSpriteUnit))]
        private static void Outfit(Actor pActor, ref ColorAsset pKingdomColor) =>
            pKingdomColor = ResidentDye(pActor, pKingdomColor);

        [HarmonyPostfix, HarmonyPatch(typeof(ActorAvatarData), nameof(ActorAvatarData.setData), typeof(Actor))]
        private static void Portrait(ActorAvatarData __instance, Actor pActor) =>
            __instance.kingdom_color = ResidentDye(pActor, __instance.kingdom_color);

        [HarmonyPrefix, HarmonyPatch(typeof(ActorTextureSubAsset), nameof(ActorTextureSubAsset.getTextureSkinBasedOnSex))]
        private static bool getTextureSkinBasedOnSex_prefix(ActorTextureSubAsset __instance, Actor pActor, ref string __result)
        {
            pActor.data.get(Autonomy.PopulationRegister.ClothingKey, out int outfit, -1);
            if (outfit >= 0 && pActor.subspecies?.has_mutation_reskin != true)
            {
                var skins = pActor.isSexFemale() ? pActor.asset.skin_citizen_female : pActor.asset.skin_citizen_male;
                if (outfit < skins.Length)
                {
                    __result = __instance.texture_path_base + skins[outfit];
                    return false;
                }
            }
            var skinID = GetCultureSkinID(pActor);
            if (skinID == -1) return true;

            if (pActor.isSexFemale())
            {
                __result = __instance.texture_path_base + pActor.asset.skin_citizen_female[skinID % pActor.asset.skin_citizen_female.Length];
            }
            else
            {
                __result = __instance.texture_path_base + pActor.asset.skin_citizen_male[skinID % pActor.asset.skin_citizen_male.Length];
            }
            return false;
        }
        private static int GetCultureSkinID(Actor pActor)
        {
            if (!pActor.hasCultureTrait(CultureTraits.CultureSkin.id)) return -1;
            var culture = pActor.culture;
            culture.data.get(ContentCultureDataKeys.SkinID_int, out int skinID, -1);
            if (skinID == -1)
            {
                skinID = Randy.randomInt(0, pActor.asset.skin_citizen_male.Length);
                culture.data.set(ContentCultureDataKeys.SkinID_int, skinID);
            }
            return skinID;
        }
    }
}