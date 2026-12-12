#if S3COND2_WORLDFALL
using System;
using System.Reflection;
using FirstPerson.Core;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    /// <summary>按独立床件登记原生床位，同时保留 Blender 中的真实床脚和铺面。</summary>
    /// <param name="room">院落室内。</param><param name="records">床件、睡卧方向和床边起身点。</param>
    private static void AddCourtyardBeds(Interior room, string records)
    {
        if (records == null) return;
        MeshInstance shell = room.Meshes[0];
        while (room.SpotUse.Count < room.Spots.Count) room.SpotUse.Add(string.Empty);
        foreach (string record in records.Split('|'))
        {
            string[] fields = record.Split(',');
            MeshInstance bed = CourtyardBedInstance(shell, fields[0], fields[1]);
            room.Meshes.Add(bed);
            Vec3 approach = shell.Position + shell.Basis.Mul(new Vec3(Number(fields[2]), Number(fields[3]), 0));
            room.Spots.Add([approach.X, approach.Y, 0f, 0f, bed.Position.Z]);
            room.SpotUse.Add("bed");
        }
    }

    /// <summary>把床的模型原点放在床脚中心，让 Worldfall 使用实际铺高、枕头和朝向。</summary>
    /// <param name="shell">院落的原始网格。</param><param name="name">可编辑的床件名称。</param>
    /// <param name="axis">床的纵轴。-x 表示横床的床头在右侧。</param>
    /// <returns>供原生房间绘制和休息交互使用的床。</returns>
    private static MeshInstance CourtyardBedInstance(MeshInstance shell, string name, string axis)
    {
        MeshModel source = shell.Model;
        int index = source.PartIndex(name);
        MeshPart original = source.Parts[index];
        float[] vertices = (float[])original.Pos.Clone();
        Vec3 low = new(vertices[0], vertices[1], vertices[2]), high = low;
        for (int i = 3; i < vertices.Length; i += 3)
        {
            low = new Vec3(Math.Min(low.X, vertices[i]), Math.Min(low.Y, vertices[i + 1]), Math.Min(low.Z, vertices[i + 2]));
            high = new Vec3(Math.Max(high.X, vertices[i]), Math.Max(high.Y, vertices[i + 1]), Math.Max(high.Z, vertices[i + 2]));
        }
        Vec3 origin = new((low.X + high.X) * 0.5f, (low.Y + high.Y) * 0.5f, low.Z);
        bool reversed = axis == "-x";
        float direction = reversed ? -1f : 1f;
        for (int i = 0; i < vertices.Length; i += 3)
        {
            vertices[i] = (vertices[i] - origin.X) * direction;
            vertices[i + 1] = (vertices[i + 1] - origin.Y) * direction;
            vertices[i + 2] -= origin.Z;
        }
        Vec3 minimum = low - origin, maximum = high - origin;
        Mat3 basis = shell.Basis;
        float[] normals = original.Nrm;
        if (reversed)
        {
            // 同时转动局部网格和实例方向，床在原处，人物改为头朝外墙。
            normals = (float[])normals.Clone();
            for (int i = 0; i < normals.Length; i += 3)
            {
                normals[i] = -normals[i];
                normals[i + 1] = -normals[i + 1];
            }
            (minimum, maximum) = (new Vec3(-maximum.X, -maximum.Y, minimum.Z),
                new Vec3(-minimum.X, -minimum.Y, maximum.Z));
            basis = new Mat3(basis.C0 * -1f, basis.C1 * -1f, basis.C2);
        }
        MeshPart part = new()
        {
            Name = name, Parent = -1, Pos = vertices, Tri = original.Tri,
            Nrm = normals, Axis = original.Axis, Slot = original.Slot, Uv = original.Uv, Version = original.Version
        };
        MeshModel model = source.Derive(name, [part]);
        model.Min = minimum;
        model.Max = maximum;
        WorldfallMeshes.SetInfo(model, $"use=bed;sleeps=1;lie={(reversed ? "x" : axis)};walk=0");
        // 床本身交给原生绘制与休息检查，墙壳里隐藏同一份床件。
        shell.Hidden |= 1UL << index;
        return new MeshInstance
        {
            Model = model, Palette = shell.Palette, NoShadow = true, Tag = -1,
            Position = shell.Position + shell.Basis.Mul(origin), Basis = basis
        };
    }

    /// <summary>多人间相邻时，用房间真实墙面限制原生床位提示。</summary>
    /// <param name="assembly">Worldfall 程序集。</param><param name="harmony">室内补丁组。</param>
    private static void InstallCourtyardBedAccess(Assembly assembly, Harmony harmony)
    {
        Type sleep = assembly.GetType("FirstPerson.Towns.HomeLife");
        harmony.Patch(AccessTools.Method(sleep, "NearBed"), postfix: Hook(nameof(KeepBarracksBedReachable)));
    }

    /// <summary>只有同侧能接近的床才显示原生睡眠提示，避免隔墙选中另一间的铺位。</summary>
    /// <param name="room">当前室内。</param><param name="eye">玩家在地板上的位置。</param>
    /// <param name="yaw">玩家视线方向。</param><param name="__result">原生床位检测结果。</param>
    private static void KeepBarracksBedReachable(Interior room, Vector2 eye, float yaw, ref bool __result)
    {
        if (!__result || !IsCourtyardRoom(room) ||
            !RoomInteractions.TryGetValue(room, out RoomInteraction interaction)) return;
        float feet = floorHeight();
        foreach (MeshInstance bed in room.Meshes)
        {
            if (Sleepers.Sleeps(bed.Model) == 0 || Mathf.Abs(bed.Position.Z - feet) > 0.6f) continue;
            Vector2 center = new(bed.Position.X, bed.Position.Y);
            Vector2 delta = center - eye;
            float distance = delta.sqrMagnitude;
            if (distance > 1.69f || !float.IsNaN(yaw) && distance >= 0.25f &&
                Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg)) > 50f)
                continue;
            if (!CourtyardFurnitureBlocked(interaction, eye, center, feet)) return;
        }
        __result = false;
    }

    /// <summary>家具选择沿视线检查实墙，靠墙摆放的椅凳仍可从房间内选中。</summary>
    /// <param name="interaction">室内真实墙面。</param><param name="eye">玩家脚下位置。</param>
    /// <param name="at">家具位置。</param><param name="feet">玩家当前地面高度。</param>
    private static bool CourtyardFurnitureBlocked(RoomInteraction interaction, Vector2 eye, Vector2 at, float feet)
    {
        float height = feet + RoomFloor.HeadOf(roomBodyHeight()) * 0.5f;
        return HallWallTravel(interaction, new Vector3(eye.x, eye.y, height), new Vector3(at.x, at.y, height),
            Vector3.one * 0.04f) < 1f;
    }
}
#endif
