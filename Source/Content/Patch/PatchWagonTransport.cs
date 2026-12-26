using Cultiway.Content.Systems.Logic;
using HarmonyLib;

namespace Cultiway.Content.Patch;

internal static class PatchWagonTransport
{
    /// <summary>新建和读档的马车都接入原版乘客关系，由商路负责调度。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.addChildren))]
    private static void AddPassengerCarrier(Actor __instance)
    {
        if (__instance.asset != Actors.Wagon) return;
        var carrier = new Boat();
        __instance.addChildSimple(carrier);
        __instance.callbacks_on_death -= carrier.deathAction;
        __instance.callbacks_on_death -= carrier.spawnBoatExplosion;
        __instance.callbacks_landed -= carrier.cancelWork;
        __instance.callbacks_cancel_path_movement -= carrier.cancelPathfinderMovement;
    }

    /// <summary>马车被移除前释放在途乘客。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.die))]
    private static void BeforeVehicleDeath(Actor __instance)
    {
        if (__instance.asset == Actors.Wagon) WagonTransportSystem.ReleasePassengers(__instance);
    }

    /// <summary>保存城市经营的路线和车辆进度。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(City), nameof(City.save))]
    private static void SaveWagonRoute(City __instance) => WagonTransportSystem.Save(__instance);
}
