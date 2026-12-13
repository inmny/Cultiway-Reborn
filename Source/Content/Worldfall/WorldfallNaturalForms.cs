using System;
using System.Collections.Generic;
using System.Globalization;
using Cultiway.Content.Crafting;
using Cultiway.Utils.Extension;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Content.Semantics;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.Visuals;
using UnityEngine;
#if S3COND2_WORLDFALL
using FirstPerson.Core;
#endif

namespace Cultiway.Content.Worldfall;

/// <summary>以构造和可见阶段定位模型。只在空间视角真正请求该方向的细节时才生成网格。</summary>
internal static class WorldfallNaturalForms
{
    private const string Prefix = "cultiway_nature_";
    private static readonly Dictionary<int, string> names = new();

    // 机架只保留影响造型的值，避免缓存持有已销毁的世界实体。
    private static readonly Dictionary<WorkerView, string> frames = new();
    private static readonly Dictionary<string, WorkerView> workers = new();
    private const string Dragon = "cultiway_dragon_";
    private const string Worker = "cultiway_worker_";

    internal static string Creature(Actor actor)
    {
        if (actor?.asset == null || actor.asset != Actors.GhostFire && actor.asset.id != "dragon" ||
            !actor.TryGetExtend(out var owner)) return null;
        if (owner.TryGetComponent(out DeviceCarrier link) && !link.Source.IsNull &&
            link.Source.TryGetComponent(out InscribedDevice device) && device.Mobile && device.Carrier == actor.id)
        {
            var view = new WorkerView(device);
            if (frames.TryGetValue(view, out var family)) return family;
            family = Worker + workers.Count.ToString(CultureInfo.InvariantCulture);
            frames.Add(view, family);
            workers.Add(family, view);
            return family;
        }
        if (!owner.TryGetComponent(out CreaturePhenotype body) || !body.IsValid || body.BodyPlanId != "yao.dragon") return null;
        int code = OrganMaterial.BodyCode(owner, body);
        return Dragon + code.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>编码按原有二十七位构造、三位成熟度和一位修剪状态排列。</summary>
    internal static string Family(NaturalForm form, int stage, bool cut)
    {
        int key = form.Code | stage << 27 | (cut ? 1 << 30 : 0);
        if (names.TryGetValue(key, out var name)) return name;
        name = Prefix + key.ToString(CultureInfo.InvariantCulture);
        names.Add(key, name);
        return name;
    }

    /// <summary>识别现有近中远后缀，直接使用原版观察所用的生长算法。</summary>
    internal static SpatialVisualMesh Build(string name)
    {
        if (name == null) return null;
        bool reduced = name.EndsWith("_m", StringComparison.Ordinal) || name.EndsWith("_f", StringComparison.Ordinal);
        bool distant = name.EndsWith("_f", StringComparison.Ordinal);
        if (name.StartsWith(Worker, StringComparison.Ordinal))
        {
            string family = reduced ? name.Substring(0, name.Length - 2) : name;
            return workers.TryGetValue(family, out var worker) ? worker.Model(0, reduced, distant).Spatial(name) : null;
        }
        if (name.StartsWith(Dragon, StringComparison.Ordinal))
        {
            string number = name.Substring(Dragon.Length, name.Length - Dragon.Length - (reduced ? 2 : 0));
            if (!int.TryParse(number, out int code) || code >> 26 != 2) return null;
            return new NaturalModel(code & 65535, (code >> 23) & 7, (code >> 16) & 63, false, reduced, distant).Spatial(name);
        }
        if (!name.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        var value = name.Substring(Prefix.Length, name.Length - Prefix.Length - (reduced ? 2 : 0));
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int key)) return null;
        var form = new NaturalForm(key & ((1 << 27) - 1));
        if (!form.Valid) return null;
        int stage = key >> 27 & 7;
        var model = new NaturalModel(form, NaturalView.Whole, reduced, stage, (key & (1 << 30)) != 0,
            name.EndsWith("_f", StringComparison.Ordinal));
        return model.Spatial(name);
    }

    internal static void Clear()
    {
        names.Clear();
        frames.Clear();
        workers.Clear();
#if S3COND2_WORLDFALL
        models.Clear();
        order.Clear();
        weight = 0;
#endif
    }

#if S3COND2_WORLDFALL
    // 依三角形总数限制常驻空间。外部持有的旧对象仍可完成当前帧。
    private static readonly Dictionary<string, MeshModel> models = new();
    private static readonly Queue<(string Key, int Faces)> order = new();
    private static int weight;

    internal static bool TryModel(string name, out MeshModel model)
    {
        if (models.TryGetValue(name, out model)) return true;
        if (Build(name) is not { } shape) return false;
        var builder = new MeshBuilder(name);
        var slots = new Dictionary<Color32, int>();
        builder.Part("body", -1, new Vec3(0, 0, 0));
        Vec3 Point(int index)
        {
            var v = shape.Vertices[shape.Triangles[index]];
            return new Vec3(v.x, v.y, v.z);
        }
        for (int i = 0; i < shape.Colors.Length; i++)
        {
            Color32 color = shape.Colors[i];
            if (!slots.TryGetValue(color, out int slot))
            {
                slot = builder.Slot("material_" + slots.Count, 0, TerrainCache.Rgb(color.r, color.g, color.b));
                slots.Add(color, slot);
            }
            builder.Face(slot, Point(3 * i), Point(3 * i + 1), Point(3 * i + 2));
        }
        var size = shape.Bounds.size;
        model = WorldfallMeshes.SetInfo(builder.Build(), FormattableString.Invariant(
            $"cultiway_native_unit=1;kingdom_slots=none;height={size.z};length={size.y}"));
        int count = shape.Colors.Length;
        while (order.Count > 0 && weight + count > 300000)
        {
            var expired = order.Dequeue();
            models.Remove(expired.Key);
            weight -= expired.Faces;
        }
        weight += count;
        order.Enqueue((name, count));
        models.Add(name, model);
        return true;
    }
#endif
}

#if S3COND2_WORLDFALL
public sealed partial class WorldfallModelIntegration
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Actor, MeshInstance> assembled = new();

    /// <summary>巨龙由独立的收集器提交。沿用该拍的飞行高度和选取标记，替换当前列表里的身体，避免改动插件的缓存实例。</summary>
    private static void ShowTrueForm(Actor __0, List<MeshInstance> ___Meshes, List<BaseSimObject> ___Tagged)
    {
        if (WorldfallNaturalForms.Creature(__0) is not { } family) return;
        for (int i = ___Meshes.Count - 1; i >= 0; i--)
        {
            var original = ___Meshes[i];
            if ((uint)original.Tag >= ___Tagged.Count || ___Tagged[original.Tag] != __0 || original.ShadowOnly ||
                !original.Model.Name.StartsWith("monster_dragon", StringComparison.Ordinal)) continue;
            string name = original.Model.Name;
            string suffix = name.EndsWith("_m", StringComparison.Ordinal) ? "_m" : name.EndsWith("_f", StringComparison.Ordinal) ? "_f" : "";
            if (!WorldfallNaturalForms.TryModel(family + suffix, out var model)) return;
            var mesh = assembled.GetOrCreateValue(__0);
            mesh.Model = model;
            mesh.EnsurePose();
            mesh.ResetPose();
            var point = original.Position;
            float scale = Mathf.Clamp(Mathf.Abs(__0.current_scale.y) * 10, .3f, 6f) * 3.5f;
            mesh.Place(point.X, point.Y, point.Z, __0.flip ? Mathf.PI : 0, scale, scale, scale);
            mesh.Tag = original.Tag;
            mesh.Flash = original.Flash;
            mesh.Multiply = original.Multiply;
            mesh.SortDepth = original.SortDepth;
            mesh.KeepSmall = true;
            ___Meshes[i] = mesh;
            recordTrainHitbox(__0, mesh, false);
            break;
        }
    }

    /// <summary>在与列车相同的实体收集入口提交实际组装体，保留闪光、阴影与选择。</summary>
    private static bool DrawAssembly(List<MeshInstance> meshes, Actor a, float x, float y, float z, float heading,
        float distance, int tag, uint flash, uint multiply, ref bool __result)
    {
        if (drawingCreatureFigure || WorldfallNaturalForms.Creature(a) is not { } family) return true;
        var key = distance < 30 ? family : family + (distance < 80 ? "_m" : "_f");
        if (!WorldfallNaturalForms.TryModel(key, out var model)) return true;
        bool dragon = a.asset.id == "dragon";
        var mesh = assembled.GetOrCreateValue(a);
        mesh.Model = model;
        mesh.EnsurePose();
        mesh.ResetPose();
        float scale = Mathf.Clamp(Mathf.Abs(a.current_scale.y) * 10, .3f, 6f) * (dragon ? 3.5f : 1.35f);
        mesh.Place(x, y, z + Mathf.Max(0, a.position_height), heading + (dragon ? Mathf.PI * .5f : 0), scale, scale, scale);
        mesh.Tag = tag;
        mesh.Flash = flash;
        mesh.Multiply = multiply;
        mesh.SortDepth = mesh.Position.Z;
        mesh.KeepSmall = true;
        meshes.Add(mesh);
        recordTrainHitbox(a, mesh, false);
        __result = true;
        return false;
    }

    /// <summary>矿石与民居同用原版建筑记录。进入绘制前按具体露头指定网格。</summary>
    private static void SelectMineral(object nb, Building b)
    {
        if (b?.asset?.building_type != BuildingType.Building_Mineral || b.isRuin()) return;
        var form = MineralDeposits.Read(b);
        if (!form.Valid || !form.Ore) return;
        string family = WorldfallNaturalForms.Family(form, 7, false);
        if ((string)CivilMeshFamily.GetValue(nb) == family && CivilFamilyAsset.GetValue(nb) == b.asset) return;
        CivilMeshFamily.SetValue(nb, family);
        CivilFamilyChecked.SetValue(nb, true);
        CivilFamilyAsset.SetValue(nb, b.asset);
        CivilFamilyGeneration.SetValue(nb, CivilPacksGeneration.GetValue(null));
        CivilModelRoute.SetValue(nb, CivilBuildingRoute);
    }
}
#endif
