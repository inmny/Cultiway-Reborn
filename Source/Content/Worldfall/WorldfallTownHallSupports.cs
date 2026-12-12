#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using FirstPerson.Core;

namespace Cultiway.Content.Worldfall;

/// <summary>让鼓架、元帐木桩和门框分别接到脚下的实际地面。</summary>
internal static class WorldfallTownHallSupports
{
    /// <summary>按近、中、远各档模型缓存原脚底的轮廓。</summary>
    private static readonly ConditionalWeakTable<MeshModel, Layout> Layouts = new();
    /// <summary>复用同一座建筑的补脚网格，地面或外观改变时再重建。</summary>
    private static readonly ConditionalWeakTable<MeshInstance, Extension> Extensions = new();

    /// <summary>一只木脚或门框立柱的截面。</summary>
    /// <param name="rim">原底面沿外侧逆时针排列的角点。</param>
    /// <param name="slot">原模型为这只脚使用的色槽。</param>
    private readonly struct Foot(Vec3[] rim, int slot)
    {
        /// <summary>脚底原有的外沿。</summary>
        internal readonly Vec3[] Rim = rim;
        /// <summary>原脚底使用的色槽。</summary>
        internal readonly int Slot = slot;
    }

    /// <summary>建筑各脚原有的轮廓与材质。</summary>
    /// <param name="feet">这座建筑需要延到地面的脚。</param>
    /// <param name="slots">实际用到的原色槽。</param>
    private sealed class Layout(Foot[] feet, int[] slots)
    {
        /// <summary>每只原脚底的资料。</summary>
        internal readonly Foot[] Feet = feet;
        /// <summary>补脚所需的原色槽。</summary>
        internal readonly int[] Slots = slots;
    }

    /// <summary>一座建筑当前使用的补脚和埋地高度。</summary>
    private sealed class Extension
    {
        /// <summary>补脚实例沿用楼身的朝向、比例和点击编号。</summary>
        internal readonly MeshInstance Mesh = new() { Static = true, KeepSmall = true };
        /// <summary>各脚底在建筑坐标中的接地高度。</summary>
        internal float[] Bottoms;
        /// <summary>当前补脚所用的外观。</summary>
        internal MeshModel Source;
    }

    /// <summary>用建筑的实地方位逐脚检查地形，再把缺少的柱身放进画面。</summary>
    /// <param name="body">完成放置和着色的建筑。</param>
    /// <param name="terrain">本帧实际显示的地面。</param>
    /// <param name="meshes">本帧绘制列表。</param>
    /// <param name="tag">本帧建筑的点击编号。</param>
    internal static void Extend(MeshInstance body, TerrainCache terrain, List<MeshInstance> meshes, int tag)
    {
        MeshModel source = body.Model;
        if (source.Info("cultiway_asset") is not ("hall_Cultiway.EasternHuman_0" or "hall_Cultiway.EasternHuman_1") ||
            source.Info("cultiway_frame") is not ("main_0" or "ruin_0")) return;
        Layout layout = Layouts.GetValue(source, FindSupports);
        if (layout.Feet.Length == 0) return;

        Extension extension = Extensions.GetValue(body, static _ => new Extension());
        bool rebuild = extension.Source != source, needsFooting = false;
        if (rebuild)
        {
            extension.Bottoms = new float[layout.Feet.Length];
            extension.Mesh.Palette = new uint[layout.Slots.Length];
            extension.Source = source;
        }
        for (int i = 0; i < layout.Feet.Length; i++)
        {
            Foot foot = layout.Feet[i];
            float bottom = FootGround(foot, body, terrain);
            rebuild |= bottom != extension.Bottoms[i];
            needsFooting |= bottom < foot.Rim[0].Z;
            extension.Bottoms[i] = bottom;
        }

        MeshInstance mesh = extension.Mesh;
        if (!needsFooting)
        {
            mesh.Model = null;
            return;
        }
        if (rebuild || mesh.Model == null)
        {
            mesh.Model = BuildExtension(source, layout, extension.Bottoms);
            mesh.EnsurePose();
        }
        for (int i = 0; i < layout.Slots.Length; i++) mesh.Palette[i] = body.Palette[layout.Slots[i]];
        mesh.Position = body.Position;
        mesh.Basis = body.Basis;
        mesh.ShadowOnly = body.ShadowOnly;
        mesh.Tag = tag;
        meshes.Add(mesh);
    }

    /// <summary>选取各款大厅需要接地的杆件底面。</summary>
    /// <param name="source">本次使用的实际外模。</param>
    /// <returns>按照原模型材质组织的脚底轮廓。</returns>
    private static Layout FindSupports(MeshModel source)
    {
        List<Foot> feet = new();
        switch (source.Info("cultiway_asset"), source.Info("cultiway_style"))
        {
            case ("hall_Cultiway.EasternHuman_0", "yuan") when source.Info("cultiway_frame") == "main_0":
                ReadFeet(source, "storey_1", "timber_light", 0f, feet);
                break;
            case ("hall_Cultiway.EasternHuman_1", "yuan"):
                ReadFeet(source, "roof_0", "tent_timber", 0f, feet);
                ReadFeet(source, "door", "yuan_gate_gold", 0f, feet);
                break;
            case ("hall_Cultiway.EasternHuman_1", "base"):
                ReadFeet(source, "storey_0", "door_lacquer_dark", source.Min.Z, feet);
                break;
        }
        return new Layout(feet.ToArray(), feet.Select(foot => foot.Slot).Distinct().ToArray());
    }

    /// <summary>去掉底盖三角面之间的边，沿剩余边组成每只脚的闭环。</summary>
    /// <param name="source">当前建筑外模。</param><param name="partName">包含柱脚的部件。</param>
    /// <param name="slotName">柱脚所用的材质。</param><param name="height">原柱脚底面的高度。</param>
    /// <param name="feet">存放找出的独立柱脚。</param>
    private static void ReadFeet(MeshModel source, string partName, string slotName, float height, List<Foot> feet)
    {
        int slot = source.SlotIndex(slotName), index = source.PartIndex(partName);
        if (slot < 0 || index < 0) return;
        MeshPart part = source.Parts[index];
        HashSet<(Vec3 From, Vec3 To)> edges = new();
        for (int triangle = 0; triangle < part.Tri.Length; triangle += 3)
        {
            if (part.Slot[triangle / 3] != slot || part.Nrm[3 * part.Tri[triangle] + 2] > -0.99f) continue;
            Vec3 a = Point(part, part.Tri[triangle]), b = Point(part, part.Tri[triangle + 1]), c = Point(part, part.Tri[triangle + 2]);
            if (a.Z != height || b.Z != height || c.Z != height) continue;
            AddEdge(b, a);
            AddEdge(c, b);
            AddEdge(a, c);
        }

        Dictionary<Vec3, Vec3> next = edges.ToDictionary(edge => edge.From, edge => edge.To);
        while (next.Count > 0)
        {
            Vec3 start = next.Keys.First(), at = start;
            List<Vec3> rim = new();
            while (next.TryGetValue(at, out Vec3 point))
            {
                next.Remove(at);
                rim.Add(at);
                at = point;
            }
            if (at.Equals(start) && rim.Count >= 3) feet.Add(new Foot(rim.ToArray(), slot));
        }

        void AddEdge(Vec3 from, Vec3 to)
        {
            if (!edges.Remove((to, from))) edges.Add((from, to));
        }
    }

    /// <summary>按模型中的原索引读取位置。</summary>
    /// <param name="part">包含顶点的部件。</param><param name="vertex">顶点序号。</param>
    /// <returns>建筑坐标中的点。</returns>
    private static Vec3 Point(MeshPart part, int vertex) =>
        new(part.Pos[vertex * 3], part.Pos[vertex * 3 + 1], part.Pos[vertex * 3 + 2]);

    /// <summary>取柱脚外沿最低的地面，略埋一段以便接稳斜坡。</summary>
    /// <param name="foot">原脚底轮廓。</param><param name="body">已放置的建筑。</param><param name="terrain">当前地面。</param>
    /// <returns>补脚底端在建筑坐标中的高度。</returns>
    private static float FootGround(Foot foot, MeshInstance body, TerrainCache terrain)
    {
        float ground = float.PositiveInfinity;
        foreach (Vec3 local in foot.Rim)
        {
            Vec3 at = body.Position + body.Basis.Mul(local);
            ground = Math.Min(ground, terrain.SampleHeight(at.X, at.Y));
        }
        // 按约百分之一地图格向下取整，微小波动不必重建网格。
        float height = (ground - 0.02f - body.Position.Z) / body.Basis.C2.Z;
        return Math.Min(foot.Rim[0].Z, (float)Math.Floor(height * 1024f) / 1024f);
    }

    /// <summary>沿原底面轮廓向下接柱，并让新木纹接续原柱身。</summary>
    /// <param name="source">提供原材质的外模。</param><param name="layout">原脚底轮廓与色槽。</param>
    /// <param name="bottoms">各脚独立的接地高度。</param><returns>可直接绘制的补脚模型。</returns>
    private static MeshModel BuildExtension(MeshModel source, Layout layout, float[] bottoms)
    {
        MeshBuilder builder = new("cultiway_town_hall_feet");
        foreach (int slot in layout.Slots)
            builder.Slot(source.SlotNames[slot], source.SlotKind[slot], source.SlotColor[slot], source.SlotFlags[slot]);
        builder.Part("hall_feet", -1, new Vec3(0f, 0f, 0f));
        for (int i = 0; i < layout.Feet.Length; i++)
        {
            Foot foot = layout.Feet[i];
            float z = bottoms[i];
            if (z == foot.Rim[0].Z) continue;
            int slot = Array.IndexOf(layout.Slots, foot.Slot);
            for (int edge = 0; edge < foot.Rim.Length; edge++)
            {
                Vec3 a = foot.Rim[edge], b = foot.Rim[(edge + 1) % foot.Rim.Length];
                builder.Face(slot, a, new Vec3(a.X, a.Y, z), new Vec3(b.X, b.Y, z), b);
            }
        }

        MeshModel result = builder.Build();
        if (source.SlotTexture == null) return result;
        int[] textures = layout.Slots.Select(slot => source.SlotTexture[slot]).ToArray();
        if (Array.TrueForAll(textures, texture => texture < 0)) return result;
        result.Textures = source.Textures;
        result.SlotTexture = textures;
        MeshPart legs = result.Parts[0];
        legs.Uv = new float[legs.VertexCount * 2];
        float scale = source.InfoFloat("cultiway_surface_scale", 0.8f);
        for (int vertex = 0; vertex < legs.VertexCount; vertex++)
        {
            int p = vertex * 3, uv = vertex * 2;
            bool side = Math.Abs(legs.Nrm[p]) > Math.Abs(legs.Nrm[p + 1]);
            legs.Uv[uv] = legs.Pos[p + (side ? 1 : 0)] * scale / 0.103f;
            legs.Uv[uv + 1] = legs.Pos[p + 2] * scale / 0.34f;
        }
        return result;
    }
}
#endif
