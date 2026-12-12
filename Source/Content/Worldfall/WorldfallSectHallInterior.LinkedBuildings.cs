#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using FirstPerson.Core;
using HarmonyLib;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    /// <summary>由各建筑外观直接指定的独立房间。</summary>
    private static readonly Dictionary<string, MeshModel> LinkedRooms = new(StringComparer.Ordinal);

    /// <summary>登记随建筑发布的房间，并加载它们指定的木纹。</summary>
    /// <param name="models">已载入的正式模型。</param>
    private static void LoadLinkedRooms(IEnumerable<MeshModel> models)
    {
        LinkedRooms.Clear();
        foreach (MeshModel room in models)
        {
            if (room.Info("cultiway_room_asset") == null) continue;
            ApplyHallWood(room);
            LinkedRooms.Add(room.Name, room);
        }
    }

    /// <summary>按本帧的实际外观读取对应房间，交互时使用已登记的门口。</summary>
    /// <param name="building">当前建筑。</param>
    /// <param name="exterior">已经选好的外观或空值。</param>
    /// <returns>当前完工外观对应的房间。</returns>
    private static MeshModel LinkedRoomFor(Building building, MeshModel exterior)
    {
        if (building?.asset == null) return null;
        if (exterior == null) return Doors.TryGetValue(building, out Doorway doorway) ? doorway.RoomModel : null;
        if (exterior.Info("cultiway_entry_sill") == null || exterior.Info("cultiway_room_model") is not string name)
            return null;
        return LinkedRooms.TryGetValue(name, out MeshModel room) && room.Info("cultiway_room_asset") == building.asset.id
            ? room : null;
    }

    /// <summary>当前参观的是随建筑外观登记的房间。</summary>
    /// <param name="room">正在使用的室内。</param>
    private static bool IsLinkedRoom(Interior room) => room != null && room.Meshes.Count > 0 &&
        room.Meshes[0].Model?.Info("cultiway_room_asset") != null;

    /// <summary>在原生分配房间碰撞格时，为高楼保留每层踏面和隔板所需的空间。</summary>
    /// <param name="instructions">原生的房间地面构建指令。</param>
    /// <returns>仍由原生完成碰撞格构建的指令。</returns>
    private static IEnumerable<CodeInstruction> FitLinkedRoomColumns(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo allocator = AccessTools.Method(typeof(ColumnField), nameof(ColumnField.Empty),
            [typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int)]);
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(allocator))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(WorldfallSectHallInterior),
                    nameof(LinkedRoomColumnCapacity)));
            }
            yield return instruction;
        }
    }

    /// <summary>按实际可走层数为高楼分配碰撞格容量。</summary>
    /// <param name="original">原生房间的容量。</param>
    /// <param name="room">正在构建碰撞的房间。</param>
    /// <returns>原生可直接使用的碰撞格容量。</returns>
    private static int LinkedRoomColumnCapacity(int original, Interior room)
    {
        if (!IsLinkedRoom(room)) return original;
        int floors = HallFloors(room.Meshes[0].Model).Length;
        return Math.Max(original, 16 + floors * 9);
    }
}
#endif
