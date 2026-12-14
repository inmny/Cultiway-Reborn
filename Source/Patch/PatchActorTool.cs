using ai;
using Cultiway.Core.Combat;
using Cultiway.Utils.Extension;
using HarmonyLib;

namespace Cultiway.Patch;

internal static class PatchActorTool
{
    [HarmonyPrefix, HarmonyPatch(typeof(ActorTool), nameof(ActorTool.applyForceToUnit))]
    private static void applyForceToUnit_prefix(AttackData pData, BaseSimObject pTargetToCheck, ref float pMod)
    {
        if (pTargetToCheck is not Actor actor) return;
        if (pData.knockback > 0f && !CombatControl.AcceptImpulse(actor, pData.initiator, pData.knockback * pMod))
        {
            pMod = 0f;
            return;
        }
        pMod *= actor.GetExtend().ForceResponseScale(pData.initiator);
        if (pMod < .01f) pMod = 0f;
    }
}
