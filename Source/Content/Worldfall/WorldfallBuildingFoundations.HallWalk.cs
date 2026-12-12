#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using FirstPerson.Core;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallBuildingFoundations
{
    private static readonly ConditionalWeakTable<Building, HallWalk> HallWalks = new();

    private sealed class HallWalk
    {
        internal MeshInstance Body;
        internal List<MeshInstance> Stairs;
        internal MeshModel Source;
        internal MeshModel Collision;
        internal float Scale;
        internal bool NearStairs;
        internal readonly List<WalkFlight> Flights = new();
    }

    private readonly struct WalkFlight(MeshModel model, Vec3 origin, Mat3 basis)
    {
        internal readonly MeshModel Model = model;
        internal readonly Vec3 Origin = origin;
        internal readonly Mat3 Basis = basis;
    }

    private static bool IsHallModel(MeshModel source) =>
        source?.Name is WorldfallMeshes.SectHallFamily or
            WorldfallMeshes.SectHallFamily + "_m" or WorldfallMeshes.SectHallFamily + "_f";

    /// <summary>军营建成和废墟外模都可从真实石阶接地。</summary>
    /// <param name="source">当前显示的建筑模型。</param>
    private static bool IsBarracksModel(MeshModel source) =>
        source?.Info("cultiway_asset") == WorldfallSectHallInterior.BarracksAssetId;

    /// <summary>大殿、军营和有门洞挡面的模型使用精细的踏面与碰撞。</summary>
    /// <param name="source">当前显示的建筑模型。</param>
    private static bool UsesStairCollision(MeshModel source) =>
        IsHallModel(source) || IsBarracksModel(source) && source.Info("cultiway_frame") == "main_0" ||
        source?.Info("cultiway_gate_barrier") != null ||
        source?.Info("cultiway_room_model") != null && source.Info("cultiway_stair_join") != null;

    /// <summary>角色靠近延长段时，继续用原生接口提交这座建筑的碰撞。</summary>
    private static bool UseHallStairCollider(bool nearby, Building building) => nearby ||
        HallWalks.TryGetValue(building, out HallWalk walk) && walk.NearStairs && UsesStairCollision(walk.Body.Model);

    /// <summary>在每件石阶自己的坐标里测镜头到边缘的距离，楼梯尽头也有原生踏面。</summary>
    private static bool NearHallStairs(List<MeshInstance> stairs, float x, float y)
    {
        foreach (MeshInstance step in stairs)
        {
            Vec3 offset = new(x - step.Position.X, y - step.Position.Y, 0f);
            Vec3 across = step.Basis.C0, along = step.Basis.C1;
            float acrossSquared = Vec3.Dot(across, across), alongSquared = Vec3.Dot(along, along);
            float localX = Vec3.Dot(offset, across) / acrossSquared, localY = Vec3.Dot(offset, along) / alongSquared;
            Vec3 min = step.Model.Min, max = step.Model.Max;
            float dx = Math.Max(min.X - localX, Math.Max(0f, localX - max.X));
            float dy = Math.Max(min.Y - localY, Math.Max(0f, localY - max.Y));
            if (dx * dx * acrossSquared + dy * dy * alongSquared <= 16f) return true;
        }
        return false;
    }

    private static float ClearHallPlatform(float ground, TerrainCache terrain, FootingShape shape,
        float x, float y, float width, float angle, float deckZ)
    {
        float high = float.NegativeInfinity;
        float cosine = (float)Math.Cos(angle), sine = (float)Math.Sin(angle);
        int columns = Math.Max(1, (int)Math.Ceiling((shape.Max.X - shape.Min.X) * width * 2f));
        int rows = Math.Max(1, (int)Math.Ceiling((shape.Max.Y - shape.Min.Y) * width * 2f));
        for (int row = 0; row <= rows; row++)
        for (int column = 0; column <= columns; column++)
        {
            float localX = shape.Min.X + (shape.Max.X - shape.Min.X) * column / columns;
            float localY = shape.Min.Y + (shape.Max.Y - shape.Min.Y) * row / rows;
            if (!WithinFooting(shape.Loops, localX, localY)) continue;
            float worldX = x + (localX * cosine - localY * sine) * width;
            float worldY = y + (localX * sine + localY * cosine) * width;
            high = Math.Max(high, terrain.SampleHeight(worldX, worldY));
        }
        return Math.Max(ground, high + GroundClearance - deckZ * width + NativeGroundInset);
    }

    private static bool WithinFooting(Vec3[][] outlines, float x, float y)
    {
        bool inside = false;
        foreach (Vec3[] outline in outlines)
        for (int i = 0; i < outline.Length; i++)
        {
            Vec3 a = outline[i], b = outline[(i + 1) % outline.Length];
            if ((a.Y > y) != (b.Y > y) && x < a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y))
                inside = !inside;
        }
        return inside;
    }

    /// <summary>使角色向前移动时使用和脚下支撑相同的建筑网格。</summary>
    /// <param name="nb">原生建筑的绘制记录。</param>
    /// <param name="model">用于生成横向碰撞的模型。</param>
    /// <param name="s">原生建筑的高度倍率。</param>
    /// <param name="across">原生用于放置碰撞轮廓的水平倍率。</param>
    private static void UseHallFootprint(object nb, ref MeshModel model, ref float s, ref float across)
    {
        if (!UsesStairCollision(model)) return;
        MeshModel source = model;
        RegisterHallWalkModel((Building)BuildingOwner.GetValue(nb), ref model, ref s);
        // 行走网格已经按实际大小生成，水平轮廓也要用同一倍率。
        if (model != source) across = s;
    }

    /// <summary>让横向碰撞的格子比踏面短，防止小体型角色还没踩上一级，就碰到下一级的边。</summary>
    /// <param name="model">原生准备划分碰撞格的网格。</param>
    /// <param name="__result">横向碰撞格的大小。</param>
    private static void UseHallFootprintCell(MeshModel model, ref float __result)
    {
        if (model.Name is WorldfallMeshes.SectHallFamily + "_walk" or
            WorldfallMeshes.SectHallFamily + "_m_walk" or WorldfallMeshes.SectHallFamily + "_f_walk" ||
            (IsBarracksModel(model) || UsesStairCollision(model)) &&
            model.Name.EndsWith("_walk", StringComparison.Ordinal))
            __result = 0.10f;
    }

    private static void RegisterHallWalkModel(Building b, ref MeshModel model, ref float scale)
    {
        if (b == null || !UsesStairCollision(model) || !HallWalks.TryGetValue(b, out HallWalk walk)) return;
        if (!SameWalkModel(walk, model, scale))
        {
            walk.Collision = CreateHallWalkModel(model, walk.Body, walk.Stairs, scale);
            walk.Source = model;
            walk.Scale = scale;
            walk.Flights.Clear();
            foreach (MeshInstance stair in walk.Stairs) walk.Flights.Add(FlightInHall(walk.Body, stair, scale));
        }
        // 原生碰撞格按模型单位计算。在一格世界尺度下，每层踏面都有独立的落脚面。
        model = walk.Collision;
        scale = 1f;
    }

    private static bool SameWalkModel(HallWalk walk, MeshModel source, float scale)
    {
        if (walk.Source != source || walk.Scale != scale || walk.Flights.Count != walk.Stairs.Count) return false;
        for (int i = 0; i < walk.Flights.Count; i++)
        {
            WalkFlight before = walk.Flights[i], now = FlightInHall(walk.Body, walk.Stairs[i], scale);
            if (before.Model != now.Model || !SamePoint(before.Origin, now.Origin) ||
                !SamePoint(before.Basis.C0, now.Basis.C0) || !SamePoint(before.Basis.C1, now.Basis.C1) ||
                !SamePoint(before.Basis.C2, now.Basis.C2)) return false;
        }
        return true;
    }

    private static bool SamePoint(Vec3 a, Vec3 b) => Vec3.Dot(a - b, a - b) < 0.000025f;

    private static WalkFlight FlightInHall(MeshInstance body, MeshInstance stair, float scale)
    {
        Vec3 AlongHallAxes(Vec3 vector) => new(Vec3.Dot(vector, body.Basis.C0) / scale,
            Vec3.Dot(vector, body.Basis.C1) / scale, Vec3.Dot(vector, body.Basis.C2) / scale);
        return new WalkFlight(stair.Model, AlongHallAxes(stair.Position - body.Position),
            new Mat3(AlongHallAxes(stair.Basis.C0), AlongHallAxes(stair.Basis.C1), AlongHallAxes(stair.Basis.C2)));
    }

    private static MeshModel CreateHallWalkModel(MeshModel source, MeshInstance body, List<MeshInstance> stairs, float scale)
    {
        Mat3 enlarge = new(new Vec3(scale, 0f, 0f), new Vec3(0f, scale, 0f), new Vec3(0f, 0f, scale));
        List<MeshPart> parts = new(source.Parts.Length + stairs.Count);
        Vec3 min = source.Min * scale, max = source.Max * scale;
        string water = source.Info("cultiway_water_surface_part");
        foreach (MeshPart part in source.Parts)
            parts.Add(part.Name == water
                ? new MeshPart { Name = part.Name, Parent = part.Parent, Pos = [], Tri = [], Slot = [] }
                : TransformWalkPart(part, default, enlarge, part.Slot, ref min, ref max));

        if (source.Info("cultiway_gate_barrier") is string gate)
            parts.Add(GateBarrier(gate, scale));

        byte tread = (byte)Math.Max(0, source.SlotIndex(source.Info("cultiway_stair_tread")));
        foreach (MeshInstance stairsMesh in stairs)
        {
            WalkFlight flight = FlightInHall(body, stairsMesh, scale);
            foreach (MeshPart part in flight.Model.Parts)
            {
                byte[] slots = new byte[part.TriangleCount];
                for (int i = 0; i < slots.Length; i++) slots[i] = tread;
                parts.Add(TransformWalkPart(part, flight.Origin, flight.Basis, slots, ref min, ref max));
            }
        }
        MeshModel collision = source.Derive(source.Name + "_walk", parts.ToArray());
        collision.Min = min;
        collision.Max = max;
        return collision;
    }

    /// <summary>把门洞挡面只加入行走网格，门面和交互仍由原模型提供。</summary>
    /// <param name="gate">外模门洞的中心、底与顶高度、半宽。</param>
    /// <param name="scale">本次外模放置的倍率。</param>
    private static MeshPart GateBarrier(string gate, float scale)
    {
        float[] opening = Array.ConvertAll(gate.Split(','), value => float.Parse(value, CultureInfo.InvariantCulture) * scale);
        float left = opening[0] - opening[4] - 0.006f * scale;
        float right = opening[0] + opening[4] + 0.006f * scale;
        float y = opening[1], bottom = opening[2], top = opening[3];
        return new MeshPart
        {
            Name = "front_gate_barrier",
            Parent = -1,
            Pos = [left, y, bottom, right, y, bottom, right, y, top, left, y, top],
            Tri = [0, 1, 2, 0, 2, 3],
            Slot = [0, 0]
        };
    }

    private static MeshPart TransformWalkPart(MeshPart part, Vec3 origin, Mat3 basis, byte[] slots,
        ref Vec3 min, ref Vec3 max)
    {
        float[] points = new float[part.Pos.Length];
        for (int i = 0; i < points.Length; i += 3)
        {
            Vec3 at = origin + basis.Mul(new Vec3(part.Pos[i], part.Pos[i + 1], part.Pos[i + 2]));
            min = new Vec3(Math.Min(min.X, at.X), Math.Min(min.Y, at.Y), Math.Min(min.Z, at.Z));
            max = new Vec3(Math.Max(max.X, at.X), Math.Max(max.Y, at.Y), Math.Max(max.Z, at.Z));
            points[i] = at.X;
            points[i + 1] = at.Y;
            points[i + 2] = at.Z;
        }
        return new MeshPart { Name = part.Name, Parent = part.Parent, Pos = points, Tri = part.Tri, Slot = slots };
    }
}
#endif
