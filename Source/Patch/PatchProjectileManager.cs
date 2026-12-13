using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>处理飞行期间失去所属国家的投射物。</summary>
internal static class PatchProjectileManager
{
    /// <summary>在飞行和命中检查之前移除失去归属的投射物，已到达的投射物继续原来的收尾动画。</summary>
    /// <param name="__instance">正在更新投射物的原版管理器。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ProjectileManager), nameof(ProjectileManager.updateProjectiles))]
    private static void RemoveOrphanedProjectiles(ProjectileManager __instance)
    {
        var projectiles = __instance.list;
        bool removed = false;
        for (int index = projectiles.Count - 1; index >= 0; index--)
        {
            var projectile = projectiles[index];
            var kingdom = projectile.kingdom;
            if (projectile.isTargetReached() || kingdom?.asset != null && kingdom.data != null && kingdom.isAlive()) continue;

            __instance.removeObject(projectile);
            removed = true;
        }
        if (removed) __instance.checkLists();
    }
}
