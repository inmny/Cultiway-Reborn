#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using FirstPerson.Core;
using HarmonyLib;

namespace Cultiway.Content.Worldfall;

/// <summary>在三维地表副本中露出模型的地下坑腔，不改地图、碰撞或模型落点。</summary>
internal static class WorldfallGroundPits
{
    /// <summary>模型文件明确登记的坑口内外半径和坑底，使用模型自身尺寸。</summary>
    private static readonly Dictionary<MeshModel, (float Inner, float Radius, float Floor)> Shapes = new();
    /// <summary>一起交给地表绘制线程的地图和坑口，发布后只读。</summary>
    /// <param name="terrain">坑口所属的地图。</param>
    /// <param name="areas">坑口在地图上的位置、半径和坑底高度。</param>
    private sealed class VisiblePits(TerrainCache terrain, (float X, float Y, float Inner, float Radius, float Floor)[] areas)
    {
        /// <summary>坑口所属的地图。</summary>
        public readonly TerrainCache Terrain = terrain;
        /// <summary>本次绘制可以使用的所有坑口。</summary>
        public readonly (float X, float Y, float Inner, float Radius, float Floor)[] Areas = areas;
    }

    /// <summary>绘制线程每次读取同一份地图和坑口，避免切换世界时混用数据。</summary>
    private static volatile VisiblePits Current = new(null, []);
    /// <summary>主线程复用的收集列表，仅在坑口变化时复制给绘制线程。</summary>
    private static readonly List<(float X, float Y, float Inner, float Radius, float Floor)> NextPits = new();
    /// <summary>场景本帧实际绘制的网格。</summary>
    private static FieldInfo SceneMeshes;
    /// <summary>本帧地表花草和远景植被贴片。</summary>
    private static FieldInfo SceneBillboards;
    /// <summary>绘制编号对应的实际游戏对象，用于区分植物和单位。</summary>
    private static FieldInfo SceneTagged;
    /// <summary>原生采样器持有的地表缓存。</summary>
    private static FieldInfo SamplerCache;
    /// <summary>通知原生渲染器重新上传指定范围。</summary>
    private static MethodInfo MarkChanged;

    /// <summary>只有已登记深坑模型时，才安装地表显示补丁。</summary>
    /// <param name="collector">已核对版本的场景收集类型。</param>
    /// <param name="harmony">现有的模型补丁组。</param>
    /// <param name="models">已经读入的自有模型。</param>
    internal static void Install(Type collector, Harmony harmony, Dictionary<string, MeshModel> models)
    {
        foreach (MeshModel model in models.Values)
        {
            if (model.Info("cultiway_ground_pit") != "1") continue;
            Shapes.Add(model, (
                float.Parse(model.Info("pit_cut_inner"), CultureInfo.InvariantCulture),
                float.Parse(model.Info("pit_cut_radius"), CultureInfo.InvariantCulture),
                float.Parse(model.Info("pit_floor"), CultureInfo.InvariantCulture)));
        }
        if (Shapes.Count == 0) return;
        Type gpuTerrain = collector.Assembly.GetType("FirstPerson.Gpu.GpuTerrain");
        MethodInfo packInto = gpuTerrain?.GetMethod("PackInto", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            null, [typeof(TerrainCache), typeof(int), typeof(int), typeof(int), typeof(int), typeof(uint[]),
                typeof(bool), typeof(bool), typeof(int), typeof(int), typeof(int)], null);
        if (packInto == null)
        {
            ModClass.LogWarning("Worldfall 地表绘制接口不匹配，已跳过三维坑口显示。");
            return;
        }
        SceneMeshes = AccessTools.Field(collector, "Meshes");
        SceneBillboards = AccessTools.Field(collector, "Billboards");
        SceneTagged = AccessTools.Field(collector, "Tagged");
        SamplerCache = AccessTools.Field(collector.Assembly.GetType("FirstPerson.WorldSampler"), "Cache");
        MarkChanged = AccessTools.Method(typeof(TerrainCache), "MarkChanged");
        harmony.Patch(AccessTools.Method(collector, "Collect"),
            postfix: new HarmonyMethod(AccessTools.Method(typeof(WorldfallGroundPits), nameof(CollectPits))));
        harmony.Patch(packInto,
            postfix: new HarmonyMethod(AccessTools.Method(typeof(WorldfallGroundPits), nameof(ExposePits))));
    }

    /// <summary>从本帧真正显示的建筑取坑口，移除、换世界和切换距离档都会同步。</summary>
    /// <param name="__instance">原生场景收集器。</param>
    /// <param name="sampler">当前世界的采样器。</param>
    private static void CollectPits(object __instance, object sampler)
    {
        List<MeshInstance> meshes = (List<MeshInstance>)SceneMeshes.GetValue(__instance);
        UpdatePits((TerrainCache)SamplerCache.GetValue(sampler), meshes);
        HidePitVegetation(meshes, (List<Billboard>)SceneBillboards.GetValue(__instance),
            (List<BaseSimObject>)SceneTagged.GetValue(__instance));
    }

    /// <summary>仅从本帧绘制列表移除坑口里的地表植被，不删除地图植物，也不隐藏单位和坑体。</summary>
    /// <param name="meshes">本帧实际显示的模型。</param>
    /// <param name="billboards">原生草丛及远景植被贴片。</param>
    /// <param name="tagged">绘制编号对应的游戏对象。</param>
    internal static void HidePitVegetation(List<MeshInstance> meshes, List<Billboard> billboards,
        List<BaseSimObject> tagged)
    {
        if (Current.Areas.Length == 0) return;
        meshes.RemoveAll(mesh => IsVegetation(tagged, mesh.Tag) && InPit(mesh.Position.X, mesh.Position.Y));
        billboards.RemoveAll(bill => (IsVegetation(tagged, bill.Tag) ||
            bill.Tag < 0 && bill.Kind == BillboardKind.Cross) && InPit(bill.X, bill.Y));
    }

    /// <summary>原生草丛没有编号，其他植物则由实际建筑类别识别，人物和特效不会被当作植物。</summary>
    /// <param name="tagged">本帧编号对应的游戏对象。</param>
    /// <param name="tag">本次绘制编号。</param>
    /// <returns>编号是否指向树木或地表花草。</returns>
    private static bool IsVegetation(List<BaseSimObject> tagged, int tag) =>
        tag >= 0 && tag < tagged.Count && tagged[tag] is Building building &&
        building.asset.type is "type_tree" or "type_vegetation";

    /// <summary>覆盖地表已被压低的整个坑口，包括坑缘的过渡圈。</summary>
    /// <param name="x">本次植被的地图横坐标。</param>
    /// <param name="y">本次植被的地图纵坐标。</param>
    /// <returns>是否需要隐藏仍留在旧地表高度的植物。</returns>
    private static bool InPit(float x, float y)
    {
        foreach (var pit in Current.Areas)
        {
            float dx = x - pit.X, dy = y - pit.Y;
            if (dx * dx + dy * dy < pit.Radius * pit.Radius) return true;
        }
        return false;
    }

    /// <summary>先收集坑口，再比较前后位置，只有发生变化才要求重新上传地表。</summary>
    /// <param name="land">本帧的原生地表。</param>
    /// <param name="meshes">本帧实际显示的模型。</param>
    internal static void UpdatePits(TerrainCache land, List<MeshInstance> meshes)
    {
        NextPits.Clear();
        foreach (MeshInstance mesh in meshes)
        {
            if (!Shapes.TryGetValue(mesh.Model, out var shape)) continue;
            float scale = Math.Abs(mesh.Basis.C2.Z);
            NextPits.Add((mesh.Position.X, mesh.Position.Y, shape.Inner * scale,
                shape.Radius * scale, mesh.Position.Z + shape.Floor * scale - 0.1f));
        }
        VisiblePits previous = Current;
        if (ReferenceEquals(previous.Terrain, land) && NextPits.SequenceEqual(previous.Areas)) return;
        VisiblePits next = new(land, NextPits.ToArray());
        Current = next;
        if (previous.Terrain != null) DirtyPits(previous.Terrain, previous.Areas);
        DirtyPits(land, next.Areas);
    }

    /// <summary>只标记坑缘附近的上传范围，建筑消失后原生打包会恢复原表面。</summary>
    /// <param name="land">需要刷新显示的地表。</param>
    /// <param name="pits">变化之前或之后的坑口。</param>
    private static void DirtyPits(TerrainCache land, (float X, float Y, float Inner, float Radius, float Floor)[] pits)
    {
        foreach (var pit in pits)
        {
            int x0 = Math.Max(0, (int)Math.Floor(pit.X - pit.Radius) - 1);
            int y0 = Math.Max(0, (int)Math.Floor(pit.Y - pit.Radius) - 1);
            int x1 = Math.Min(land.Width, (int)Math.Ceiling(pit.X + pit.Radius) + 1);
            int y1 = Math.Min(land.Height, (int)Math.Ceiling(pit.Y + pit.Radius) + 1);
            MarkChanged.Invoke(land, new object[] { x0, y0, x1, y1 });
        }
    }

    /// <summary>在原生打包完成、显卡上传之前压低坑口内的地表副本。</summary>
    /// <param name="land">原生地表数据。</param>
    /// <param name="x0">本次上传范围的左边界。</param>
    /// <param name="y0">本次上传范围的前边界。</param>
    /// <param name="x1">本次上传范围的右边界，不含此列。</param>
    /// <param name="y1">本次上传范围的后边界，不含此行。</param>
    /// <param name="p">这次会被上传的地表数据，可能只包含地图的一部分。</param>
    /// <param name="px0">上传数组左边第一格的地图横坐标。</param>
    /// <param name="py0">上传数组前边第一格的地图纵坐标。</param>
    /// <param name="pw">上传数组每行的格数，负值表示使用地图宽度。</param>
    private static unsafe void ExposePits(TerrainCache land, int x0, int y0, int x1, int y1,
        uint[] p, int px0, int py0, int pw)
    {
        VisiblePits visible = Current;
        if (!ReferenceEquals(visible.Terrain, land) || visible.Areas.Length == 0) return;
        int width = pw < 0 ? land.Width : pw;
        foreach (var pit in visible.Areas)
        {
            int left = Math.Max(x0, (int)Math.Floor(pit.X - pit.Radius));
            int front = Math.Max(y0, (int)Math.Floor(pit.Y - pit.Radius));
            int right = Math.Min(x1, (int)Math.Ceiling(pit.X + pit.Radius));
            int back = Math.Min(y1, (int)Math.Ceiling(pit.Y + pit.Radius));
            for (int y = front; y < back; y++)
            for (int x = left; x < right; x++)
            {
                float dx = x + 0.5f - pit.X, dy = y + 0.5f - pit.Y;
                float distance = (float)Math.Sqrt(dx * dx + dy * dy);
                if (distance >= pit.Radius) continue;
                float amount = Math.Max(0f, (distance - pit.Inner) / (pit.Radius - pit.Inner));
                amount = 1f - amount * amount * (3f - 2f * amount);
                int index = ((y - py0) * width + x - px0) * 4;
                for (int field = 0; field < 2; field++)
                {
                    uint bits = p[index + field];
                    float height = *(float*)&bits;
                    height += (Math.Min(height, pit.Floor) - height) * amount;
                    p[index + field] = *(uint*)&height;
                }
            }
        }
    }
}
#endif
