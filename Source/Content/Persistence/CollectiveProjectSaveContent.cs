using System.IO;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.CollectiveProjects;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Content.Persistence;

/// <summary>工程目标采用明确记录，语义只保存稳定编号。</summary>
internal static class CollectiveProjectSaveContent
{
    /// <summary>登记当前玩法的工程目标与历史。</summary>
    internal static void Initialize()
        => ModClass.I.WorldSaves.World.Register(new SaveSection<MapBox, CollectiveProjectWorldSaveData>(
            "collective-projects", "集体工程与完成历史", 1,
            _ => CollectiveProjectService.CaptureWorldSave(Capture),
            (_, data) => CollectiveProjectService.RestoreWorldSave(data, Restore, ModClass.I.WorldSaves.LastReport)));

    /// <summary>只保存当前实际存在的工程目标类型。</summary>
    /// <param name="payload">玩法当前维护的工程目标。</param>
    private static JObject Capture(object payload)
    {
        if (payload == null) return null;
        if (payload is not CityMagicUtilityProjectPayload value)
            throw new System.InvalidOperationException("工程目标尚未登记存档");
        return JObject.FromObject(new PayloadRecord
        {
            Semantic = value.EffectSemantic?.id,
            Goal = value.Goal,
            MinimumUtility = value.MinimumUtility,
            MinimumNetGain = value.MinimumNetGain,
            Operation = value.TileWork?.Name,
            PlannedRadius = value.PlannedRadius,
            PlannedFootprintTileIds = value.PlannedFootprintTileIds,
            PlannedActionTileIds = value.PlannedActionTileIds,
            ExpectedUtility = value.ExpectedUtility,
            ExecutionFootprintTileIds = value.ExecutionFootprintTileIds,
            BaselineUsefulTileIds = value.BaselineUsefulTileIds,
            BaselineMetric = value.BaselineMetric,
            HasExecutionBaseline = value.HasExecutionBaseline,
            ConfirmedWorldChange = value.ConfirmedWorldChange,
            Districts = value.Districts,
        }, JsonSerializer.Create(StableSaveJson.Settings));
    }

    /// <summary>用当前语义库重新连接工程目标。</summary>
    /// <param name="source">原始目标记录。</param>
    private static object Restore(JObject source)
    {
        if (source == null) return null;
        PayloadRecord value = source.ToObject<PayloadRecord>(JsonSerializer.Create(StableSaveJson.Settings));
        if (value.Version != 1 || !ModClass.L.SemanticLibrary.TryResolve(value.Semantic, out var semantic))
            throw new InvalidDataException("工程目标版本或语义已不支持");
        int[] footprint = value.PlannedFootprintTileIds ?? System.Array.Empty<int>();
        int[] actions = value.PlannedActionTileIds ?? System.Array.Empty<int>();
        int tileCount = World.world.tiles_list.Length;
        if (footprint.Length > tileCount || actions.Length > tileCount ||
            footprint.Any(id => id < 0 || id >= tileCount) ||
            actions.Any(id => id < 0 || id >= tileCount) ||
            (footprint.Length == 0) != (actions.Length == 0) ||
            !new HashSet<int>(actions).IsSubsetOf(footprint))
            throw new InvalidDataException("工程构造足迹超出当前地图或缺少主作用范围");
        if (value.Districts is { } districts &&
            (districts.SourceBuilding <= 0 || districts.Nodes == null ||
             districts.Nodes.Length < 2 || districts.Nodes.Length > tileCount ||
             districts.Completed < 0 || districts.Completed >= districts.Nodes.Length ||
             districts.Nodes.Any(node => node == null || node.Target < 0 || node.Target >= tileCount ||
                 node.Route == null || node.Route.Length > tileCount || node.Route.Any(id => id < 0 || id >= tileCount)) ||
             districts.Nodes.Select(node => node.Target).Distinct().Count() != districts.Nodes.Length))
            throw new InvalidDataException("城市分区工程的来源、进度或线路超出当前地图");

        TileOperationV4 operation = null;
        if (value.Operation != null && (!TileOperationV4.TryProjectOperation(value.Operation, out operation) ||
            value.Goal is not (CityMagicUtilityProjectGoal.EmergencyClean or CityMagicUtilityProjectGoal.RoutineClean) ||
            footprint.Length != 0 || value.PlannedRadius != 0))
            throw new InvalidDataException("单格工程的地块操作或范围无效");

        return new CityMagicUtilityProjectPayload
        {
            EffectSemantic = semantic,
            TileWork = operation,
            Goal = value.Goal,
            MinimumUtility = value.MinimumUtility,
            MinimumNetGain = value.MinimumNetGain,
            PlannedRadius = value.PlannedRadius,
            PlannedFootprintTileIds = value.PlannedFootprintTileIds ?? System.Array.Empty<int>(),
            PlannedActionTileIds = value.PlannedActionTileIds ?? System.Array.Empty<int>(),
            ExpectedUtility = value.ExpectedUtility,
            ExecutionFootprintTileIds = value.ExecutionFootprintTileIds,
            BaselineUsefulTileIds = value.BaselineUsefulTileIds,
            BaselineMetric = value.BaselineMetric,
            HasExecutionBaseline = value.HasExecutionBaseline,
            ConfirmedWorldChange = value.ConfirmedWorldChange,
            Districts = value.Districts,
        };
    }

    /// <summary>城市工程目标的第一版记录。</summary>
    private sealed class PayloadRecord
    {
        /// <summary>目标记录版本。</summary>
        public int Version = 1;

        /// <summary>效果语义编号。</summary>
        public string Semantic;

        /// <summary>只保存单格操作编号。旧记录没有此项，沿用圆形或构造的实际足迹。</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string Operation;

        /// <summary>目标的 Goal。</summary>
        public CityMagicUtilityProjectGoal Goal;

        /// <summary>目标的 MinimumUtility。</summary>
        public float MinimumUtility;

        /// <summary>目标的 MinimumNetGain。</summary>
        public int MinimumNetGain;

        /// <summary>目标的 PlannedRadius。</summary>
        public float PlannedRadius;

        /// <summary>构造的全部预估作用足迹，旧记录为空。</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public int[] PlannedFootprintTileIds;

        /// <summary>当前需求对应原理的明确足迹，旧记录为空。</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public int[] PlannedActionTileIds;

        /// <summary>目标的 ExpectedUtility。</summary>
        public float ExpectedUtility;

        /// <summary>目标的 ExecutionFootprintTileIds。</summary>
        public int[] ExecutionFootprintTileIds;

        /// <summary>目标的 BaselineUsefulTileIds。</summary>
        public int[] BaselineUsefulTileIds;

        /// <summary>目标的 BaselineMetric。</summary>
        public float BaselineMetric;

        /// <summary>目标的 HasExecutionBaseline。</summary>
        public bool HasExecutionBaseline;

        /// <summary>进入共同执行的项目已实际改变任务地块，没有该字段的旧档沿用原验收规则。</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? ConfirmedWorldChange;

        /// <summary>城市分区及已经正式验收的数量。</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public CityDistrictPlan Districts;
    }
}
