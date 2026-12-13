using System;
using System.Collections.Generic;
using System.Globalization;
using Cultiway.Content.Crafting;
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
        if (!name.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        bool reduced = name.EndsWith("_m", StringComparison.Ordinal) || name.EndsWith("_f", StringComparison.Ordinal);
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
