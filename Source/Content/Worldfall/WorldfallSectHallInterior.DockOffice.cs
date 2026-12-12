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
    /// <summary>东人普通码头的外模编号。</summary>
    private const string DockOfficeAssetId = "docks_Cultiway.EasternHuman";
    /// <summary>码头货运办公室的独立内模名称。</summary>
    private const string DockOfficeModelName = "building_cultiway_" + DockOfficeAssetId + "_interior";
    /// <summary>独立内模的地板在实景中比栈桥低的高度，单位为地图格。</summary>
    private const float DockOfficeFloorOffset = -0.20f;
    /// <summary>在开门时为视点留出的净距，避免走到门洞取景面外。</summary>
    private const float DockDoorClearance = 0.15f;
    /// <summary>把原生的整块房间地形放到房间绘制距离以外，脚下由木地板支撑。</summary>
    private const float DockOfficeBaseHeight = -256f;
    /// <summary>已加载且可用于进入的办公室网格。</summary>
    private static MeshModel dockOfficeModel;

    /// <summary>用办公室内模登记单层地面、门和侧窗。</summary>
    /// <param name="interiorModel">办公室网格。</param>
    internal static Interior CreateDockOfficeRoom(MeshModel interiorModel)
    {
        Interior room = BuildHumanRoom(interiorModel);
        room.MinY = room.DoorY + DockDoorClearance;
        TerrainCache terrain = room.Floor;
        terrain.OutsideHeight = DockOfficeBaseHeight;
        for (int i = 0; i < terrain.Heights.Length; i++)
            terrain.Heights[i] = terrain.Ground[i] = DockOfficeBaseHeight;
        SetBalconyLightFloor(room);
        return room;
    }

    /// <summary>判断正在绘制的房间是否为码头办公室。</summary>
    /// <param name="room">当前房间。</param>
    private static bool IsDockOfficeRoom(Interior room) =>
        room != null && room.Meshes.Count > 0 && room.Meshes[0].Model?.Name == DockOfficeModelName;

    /// <summary>在登记室内访客时，使用区分办公室和泊位的建筑判定。</summary>
    /// <param name="instructions">原生访客登记指令。</param>
    private static IEnumerable<CodeInstruction> ExcludeDockedShipsFromOffice(IEnumerable<CodeInstruction> instructions)
    {
        FieldInfo insideBuilding = AccessTools.Field(typeof(Actor), nameof(Actor.inside_building));
        List<CodeInstruction> code = new(instructions);
        CodeInstruction building = code.Find(instruction => instruction.LoadsField(insideBuilding));
        if (building == null) throw new InvalidOperationException("找不到 Worldfall 室内访客的建筑登记。");

        building.opcode = OpCodes.Call;
        building.operand = AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(RoomOfDockVisitor));
        return code;
    }

    /// <summary>船只的建筑记录代表停靠或修理地点，只有访客需要放进办公室。</summary>
    /// <param name="actor">准备登记的船只或访客。</param>
    private static Building RoomOfDockVisitor(Actor actor)
    {
        Building building = actor.inside_building;
        return actor.asset?.is_boat == true && building?.asset?.id == DockOfficeAssetId ? null : building;
    }

}
#endif
