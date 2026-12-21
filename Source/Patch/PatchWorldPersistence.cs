using Cultiway.Utils.Extension;
using Cultiway.Core.Persistence;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>在原版手动、自动保存与导入世界的共同入口接入模组资料。</summary>
internal static class PatchWorldPersistence
{
    /// <summary>只有原版文件写入支持附加块，内存导出仍走内嵌格式。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(SaveManager), nameof(SaveManager.saveMapData))]
    private static void BeginFile(bool pCompress) => PersonPages.SavingFile = pCompress;

    [HarmonyFinalizer, HarmonyPatch(typeof(SaveManager), nameof(SaveManager.saveMapData))]
    private static void EndFile() => PersonPages.SavingFile = false;

    [HarmonyPostfix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.toZip), typeof(string))]
    private static void AppendPages(SavedMap __instance, string pFilePath)
    {
        Content.Autonomy.PopulationRegister.AppendPages(pFilePath);
        WorldBlockFile.Append(__instance.mapStats.custom_data, pFilePath);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SaveManager), nameof(SaveManager.loadData))]
    private static void ReadPages(SavedMap pData, string pPath) => PersonPages.Prepare(pData?.mapStats?.custom_data, pPath);

    /// <summary>清理本次世界的报告，保留应用级的数据部分登记。</summary>
    public static void SpecialPatch()
        => PatchMapBox.RegisterActionOnClearWorld(() => ModClass.I.WorldSaves.ClearWorldState());

    /// <summary>人物资料准备完毕后写入模组自己的数据键。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.prepareForSave))]
    private static void SaveActor(Actor __instance)
    {
        Content.Autonomy.PopulationRegister.SaveVisit(__instance);
        if (__instance.TryGetExtend(out var actor)) ModClass.I.WorldSaves.CaptureActor(actor);
    }

    /// <summary>原版已恢复身份和特质，但尚未重算属性及限制生命时，先恢复成长。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.loadFromSave))]
    private static void LoadActor(Actor __instance) => ModClass.I.WorldSaves.RestoreActor(__instance);

    /// <summary>复制原版即将限制的数值，世界关系就绪后按最终属性恢复。</summary>
    /// <param name="pData">原版文件中的人物记录。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ActorManager), nameof(ActorManager.loadObject))]
    private static void RememberVitals(ActorData pData) => ModClass.I.WorldSaves.RememberActorVitals(pData);

    /// <summary>书籍和地图均已读取，在人物出现前恢复它们依赖的模组定义。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(SaveManager), "loadActors")]
    private static void PrepareActors(SavedMap ___data) => ModClass.I.WorldSaves.PrepareLoad(___data);

    /// <summary>采集世界资料，沿用原版世界文件及保存方式。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.create))]
    private static void SaveWorld(SavedMap __instance) => ModClass.I.WorldSaves.CaptureWorld(__instance);

    /// <summary>分享或内存导出也先完成模拟边界和已经提交的修改，再采集原版人物。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(SavedMap), nameof(SavedMap.create))]
    private static void PrepareSnapshot()
    {
        PatchFramePriorityScheduler.FinishSimulationBeforeSave();
        // 个人授书或生产可能刚增加了原书。原版按列表存书，附加内容按身份存，两边必须取同一批。
        Content.Autonomy.ResidentActivity.ResumeAll();
        // 月结与选人可能在当前帧刚把居民交给原版。保存前先让原版接收这些人物。
        World.world.units.checkContainer();
        Content.Autonomy.PopulationRegister.Flush();
        World.world.books.checkLists();
        World.world.clans.checkLists();
    }

    /// <summary>把世界关系恢复安排在原版人物和建筑全部加载之后。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(SaveManager), nameof(SaveManager.loadData))]
    private static void LoadWorld(SavedMap pData, string pPath)
        => SmoothLoader.add(() => ModClass.I.WorldSaves.FinishLoad(pData, pPath), "恢复修仙世界资料");

    /// <summary>原档无法保留时，只禁止覆盖原位置。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(SaveManager), nameof(SaveManager.saveWorldToDirectory))]
    private static void ProtectSource(string pFolder) => ModClass.I.WorldSaves.EnsureCanSave(pFolder);
}
